#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections;
using UnityEngine;

public sealed partial class ThorHand
{
    int pagingVersion;
    bool PagingBusy { get; set; }

    void CancelPaging()
    {
        ForgetGridItem();
        ++pagingVersion;
        PagingBusy = false;
    }

    // A zoom can outlive its pooled cell. Only return focus to the same
    // inventory object, in the same visible grid, after the zoom dismisses.
    Transform readerGrid;
    object readerItem;
    float readerExpiry;

    void ForgetGridItem()
    {
        readerItem = null;
        readerGrid = null;
    }

    void RememberGridItem(Collider zoom)
    {
        var card = zoom.GetComponent<CWDeckZoom>();
        var hero = zoom.GetComponent<CWLeaderZoom>();
        if (!card && !hero) return;
        ForgetGridItem();
        var deck = PanelManagerDeck.GetInstance();
        if (!deck || !deck.activeCard) return;
        Transform page = deck.activeCard.transform;
        while (page && !DeckPage(page)) page = page.parent;
        if (!page) return;
        var grid = PagingGrid(page);
        if (!grid || !deck.activeCard.transform.IsChildOf(grid)) return;
        readerItem = card ? (object)card.card : hero.leader;
        readerGrid = grid;
        readerExpiry = Time.unscaledTime + 1.5f;
    }

    int ResumeGridItem()
    {
        if (readerItem == null) return -1;
        if (!readerGrid || !readerGrid.gameObject.activeInHierarchy || !padMode ||
            Time.unscaledTime >= readerExpiry || PagingBusy)
        {
            ForgetGridItem();
            return -1;
        }
        if (topOrder != 1 && topOrder != 2) return -1;
        if (!readerGrid.parent) return -1;
        var drag = readerGrid.parent.GetComponent<UIDraggablePanel>();
        if (!drag || !drag.panel || !drag.isActiveAndEnabled || drag.Pressed) return -1;
        for (int i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (key.group != Group.Top || !key.col || !key.col.transform.IsChildOf(readerGrid)) continue;
            var card = key.col.GetComponent<CWDeckCard>();
            var hero = key.col.GetComponent<CWDeckHero>();
            if (!(card && ReferenceEquals(card.card, readerItem)) &&
                !(hero && ReferenceEquals(hero.leader, readerItem))) continue;
            if (!VisiblePageItem(key, readerGrid, drag)) continue;
            ForgetGridItem();
            showFocus = float.PositiveInfinity;
            repaint = true;
            return i;
        }
        return -1;
    }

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

    bool PagingAllowed(bool dungeon = false)
    {
        return live && !paused && !hand && !BattleManagerScript.GetInstance() &&
            !touchActive && Input.touchCount == 0 && !UICamera.InputLocked && !UICamera.useInputEnabler &&
            (dungeon ? topOrder == 2 && VisibleKeys(Group.ExtrasPage) :
                topOrder >= 1 && topOrder <= 2 && DeckCameraLive());
    }

    bool VisiblePageItem(Key key, Transform grid, UIDraggablePanel drag)
    {
        var col = key.col;
        if (key.group != Group.Top || !Enabled(col) || !col.transform.IsChildOf(grid) ||
            !drag.panel.IsVisible(col.bounds.center)) return false;
        var cam = CameraFor(col.gameObject.layer);
        if (!cam || !cam.isActiveAndEnabled) return false;
        var p = Project(cam, col.bounds.center);
        if (!InScreen(p)) return false;
        var prior = UICamera.currentCamera;
        try { return HitUpper(col, ScreenPixel(p)); }
        finally { UICamera.currentCamera = prior; }
    }

