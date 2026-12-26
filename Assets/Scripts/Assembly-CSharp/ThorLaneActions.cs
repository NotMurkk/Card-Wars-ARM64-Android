#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // Each key retains the original floor button as its only action. The game
    // remains responsible for the effect, cost, targeting and confirmation.
    int FloopLane(Collider col)
    {
        if (!col || !hand || selected || !tileVisible || topOrder != 1 || !hand.CanPlay() || col.name != "FLOOPButton" || !GameState.Instance.IsSetUp)
            return -1;
        var battle = PanelManagerBattle.GetInstance();
        if (!battle || battle.P1FloorDisplays == null)
            return -1;
        for (int i = 0; i < 4 && i < battle.P1FloorDisplays.Length; i++)
        {
            var floor = battle.P1FloorDisplays[i];
            if (floor && floor.floopButton == col.gameObject && GameState.Instance.LaneHasCreature(PlayerType.User, i))
                return i;
        }

        return -1;
    }

    bool FocusedFloop(int i)
    {
        return tileVisible && !selected && focus >= 0 && focus < keys.Count && ControllerFocus(focus) && keys[focus].group == Group.Floop && keys[focus].lane == i && FloopLane(keys[focus].col) == i;
    }

    int legalLanes;
    void RefreshLanes()
    {
        legalLanes = 0;
        if (!SameSelection() || selectedCard.Form == null)
            return;
        for (int i = 0; i < 4; ++i)
            if (selectedCard.Form.CanPlay(PlayerType.User, i))
                legalLanes |= 1 << i;
    }

    void MoveLane(int direction)
    {
        int next = target;
        for (int i = 0; i < 4; i++)
        {
            next = (next + (direction > 0 ? 1 : 3)) % 4;
            if (legalLanes == 0 || (legalLanes & (1 << next)) != 0)
                break;
        }

        target = next;
        selected.ThorHighlight(target);
    }

    void DimBattleDuringPlacement()
    {
        if (!selected || !tileVisible || !shade) return;
        foreach (var k in keys)
        {
            if (k.group != Group.Tray || !k.col || k.col.name != "Q_2_BattleButton") continue;
            var rect = KeyRect(k);
            if (rect.width > 0) Image(Pad(rect, 3), shade, new Rect(0,0,1,1));
            return;
        }
    }

    void DrawLaneAction(int lane, Rect r)
    {
        if (!tileVisible)
            return;
        if (selected)
        {
            if ((legalLanes & (1 << lane)) == 0)
            {
                if (shade)
                    Image(r, shade, new Rect(0, 0, 1, 1));
            }
            else
            {
                bool hot = lane == target;
                if (hot) Art("CheckMark", Around(new Vector2(r.center.x, r.y + 59), 87, 87));
                Letter((lane+1).ToString(), Around(new Vector2(r.center.x, r.y+(hot ? 129 : 92)), 80, hot ? 42 : 50), hot);
            }
            return;
        }

        for (int i = 0; i < keys.Count; ++i)
        {
            var key = keys[i];
            if (key.group != Group.Floop || key.lane != lane || !Enabled(key.col) || FloopLane(key.col) != lane)
                continue;
            var creature = GameState.Instance.GetCreature(PlayerType.User, lane);
            if (creature == null)
                break;
            var x = r.center.x;
            var y = r.y + 111;
            var b = Around(new Vector2(x, y), 141, 78);
            Art("uiButtonGreen", ControllerFocus(i) ? Pad(b, 5) : b, true, .45f);
            Letter(KFFLocalization.Get("!!FLOOP"), Around(new Vector2(x, y), 114, 35));
            Art("Frame_Cost", Around(new Vector2(x, r.y + 43), 76, 76));
            Letter(creature.DetermineFloopCost().ToString(), Around(new Vector2(x, r.y + 43), 56, 43));
            break;
        }
    }

    // Use the lane's world-space anchor, so a dark landscape remains
    // unambiguous and the cue follows the real camera during a move.
    void DrawUpperLane()
    {
        if (!gameAtlas || !hand || !tileVisible || topOrder != 1 || target < 0 || target >= 4 ||
            (legalLanes & (1 << target)) == 0 || UICamera.useInputEnabler) return;
        var battle = PanelManagerBattle.GetInstance();
        if (!battle || battle.P1FloorDisplays == null || battle.P1FloorDisplays.Length <= target) return;
        var floor = battle.P1FloorDisplays[target];
        if (!floor || !floor.floopButton) return;
        var cam = CameraFor(0);
        if (!cam || !cam.isActiveAndEnabled) return;
        Vector3 pt = cam.WorldToScreenPoint(floor.floopButton.transform.position);
        if (pt.z <= 0) return;
        DrawLanePointer(pt, .95f);
    }

    void DrawLandscapeTarget()
    {
        if (!gameAtlas || !hand || hand.laneColliders == null || landTarget >= hand.laneColliders.Length ||
            !LandFree(landTarget) || UICamera.useInputEnabler) return;
        var box = hand.laneColliders[landTarget];
        var panel = PanelManagerBattle.GetInstance();
        if (!box || !panel || !panel.newCamera) return;
        var cam = panel.newCamera.GetComponent<Camera>();
        if (!cam || !cam.isActiveAndEnabled) return;
        var pt = cam.WorldToScreenPoint(box.transform.TransformPoint(box.center));
        if (pt.z > 0) DrawLanePointer(pt, -.25f);
    }

    void DrawLanePointer(Vector3 pt, float offset)
    {
        Rect uv, inner;
        if (!Source(gameAtlas, "Tutorial_Arrow", out uv, out inner)) return;
        float size = 87f * Screen.height / 1080f;
        var tip = new Vector2(pt.x, Screen.height - pt.y + size * (offset + .095f * Mathf.Sin(Time.unscaledTime * 6)));
        if (tip.y < size || tip.y > Screen.height - size) return;
        Matrix4x4 saved = GUI.matrix;
        try
        {
            GUIUtility.RotateAroundPivot(-90,tip);
            GUI.DrawTextureWithTexCoords(Around(tip,size,size),gameAtlas.texture,uv,true);
        }
        finally { GUI.matrix = saved; }
    }

    void FocusFloop()
    {
        if (!hand || selected || topOrder != 1 || !hand.CanPlay())
            return;
        for (int n = 1; n <= keys.Count; n++)
        {
            int i = (focus + n + keys.Count) % keys.Count;
            if (keys[i].group != Group.Floop || !Enabled(keys[i].col) || FloopLane(keys[i].col) != keys[i].lane)
                continue;
            focus = i;
            showFocus = float.PositiveInfinity;
            repaint = true;
            return;
        }
    }
}
#endif
