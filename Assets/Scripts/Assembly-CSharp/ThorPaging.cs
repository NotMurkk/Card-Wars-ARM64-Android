#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections;
using UnityEngine;

public sealed partial class ThorHand
{
    // The first four pages recycle UIFastGrid cells. Build and hero selection
    // use UIGrid. All six have a horizontal UIDraggablePanel on the grid parent.
    static Transform PagingGrid(Transform page)
    {
        switch (page.name)
        {
            case "D_0_Inventory":
            case "C_0_Fuse": return page.Find("Table/Table/UIGrid");
            case "E_0_SellCards": return page.Find("CardTable/CardTable/UIGrid");
            case "B_1_AddPanel": return page.Find("Table_Root/Table/UITable");
            case "B_0_BuildDeck": return page.Find("Table/CardTable/UIGrid");
            case "B_4_SelectHero": return page.Find("TableRoot/Table/UITable");
            default: return null;
        }
    }

    bool PagingAllowed()
    {
        return live && !paused && !hand && !BattleManagerScript.GetInstance() &&
            !touchActive && Input.touchCount == 0 && !UICamera.InputLocked && !UICamera.useInputEnabler &&
            topOrder >= 1 && topOrder <= 2 && DeckCameraLive();
    }

    bool VisiblePageCard(Key key, Transform grid, UIDraggablePanel drag)
    {
        var col = key.col;
        if (key.group != Group.Top || !Enabled(col) || !col.transform.IsChildOf(grid) || !UpperCell(col) ||
            !drag.panel.IsVisible(col.bounds.center)) return false;
        var cam = CameraFor(col.gameObject.layer);
        if (!cam || !cam.isActiveAndEnabled) return false;
        var p = Project(cam, col.bounds.center);
        if (!InScreen(p)) return false;
        var prior = UICamera.currentCamera;
        try { return HitUpper(col, ScreenPixel(p)); }
        finally { UICamera.currentCamera = prior; }
    }

    bool PageCollection(int direction)
    {
        if (direction == 0 || !PagingAllowed() || Time.unscaledTime < lockUntil) return false;
        // Start at the focused cell. A shoulder press on a lower control instead
        // uses the first unobstructed card in the active upper page.
        for (int n = -1; n < keys.Count; ++n)
        {
            int index = n < 0 ? focus : n;
            if (index < 0 || index >= keys.Count || (n >= 0 && index == focus)) continue;
            var key = keys[index];
            if (key.group != Group.Top || !Enabled(key.col) || !UpperCell(key.col)) continue;
            var page = key.col.transform;
            while (page && !DeckPage(page)) page = page.parent;
            if (!page || !page.gameObject.activeInHierarchy) continue;
            bool edit = page.name == "B_1_AddPanel" || page.name == "B_4_SelectHero";
            if (topOrder != (edit ? 2 : 1)) continue;
            var grid = PagingGrid(page);
            if (!grid || !grid.gameObject.activeInHierarchy) continue;
            var drag = grid.parent.GetComponent<UIDraggablePanel>();
            if (!drag || !drag.isActiveAndEnabled || !drag.panel || !drag.panel.isActiveAndEnabled ||
                drag.panel.clipping == UIDrawCall.Clipping.None || drag.scale.x == 0f ||
                !VisiblePageCard(key, grid, drag)) continue;
            var spring = drag.GetComponent<SpringPanel>();
            if (drag.Pressed || (spring && spring.enabled)) return true;

            var fast = grid.GetComponent<UIFastGrid>();
            var fixedGrid = grid.GetComponent<UIGrid>();
            float pitch = fast ? fast.cellWidth : fixedGrid ? fixedGrid.cellWidth : 0;
            pitch *= Mathf.Abs(grid.localScale.x);
            var clip = drag.panel.clipRange;
            if (pitch <= 0 || clip.z <= 0 || !drag.shouldMoveHorizontally) return false;

            // Work in panel units. Anchor scale, oversized pools, and clipped
            // edge cards must not determine the length of a page.
            float soft = drag.panel.clipping == UIDrawCall.Clipping.SoftClip ? drag.panel.clipSoftness.x : 0;
            float half = clip.z * .5f - soft;
            var bounds = drag.bounds;
            float first = bounds.min.x + half;
            float last = bounds.max.x - half;
            if (half <= 0 || first >= last) return false;
            bool shoulder = Input.GetKeyDown(KeyCode.JoystickButton4) || Input.GetKeyDown(KeyCode.JoystickButton5);
            int columns = shoulder ? Mathf.Max(1, Mathf.FloorToInt(2 * half / pitch)) : 1;
            int sign = direction < 0 ? -1 : 1;
            float delta = Mathf.Clamp(clip.x + sign * columns * pitch, first, last) - clip.x;
            if (delta * sign < .5f) return false;
            Vector3 wanted = drag.transform.InverseTransformPoint(key.col.bounds.center);
            wanted.x += sign * Mathf.Max(pitch, Mathf.Abs(delta));
            if (hover) { hover.OnHover(false); hover = null; }
            showFocus = 0;
            drag.currentMomentum = Vector3.zero;
            Vector3 goal = drag.transform.localPosition - Vector3.right * delta;
            spring = SpringPanel.Begin(drag.gameObject, goal, 26f);
            lockUntil = Time.unscaledTime + .28f;
            StartCoroutine(FinishCollectionPage(grid, drag, spring, goal, wanted, surfaceVersion, topOrder));
            return true;
        }
        return false;
    }

    IEnumerator FinishCollectionPage(Transform grid, UIDraggablePanel drag, SpringPanel spring,
        Vector3 goal, Vector3 wanted, int generation, int order)
    {
        float deadline = Time.unscaledTime + .7f;
        while (spring && spring.isActiveAndEnabled && spring.target == goal && Time.unscaledTime < deadline)
        {
            if (!drag || !drag.isActiveAndEnabled || drag.Pressed || !PagingAllowed() ||
                generation != surfaceVersion || order != topOrder) yield break;
            yield return null;
        }
        // The native grid populates new rows in batches. A pooled collider can
        // now represent a different item, so restore the row and column by position.
        if (!drag || !grid || !grid.gameObject.activeInHierarchy || !PagingAllowed() ||
            generation != surfaceVersion || order != topOrder || drag.transform.localPosition != goal) yield break;
        yield return null;
        candidates = null;
        nextCandidates = scanAt = 0;
        repaint = true;
        yield return null;
        if (!drag || !drag.panel || !grid || !grid.gameObject.activeInHierarchy || drag.Pressed ||
            !PagingAllowed() || generation != surfaceVersion || order != topOrder ||
            drag.transform.localPosition != goal) yield break;
        float best = float.MaxValue;
        int next = -1;
        for (int i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (!VisiblePageCard(key, grid, drag)) continue;
            var delta = drag.transform.InverseTransformPoint(key.col.bounds.center) - wanted;
            float score = Mathf.Abs(delta.x) + 3f * Mathf.Abs(delta.y);
            if (score < best) { best = score; next = i; }
        }
        if (next < 0) yield break;
        focus = next;
        showFocus = float.PositiveInfinity;
        repaint = true;
    }
}
#endif
