#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // Navigation in a 3D room uses its live objects, in their board order.
    // The top keeps the animated set. The lower keys issue a real tap to the
    // active object, so a locked, moving or hidden choice cannot be activated.
    enum Room
    {
        None,
        Deck,
        Market,
        Chests,
        Adventure,
        Options,
        Extras,
        Map
    }

    static Group RoomGroup(Transform t)
    {
        var parent = t.parent;
        if (!parent)
            return Group.Top;
        switch (parent.name)
        {
            case "E_2_Prize":
                if (t.name == "NextButton")
                    return Group.Reward;
                break;
            case "E_1_YesNoWindow":
                switch (t.name)
                {
                    case "StoreButton":
                    case "NoButton":
                    case "YesButton":
                    case "Window":
                    case "WindowKey":
                        return Group.ChestWindow;
                }

                break;
            case "D_2_MarketGems_New":
            case "R_MarketGems":
            case "R_B_MarketGems":
                if (t.name != TradePreviewRoot && t.name != "Black" && !t.name.Contains("Tween"))
                    return Group.Exchange;
                break;
            case "D_3_MarketInventory":
                if (t.name != "Black")
                    return Group.InventorySpace;
                break;
            case "F_1_QuestsMap_BottomInfo":
                if (t.name == "BackButton" || t.name == "DeckButton")
                    return Group.MapBar;
                if (t.name == "OfflineStatus")
                    return Group.ObsoleteHint;
                break;
        }

        return Group.Top;
    }

    static bool Ancestor(Transform t, string name)
    {
        for (; t; t = t.parent)
            if (t.name == name)
                return true;
        return false;
    }

    static Vector2 WindowMap(Group g, Vector2 p, Transform t)
    {
        if (g == Group.ChestWindow)
        {
            var arrow = t.GetComponentInParent<CWTutorialArrow>();
            if (arrow && arrow.Target)
                t = arrow.Target.transform;
            if (Ancestor(t, "NoButton"))
                return new Vector2(358, 708) + (p - new Vector2(1665, 959)) * 1.39f;
            if (Ancestor(t, "YesButton") || Ancestor(t, "StoreButton"))
                return new Vector2(882, 708) + (p - new Vector2(1835, 959)) * 1.39f;
            float origin = Ancestor(t, "WindowKey") ? 960 : 897;
            return new Vector2(620, 328) + (p - new Vector2(origin, 959)) * 1.19f;
        }

        if (g == Group.Exchange)
            return new Vector2(620, 535) + (p - new Vector2(960, 584)) * .926f;
        if (g == Group.InventorySpace)
            return new Vector2(620, 540) + (p - new Vector2(952, 580)) * 1.074f;
        if (g == Group.MapBar)
        {
            if (Ancestor(t, "DeckButton"))
                return new Vector2(1014, 846) + (p - new Vector2(1830, 999)) * 1.7f;
            return new Vector2(183, 846) + (p - new Vector2(90, 999)) * 1.6f;
        }

        bool extra = Ancestor(t, "I_0_Extras_BottomInfo");
        return new Vector2(166, 884) + (p - new Vector2(124, extra ? 939 : 959)) * 1.1f;
    }

    static bool FooterAction(Transform t)
    {
        return Ancestor(t, "BackButton") || Ancestor(t, "SaleButton");
    }

    static readonly string[] mainWords =
    {
        "Options",
        "Extras",
        "Cards",
        "Store",
        "Chests"
    };
    static Vector2 HomeCenter(int i)
    {
        return new Vector2(i < 4 ? 182 + 292 * i : i == 4 ? 301 : 800, i < 4 ? 285 : 745);
    }

    static Room RoomFor(Transform t)
    {
        if (!t || !t.parent)
            return Room.None;
        switch (t.parent.name)
        {
            case "C_0_DeckMenu":
                return Room.Deck;
            case "D_0_MarketMenu":
                return Room.Market;
            case "E_0_GatchaMenu":
                return Room.Chests;
            case "A_0_OptionsMenu":
                return Room.Options;
            case "I_0_ExtrasMenu":
                return Room.Extras;
            case "F_0_QuestsMenu":
                return Room.Adventure;
        }

        return Room.None;
    }

    struct ActionArt
    {
        public string title, icon, word;
        public Rect box;
        public ActionArt(string caption, string sprite, string label, int index, bool grid = false)
        {
            title = caption;
            icon = sprite;
            word = label;
            float cx = (index % 2) == 0 ? 350 : 890;
            box = caption == "Chests" ? Around(new Vector2(cx, 497), 494, 465) : Around(new Vector2(cx, grid ? ((index / 2) == 0 ? 362 : 663) : 490), 494, grid ? 246 : 370);
        }
    }

    static ActionArt RoomButton(Room room, string name)
    {
        switch (room)
        {
            case Room.Deck:
                switch (name)
                {
                    case "DeckMenu_Inventorybutton":
                        return new ActionArt("Cards", "IconInventory", "Card Box", 0, true);
                    case "DeckMenu_Sellbutton":
                        return new ActionArt("Cards", "Prize_Coins2", "Sell Cards", 1, true);
                    case "DeckMenu_Buildbutton":
                        return new ActionArt("Cards", "Deck", "Build Deck", 2, true);
                    case "DeckMenu_Fusebutton":
                        return new ActionArt("Cards", "Hammer", "Craft Cards", 3, true);
                }

                break;
            case Room.Chests:
                if (name == "NormalChest")
                    return new ActionArt("Chests", "UI_Coin_Icon", "Cool Chest", 0);
                if (name == "PremiumChest")
                    return new ActionArt("Chests", "UI_Gem_Icon", "Algebraic Chest", 1);
                break;
            case Room.Market:
                if (name == "ButtonInventory")
                    return new ActionArt("Store", "IconInventory", "More Space", 0);
                if (name == "ButtonGems")
                    return new ActionArt("Store", "GsGems_3", "Trade Coins", 1);
                break;
            case Room.Adventure:
                if (name == "QuestMenu_Mapbutton_FionnaCake")
                    return new ActionArt("Adventure", "Book", "Storybook", 0);
                if (name == "QuestMenu_Mapbutton_Solo")
                    return new ActionArt("Adventure", "uiMap", "Quests", 1);
                break;
            case Room.Extras:
                if (name == "ExtrasMenu_Dungeon")
                    return new ActionArt("Extras", "GsSkull", "Daily Dungeon", 0);
                if (name == "ExtrasMenu_DailyGift")
                    return new ActionArt("Extras", "DailyGift", "Daily Gift", 1);
                break;
            case Room.Options:
                if (name == "Credits")
                    return new ActionArt("Options", "Book", "Credits", 0, true);
                if (name == "CartoonNetwork")
                    return new ActionArt("Options", "StarButton", "About", 1, true);
                if (name == "AudioSettings")
                    return new ActionArt("Options", "UI_Gear", "Settings", 2, true);
                if (name == "Tutorials")
                    return new ActionArt("Options", "Prize_Chest_Gems", "Redeem Code", 3, true);
                break;
        }

        return default(ActionArt);
    }

    bool IsRoomKey(Transform t)
    {
        var room = RoomFor(t);
        return room != Room.None && RoomButton(room, t.name).word != null;
    }

    void DrawChoice(ActionArt art, bool hot)
    {
        var b = art.box;
        bool grid = b.height < 300;
        Art(hot ? "uiButtonGreen" : "uiButtonBlue", hot ? Pad(b, 8) : b, true);
        float size = grid ? 116 : 191;
        Art(art.icon, Around(new Vector2(b.center.x, b.center.y - (grid ? 32 : 43)), size * 1.32f, size));
        Letter(art.word, Around(new Vector2(b.center.x, b.yMax - (grid ? 57 : 81)), b.width - 75, grid ? 45 : 49), hot);
    }

    static string QuestName(CWMapQuestInfoSet model)
    {
        if (!model || model.questData == null)
            return "";
        string number = model.questData.QuestLabel;
        if (string.IsNullOrEmpty(number))
            number = model.questData.iQuestID.ToString();
        return "Level " + number;
    }

    static Rect QuestBox()
    {
        return new Rect(192, 224, 856, 483);
    }

    bool ControllerFocus(int index)
    {
        return !selected && focus == index && Time.unscaledTime < showFocus;
    }

    void DrawRoom()
    {
        if (topOrder != 1 || hand || keys.Count == 0)
            return;
        bool title = false, map = false;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (!k.col || !k.col.enabled)
                continue;
            if (k.group == Group.Room)
            {
                var a = RoomButton(RoomFor(k.col.transform), k.col.name);
                if (a.word == null)
                    continue;
                if (!title)
                {
                    Letter(a.title, Around(new Vector2(620, 135), 825, 88), true);
                    title = true;
                }

                bool chest = RoomFor(k.col.transform) == Room.Chests;
                if (chest)
                {
                    var caption = k.col.transform.Find("Label");
                    var label = caption ? caption.GetComponent<UILabel>() : null;
                    if (label && !string.IsNullOrEmpty(label.text))
                        a.word = label.text.Replace("\n", " ").Trim();
                }

                if (chest)
                    DrawChestOffer(k, a, ControllerFocus(i));
                else
                    DrawChoice(a, ControllerFocus(i));
            }
            else if (k.group == Group.Node)
            {
                DrawMapChoice(k.col, ControllerFocus(i));
            }
            else if (k.group == Group.MapBar)
            {
                map = true;
                if (k.col.name == "DeckButton")
                    Letter("Deck", Around(new Vector2(1014, 1011), 272, 45));
            }
            else if (k.group >= Group.Options && k.group <= Group.Chest)
            {
                int j = (int)k.group - 1;
                var center = HomeCenter(j);
                Letter(mainWords[j], Around(new Vector2(center.x, center.y + 183), 246, 49), ControllerFocus(i));
            }
        }

        if (map)
            Letter("Quest Map", Around(new Vector2(620, 133), 850, 82), true);
    }

    static bool LiveLoot(Collider col)
    {
        var trigger = col.GetComponent<CWLootingSequenceTrigger>();
        var sequence = CWLootingSequencer.GetInstance();
        return trigger && trigger.isActiveAndEnabled && !trigger.awarded && sequence && sequence.holdLootFlag && !sequence.playedChest.Contains(trigger.lane);
    }

    static Rect LootButton()
    {
        return new Rect(350, 472, 540, 347);
    }

    void DrawContext()
    {
        if (topOrder == 3)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                var loot = keys[i];
                if (loot.group != Group.LootAction || !Enabled(loot.col) || !LiveLoot(loot.col))
                    continue;
                var box = LootButton();
                Art(ControllerFocus(i) ? "uiButtonGreen" : "uiButtonBlue", box, true);
                Art("Chance_chest", Around(box.center + Vector2.up * 14, 322, 322));
                break;
            }
        }

        if (topOrder <= 2)
        {
            foreach (var key in keys)
                if (key.group == Group.Reward && Enabled(key.col))
                {
                    DrawPrize();
                    break;
                }
        }

        if (topOrder != 4)
            return;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (!k.col)
                continue;
            if (k.group == Group.KeyChoice)
            {
                DrawKeyChoice(k, ControllerFocus(i));
                continue;
            }

            if (k.group != Group.ChestWindow)
                continue;
            string n = k.col.name;
            if (ChestAction(n))
                Letter(n == "StoreButton" ? "Store" : n == "YesButton" ? "Open" : "Cancel", Around(k.bottom + new Vector2(0, 155), 310, 49), ControllerFocus(i));
        }
    }

    void DrawCursor()
    {
        if (focus < 0 || focus >= keys.Count || !ControllerFocus(focus) || !gameAtlas)
            return;
        var key = keys[focus];
        if (!key.col || !Enabled(key.col) || key.group == Group.Top || key.group == Group.Node || key.group == Group.Room || key.group == Group.Floop || key.col.GetComponent<CWTBDragToMove>())
            return;
        Rect rect = KeyRect(key);
        if (rect.width < 5 || rect.width > 1130 || rect.height > 660)
            return;
        if (key.group == Group.Tray && key.col.name == "Q_2_BattleButton")
        {
            if (!buttonRing) buttonRing = CardStamp(3);
            Image(Pad(rect, 9), buttonRing, new Rect(0,0,1,1));
            return;
        }
        var point = rect.center;
        float x = Mathf.Clamp(rect.xMax + 22, 39, W - 39);
        float y = Mathf.Clamp(point.y, 40, H - 40);
        Art("Tutorial_Arrow", Around(new Vector2(x, y), 70, 70));
    }

    // Top-side controller selection is an overlay on the original visible grid.
    // Touch clears focus. The artwork is never copied from one display to the other.
    void OnGUI()
    {
        if (!live || paused || Event.current.type != EventType.Repaint) return;
        if (landManager && landChoice >= 0 && landTarget >= 0 && topOrder == 1)
        {
            DrawLandscapeTarget();
            return;
        }
        if (selected)
        {
            DrawUpperLane();
            return;
        }
        if (focus < 0 || focus >= keys.Count || !ControllerFocus(focus) || !gameAtlas || (keys[focus].group != Group.Top && keys[focus].group != Group.Node))
            return;
        var k = keys[focus];
        if (!k.col || !Enabled(k.col))
            return;
        Rect uv, inside;
        if (!Source(gameAtlas, "Tutorial_Arrow", out uv, out inside))
            return;
        var cam = CameraFor(k.col.gameObject.layer);
        if (!cam)
            return;
        var b = k.col.bounds;
        var c = Project(cam, b.center);
        if (!InScreen(c))
            return;
        float right = Mathf.Max(Project(cam, b.min).x, Project(cam, b.max).x);
        var tip = new Vector2(Mathf.Clamp(right + 31f, 51, 1869), Mathf.Clamp(c.y, 45, 1035));
        float sx = Screen.width / 1920f, sy = Screen.height / 1080f;
        GUI.DrawTextureWithTexCoords(Around(new Vector2(tip.x * sx, tip.y * sy), 85 * sx, 85 * sy), gameAtlas.texture, uv, true);
    }
}
#endif
