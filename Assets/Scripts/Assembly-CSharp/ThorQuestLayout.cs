#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

// Layout is shared by the original quest widgets, their tap targets and controller focus.
// The quest camera is orthographic and rotates with the map. Work in its projected
// plane so panel depth and camera orientation never enter the 2-D layout.
internal static class ThorQuestLayout
{
    // 1080 / (2 * 5.8) camera pixels per world unit, .0075 world units per panel unit.
    const float Unit = 1080f * .0075f / 11.6f;
    static readonly Vector2 Rest = new Vector2(960f - 200f * Unit, 540f + .1777515f * 1080f / 11.6f - 50f * Unit);

    struct Placement
    {
        public Vector2 source, destination;
        public float scale;
        public bool rotate, hidden;
        public float crossScale;
    }

    static Placement Place(float x, float y, float toX, float toY, float size)
    {
        return new Placement {
            source = Rest + new Vector2(x * Unit, -y * Unit),
            destination = new Vector2(toX, toY),
            scale = size / Unit
        };
    }

    // The original rewards tray is vertical. Turn its two background sprites as
    // a pair, leaving the actual cards, labels and touch targets upright.
    static Placement Tray(float x, float y, float width, float height)
    {
        var r = Place(x, y, 432, 904, 744f / height);
        r.rotate = true;
        r.crossScale = 222f / (width * Unit);
        return r;
    }

    static Placement Reward(Transform t)
    {
        switch (t.name)
        {
            case "CardRoot0": return Place(937, 218, 148, 904, .62f);
            case "CardRoot1": return Place(937, 60, 286, 904, .62f);
            case "CardRoot2": return Place(937, -97, 424, 904, .62f);
            case "CardRoot3": return Place(937, -256, 562, 904, .62f);
            case "Label": return Place(939, -492, 708, 904, .68f);
            case "QuestRewardBG": return Tray(915, -51, 470, 896);
            case "BG": return Tray(954, -55, 470, 896);
            case "CardUnknownLabel": return Place(920, -67, 366, 904, .55f);
            case "B_2_ZoomCard": return Place(875, -50, 620, 540, 1.27f);
            case "ZoomBlackPanel": return Place(198, -22, 620, 540, .74f);
            default: return Place(937, 0, 432, 904, .62f);
        }
    }

    static Placement Resolve(Transform t)
    {
        // The tutorial spawns its own panel outside the quest. Follow its target.
        var arrow = t.GetComponentInParent<CWTutorialArrow>();
        if (arrow && arrow.Target) t = arrow.Target.transform;
        Transform child = null;
        for (var n = t; n && n.parent; child = n, n = n.parent)
        {
            var root = n.parent;
            if (root.name != "F_QuestInfo") continue;
            var r = GroupPlacement(t, n, child);
            // Remove the current slide from the original coordinates and add it
            // back in display space. All controls enter together, even the two
            // rotated tray sprites and the independently scaled close button.
            var d = root.localPosition;
            var slide = new Vector2(d.x + 200, 50 - d.y);
            r.source += slide * Unit;
            r.destination += slide * .715f;
            return r;
        }
        return Place(0, 0, 620, 421, .715f);
    }

