#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

// Route widgets to one display and derive their input and rendering priority.
public sealed partial class ThorHand
{
    Group Named(Transform t)
    {
        var result = ResultGroup(t);
        if (result != Group.Top)
            return result;
        if (t.parent && t.parent.name == "Start" && t.parent.parent && t.parent.parent.name == "1_StartButton")
        {
            if (t.name == "Start_Label" || t.name == "Start_BG")
                return Group.Title;
            if (t.name == "UserAccount_Label")
                return Group.ObsoleteHint;
        }

        if (RoomDecoration(t))
            return Group.ObsoleteHint;
        var collection = CollectionGroup(t);
        if (collection != Group.Top)
            return collection;
        var extras = ExtrasGroup(t);
        if (extras != Group.Top)
            return extras;
        var options = OptionsGroup(t);
        if (options != Group.Top)
            return options;
        var room = RoomGroup(t);
        if (room != Group.Top)
            return room;
        if ((t.name == "PlaceLabel_Sprite" || t.name == "PlaceLabel_Label1" || t.name == "Label_BG1") && t.parent && t.parent.name == "B_1_Landscape_Placelabel")
            return Group.Landscape;
        if (t.name == "PlaceLabel_Sprite" && t.parent && t.parent.name == "B_5_PlayersFirstTurn_Placelabel")
            return Group.ObsoleteHint;
        switch (t.name)
        {
            case "Q_5_BattleRing_ProtoType":
            case "Q_5a_BattleRing_AttackTutorial":
            case "Q_5a_BattleRing_DefendTutorial":
                return Group.Ring;
            case "B_1_Landscape Cards":
                return Group.Landscape;
            case "B_3_KetchupBottle":
            case "B_4_BottleSpin_Label":
                if (t.parent && t.parent.name == "B")
                    return Group.TurnOrder;
                break;
            case "Q_0_CardTray":
                return Group.Tray;
            case "F_QuestInfo":
                return Group.Quest;
            case "F_0_QuestsMenu_BottomInfo":
            case "C_1_DeckMenu_BottomInfo":
            case "I_0_Extras_BottomInfo":
            case "D_0_MarketMenuBottomInfo":
            case "A_0_OptionsMenu_BottomInfo":
            case "E_0_GatchaMenuBottomInfo":
                return Group.Bar;
            case "Q_9_AbilityDescription":
                return Group.Ability;
            case "Q_1_CreatureInfoPanel":
                return Group.Creature;
            case "P_1_ZoomCard":
                return Group.Detail;
            case "P_6_LootOpen":
                return Group.LootAction;
            case "Q_6_BuildingDescription":
            case "Q_3_FloopDescription":
            case "Q_7_SpellDescription":
                return Group.Effect;
            case "Q_2_YesNo":
            case "Q_10_YesNoAbility":
                return Group.Activate;
            case "P_8_YesNoReshuffle":
            case "P_5_ReturnToMainMenu":
            case "P_3_WarningPopUp":
            case "P_4_ReplaceWindow":
            case "Q_12_SurrenderPopUp":
            case "B_2_ErrorPopup":
            // The chest, quest and dungeon screens each have an independent
            // full-inventory dialog. The chest one opens over the main menu.
            case "E_3_TooManyCards":
            case "D_3A_ExpandInventoryIncrease_Popup":
            case "D_3B_ExpandInventoryStore_Popup":
            case "F_2_TutorialNotCompletePopup":
            case "F_5_NotEnoughCoin":
            case "F_6_UnderMaintenance":
            case "M_Locked":
            case "J_TooManyCards":
            case "P_FCLeaderPopup":
                return Group.Modal;
        }

        if (t.parent && t.parent.name == "y_CardTutorial" && (t.name == "Attack" || t.name == "Defense" || t.name == "Magic Cost" || t.name == "Landscape Type"))
            return Group.Pointer;
        if (t.parent && t.parent.name == "9_MainMenuButtons")
        {
            switch (t.name)
            {
                case "A_OptionsButton":
                    return Group.Options;
                case "B_DeckManagerButton":
                case "G_ExtrasButton":
                    return Group.Extra;
                case "C_DeckButton":
                    return Group.Deck;
                case "D_MarketButton":
                    return Group.Store;
                case "E_GachaButton":
                    return Group.Chest;
                case "F_BattleButton":
                    return Group.Battle;
            }
        }

        return Group.Top;
    }

