#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using UnityEngine;

// Keep one ordered set of enabled touch and gamepad targets for the active panel.
public sealed partial class ThorHand
{
    bool MovedTarget(GameObject obj)
    {
        return live && obj && (Where(obj.transform) != Group.Top ||
            (obj.name == "FLOOPButton" && obj.GetComponentInParent<CWCreatureStatsFloorDisplay>()));
    }

    bool IndependentTarget(GameObject obj)
    {
        if (!live || !obj)
            return false;
        Group g = Where(obj.transform);
        if (Priority(g) < topOrder)
            return false;
        return g == Group.OptionsPage || g == Group.OptionsPopup || CollectionOrder(g) > 0 || (g == Group.ExtrasPage && obj.GetComponent<UISlider>());
    }

    bool VisibleKeys(Group group)
    {
        if (group == Group.Top)
            return true;
        if (group == Group.Room)
            group = Group.Bar;
        if (group == Group.Floop)
            group = Group.Tray;
        if (group == Group.Reward)
            return topOrder < 2 || topOrder == Priority(group);
        foreach (var it in draws)
            if (it.group == group && it.order == topOrder && InScreen(it.origin))
                return true;
        return false;
    }

    static bool DungeonChoice(Collider c)
    {
        return c.GetComponentInParent<DungeonWorldItem>() || c.GetComponentInParent<DungeonStageItem>();
    }

    bool Enabled(Collider c)
    {
        if (!c || !c.enabled || !c.gameObject.activeInHierarchy)
            return false;
        if (ThorQuestLayout.BlockedByZoom(c))
            return false;
        if (!UICamera.useInputEnabler)
            return true;
        var en = c.GetComponent<UIInputEnabler>();
        return en && en.inputEnabled;
    }

    static bool BackKey(Collider col)
    {
        if (!col)
            return false;
        // Only these neutral "Button" controls are native dismissals.
        var owner = col.transform.parent;
        if (owner && col.name == "Button")
        {
            switch (owner.name)
            {
                case "B_7_BattleDeckError":
                case "E_2_ErrorPopup":
                case "B_2_ErrorPopup":
                case "D_3A_ExpandInventoryIncrease_Popup":
                case "F_2_TutorialNotCompletePopup":
                case "F_5_NotEnoughCoin":
                case "F_6_UnderMaintenance":
                    return true;
            }
        }
        if (owner && col.name == "OkButton" && owner.name == "MaxReachedPanel" && Ancestor(owner, "D_3_MarketInventory"))
            return true;
        switch (col.name.ToLowerInvariant().Replace("_", "").Replace(" ", ""))
        {
            case "warningnobutton":
            case "q9abilitydescriptioncancel":
            case "0.back":
            case "back":
            case "backbutton":
            case "buttonback":
            case "buttonno":
            case "nobutton":
            case "no":
            case "buttonclose":
            case "close":
            case "closebutton":
            case "buttoncancel":
            case "cancelbutton":
            case "cancel":
            case "canceldummy":
            case "buttonexit":
            case "exitbutton":
            case "returnbutton":
                return true;
        }

        return false;
    }

    static bool UpperCell(Collider source)
    {
        return source.GetComponent<CWDeckCard>() || source.GetComponent<CWDeckHero>() || source.GetComponent<CWFuseRecipeClicked>() || source.GetComponent<CWFuseLockedClicked>();
    }

    static bool MapCell(Collider source)
    {
        var node = source.GetComponent<CWMapQuestInfoSet>();
        return node && node.questData != null;
    }

    static bool HitUpper(Collider col, Vector2 px)
    {
        RaycastHit hit;
        return UICamera.Raycast(px, out hit) && hit.collider == col;
    }

    static Vector2 ScreenPixel(Vector2 p)
    {
        return new Vector2(p.x * Screen.width / 1920f, (1080 - p.y) * Screen.height / 1080f);
    }