    static Placement GroupPlacement(Transform t, Transform n, Transform child)
    {
        switch (n.name)
        {
            case "QuestRewardPanel": if (child) return Reward(child); break;
            case "CloseButton": return Place(1118.7f, 355, 1126, 129, .84f);
            case "GoButton":
                if (t.name == "Heart" || t.name == "Stamina" || (t.parent && t.parent.name == "Heart"))
                    return new Placement { hidden = true };
                return Place(-22, -537, 997, 904, .70f);
            case "QuestHeader": return Place(0, 400, 620, 118, .745f);
            case "Boosts": return Place(1232, 128, 921, 721, .265f);
            case "Player":
                if (child && child.name == "DeckButton")
                {
                    if (t.name == "DeckNumber" || t.name == "DeckNumber_BG" || t.name == "DeckButtonInfo")
                        return Place(-370, -424, 355, 711, .67f);
                    if (t.name == "DeckButton" || (t.parent && t.parent.name == "DeckButton" && t.name == "DeckButton_BG"))
                        return Place(-370, -344, 355, 711, .72f);
                }
                break;
        }
        if (child && child.name.StartsWith("Landscapes"))
        {
            bool left = n.name == "Player";
            bool icons = child.name.EndsWith("Icons");
            return Place(icons ? (left ? -368 : 432) : (left ? -412 : 414),
                icons ? -345 : (left ? -251 : -237), left ? 355 : 885, 660, .66f);
        }
        if (t.name == "Ability_Label" && (n.name == "Player" || n.name == "Opponent"))
        {
            // Both panels use a top-centred label with a fixed 150-unit text
            // box. Centre the lines NGUI actually wrapped, not the box.
            var label = t.GetComponent<UILabel>();
            string text = label ? label.processedText : null;
            int lines = 1;
            if (!string.IsNullOrEmpty(text))
                for (int i = 0; i < text.Length; ++i)
                    if (text[i] == '\n') ++lines;
            bool left = n.name == "Player";
            float height = Mathf.Max(1f, Mathf.Abs(t.localScale.y) * lines);
            float size = Mathf.Min(.69f, 90f / height);
            return Place(left ? -370 : 365, -135, left ? 356 : 881, 568f - height * size * .5f, size);
        }
        // Portraits, health shields, level labels, goal, stars and the two-tone
        // quest frame keep the same relative registration as the original panel.
        return Place(0, 0, 620, 421, .715f);
    }

    // Only a live reward zoom owns the modal state. The dimmer animates
    // independently and can outlast the card during the close tween.
    static Transform rewardZoom;
    public static bool ZoomVisible { get { return rewardZoom && rewardZoom.gameObject.activeInHierarchy; } }

    public static bool BlockedByZoom(Collider col)
    {
        return ZoomVisible && (!col || col.transform != rewardZoom);
    }

    // The original zoom has coplanar sprites. Depth sorting by camera
    // distance puts the type banner across the two upper corner badges on
    // some map orientations. Resolve these layers before camera distance.
    static int ZoomLayer(Transform widget)
    {
        switch (widget.name)
        {
            case "Card_Art": return 2;
            case "Card_Glimmer":
            case "Card_Art_Glimmer": return 3;
            case "BG_Name":
            case "BG_Type": return 4;
            case "Card_Frame": return 5;
            case "Card_Frame_Combat":
            case "Card_Frame_Gold": return 6;
            case "Frame_ATK":
            case "Frame_DEF": return 7;
            case "Icon_ATK":
            case "Icon_DEF":
            case "Icon_FACT":
            case "Icon_Magic": return 8;
            default: return 9; // Rarity stars and labels.
        }
    }

    public static int DrawLayer(Transform t)
    {
        for (var p = t; p && p.name != "F_QuestInfo"; p = p.parent)
        {
            if (p.name == "QuestBG") return -2;
            if (p.name == "QuestInfo_BG" || (p.name == "Frame" && p.parent && p.parent.name=="Frame_Root")) return -1;
            if (p.name == "B_2_ZoomCard" && p.parent && p.parent.name == "QuestRewardPanel")
            {
                rewardZoom = p;
                return ZoomLayer(t);
            }
            if (p.name == "ZoomBlackPanel") return 1;
        }
        return 0;
    }

    // One entry is sufficient. NGUI submits every vertex for a widget together.
    static Transform current;
    static int frame;
    static Placement placement;
    static Placement For(Transform t)
    {
        if (t != current || frame != Time.frameCount)
        {
            current = t;
            frame = Time.frameCount;
            placement = Resolve(t);
        }
        return placement;
    }

    public static bool Hidden(Transform t) { return !t || For(t).hidden; }

    public static Vector2 Map(Transform t, Vector2 p)
    {
        if (!t) return p;
        var r = For(t);
        var d = p - r.source;
        if (r.rotate) return r.destination + new Vector2(-d.y * r.scale, d.x * r.crossScale);
        return r.destination + d * r.scale;
    }
}
#endif