    Group Where(Transform t)
    {
        if (!t)
            return Group.Top;
        Group g;
        if (hierarchy.TryGetValue(t, out g))
            return g;
        g = Named(t);
        if (g == Group.Top && t.name.StartsWith("Tutorial_Arrow"))
        {
            var a = t.GetComponent<CWTutorialArrow>();
            if (a && a.Target)
                g = Where(a.Target.transform);
            if (g == Group.Top && abilityVisible)
                g = Group.Pointer;
        }

        if (g == Group.Top)
            g = Where(t.parent);
        hierarchy[t] = g;
        return g;
    }

    Camera CameraFor(int layer)
    {
        Camera c;
        if (!cameras.TryGetValue(layer, out c) || !c || !c.isActiveAndEnabled)
        {
            // Three cameras include Default in the battle scene. Only the actual game
            // camera follows the table, including the spinner and the floor controls.
            // The other two render player cutaways and can be found first by NGUI.
            var board = layer == 0 ? PanelManagerBattle.GetInstance() : null;
            c = board && board.newCamera ? board.newCamera.GetComponent<Camera>() : null;
            if (!c || !c.isActiveAndEnabled)
                c = NGUITools.FindCameraForLayer(layer);
            cameras[layer] = c;
        }

        return c;
    }

    static Vector2 Project(Camera cam, Vector3 world)
    {
        var v = cam.WorldToViewportPoint(world);
        return new Vector2(v.x * 1920, 1080 - v.y * 1080);
    }

    Vector2 Map(Group g, Vector2 p, Transform t)
    {
        if (IsResult(g))
            return MapResult(g, p);
        int i = (int)g - 1;
        if (i >= 0 && i <= 5)
        {
            var a = new Vector2(i == 5 ? 1472 : 346 + 205 * i, 959);
            return HomeCenter(i) + (p - a) * 1.27f;
        }

        switch (g)
        {
            case Group.Title:
                if (t.name == "Start")
                    return new Vector2(620, 810);
                return new Vector2(620, 810) + Vector2.Scale(p - new Vector2(960, 940), t.name == "Start_BG" ? new Vector2(.718f, 1.32f) : Vector2.one);
            case Group.Reward:
                return ClaimBox().center + (p - new Vector2(1016, 960));
            case Group.Ring:
                if (t.name == "TapToAttack")
                    return new Vector2(620, 970) + (p - new Vector2(960, 1030)) * 1.54f;
                return new Vector2(620, 487) + (p - new Vector2(960, 767)) * 1.795f;
            case Group.Tray:
                return new Vector2(620, 1040) + (p - new Vector2(960, 1080)) * .78f;
            case Group.Quest:
                return ThorQuestLayout.Map(t, p);
            case Group.Pointer:
                return new Vector2(620, 538) + Vector2.Scale(p - new Vector2(960, 540), new Vector2(.79f, .81f));
            case Group.LootAction:
                return new Vector2(620, 315) + (p - new Vector2(960, 150)) * .94f;
            case Group.Activate:
                return new Vector2(620, 810) + (p - new Vector2(960, 997)) * 1.01f;
            case Group.Effect:
            case Group.Ability:
                return new Vector2(620, activationVisible ? 365 : 530) + (p - new Vector2(960, 130)) * 1.44f;
            case Group.Creature:
                return new Vector2(620, 530) + (p - new Vector2(960, 912)) * 1.15f;
            case Group.OptionsPage:
            case Group.OptionsPopup:
                return OptionsMap(g, p, t);
            case Group.Landscape:
                return MapLandscape(p, t);
            case Group.TurnOrder:
                var spinPoint = new Vector2(620, 540) + (p - new Vector2(960, 540)) * .94f;
                if (t.name == "TapTheScreen" || t.name == "TapScreen_BG")
                    spinPoint.y += padHints ? 505 : -276;
                else if (padHints && (t.name == "WhoGoesFirstLabel" || t.name == "WhoGoesFirst_BG"))
                    spinPoint.y -= 781;
                return spinPoint;
            case Group.Collection:
            case Group.CollectionEdit:
            case Group.CollectionSort:
            case Group.CollectionModal:
                return CollectionMap(g, p, t);
            case Group.ExtrasPage:
            case Group.ExtrasPopup:
            case Group.ExtrasConfirm:
            case Group.ExtrasAlert:
                return ExtrasMap(g, p, t);
            case Group.MapBar:
            case Group.Bar:
            case Group.Exchange:
            case Group.InventorySpace:
            case Group.ChestWindow:
                return WindowMap(g, p, t);
            case Group.Modal:
                if (Ancestor(t, "E_3_TooManyCards") || Ancestor(t, "J_TooManyCards"))
                    return new Vector2(620, 540) + (p - new Vector2(960, 493)) * .98f;
                if (Ancestor(t, "P_3_WarningPopUp"))
                    return new Vector2(620, 540) + (p - new Vector2(960, 420)) * 1.14f;
                if (Ancestor(t, "P_4_ReplaceWindow"))
                    return new Vector2(620, 540) + (p - new Vector2(960, 510)) * 1.16f;
                if (Ancestor(t, "P_5_ReturnToMainMenu"))
                    return new Vector2(620, 540) + (p - new Vector2(953, 445)) * 1.16f;
                goto case Group.Detail;
            case Group.Detail:
                if (Ancestor(t, "P_1_ZoomCard"))
                    return new Vector2(620, 540) + (p - new Vector2(960, 540)) * .98f;
                return new Vector2(620, 540) + (p - new Vector2(960, 540)) * .84f;
        }

        return p;
    }