    static bool BoardTarget(Collider col)
    {
        var applied = col.GetComponent<FlippedLandscapeScript>();
        return applied && applied.isActiveAndEnabled && applied.Flash && applied.MyCollider == col;
    }

    static bool RoutedKey(Group g)
    {
        return g != Group.Top && g != Group.Room && g != Group.Node && g != Group.KeyChoice && g != Group.LootAction && g != Group.ResultChests && g != Group.Title;
    }

    int KeyIndex(Collider c)
    {
        if (!c)
            return -1;
        for (int i = 0; i < keys.Count; i++)
            if (keys[i].col == c)
                return i;
        return -1;
    }

    bool HasVisibleQuestOffer(Transform owner)
    {
        foreach (var w in draws)
            if (w.group == Group.Quest && w.widget && w.widget.transform.IsChildOf(owner) &&
                InScreen(w.origin) && w.widget.alpha > .01f && !(w.widget is UILabel))
                return true;
        return false;
    }

    int StartFocus()
    {
        int safe = ResultFocus();
        if (safe >= 0)
            return safe;
        if (hand && topOrder == 1 && hand.CanPlay() && GameState.Instance.IsSetUp)
        {
            int action = -1, battle = -1, first = -1;
            for (int i = 0; i < keys.Count; i++)
            {
                var k = keys[i];
                if (!Enabled(k.col))
                    continue;
                if (k.group == Group.Floop && action < 0)
                {
                    action = i;
                    continue;
                }

                if (k.group != Group.Tray)
                    continue;
                if (k.col.name == "Q_2_BattleButton")
                {
                    battle = i;
                    continue;
                }

                var card = HandCard(k.col);
                if (card == null || card.Form == null)
                    continue;
                if (first < 0)
                    first = i;
                for (int lane = 0; lane < 4; lane++)
                    if (card.Form.CanPlay(PlayerType.User, lane))
                        return i;
            }

            if (action >= 0)
                return action;
            if (battle >= 0)
                return battle;
            if (first >= 0)
                return first;
        }

        if (topOrder >= 2)
            for (int i = 0; i < keys.Count; i++)
                if (BackKey(keys[i].col))
                    return i;
        for (int i = 0; i < keys.Count; i++)
        {
            var g = keys[i].group;
            if (g == Group.Room || g == Group.Node || g == Group.Tray || g == Group.Battle)
                return i;
        }

        return 0;
    }

    void AddHandKeys()
    {
        // These are FingerGestures objects on a separate physics layer. Their old
        // overlapped tray cannot be picked using the NGUI camera's receiver mask.
        // Only publish the exact live roots rendered into the seven hand slots.
        if (!hand || topOrder != 1 || !hand.CanPlay() || !GameState.Instance.IsSetUp)
            return;
        var cards = GameState.Instance.GetHand(PlayerType.User);
        for (int slot = 0; cards != null && slot < cards.Count && slot < roots.Length; slot++)
        {
            var root = roots[slot];
            if (!root || handBoxes[slot].width <= 0)
                continue;
            var col = root.GetComponent<Collider>();
            if (!Enabled(col) || !root.GetComponent<CWTBDragToMove>() || HandCard(col) != cards[slot])
                continue;
            keys.Add(new Key { col = col, group = Group.Tray, order = 1, top = centers[slot], bottom = handBoxes[slot].center });
        }
    }