    // Each dungeon column has its own vertical grid. Follow actual row centers
    // rather than the visible key list, which excludes clipped destinations.
    bool MoveDungeon(int direction, bool shoulder)
    {
        if ((!shoulder && Mathf.Abs(direction) != 2) || direction == 0 ||
            topOrder != 2 || focus < 0 || focus >= keys.Count) return false;
        var key = keys[focus];
        if (key.group != Group.Top || !Enabled(key.col) || !DungeonChoice(key.col)) return false;
        var grid = key.col.transform.parent;
        if (!grid || !grid.parent || (grid.name != "UIGridWorld" && grid.name != "UIGridStage") ||
            !Ancestor(grid, "I_4_Dungeon")) return false;
        var drag = grid.parent.GetComponent<UIDraggablePanel>();
        if (!drag || !drag.isActiveAndEnabled || drag.scale.y == 0f || !drag.panel ||
            !drag.panel.isActiveAndEnabled || drag.panel.clipping == UIDrawCall.Clipping.None) return false;
        var spring = drag.GetComponent<SpringPanel>();
        if (!PagingAllowed(true) || drag.Pressed || (spring && spring.enabled)) return true;

        var panel = drag.transform;
        float origin = panel.InverseTransformPoint(key.col.bounds.center).y;
        float sign = direction > 0 ? -1f : 1f;
        float nearest = float.PositiveInfinity;
        Collider row = null;
        for (int i = 0; i < grid.childCount; ++i)
        {
            var candidate = grid.GetChild(i).GetComponent<Collider>();
            if (candidate == key.col || !Enabled(candidate) || !DungeonChoice(candidate)) continue;
            float gap = sign * (panel.InverseTransformPoint(candidate.bounds.center).y - origin);
            if (gap <= .5f || gap >= nearest) continue;
            nearest = gap;
            row = candidate;
        }
        // Down from the final row can still reach Go or Close below.
        if (!row) return shoulder;
        var clip = drag.panel.clipRange;
        float half = clip.w * .5f;
        if (drag.panel.clipping == UIDrawCall.Clipping.SoftClip) half -= drag.panel.clipSoftness.y;
        if (half <= 0f) return false;
        drag.UpdateScrollbars(true);
        var bounds = drag.bounds;
        var wanted = panel.InverseTransformPoint(row.bounds.center);
        float margin = Mathf.Min(half, nearest * .5f);
        float center = Mathf.Clamp(clip.y, wanted.y - half + margin, wanted.y + half - margin);
        float delta = bounds.size.y <= 2f * half ? 0f :
            Mathf.Clamp(center, bounds.min.y + half, bounds.max.y - half) - clip.y;
        if (Mathf.Abs(delta) < .5f)
        {
            int index = KeyIndex(row);
            if (index >= 0 && VisiblePageItem(keys[index], grid, drag))
            {
                if (hover) { hover.OnHover(false); hover = null; }
                focus = index;
                showFocus = float.PositiveInfinity;
                repaint = true;
            }
            return true;
        }
        BeginPaging(grid, drag, panel.localPosition - Vector3.up * delta, wanted, row);
        return true;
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
                !VisiblePageItem(key, grid, drag)) continue;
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
            BeginPaging(grid, drag, drag.transform.localPosition - Vector3.right * delta, wanted, null);
            return true;
        }
        return false;
    }

    void BeginPaging(Transform grid, UIDraggablePanel drag, Vector3 goal, Vector3 wanted, Collider row)
    {
        if (hover) { hover.OnHover(false); hover = null; }
        showFocus = 0;
        drag.currentMomentum = Vector3.zero;
        var spring = SpringPanel.Begin(drag.gameObject, goal, 26f);
        lockUntil = Time.unscaledTime + .28f;
        PagingBusy = true;
        StartCoroutine(FinishPaging(grid, drag, spring, goal, wanted, row, ++pagingVersion, surfaceVersion, topOrder));
    }

    IEnumerator FinishPaging(Transform grid, UIDraggablePanel drag, SpringPanel spring,
        Vector3 goal, Vector3 wanted, Collider row, int version, int generation, int order)
    {
        bool dungeon = row != null;
        bool Current()
        {
            return version == pagingVersion && generation == surfaceVersion && order == topOrder &&
                grid && grid.gameObject.activeInHierarchy && drag && drag.isActiveAndEnabled &&
                drag.panel && !drag.Pressed && PagingAllowed(dungeon) && (!dungeon || Enabled(row));
        }
        try
        {
            float deadline = Time.unscaledTime + .7f;
            while (spring && spring.isActiveAndEnabled && spring.target == goal && Time.unscaledTime < deadline)
            {
                if (!Current()) yield break;
                yield return null;
            }
            // A pooled deck collider can represent a different card after the
            // spring. Keep A/X blocked through both grid refresh and key scan.
            if (!Current() || drag.transform.localPosition != goal) yield break;
            yield return null;
            if (!Current() || drag.transform.localPosition != goal) yield break;
            candidates = null;
            nextCandidates = scanAt = 0;
            repaint = true;
            yield return null;
            if (!Current() || drag.transform.localPosition != goal) yield break;
            int next = dungeon ? KeyIndex(row) : NearestPageCard(grid, drag, wanted);
            if (next < 0 || !VisiblePageItem(keys[next], grid, drag)) yield break;
            focus = next;
            showFocus = float.PositiveInfinity;
            repaint = true;
        }
        finally
        {
            if (version == pagingVersion) PagingBusy = false;
        }
    }

    int NearestPageCard(Transform grid, UIDraggablePanel drag, Vector3 wanted)
    {
        float best = float.MaxValue;
        int next = -1;
        for (int i = 0; i < keys.Count; i++)
        {
            var key = keys[i];
            if (!VisiblePageItem(key, grid, drag) || !UpperCell(key.col)) continue;
            var delta = drag.transform.InverseTransformPoint(key.col.bounds.center) - wanted;
            float score = Mathf.Abs(delta.x) + 3f * Mathf.Abs(delta.y);
            if (score < best) { best = score; next = i; }
        }
        return next;
    }
}
#endif
