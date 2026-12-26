#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // Keep the scroller, editable field, screen dimmers and background blockers
    // with their original camera. Only live controls and panel art change displays.
    static bool IsCodeResult(string name)
    {
        return name == "A_5_RedemptionSuccess" || name == "A_6_RedemptionFail" || name == "A_7_RedemptionDupe";
    }

    static bool IsPolicyReader(string name)
    {
        return name == "1B_TOS" || name == "1C_PP";
    }

    static Group OptionsGroup(Transform t)
    {
        var parent = t.parent;
        if (!parent) return Group.Top;
        string branch = t.name;
        switch (parent.name)
        {
            case "A_2_SettingsCredits":
            case "A_3_CodeRedemption":
                if (branch == "BackButton") return Group.OptionsPage;
                break;
            case "1B_TOS":
            case "1C_PP":
                // These readers are shared with the first-run consent flow.
                // Only move their OK footer when opened from Options.
                if (branch == "BottomBar")
                {
                    var menu = MenuController.GetInstance();
                    if (menu && menu.MenuState == MenuController.MenuStates.Options) return Group.OptionsPopup;
                }
                break;
            case "OptionsFrame":
                if (branch == "EnterButton" && parent.parent && parent.parent.name == "A_3_CodeRedemption")
                    return Group.OptionsPage;
                break;
            case "A_4_CartoonNetwork":
                if (branch == "BackButton" || branch == "Backgrounds" ||
                    branch == "ButtonLayout" || branch == "ButtonLayoutUnderage") return Group.OptionsPage;
                break;
            case "Background":
                if (parent.parent && IsCodeResult(parent.parent.name))
                {
                    var sprite = t.GetComponent<UISprite>();
                    if (sprite && sprite.spriteName != "CW_Grey") return Group.OptionsPopup;
                }
                break;
            case "A_5_RedemptionSuccess":
            case "A_6_RedemptionFail":
            case "A_7_RedemptionDupe":
                if (branch == "Button" || branch == "CardName_Val" || branch == "Title" || branch == "Text")
                    return Group.OptionsPopup;
                break;
        }
        return Group.Top;
    }

    static int OptionsLayer(Transform t)
    {
        if (t.parent && t.parent.name == "BackButton") return 1;
        switch (t.name)
        {
            case "BG": case "BG_Title": return -3;
            case "BG_Title_Frame": case "BG_Frame": case "Frame": return -2;
            case "Background": return -1;
            default: return 0;
        }
    }

    // Order the original visible actions by their source positions. The child
    // order is different on the restricted layout and some links can be absent.
    static Rect AboutButton(Transform button, bool label)
    {
        Transform list = button.parent;
        int index = 0, count = 0;
        for (int i = 0; i < list.childCount; i++)
        {
            Transform sibling = list.GetChild(i);
            if (!sibling.gameObject.activeInHierarchy) continue;
            if (sibling.localPosition.y > button.localPosition.y) index++;
            count++;
        }
        float pitch = Mathf.Min(250f, 630f / Mathf.Max(1, count));
        float height = Mathf.Min(172f, pitch - 42f);
        Vector2 center = new Vector2(620, 642 + (index - (count - 1) * .5f) * pitch);
        return label ? Around(center, 672, Mathf.Min(54, height * .36f)) : Around(center, 808, height);
    }

    static Rect OptionBox(Transform root, Transform branch, Transform t, bool label)
    {
        string name = t.name;
        if (IsPolicyReader(root.name))
        {
            Vector2 center = new Vector2(620, 618);
            if (name == "BG_Title") return Around(center, 698, 263);
            if (name == "BG_Title_Frame") return Around(center, 740, 311);
            return Around(center, label ? 392 : 518, label ? 70 : 206);
        }
        if (root.name == "A_4_CartoonNetwork")
        {
            if (branch.name == "BackButton") return Around(new Vector2(1038, 175), 138, 145);
            if (branch.name == "Backgrounds")
            {
                switch (name)
                {
                    case "BG_Title": return Around(new Vector2(620, 175), 1036, 166);
                    case "BG_Title_Frame": return Around(new Vector2(620, 175), 1080, 218);
                    case "Label": return Around(new Vector2(532, 175), 742, 68);
                    case "BG_Frame": return Around(new Vector2(620, 645), 1080, 748);
                    default: return Around(new Vector2(620, 645), 1036, 698);
                }
            }
            return AboutButton(t.parent == branch ? t : t.parent, label);
        }
        if (branch.name == "BackButton")
        {
            bool credits = root.name == "A_2_SettingsCredits";
            return Around(new Vector2(620, credits ? 618 : 710), t == branch ? 636 : 132, t == branch ? 220 : 139);
        }
        if (root.name == "A_3_CodeRedemption")
            return Around(new Vector2(620, 402), label ? 490 : 636, label ? 73 : 220);

        switch (branch.name)
        {
            case "Background":
                return Around(new Vector2(620, 537), name == "Frame" ? 1060 : 1018, name == "Frame" ? 694 : 648);
            case "Text":
                return Around(new Vector2(620, root.name == "A_5_RedemptionSuccess" ? 358 : 430), 856, 102);
            case "CardName_Val": return Around(new Vector2(620, 513), 856, 79);
            case "Button": return Around(new Vector2(620, 710), label ? 292 : 422, label ? 73 : 173);
            // The serialized title is an English "Nope!" placeholder even on
            // success. The live localized Text widget supplies the actual result.
            default: return Rect.zero;
        }
    }

    // A sliced sprite is already four columns by four rows of vertices. Once
    // the outer rectangle fits, move just the two inner seams on each axis.
    // The atlas can have unequal insets (e.g. the shadow below a button).
    struct OptionSlice
    {
        readonly float first, middle, last, near, far;

        public OptionSlice(float start, float length, float authored, float before, float after, float density)
        {
            // Use the midpoints between NGUI's four original grid lines to
            // recognize each seam even after projecting through the UI camera.
            float halfScale = .5f * length / Mathf.Max(authored, before + after);
            first = start + before * halfScale;
            middle = start + length * .5f + (before - after) * halfScale;
            last = start + length - after * halfScale;
            near = start + before * density;
            far = start + length - after * density;
        }

        public float Fit(float p)
        {
            if (p <= first || p >= last) return p;
            return p < middle ? near : far;
        }
    }

    struct OptionFit
    {
        public Vector2 offset, scale;
        public bool sliced;
        public OptionSlice x, y;

        public Vector2 Map(Vector2 p)
        {
            Vector2 point = offset + Vector2.Scale(p, scale);
            if (!sliced) return point;
            return new Vector2(x.Fit(point.x), y.Fit(point.y));
        }
    }

    static readonly BetterList<Vector3> optionVertices = new BetterList<Vector3>();
    static readonly BetterList<Vector2> optionUV = new BetterList<Vector2>();
    static readonly BetterList<Color32> optionColors = new BetterList<Color32>();
    static Transform optionLast;
    static int optionFrame;
    static OptionFit optionFit;

    // Use the final NGUI geometry, including glyph outlines and the sliced
    // sprite's actual borders. Several serialized sizes differ from the art.
    // Measure once per widget and reuse the mapping for its complete mesh.
    static OptionFit FitOption(Transform t)
    {
        var branch = t;
        var root = t.parent;
        while (root && root.name != "A_2_SettingsCredits" && root.name != "A_3_CodeRedemption" &&
               root.name != "A_4_CartoonNetwork" && !IsCodeResult(root.name) && !IsPolicyReader(root.name))
        {
            branch = root;
            root = root.parent;
        }
        if (!root) return default(OptionFit);
        var w = t.GetComponent<UIWidget>();
        bool label = w is UILabel;
        Rect box = OptionBox(root, branch, t, label);
        if (box.width <= 0) return default(OptionFit);
        Camera camera = NGUITools.FindCameraForLayer(t.gameObject.layer);
        if (!camera) return default(OptionFit);
        Vector2 a, b;
        if (w && w.panel && w.hasGeometry)
        {
            optionVertices.Clear();
            optionUV.Clear();
            optionColors.Clear();
            w.WriteToBuffers(optionVertices, optionUV, optionColors, null, null);
            if (optionVertices.size == 0) return default(OptionFit);
            Bounds bounds = new Bounds(optionVertices.buffer[0], Vector3.zero);
            for (int i = 1; i < optionVertices.size; i++) bounds.Encapsulate(optionVertices.buffer[i]);
            var panel = w.panel.transform;
            a = Project(camera, panel.TransformPoint(bounds.min));
            b = Project(camera, panel.TransformPoint(bounds.max));
        }
        else
        {
            var col = t.GetComponent<Collider>();
            if (!col) return default(OptionFit);
            var bounds = col.bounds;
            a = Project(camera, bounds.min);
            b = Project(camera, bounds.max);
        }
        float tween = Mathf.Max(0, root.localScale.x);
        Vector2 pivot = new Vector2(W * .5f, H * .5f);
        Vector2 center = pivot + (box.center - pivot) * tween;
        var scale = new Vector2(box.width * tween / Mathf.Max(.01f, Mathf.Abs(b.x - a.x)),
                                box.height * tween / Mathf.Max(.01f, Mathf.Abs(b.y - a.y)));
        if (label) scale.x = scale.y = Mathf.Min(scale.x, scale.y);
        var fit = new OptionFit { offset = center - Vector2.Scale((a + b) * .5f, scale), scale = scale };
        // Preserve the actual atlas, UVs, button tint, press animation and
        // translated label. A collider still maps to the complete outer box.
        var sprite = w as UISprite;
        if (sprite && sprite.panel && sprite.hasGeometry && sprite.type == UISprite.Type.Sliced &&
            (optionVertices.size == 36 || optionVertices.size == 32))
        {
            var border = sprite.border;
            var size = t.localScale;
            float horizontal = border.x + border.z;
            float vertical = border.y + border.w;
            if (horizontal > 0 && vertical > 0 && (size.x > horizontal || size.y > vertical))
            {
                // The four-link layout needs smaller corners on both axes.
                float width = box.width * tween, height = box.height * tween;
                float density = tween * Mathf.Min(1f, Mathf.Min((box.width - 1f) / horizontal, (box.height - 1f) / vertical));
                // The 130-high redemption button has 150 pixels of borders.
                // NGUI merges its two inner rows, so keep that seam together
                // and use the same scale for the remaining axis.
                if (size.y <= vertical) density = height / vertical;
                if (size.x <= horizontal) density = width / horizontal;
                if (density * horizontal > width + .01f || density * vertical > height + .01f) return fit;
                fit.sliced = true;
                fit.x = new OptionSlice(center.x - .5f * width, width, size.x, border.x, border.z, density);
                fit.y = new OptionSlice(center.y - .5f * height, height, size.y, border.y, border.w, density);
            }
        }
        return fit;
    }

    static Vector2 OptionsMap(Group g, Vector2 p, Transform t)
    {
        if (t != optionLast || optionFrame != Time.frameCount)
        {
            optionFit = FitOption(t);
            optionLast = t;
            optionFrame = Time.frameCount;
        }
        return optionFit.Map(p);
    }

    void DrawOptionDetails()
    {
        if (topOrder != 2) return;
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (k.group != Group.OptionsPage || !Enabled(k.col) || k.col.name != "BackButton") continue;
            var root = k.col.transform.parent;
            if (!root || (root.name != "A_2_SettingsCredits" && root.name != "A_3_CodeRedemption")) continue;
            Rect box = KeyRect(k);
            if (box.width < 120 || !gameAtlas || !menuFont) return;
            bool hot = ControllerFocus(i);
            if (hot) Art("uiButtonGreen", Pad(box, 12), true);
            Art("uiButtonBlue", box, true);
            Vector2 icon = new Vector2(box.xMin + box.width * .21f, box.center.y);
            Vector2 text = new Vector2(box.xMin + box.width * .61f, box.center.y);
            Art(hot ? "Button_Back_Gold" : "Button_Back", Around(icon, box.height * .6f, box.height * .6f));
            Letter(KFFLocalization.Get("!!BACK"), Around(text, box.width * .53f, box.height * .31f), hot);
            return;
        }
    }
}
#endif
