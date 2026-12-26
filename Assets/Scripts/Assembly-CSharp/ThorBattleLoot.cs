#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    bool lootReady;

    // SpawnChests creates these colliders after the last board scan. Refresh
    // once on the header's entrance and after a reveal returns to the board.
    void CheckBattleLoot()
    {
        var owner = CWBattleEndChestController.GetInstance();
        bool ready = owner && owner.earningHeader && owner.earningHeader.gameObject.activeInHierarchy &&
                     !owner.earningHeader.enabled && owner.openedChestCount < owner.chestCount &&
                     (!owner.tapAnywherePanel || !owner.tapAnywherePanel.activeInHierarchy);
        if (ready == lootReady) return;
        lootReady = ready;
        nextCandidates = scanAt = 0;
        repaint = true;
    }

    static int BattleLootSlot(Collider col, CWBattleEndChestController owner)
    {
        if (!owner || !col || owner.chestSpawnPoints == null) return -1;
        for (int i = 0; i < owner.chestCount && i < owner.chestSpawnPoints.Length; i++)
        {
            var anchor = owner.chestSpawnPoints[i];
            if (anchor && col.transform.IsChildOf(anchor)) return i;
        }
        return -1;
    }

    bool BattleLootActive(Collider col)
    {
        if (!lootReady || topOrder != 2 || UICamera.InputLocked || UICamera.inputHasFocus ||
            Time.timeScale <= 0f || !Enabled(col) || !VisibleKeys(Group.ResultChests)) return false;
        var owner = CWBattleEndChestController.GetInstance();
        if (BattleLootSlot(col, owner) < 0 || !owner.isActiveAndEnabled ||
            !owner.earningHeader || !ResultSettled(owner.earningHeader.transform) ||
            (owner.tapAnywherePanel && owner.tapAnywherePanel.activeInHierarchy)) return false;
        var trigger = col.GetComponent<CWResultChestTrigger>();
        return trigger && trigger.isActiveAndEnabled && trigger.card != null;
    }

    // The lower targets follow the original 3 + 2 arrangement. Keep each slot
    // attached to its own spawn point even after earlier chests have vanished.
    static Rect BattleLootBox(Collider col)
    {
        var owner = CWBattleEndChestController.GetInstance();
        int slot = BattleLootSlot(col, owner);
        if (slot < 0) return Rect.zero;
        int count = owner.chestCount;
        int rowSize = slot < 3 ? Mathf.Min(3, count) : count - 3;
        float spacing = count == 2 ? 464 : 378;
        float x = 620 + (slot % 3 - (rowSize - 1) * .5f) * spacing;
        float y = count < 4 ? 626 : slot < 3 ? 410 : 772;
        float side = count == 1 ? 446 : count == 2 ? 382 : 290;
        return Around(new Vector2(x, y), side, side);
    }

    // A nearer chest's generous collision box can hide the center of one
    // behind it. Use an exposed point on the same collider or decline the tap.
    static Vector2 BattleLootPoint(Camera cam, Collider col)
    {
        var saved = UICamera.currentCamera;
        try
        {
            var b = col.bounds;
            for (int i = 0; i < 5; i++)
            {
                var point = b.center;
                if (i == 1) point.y += b.extents.y * .72f;
                if (i >= 2)
                {
                    point.x -= b.extents.x * .9f;
                    point.y += b.extents.y * .92f;
                    if (i >= 3) point.z += b.extents.z * (i == 3 ? .6f : -.6f);
                }
                var p = Project(cam, point);
                if (InScreen(p) && HitUpper(col, ScreenPixel(p))) return p;
            }
            return new Vector2(-1, -1);
        }
        finally { UICamera.currentCamera = saved; }
    }

    void DrawBattleLoot()
    {
        if (!lootReady || topOrder != 2) return;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (k.group != Group.ResultChests || !BattleLootActive(k.col)) continue;
            var box = BattleLootBox(k.col);
            Art(ControllerFocus(i) ? "uiButtonGreen" : "uiButtonBlue", box, true);
            // GUIAtlas's original mystery chest has transparent padding above
            // and below its outline. Preserve the square sprite aspect.
            Art("Chance_chest", Around(box.center + Vector2.up * (box.width * .045f), box.width, box.width));
        }
    }
}
#endif