    void Scan()
    {
        Collider old = focus >= 0 && focus < keys.Count ? keys[focus].col : null;
        keys.Clear();
        keyChoices.Clear();
        var previous = UICamera.currentCamera;
        bool cells = false, map = false, board = false;
        int order = 0;
        try
        {
            if (candidates == null || Time.unscaledTime >= nextCandidates)
            {
                candidates = FindObjectsOfType<Collider>();
                nextCandidates = Time.unscaledTime + .95f;
            }

            foreach (var col in candidates)
            {
                if (!Enabled(col))
                    continue;
                var t = col.transform;
                var g = Where(t);
                if (g == Group.Top && t.name == "Start" && t.parent && t.parent.name == "1_StartButton")
                    g = Group.Title;
                if (g == Group.Top && topOrder == 2 && col.GetComponent<CWResultChestTrigger>())
                    g = Group.ResultChests;
                if (!ResultCandidate(col, g))
                    continue;
                if (g == Group.Landscape || g == Group.TurnOrder || g == Group.ObsoleteHint)
                    continue;
                if (g == Group.Tray && HandSlot(t) >= 0)
                    continue;
                string n = col.name;
                // Pause is a dedicated Start / upper touch action. A late
                // wheel press must never open the quit dialog on a cutaway.
                if (hand && g == Group.Top && n == "P_0_MainMenuButton") continue;
                if (g == Group.Quest && t.parent && t.parent.name == "Boosts" && !HasVisibleQuestOffer(t))
                    continue;
                if (n.Contains("Blocker") || n.Contains("Collider_Back") || n.Contains("ColliderBack") || n.Contains("Dim") || n.Contains("Background") || n == "BackButton_BG" || n == "Window" || n == "WindowKey" || n == "Black" || n == "Thumb" || n == "BG_Root" || n == "BG" || n == "Trophies_Button_Show" || n == "Trophies_Button_Hide")
                    continue;
                if (g == Group.Modal && n == "Collider" && Ancestor(t, "P_5_ReturnToMainMenu"))
                    continue;
                if (g == Group.Bar && !FooterAction(t))
                    continue;
                if (g == Group.InventorySpace && spaceNotice && !BackKey(col))
                    continue;
                int floop = g == Group.Top && n == "FLOOPButton" ? FloopLane(col) : -1;
                if (floop >= 0)
                    g = Group.Floop;
                else if (g == Group.Top && n == "FLOOPButton" && col.GetComponentInParent<CWCreatureStatsFloorDisplay>())
                    continue;
                if (g == Group.Top && hand && topOrder == 3 && LiveLoot(col))
                    g = Group.LootAction;
                bool upperCell = false, targetBox = false, keyItem = false;
                ActionArt art = default(ActionArt);
                if (g == Group.Top)
                {
                    var desk = RoomFor(t);
                    if (desk != Room.None)
                    {
                        art = RoomButton(desk, n);
                        if (art.word == null)
                            continue;
                        g = Group.Room;
                    }
                    else
                    {
                        upperCell = UpperCell(col);
                        if (MapCell(col))
                            continue; // ScanMap selects the one active preview.
                        keyItem = col.GetComponent<KeyItemController>() != null;
                        targetBox = hand && BoardTarget(col);
                        if (!upperCell && !keyItem && !targetBox && !DungeonChoice(col) && !col.GetComponent<CWResultChestTrigger>() && !col.GetComponent<UIButton>() && !col.GetComponent<UIButtonMessage>() && !n.Contains("Button") && !n.Contains("Quest") && !n.Contains("Tap") && !BackKey(col))
                            continue;
                    }
                }

                var cam = CameraFor(col.gameObject.layer);
                if (!cam || !cam.enabled)
                    continue;
                Vector2 p = g == Group.ResultChests ? BattleLootPoint(cam, col) : Project(cam, col.bounds.center);
                if (!InScreen(p))
                    continue;
                if (g == Group.Quest && ThorQuestLayout.Hidden(t))
                    continue;
                if (!VisibleKeys(g))
                    continue;
                Vector2 q = g == Group.ResultChests ? BattleLootBox(col).center : g == Group.LootAction ? LootButton().center : g == Group.Floop ? Tile(floop).center : g == Group.Reward ? ClaimBox().center : g == Group.Room ? art.box.center : g == Group.Top ? p : Map(g, p, t);
                if (g != Group.Top && (q.x < 0 || q.x > W || q.y < 0 || q.y > H))
                    continue;
                RaycastHit hit;
                if (RoutedKey(g))
                {
                    if (!UICamera.RaycastSecondary(col, ScreenPixel(p), out hit))
                        continue;
                }
                else if (!HitUpper(col, ScreenPixel(p)))
                    continue;
                if (keyItem)
                {
                    keyChoices.Add(col);
                    continue;
                }

                int depth = g == Group.Top ? 0 : Priority(g);
                order = Math.Max(order, depth);
                cells |= upperCell;
                map |= g == Group.MapBar;
                board |= targetBox;
                keys.Add(new Key { col = col, top = p, bottom = q, group = g, order = depth, lane = floop });
            }
        }
        finally
        {
            UICamera.currentCamera = previous;
        }

        RefreshLanes();
        AddHandKeys();
        order = Math.Max(order, topOrder);
        bool deckPage = false, extrasPage = false, zoom = false;
        foreach (var item in draws)
        {
            if (item.group == Group.Collection || item.group == Group.CollectionEdit)
                deckPage = true;
            if (item.group == Group.ExtrasPage)
                extrasPage = true;
            if (item.group == Group.CollectionModal || item.group == Group.CollectionSort)
                zoom = true;
        }

        for (int i = keys.Count - 1; i >= 0; i--)
        {
            var k = keys[i];
            if (board && order <= 1)
            {
                if (!BoardTarget(k.col))
                    keys.RemoveAt(i);
                continue;
            }

            if (k.order >= order)
                continue;
            if (k.group == Group.Top)
            {
                if (resultPhase && k.col.GetComponent<CWResultChestTrigger>() && order <= 1)
                    continue;
                if (deckPage && cells && !zoom && order <= 2 && UpperCell(k.col))
                    continue;
                if (map && order == 1 && MapCell(k.col))
                    continue;
                if (extrasPage && order == 2 && DungeonChoice(k.col))
                    continue;
            }

            keys.RemoveAt(i);
        }

        AddKeyChoices();
        ScanMap();
        IncludeTutorialKey();
        keys.Sort(keyComparison);
        int found = MenuReturn(ResumeFocus(KeyIndex(old)));
        // The leader arrows appear before the Play button finishes its tween.
        // Resolve the default only once, unless the player has already moved.
        if (focusQuestPlay && topOrder == 2 && !ThorQuestLayout.ZoomVisible)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i].group != Group.Quest || !keys[i].col || keys[i].col.name != "GoButton") continue;
                found = i;
                showFocus = float.PositiveInfinity;
                focusQuestPlay = false;
                break;
            }
        }
        if (requestHandFocus && hand && topOrder == 1 && !selected && hand.CanPlay() && Time.unscaledTime >= lockUntil && keys.Count > 0)
        {
            found = -1;
            // Wait for the complete tray before making the next choice sticky.
            // Early snapshots during the entrance contain only hand cards.
            for (int i = 0; i < keys.Count; ++i)
                if (keys[i].group == Group.Tray && keys[i].col && keys[i].col.name == "Q_2_BattleButton")
                {
                    requestHandFocus = false;
                    break;
                }
        }

        int next = found >= 0 ? found : StartFocus();
        if (hover && (found < 0 || keys.Count == 0 || keys[next].col.gameObject != hover.gameObject))
        {
            hover.OnHover(false);
            hover = null;
        }

        focus = next;
    }

    static readonly Comparison<Key> keyComparison = CompareKeys;
    static int CompareKeys(Key a, Key b)
    {
        if ((a.group == Group.Top) != (b.group == Group.Top))
            return a.group == Group.Top ? 1 : -1;
        int ay = Mathf.RoundToInt(a.bottom.y / 105), by = Mathf.RoundToInt(b.bottom.y / 105);
        if (ay != by)
            return ay.CompareTo(by);
        int d = a.bottom.x.CompareTo(b.bottom.x);
        return d == 0 ? a.col.GetInstanceID().CompareTo(b.col.GetInstanceID()) : d;
    }
}
#endif
