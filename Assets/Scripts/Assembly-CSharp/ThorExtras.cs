#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // The first-key tutorial advances on a primary tap, including its own
    // typewriter delay. Its scene Button has no visible art or usable hit box.
    static Transform extrasTapOwner;
    static Transform giftFooter;
    UILabel giftSummary;
    DailyGiftController giftOwner;
    static bool ExtrasTapActive => extrasTapOwner && extrasTapOwner.gameObject.activeInHierarchy;

    static int ExtrasOrder(Group g)
    {
        switch (g)
        {
            case Group.ExtrasPage: return 2;
            case Group.ExtrasPopup: return 3;
            case Group.ExtrasConfirm: return 4;
            case Group.ExtrasAlert: return 6;
            default: return 0;
        }
    }

    // The reward icon and card live in a nested panel whose local depths
    // restart at 1. Draw the outer frame first when flattening both panels.
    static int ExtrasLayer(Transform t)
    {
        if (!t.parent) return 0;
        switch (t.parent.name)
        {
            case "OptionsFrame":
                if (t.name == "BG" || t.name == "BG_Title") return -4;
                if (t.name == "BG_Frame" || t.name == "BG_Title_Frame") return -3;
                break;
            case "Slider":
                if (t.name == "Background") return -2;
                if (t.name == "Foreground") return -1;
                break;
            case "StaticArt":
            case "Art":
                if (t.name == "Background") return -4;
                if (t.name == "Frame" || t.name == "Header") return -3;
                break;
            case "Background":
                if (t.name == "Frame") return -2;
                break;
            case "Reward":
                if (t.name == "RewardFrame") return -1;
                break;
        }
        return 0;
    }

    static bool DungeonLocked(Transform root)
    {
        var screen = root.GetComponent<DungeonScreenController>();
        return screen && ((screen.levelLimitLabel && screen.levelLimitLabel.gameObject.activeInHierarchy) ||
            (screen.invalidHeroLabel && screen.invalidHeroLabel.gameObject.activeInHierarchy));
    }

    // Named() walks up from a widget or collider. Select only the live branches
    // that belong downstairs. Dimmers and full-screen input blockers stay with
    // the original camera, as do scrolling lists, the gift wheel and the animated rewards.
    static Group ExtrasGroup(Transform t)
    {
        Transform parent = t.parent;
        if (!parent) return Group.Top;
        string branch = t.name;
        switch (parent.name)
        {
            case "Button_Activate":
                if (parent.parent && parent.parent.parent && parent.parent.parent.name == "I_1_DailyGift")
                    return Group.ObsoleteHint;
                break;
            case "I_1_DailyGift":
                if (branch == "Buttons" || branch == "RefreshTime") return Group.ExtrasPage;
                break;
            case "I_4_Dungeon":
                if ((branch == "DungeonList_World" || branch == "DungeonList_Stage") && DungeonLocked(parent))
                    return Group.ObsoleteHint;
                if (branch == "Buttons" || branch == "Title" || branch == "Desc") return Group.ExtrasPage;
                break;
            case "I_5_Calendar":
                if (branch == "Buttons" || branch == "RefreshTime" || branch == "Special") return Group.ExtrasPage;
                break;
            case "A_1_SettingsAudio":
                if (branch == "BackButton" || branch == "Notifications_Button" || branch == "BattleWheel_Button" ||
                    branch == "OptionsFrame" || branch == "VOICEControl" || branch == "SFXControl" || branch == "MusicControl")
                    return Group.ExtrasPage;
                break;
            case "I_3_YouGotThis":
                if (branch == "Label") return Group.ExtrasPopup;
                break;
            case "I_6_CalendarReward":
                if (branch == "Buttons" || branch == "Reward") return Group.ExtrasPopup;
                break;
            case "I_2_AreYouSure":
            case "I_7_CalendarCatchup":
            case "I_9_ConfirmPopup":
                if (branch == "Buttons" || branch == "StaticArt" || branch == "Title") return Group.ExtrasConfirm;
                break;
            case "I_8_NotEnoughGems":
            case "I_14_NotEnoughStamina":
                if (branch == "Buttons" || branch == "StaticArt" || branch == "Title") return Group.ExtrasAlert;
                break;
            case "I_10_TooManyCards":
                if (branch == "Button" || branch == "Art" || branch == "Labels") return Group.ExtrasAlert;
                break;
            case "I_5B_GachaKeyTutorial":
                extrasTapOwner = parent;
                if (branch != "Black" && branch != "Button" && branch != "Button2") return Group.ExtrasAlert;
                break;
            case "StaticArt":
                if (!parent.parent) break;
                if (branch == "Footer" && parent.parent.name == "I_1_DailyGift") giftFooter = t;
                if (parent.parent.name == "I_6_CalendarReward" && branch != "Fade") return Group.ExtrasPopup;
                if (parent.parent.name == "I_4_Dungeon")
                {
                    if (branch == "Header") return Group.ExtrasPage;
                    if (DungeonLocked(parent.parent))
                        return branch == "Frame" || branch == "Background" ? Group.ExtrasPage : Group.ObsoleteHint;
                }
                if (parent.parent.name == "I_1_DailyGift" && branch == "Icon") return Group.ExtrasPage;
                break;
            case "Labels":
                if (branch != "Desc_Label" || !parent.parent) break;
                switch (parent.parent.name)
                {
                    case "I_11_DungeonHeartPanel":
                    case "I_12_DungeonLeaderCardAcquire":
                    case "I_13_DungeonNewRecipe": return Group.ExtrasPopup;
                }
                break;
        }
        return Group.Top;
    }

    // Menu UI Camera has an orthographic size of 5.8 and the root scale is .01.
    // Coordinates here are original panel units, positive y upward. The lower
    // target uses pixels, positive y downward. Scale offsets with the original
    // TweenScale so all children grow from one center during entry and exit.
    const float ExtrasUnit = 1080f * .01f / 11.6f;
    struct ExtrasPlacement
    {
        public Vector2 offset;
        public float scale;
    }

    static ExtrasPlacement ExtrasPlace(float x, float y, float left, float down, float size, float tween = 1f, float rootY = 0f)
    {
        float scale = size / ExtrasUnit;
        Vector2 source = new Vector2(960f + x * tween * ExtrasUnit, 540f - (y * tween + rootY) * ExtrasUnit);
        Vector2 target = new Vector2(620f + (left - 620f) * tween, 540f + (down - 540f) * tween);
        return new ExtrasPlacement { offset = target - source * scale, scale = scale };
    }

    static ExtrasPlacement ExtrasPosition(Transform t)
    {
        Transform child = null;
        for (Transform node = t; node; child = node, node = node.parent)
        {
            string name = node.name;
            switch (name)
            {
                case "I_1_DailyGift":
                {
                    float s = node.localScale.x;
                    if (child && child.name == "RefreshTime") return TimerPlacement(t, false, s);
                    if (child && child.name == "Buttons" && IsExtrasClose(t))
                        return ExtrasPlace(311.12f, 358.4f, 1100, 130, 1.28f, s);
                    if (child && child.name == "StaticArt")
                        return ExtrasPlace(-315, 340, 620, 285, 2.25f, s);
                    return ExtrasPlace(-15, 0, 620, 604, .82f, s);
                }
                case "I_5_Calendar":
                {
                    float s = node.localScale.x;
                    if (child && child.name == "RefreshTime") return TimerPlacement(t, true, s);
                    if (child && child.name == "Special")
                        return ExtrasPlace(0, -390.2f, 620, 363, 2.2f, s);
                    return ExtrasPlace(613.63f, 470.61f, 1100, 130, 1.28f, s);
                }
                case "I_4_Dungeon":
                {
                    float s = node.localScale.x;
                    if (child && child.name == "Buttons")
                    {
                        if (IsExtrasClose(t)) return ExtrasPlace(635, 358, 1104, 141, 1.24f, s, -80);
                        return ExtrasPlace(449, -323, 620, 813, 1.62f, s, -80);
                    }
                    if (child && child.name == "Desc")
                    {
                        if (t.name == "Label_Desc") return ExtrasPlace(-274, -324, 620, 454, 1.3f, s, -80);
                        return DungeonNotice(t, s);
                    }
                    if (child && child.name == "StaticArt" && t.name != "Header")
                        return ExtrasPlace(t.name == "Frame" ? -13 : 0, 0, 620, 612, .79f, s, -80);
                    // The original top-pivoted header and title travel together.
                    return ExtrasPlace(-13, 325, 526, 141, .65f, s, -80);
                }
                case "A_1_SettingsAudio":
                {
                    float s = node.localScale.x;
                    switch (child ? child.name : "")
                    {
                        case "BackButton": return ExtrasPlace(372.36f, 415.53f, 975, 133, .98f, s, 22);
                        case "Notifications_Button": return ExtrasPlace(-271, -224, 395, 914, 1.44f, s, 22);
                        case "BattleWheel_Button": return ExtrasPlace(249, -224, 845, 914, 1.44f, s, 22);
                        case "VOICEControl": return ExtrasSlider(t, 150, 394, s);
                        case "SFXControl": return ExtrasSlider(t, 30, 559, s);
                        case "MusicControl": return ExtrasSlider(t, -90, 724, s);
                        default: return ExtrasPlace(-12, -20, 620, 540, .91f, s, 22);
                    }
                }
                case "I_2_AreYouSure":
                    // This tall confirmation slides in on the right of the wheel.
                    // Center the original stack without changing its vertical tween.
                    return ExtrasPlace(child && child.name == "StaticArt" ? 492 : 540, 0, 620, 540, 1.15f);
                case "I_3_YouGotThis":
                    return ExtrasPlace(0, -180, 620, 540, 1.05f);
                case "I_5B_GachaKeyTutorial":
                    // Top-pivoted 1050 x 600 text panel, root at y=270.
                    return ExtrasPlace(0, -300, 620, 540, 1.07f, node.localScale.x, 270);
                case "I_6_CalendarReward":
                case "I_7_CalendarCatchup":
                case "I_8_NotEnoughGems":
                case "I_9_ConfirmPopup":
                case "I_14_NotEnoughStamina":
                    return ExtrasPlace(0, 0, 620, 540, .905f);
                case "I_10_TooManyCards":
                    // 1800 units wide with an authored resting scale of .75.
                    return ExtrasPlace(0, 0, 620, 540, .82f);
                case "I_11_DungeonHeartPanel": return ExtrasPlace(0, -350, 620, 540, 1f);
                case "I_12_DungeonLeaderCardAcquire": return ExtrasPlace(0, -365, 620, 540, 1f);
                case "I_13_DungeonNewRecipe": return ExtrasPlace(0, -360, 620, 540, 1f);
            }
        }
        return ExtrasPlace(0, 0, 620, 540, .9f);
    }

    // Fit the actual glyph bounds rather than assuming the label pivot is the
    // text center. The localized level requirement can wrap to several lines.
    static readonly BetterList<Vector3> noticeVertices = new BetterList<Vector3>();
    static readonly BetterList<Vector2> noticeUV = new BetterList<Vector2>();
    static readonly BetterList<Color32> noticeColors = new BetterList<Color32>();
    static ExtrasPlacement TimerPlacement(Transform t, bool calendar, float s)
    {
        // The original plate and each of its localized lines have independent
        // right pivots. Keep the plate's placement and center the actual ink.
        var plate = calendar ? ExtrasPlace(385, -390.23f, 620, 799, 1.98f, s)
                             : ExtrasPlace(95, -325, 620, 860, 1.85f, s);
        float y, height;
        switch (t.name)
        {
            case "Label_RefreshTime": y = calendar ? 799 : 818; height = 59; break;
            case "Val_TimeToRefresh": y = calendar ? 891 : 898; height = 69; break;
            case "Val_DaysRemaining": y = 707; height = 64; break;
            default: return plate;
        }
        return CenterLabel(t, s, y, calendar ? 800 : 748, height, calendar ? 1.98f : 1.85f, plate);
    }

    static ExtrasPlacement DungeonNotice(Transform t, float s)
    {
        return CenterLabel(t, s, 612, 951, 523, 1.54f, ExtrasPlace(-411, 0, 620, 612, 1.46f, s, -80));
    }

    static ExtrasPlacement CenterLabel(Transform t, float s, float y, float width, float height,
        float maxScale, ExtrasPlacement fallback)
    {
        var label = t.GetComponent<UILabel>();
        if (!label || !label.panel || !label.hasGeometry) return fallback;
        var camera = UICamera.FindCameraForLayer(t.gameObject.layer);
        var cam = camera && camera.isActiveAndEnabled ? camera.cachedCamera : null;
        if (!cam || !cam.isActiveAndEnabled) cam = NGUITools.FindCameraForLayer(t.gameObject.layer);
        if (!cam) return fallback;
        noticeVertices.Clear();
        noticeUV.Clear();
        noticeColors.Clear();
        label.WriteToBuffers(noticeVertices, noticeUV, noticeColors, null, null);
        if (noticeVertices.size == 0) return fallback;
        var bounds = new Bounds(noticeVertices.buffer[0], Vector3.zero);
        for (int i = 1; i < noticeVertices.size; ++i) bounds.Encapsulate(noticeVertices.buffer[i]);
        var panel = label.panel.transform;
        var a = Project(cam, panel.TransformPoint(bounds.min));
        var b = Project(cam, panel.TransformPoint(bounds.max));
        float scale = Mathf.Min(maxScale / ExtrasUnit, width * s / Mathf.Max(1, Mathf.Abs(b.x - a.x)));
        scale = Mathf.Min(scale, height * s / Mathf.Max(1, Mathf.Abs(b.y - a.y)));
        return new ExtrasPlacement {
            scale = scale,
            offset = new Vector2(620, 540 + s * (y - 540)) - (a + b) * (.5f * scale)
        };
    }

    // A non-interactive sibling of the original plate. It follows the window's
    // tween and leaves the prize wheel, cells and their colliders untouched.
    void RestoreGiftFooter()
    {
        if (giftSummary)
        {
            giftSummary.enabled = false;
            Destroy(giftSummary.gameObject);
        }
        giftSummary = null;
        giftOwner = null;
    }

    void SyncGiftFooter()
    {
        if (!giftFooter || !giftFooter.gameObject.activeInHierarchy || !menuFont) return;
        var art = giftFooter.parent;
        if (!art || !art.parent) return;
        if (!giftOwner || giftOwner.transform != art.parent)
        {
            RestoreGiftFooter();
            giftOwner = art.parent.GetComponent<DailyGiftController>();
        }
        if (!giftOwner) return;
        string prize = giftOwner.RevealedGift;
        bool english = KFFLocalization.ReturnLang() == LanguageCode.EN;
        string text = null;
        if (!string.IsNullOrEmpty(prize)) text = english ? "You won " + prize : prize;
        else if (english)
        {
            int seconds = DailyGiftController.refreshDurationSec;
            if (seconds > 0 && seconds % 3600 == 0)
                text = seconds == 3600 ? "One free spin every hour" :
                    "One free spin every " + (seconds / 3600) + " hours";
        }
        if (string.IsNullOrEmpty(text))
        {
            if (giftSummary) giftSummary.enabled = false;
            return;
        }
        if (!giftSummary)
        {
            var plate = giftFooter.GetComponent<UIWidget>();
            if (!plate) return;
            giftSummary = NGUITools.AddWidget<UILabel>(art.gameObject);
            giftSummary.name = "Gift summary";
            giftSummary.font = menuFont;
            giftSummary.pivot = UIWidget.Pivot.Center;
            giftSummary.depth = plate.depth + 7;
            giftSummary.transform.localPosition = giftFooter.localPosition +
                new Vector3(0, giftFooter.localScale.y * .5f, -10);
            giftSummary.effectStyle = UILabel.Effect.Outline;
            giftSummary.effectColor = Color.black;
            giftSummary.effectDistance = new Vector2(2, 2);
        }
        giftSummary.enabled = true;
        if (giftSummary.text != text)
            IAPButtonScript.SetFittedText(giftSummary, text, giftFooter.localScale.x - 80, 49);
    }

    void DrawExtrasDetails()
    {
        SyncGiftFooter();
        if (topOrder != ExtrasOrder(Group.ExtrasPage)) return;
        for (int i = 0; i < keys.Count; ++i)
        {
            Key k = keys[i];
            if (k.group != Group.ExtrasPage || !Enabled(k.col) || k.col.name != "Button_Activate") continue;
            Rect box = KeyRect(k);
            if (box.width < 100 || box.height < 60) continue;
            var player = PlayerInfoScript.GetInstance();
            if (!player) return;
            bool free = player.LastGiftTimestamp == System.DateTime.MinValue ||
                (TFUtils.ServerTime - player.LastGiftTimestamp).TotalSeconds >= DailyGiftController.refreshDurationSec;
            string caption;
            if (free)
            {
                // The local wheel grants exactly one free turn. Retain the
                // original localized action without the redundant count line.
                caption = KFFLocalization.Get("!!I_1_GETGIFTBUTTON");
                if (!string.IsNullOrEmpty(caption))
                {
                    int line = caption.IndexOf('\n');
                    if (line > 0) caption = caption.Substring(0, line).Trim();
                    caption = caption.Replace("<Val1>", "1");
                }
            }
            else
            {
                // The regular confirmation still owns the gem transaction.
                int price = DailyGiftDataManager.Instance.RetyGemCost;
                caption = price + " " + KFFLocalization.Get(price == 1 ? "!!GEM" : "!!GEMS");
                if (KFFLocalization.ReturnLang() == LanguageCode.EN)
                {
                    Art("uiButtonGreen", box, true);
                    Letter("Spin Again", Around(box.center - new Vector2(0, box.height * .15f),
                        box.width * .8f, box.height * .29f), ControllerFocus(i));
                    Letter(caption, Around(box.center + new Vector2(0, box.height * .17f),
                        box.width * .72f, box.height * .21f), true);
                    return;
                }
            }
            Art("uiButtonGreen", box, true);
            Letter(caption, Around(box.center, box.width * .8f, box.height * .4f), ControllerFocus(i));
            return;
        }
    }

    // Keep the gear, track, fill and slider hit box on one affine mapping.
    // The original parent scale is .8, so the 600-unit track is 480 units wide.
    static ExtrasPlacement ExtrasSlider(Transform t, float y, float targetY, float s)
    {
        if (t.name == "Label") return ExtrasPlace(-11, y + 56, 620, targetY - 77, .89f, s, 22);
        return ExtrasPlace(-11, y, 620, targetY, 690f / 480f, s, 22);
    }

    static bool IsExtrasClose(Transform t)
    {
        return t.name == "Button_Close" || (t.parent && t.parent.name == "Button_Close");
    }

    // Map runs for every glyph vertex. Walk the hierarchy once per draw instead.
    static Transform extrasLastTransform;
    static ExtrasPlacement extrasPlacement;
    static int extrasLastFrame = -1;
    static Vector2 ExtrasMap(Group g, Vector2 p, Transform t)
    {
        if (extrasLastTransform != t || extrasLastFrame != Time.frameCount)
        {
            extrasPlacement = ExtrasPosition(t);
            extrasLastTransform = t;
            extrasLastFrame = Time.frameCount;
        }
        Vector2 result = extrasPlacement.offset + p * extrasPlacement.scale;
        // The wheel's original square button becomes a horizontal nine-slice.
        if (g == Group.ExtrasPage && t.name == "Button_Activate")
            result.x = 620 + (result.x - 620) * (680f / 205f);
        return result;
    }
}
#endif
