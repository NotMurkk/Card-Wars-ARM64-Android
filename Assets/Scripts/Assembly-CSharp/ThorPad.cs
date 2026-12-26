#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    bool padMode;
    bool focusQuestPlay;
    Collider resumeButton;
    CardItem resumeCard;
    Group resumeGroup;
    int resumeScene;
    float resumeDeadline;

    void ForgetFocus()
    {
        resumeButton = null;
        resumeCard = null;
        resumeDeadline = 0;
    }

    void RememberHandCard(CardItem card)
    {
        ForgetFocus();
        resumeCard = card;
        resumeGroup = Group.Tray;
        resumeScene = activeSceneHandle;
    }

    // Keep only the identity of a stable main menu action or a specific
    // card. Never replay a press, a purchase, a target or a recycled cell.
    void RememberFocus()
    {
        if (!live || !padMode || focus < 0 || focus >= keys.Count) return;
        var k = keys[focus];
        if (!k.col) return;
        if (k.group == Group.Tray)
        {
            var card = HandCard(k.col);
            if (card != null) RememberHandCard(card);
            return;
        }
        if ((int)k.group < (int)Group.Options || (int)k.group > (int)Group.Battle) return;
        ForgetFocus();
        resumeButton = k.col;
        resumeGroup = k.group;
        resumeScene = activeSceneHandle;
    }

    int ResumeFocus(int current)
    {
        int grid = ResumeGridItem();
        if (grid >= 0) return grid;
        if (!resumeButton && resumeCard == null) return current;
        // Start the timeout on the new surface, independent of lid duration.
        // HUD buttons typically register a frame before the hand does.
        float now = Time.unscaledTime;
        if (resumeDeadline == 0) resumeDeadline = now + 1.5f;
        if (!padMode || resumeScene != activeSceneHandle || now > resumeDeadline)
        {
            ForgetFocus();
            return current;
        }
        for (int i = 0; i < keys.Count; i++)
        {
            var k = keys[i];
            if (k.group != resumeGroup || !Enabled(k.col)) continue;
            if (resumeCard != null)
            {
                if (topOrder != 1 || !hand || !hand.CanPlay() ||
                    !ReferenceEquals(HandCard(k.col), resumeCard)) continue;
                requestHandFocus = false;
            }
            else if (k.col != resumeButton) continue;
            showFocus = float.PositiveInfinity;
            repaint = true;
            ForgetFocus();
            return i;
        }
        return current;
    }

    // Pause and hero details temporarily replace the tray and its colliders.
    // Resume only a card highlight, never a placement or an ability.
    CardItem overlayCard;
    bool overlayEntered;
    float overlayDeadline;

    void TrackOverlay()
    {
        if (overlayCard == null) return;
        if (!padMode || !hand || playingWheel || resultPhase ||
            (!overlayEntered && Time.unscaledTime > overlayDeadline))
        {
            overlayCard = null;
            return;
        }
        if (topOrder == 3 || topOrder == 4) overlayEntered = true;
        else if (topOrder == 1 && overlayEntered)
        {
            RememberHandCard(overlayCard);
            overlayCard = null;
        }
    }

    // Keep the entry point while its submenu is active. After returning
    // re-focus the actual menu button, even if its neighbours appear first.
    Collider menuEntry;
    bool menuLeft;
    int MenuReturn(int current)
    {
        if (!menuEntry || !padMode || hand) { menuEntry = null; return current; }
        int index = KeyIndex(menuEntry);
        if (index < 0) { menuLeft = true; return current; }
        if (!menuLeft || topOrder != 1 || !Enabled(menuEntry)) return current;
        menuEntry = null;
        showFocus = float.PositiveInfinity;
        repaint = true;
        return index;
    }

    float syntheticUntil;
    Vector2 syntheticPoint;

    // A projected gamepad press also appears in Unity's touch stream. Only
    // suppress that exact gesture, never a real second finger or a lane tap.
    void SendUpper(Vector2 point, bool hold = false)
    {
        syntheticPoint = ScreenPixel(point);
        syntheticUntil = Time.unscaledTime + (hold ? .87f : .24f);
        bridge.CallStatic(hold ? "hold" : "tap", activity, point.x / 1920f, point.y / 1080f);
    }

    bool RealTopTouch(float now)
    {
        if (Input.touchCount == 0) return false;
        var t = Input.GetTouch(0);
        bool match = now < syntheticUntil && Input.touchCount == 1 &&
            (t.position - syntheticPoint).sqrMagnitude <= 18f * 18f;
        if (!match || t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled)
            syntheticUntil = 0;
        return !match;
    }

    void PadMode(bool value)
    {
        if (padMode != value)
        {
            padMode = value;
            repaint = true;
        }
        if (value) return;
        ForgetGridItem();
        ForgetFocus();
        focusQuestPlay = false;
        showFocus = 0;
        if (hover) hover.OnHover(false);
        hover = null;
        navigation.AfterAction();
    }

    bool OnHandCard(int index)
    {
        return index >= 0 && index < keys.Count && keys[index].group == Group.Tray &&
            Enabled(keys[index].col) && HandCard(keys[index].col) != null;
    }

    // Keep a short key press (both edges may arrive in one frame) and
    // neutralize opposing directions before applying analog hysteresis.
    static int PadDirection(out float h, out float v, bool horizontalOnly = false)
    {
        h = Input.GetAxisRaw("Horizontal");
        v = horizontalOnly ? 0f : Input.GetAxisRaw("Vertical");
        ThorNavigation.MergeHat(ref h, ref v, Input.GetAxisRaw("ThorHatX"),
            horizontalOnly ? 0f : Input.GetAxisRaw("ThorHatY"));
        bool l = Input.GetKeyDown(KeyCode.LeftArrow), r = Input.GetKeyDown(KeyCode.RightArrow);
        bool u = !horizontalOnly && Input.GetKeyDown(KeyCode.UpArrow);
        bool d = !horizontalOnly && Input.GetKeyDown(KeyCode.DownArrow);
        bool left = l || Input.GetKey(KeyCode.LeftArrow), right = r || Input.GetKey(KeyCode.RightArrow);
        bool up = u || (!horizontalOnly && Input.GetKey(KeyCode.UpArrow));
        bool down = d || (!horizontalOnly && Input.GetKey(KeyCode.DownArrow));
        if (left || right) h = left == right ? 0 : left ? -1 : 1;
        if (up || down) v = up == down ? 0 : up ? 1 : -1;
        if (left != right && (l || r)) return left ? -1 : 1;
        if (up != down && (u || d)) return up ? -2 : 2;
        return 0;
    }

    // All prompts use the same scene atlas and ink as the rest of the tray.
    void ButtonHint(float x, string button, string action, float y = ThorHandLayout.HintY)
    {
        float w = button.Length > 1 ? 74 : 42;
        var bounds = Around(new Vector2(x, y), w, 41);
        if (button.Length == 1) Art("Stack_Circle", bounds);
        else Art("uiButtonBlue", bounds, true, .32f);
        Letter(button, Around(bounds.center, w-16, button.Length == 1 ? 23 : 22), true, button.Length == 1);
        Letter(action, Around(new Vector2(x+w*.5f+89, y), 157, 28));
    }

    // Snapshot once per rendered frame. Both the geometry and the change
    // detector visit every visible item and must see the same prompt mode.
    bool padHints;

    bool ReachableHandCard()
    {
        for (int i=0; i<keys.Count; ++i) if (OnHandCard(i)) return true;
        return false;
    }

    // Spin and Continue occupy the same baseline on the original strip.
    // The setup screen has room for a larger label than the in-turn row.
    void SetupHint(float center, string button, string text, float y, float labelWidth)
    {
        float x = center - (labelWidth + 18f) * .5f;
        var face = Around(new Vector2(x, y), 62, 62);
        Art("Stack_Circle", face);
        Letter(button, Around(face.center, 38, 32), false, true);
        Letter(text, Around(new Vector2(center + 40, y), labelWidth, 42));
    }

    void DrawPadHints()
    {
        if (!padHints) return;
        if (landManager && landFocus >= 0 && topOrder == 1 && !landDragging)
        {
            if (landChoice >= 0)
            {
                SetupHint(422, "A", "Place " + (landTarget + 1), 530, 184);
                SetupHint(817, "B", "Cancel", 530, 173);
            }
            else SetupHint(620, "A", "Choose", 530, 186);
            return;
        }
        if (topOrder == 3)
        {
            foreach (var item in draws)
            {
                if (item.order != topOrder || !item.widget) continue;
                if (item.group == Group.TurnOrder && item.widget.name == "BottleSpin_Label")
                {
                    if (turnOrder && !turnOrder.Spin && turnOrder.ThorCanSpin)
                        SetupHint(620, "A", "Spin", 932, 118);
                    return;
                }
                if (item.group == Group.TurnOrder && item.widget.name == "TapTheScreen")
                {
                    SetupHint(620, "A", "Continue", 932, 222);
                    return;
                }
            }
            if (hand)
                foreach (var k in keys)
                    if (k.col && k.col.GetComponent<CWHandCardZoom>())
                    {
                        ButtonHint(527,"B","Back",1024);
                        return;
                    }
        }
        if (!hand)
        {
            if (topOrder == 4)
                foreach (var zoomKey in keys)
                    if (zoomKey.group == Group.CollectionModal && zoomKey.col &&
                        (zoomKey.col.GetComponent<CWDeckZoom>() || zoomKey.col.GetComponent<CWLeaderZoom>()))
                    {
                        ButtonHint(53, "B", "Back", 984);
                        break;
                    }
            return;
        }
        if (playingWheel && topOrder == 5)
        {
            var ring = CWBattleSequenceController.GetInstance();
            if (!ring || !ring.tapToAttack || !ring.tapToAttack.isActiveAndEnabled || !ring.tapToAttack.isVisible)
                return;
            bool attack = BattlePhaseManager.GetInstance().Phase == BattlePhase.P1Battle;
            var face = Around(new Vector2(420, 966), 106, 106);
            Art("Stack_Circle", face);
            Letter("A", Around(face.center, 62, 55), false, true);
            Letter(attack ? "Attack!" : "Block!", Around(new Vector2(679, 966), 354, 79));
            return;
        }
        if (!tileVisible || topOrder != 1 || focus < 0 || focus >= keys.Count || UICamera.useInputEnabler)
            return;
        var key = keys[focus];
        if (!Enabled(key.col) || (!selected && !ControllerFocus(focus))) return;
        if (selected)
        {
            if ((legalLanes & (1 << target)) != 0)
                ButtonHint(130, "A", (selectedCard.Form.Type == CardType.Spell ? "Cast " : "Place ") + (target + 1));
            ButtonHint(398, "B", "Cancel");
            ButtonHint(662, "X", "Inspect");
            ButtonHint(930, "L/R", "Cards");
        }
        else if (OnHandCard(focus))
        {
            ButtonHint(130, "A", "Select");
            ButtonHint(398, "X", "Inspect");
            ButtonHint(662, "Y", "Hero");
            ButtonHint(930, "L/R", "Cards");
        }
        else if (key.group == Group.Floop || key.col.name == "Q_2_BattleButton")
        {
            ButtonHint(218, "A", key.group == Group.Floop ? "FLOOP" : "Battle");
            ButtonHint(526, "Y", "Hero");
            if (ReachableHandCard()) ButtonHint(839, "L/R", "Browse");
        }
    }
}
#endif
