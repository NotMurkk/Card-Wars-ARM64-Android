#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // Order comes from the scene's CardScripts array. The serialized Index of
    // each CWLandscapeCardDragOld is zero, even for the three rightmost cards.
    LandscapeManagerScript landManager;
    int landFocus = -1, landChoice = -1, landTarget = -1, landPress = -1;
    int landFinger = -1, landUpperLane = -1;
    readonly ThorNavigation landNavigation = new ThorNavigation();
    bool landDragging;
    Vector2 landDown, landPoint;

    void ResetLandscape()
    {
        if (!ReferenceEquals(landManager, null)) { repaint = true; scanAt = 0; touchKey = -1; }
        landManager = null;
        landChoice = landFocus = landTarget = landPress = landUpperLane = landFinger = -1;
        landNavigation.Reset();
        landDragging = false;
    }

    bool LandFree(int i)
    {
        return i >= 0 && i < 4 && GameState.Instance.GetLandscapeType(PlayerType.User, i) == LandscapeType.None;
    }

    bool LandSource(int i)
    {
        if (!landManager || i < 0 || i >= 4) return false;
        var card = landManager.CardScripts[i];
        if (!card || !card.ThorSourceAvailable()) return false;
        var box = card.GetComponent<BoxCollider>();
        return box && box.enabled && InScreen(Project(card.uiCamera, box.bounds.center));
    }

    int LandNext(int start, int step, bool lanes)
    {
        for (int n = 0; n < 4; n++)
        {
            start = (start + step + 4) % 4;
            if (lanes ? LandFree(start) : LandSource(start)) return start;
        }
        return -1;
    }

    static Vector2 LandCenter(int i, bool lane) => new Vector2(176 + 296 * i, lane ? 286 : 790);
    static Rect LandBox(Vector2 center) => new Rect(center.x - 132, center.y - 185, 264, 370);

    Vector2 LandSourceCenter(int i)
    {
        if (landDragging && i == landPress)
            return new Vector2(Mathf.Clamp(landPoint.x, 134, W - 134), Mathf.Clamp(landPoint.y, 187, H - 187));
        return LandCenter(i, false) + Vector2.down * (landChoice == i ? 34 : landFocus == i ? 12 : 0);
    }

    Vector2 MapLandscape(Vector2 p, Transform t)
    {
        if (!landManager || landFocus < 0) return new Vector2(-2048, -2048);
        if (t.name == "PlaceLabel_Label1" || t.name == "Label_BG1")
            return new Vector2(620, 518) + (p - new Vector2(966.52f, 526.03f)) * .82f;
        if (t.name == "PlaceLabel_Sprite")
        {
            if (landDragging) return new Vector2(-2048, -2048);
            int source = landChoice >= 0 ? landChoice : landFocus;
            int lane = LandFree(landTarget) ? landTarget : LandNext(-1, 1, true);
            if (lane < 0) return new Vector2(-2048, -2048);
            // Follow the native Finger_SwipeUp tween between the two rows.
            float phase = Mathf.Clamp01((819f - p.y) / 372f);
            return new Vector2(Mathf.Lerp(LandCenter(source, false).x, LandCenter(lane, true).x, phase) +
                (p.x - 587.6f), 735f + (p.y - 819f) * 1.14f);
        }
        for (int i = 0; i < 4; ++i)
        {
            var card = landManager.CardScripts[i];
            if (!card || !t.IsChildOf(card.transform)) continue;
            // Keep the entrance tween and the original artwork, tint and localized text.
            var original = new Vector2(960f + (i - 1.5f) * 300f * 1080f / 1160f, 886.35f);
            return LandSourceCenter(i) + (p - original) * .945f;
        }
        return new Vector2(-2048, -2048);
    }

    void DrawLandscapeSlots()
    {
        if (!landManager || landFocus < 0 || topOrder != 1 || playingWheel) return;
        if (!vacant) { vacant = CardStamp(0); shade = CardStamp(1); halo = CardStamp(2); }
        var uv = new Rect(0, 0, 1, 1);
        for (int i = 0; i < 4; i++)
        {
            if (LandFree(i))
            {
                var r = LandBox(LandCenter(i, true));
                Image(r, vacant, uv);
                if (landChoice >= 0 || landDragging)
                {
                    bool chosen = landTarget == i;
                    if (chosen)
                    {
                        if (!buttonRing) buttonRing = CardStamp(3);
                        Image(Pad(r, 8), buttonRing, uv);
                        Art("CheckMark", Around(r.center - Vector2.up * 54, 120, 120));
                    }
                    Letter((i + 1).ToString(), Around(r.center + Vector2.up * (chosen ? 62 : 0), 92, 62), chosen);
                }
            }
            if (!LandSource(i)) continue;
            var card = LandBox(LandSourceCenter(i));
            Image(Rect.MinMaxRect(card.xMin - 4, card.yMin + 4, card.xMax + 6, card.yMax + 12), shade, uv);
            if (i == landFocus)
                Image(Rect.MinMaxRect(card.xMin - 8, card.yMin - 8, card.xMax + 8, card.yMax + 8), halo, uv);
        }
    }

    int LandHit(Vector2 p, bool lane)
    {
        for (int i = 0; i < 4; i++)
            if ((lane ? LandFree(i) : LandSource(i)) &&
                LandBox(lane ? LandCenter(i, true) : LandSourceCenter(i)).Contains(p)) return i;
        return -1;
    }

    void LandSelect(int i)
    {
        if (!LandSource(i)) return;
        landNavigation.AfterAction();
        landFocus = landChoice = i;
        landTarget = LandFree(i) ? i : LandNext(-1, 1, true);
        landUpperLane = landFinger = -1;
        repaint = true;
    }

    void LandCommit(int i)
    {
        if (!LandSource(landChoice) || !LandFree(i)) return;
        if (!landManager.CardScripts[landChoice].ThorPlace(i))
        {
#if THOR_DEVICE_QA
            UnityEngine.Debug.Log("ThorLandscape rejected source=" + landChoice + " lane=" + i +
                " locked=" + UICamera.InputLocked + " gate=" + UICamera.useInputEnabler +
                " ready=" + landManager.enableDragLandscapeCard);
#endif
            return;
        }
#if THOR_DEVICE_QA
        UnityEngine.Debug.Log("ThorLandscape placed source=" + landChoice + " lane=" + i +
            " total=" + landManager.populatedLandscapeCount);
#endif
        landNavigation.AfterAction();
        landFocus = LandNext(landChoice, 1, false);
        landChoice = landTarget = landPress = landUpperLane = landFinger = -1;
        landDragging = false;
        repaint = true;
        scanAt = 0;
        lockUntil = Time.unscaledTime + .18f;
    }

    void LandscapeTouch(int action, Vector2 p)
    {
        if (action == 0)
        {
            landDown = p;
            landPress = LandHit(p, false);
            if (landPress < 0 && landChoice >= 0)
            {
                int lane = LandHit(p, true);
                if (lane >= 0) landPress = 4 + lane;
            }
            landDragging = false;
            landFinger = landUpperLane = -1;
        }
        else if (action == 2 && landPress >= 0 && landPress < 4 && (p - landDown).sqrMagnitude > 24 * 24)
        {
            landDragging = true;
            landPoint = p;
            landFocus = landPress;
            landTarget = LandHit(p, true);
        }
        else if (action == 1 || action == 3)
        {
            int source = landPress;
            landPress = -1;
            landDragging = false;
            if (action == 1 && source >= 0)
            {
                int lane = LandHit(p, true);
                if (source >= 4)
                {
                    if (lane == source - 4) LandCommit(lane);
                }
                else if (lane >= 0 && LandSource(source)) { LandSelect(source); LandCommit(lane); }
                else if (LandHit(p, false) == source && (p - landDown).sqrMagnitude < 80 * 80)
                    LandSelect(source);
            }
            if (landChoice >= 0)
            {
                landFocus = landChoice;
                if (!LandFree(landTarget)) landTarget = LandNext(-1, 1, true);
            }
        }
        repaint = true;
    }

    int UpperLandscapeLane(Vector2 screen)
    {
        var panel = PanelManagerBattle.GetInstance();
        if (!panel || !panel.newCamera || !hand || hand.laneColliders == null) return -1;
        var camera = panel.newCamera.GetComponent<Camera>();
        if (!camera || !camera.isActiveAndEnabled) return -1;
        Ray ray = camera.ScreenPointToRay(screen);
        // Before the fight the lane colliders are disabled and lie flat on
        // the board. Test their authored XY rectangles without enabling them.
        for (int i = 0; i < 4 && i < hand.laneColliders.Length; i++)
        {
            var box = hand.laneColliders[i];
            if (!box) continue;
            var t = box.transform;
            var plane = new Plane(t.forward, t.TransformPoint(box.center));
            float distance;
            if (!plane.Raycast(ray, out distance)) continue;
            var offset = t.InverseTransformPoint(ray.GetPoint(distance)) - box.center;
            if (Mathf.Abs(offset.x) <= box.size.x * .5f && Mathf.Abs(offset.y) <= box.size.y * .5f)
                return i;
        }
        return -1;
    }

    bool LandscapeInput(float now, int ev, bool confirm)
    {
        var phase = BattlePhaseManager.GetInstance();
        var manager = LandscapeManagerScript.GetInstance();
        if (!phase || phase.Phase != BattlePhase.LandScape || !manager ||
            manager.CardScripts == null || manager.CardScripts.Length != 4 || !manager.CardScripts[0] ||
            !manager.CardScripts[0].gameObject.activeInHierarchy || manager.populatedLandscapeCount >= 4)
        {
            ResetLandscape();
            return false;
        }

        if (landManager != manager)
        {
            ResetLandscape();
            landManager = manager;
            touchKey = -1;
            Cancel();
            repaint = true;
        }
        if (!LandSource(landFocus))
        {
            landFocus = LandNext(-1, 1, false);
            if (landFocus >= 0) repaint = true;
        }
        if (landChoice >= 0 && !LandSource(landChoice))
        {
            landChoice = landPress = landTarget = landUpperLane = landFinger = -1;
            landDragging = false;
            repaint = true;
        }
        var battle = BattleManagerScript.GetInstance();
        if (topOrder > 1 || !battle || battle.BattlePaused || !manager.enableDragLandscapeCard ||
            UICamera.useInputEnabler || Time.timeScale == 0 || landFocus < 0 || now < lockUntil)
        {
            if (landPress >= 0 || landChoice >= 0) repaint = true;
            landChoice = landPress = landTarget = landUpperLane = landFinger = -1;
            landDragging = false;
            return topOrder <= 1;
        }

        if (ev > 0)
        {
            LandscapeTouch((ev >> 24) - 1, new Vector2((ev >> 12) & 4095, ev & 4095));
            return true;
        }
        if (landPress >= 0) return true;
        if (landChoice >= 0 && Input.touchCount > 0)
        {
            var touch = Input.GetTouch(0);
            int lane = UpperLandscapeLane(touch.position);
            if (Input.touchCount != 1 || touch.phase == TouchPhase.Canceled)
                landUpperLane = landFinger = -1;
            else if (touch.phase == TouchPhase.Began)
            {
                landFinger = touch.fingerId;
                landUpperLane = lane;
            }
            else if (touch.phase == TouchPhase.Ended)
            {
                if (landFinger == touch.fingerId && landUpperLane == lane) LandCommit(lane);
                landUpperLane = landFinger = -1;
            }
            return true;
        }
        if (Input.GetKeyDown(KeyCode.JoystickButton1))
        {
            landNavigation.AfterAction();
            landChoice = landTarget = -1;
            repaint = true;
            return true;
        }
        float axis, unused;
        int pressed = PadDirection(out axis, out unused, true);
        int step = landNavigation.Step(now, axis, 0, pressed, 0, confirm);
        if (step != 0)
        {
            PadMode(true);
            if (landChoice >= 0) landTarget = LandNext(landTarget, step, true);
            else landFocus = LandNext(landFocus, step, false);
            repaint = true;
        }
        if (confirm)
        {
            if (landChoice < 0) LandSelect(landFocus);
            else LandCommit(landTarget);
        }
        return true;
    }
}
#endif