    static int Priority(Group g)
    {
        if (IsResult(g))
            return ResultPriority(g);
        if (g == Group.Ring)
            return 5;
        if (g == Group.TurnOrder || g == Group.Effect || g == Group.LootAction)
            return 3;
        if (g == Group.Activate)
            return 4;
        if (g == Group.OptionsPopup)
            return 4;
        if (g == Group.OptionsPage)
            return 2;
        int extra = ExtrasOrder(g);
        if (extra > 0)
            return extra;
        int deck = CollectionOrder(g);
        if (deck > 0)
            return deck;
        if (g == Group.Modal || g == Group.ChestWindow || g == Group.KeyChoice)
            return 4;
        if (g == Group.Reward)
            return 2;
        if (g == Group.Exchange || g == Group.InventorySpace)
            return 3;
        if (g == Group.Detail || g == Group.Pointer || g == Group.Ability || g == Group.Creature)
            return 3;
        if (g == Group.Quest)
            return 2;
        return 1;
    }

    static bool InScreen(Vector2 p)
    {
        return p.x >= 0 && p.x < 1920 && p.y >= 0 && p.y < 1080;
    }

    bool Moved(UIWidget w)
    {
        return routed.ContainsKey(w);
    }

    void Resolve()
    {
        RefreshCollectionViewport();
        hierarchy.Clear();
        cameras.Clear();
        stale.Clear();
        foreach (var x in routed)
            if (!x.Key || !x.Key.isActiveAndEnabled || Where(x.Key.transform) != x.Value.group)
                stale.Add(x.Key);
        foreach (var w in stale)
        {
            routed.Remove(w);
            Mark(w);
        }

        var list = UIWidget.list;
        for (int i = 0; i < list.size; i++)
        {
            var w = list[i];
            if (!w || !w.isActiveAndEnabled || routed.ContainsKey(w))
                continue;
            if (hand && !placeHint && w is UILabel label && label.name == "PlaceLabel_Label1" && label.transform.parent && label.transform.parent.name == "B_5_PlayersFirstTurn_Placelabel" && KFFLocalization.ReturnLang() == LanguageCode.EN)
            {
                placeHint = label;
                originalHint = label.text;
                label.text = "Pick a card below, then choose a lane on either screen.";
            }

            var g = Where(w.transform);
            if (g == Group.Top)
                continue;
            routed[w] = new Route(w, g);
            Mark(w);
        }
    }
}
#endif
