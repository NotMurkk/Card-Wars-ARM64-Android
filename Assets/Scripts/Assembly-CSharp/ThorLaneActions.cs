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
                Art("CheckMark", Around(new Vector2(r.center.x, r.y + 67), 74, 74));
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
            var y = r.y + 105;
            var b = Around(new Vector2(x, y), 140, 78);
            if (ControllerFocus(i))
                Art("Tutorial_Arrow", Around(new Vector2(r.xMax + 18, y), 62, 62));
            Art("uiButtonGreen", ControllerFocus(i) ? Pad(b, 5) : b, true, .45f);
            Letter(KFFLocalization.Get("!!FLOOP"), Around(new Vector2(x, y), 114, 35));
            Art("Frame_Cost", Around(new Vector2(x, r.y + 43), 65, 65));
            Letter(creature.DetermineFloopCost().ToString(), Around(new Vector2(x, r.y + 43), 52, 38));
            break;
        }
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
