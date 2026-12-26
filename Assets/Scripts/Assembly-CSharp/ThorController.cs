#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

// Resolve directional focus, battle shortcuts and upper-screen lane taps.
public sealed partial class ThorHand
{
    void Move(int d, bool shoulder)
    {
        if (UICamera.InputLocked || Time.unscaledTime < lockUntil)
            return;
        ForgetGridItem();
        ForgetFocus();
        focusQuestPlay = false;
        requestHandFocus = false;
        if (MapMove(d, shoulder))
            return;
        if (PagingBusy || MoveDungeon(d, shoulder))
            return;
        if (!hand && shoulder && PageCollection(d))
            return;
        if (Mathf.Abs(d) == 1 && StepKey(d))
            return;
        if (selected && !shoulder)
        {
            MoveLane(d);
            return;
        }

        if (keys.Count == 0)
            return;
        focus = Mathf.Clamp(focus, 0, keys.Count - 1);
        showFocus = float.PositiveInfinity;
        if (!shoulder && Mathf.Abs(d) == 1 && Enabled(keys[focus].col))
        {
            var slider = keys[focus].col.GetComponent<UISlider>();
            if (slider && slider.isActiveAndEnabled)
            {
                slider.sliderValue = Mathf.Clamp01(slider.sliderValue + d * .05f);
                return;
            }
        }

        if (shoulder && hand)
        {
            bool changeCard = SameSelection();
            int slot = changeCard ? HandSlot(selected.transform) : keys[focus].col ? HandSlot(keys[focus].col.transform) : -1;
            if (slot < 0)
                slot = d > 0 ? Capacity - 1 : 0;
            for (int j = 1; j <= Capacity; j++)
            {
                int nextSlot = (slot + Capacity + (d > 0 ? j : -j)) % Capacity;
                if (!roots[nextSlot])
                    continue;
                for (int k = 0; k < keys.Count; k++)
                {
                    var c = keys[k].col;
                    if (!Enabled(c) || c.transform != roots[nextSlot] || !c.GetComponent<CWTBDragToMove>())
                        continue;
                    if (changeCard && !SelectCard(c))
                        continue;
                    focus = k;
                    return;
                }
            }

            return;
        }

        var from = Navigation(keys[focus]);
        float best = float.MaxValue;
        int next = -1;
        for (int i = 0; i < keys.Count; i++)
        {
            if (i == focus || !Enabled(keys[i].col))
                continue;
            Vector2 v = Navigation(keys[i]) - from;
            float score = ThorNavigation.DirectionCost(v.x, v.y, d);
            if (score < best)
            {
                best = score;
                next = i;
            }
        }

        if (!hand && !shoulder && Mathf.Abs(d) == 1 && next < 0 && keys[focus].group == Group.Top && keys[focus].col && UpperCell(keys[focus].col) && PageCollection(d))
            return;
        focus = next < 0 ? ThorNavigation.Wrap(focus, d, keys.Count) : next;
        if (!Enabled(keys[focus].col))
            return;
        if (hover)
            hover.OnHover(false);
        hover = keys[focus].col.GetComponent<UIButtonColor>();
        if (hover)
            hover.OnHover(true);
    }

    static Vector2 Navigation(Key k)
    {
        return k.group == Group.Top ? new Vector2(k.top.x * W / 1920, k.top.y - 1120) : k.bottom;
    }

    void Controller(float now, bool confirm)
    {
        if (hand && topOrder <= 1 && !selected && now > lockUntil)
        {
            // Use the same active upper-screen controls and tutorial gates as touch.
            bool pause = Input.GetKeyDown(KeyCode.JoystickButton7) || Input.GetKeyDown(KeyCode.JoystickButton10) || Input.GetKeyDown(KeyCode.Menu);
            if (topOrder == 1 && Input.GetKeyDown(KeyCode.JoystickButton2))
            {
                if (OnHandCard(focus))
                    Choose(focus, true);
                else
                    FocusFloop();
                return;
            }

            bool leader = topOrder == 1 && Input.GetKeyDown(KeyCode.JoystickButton3);
            if (pause || leader)
            {
                var origin = GameObject.Find(leader ? "Q_8_PlayersInfo/Q_Player/Portrait" : "Battle UI Panel");
                if (!origin)
                    return;
                Transform button = origin.transform;
                if (pause)
                {
                    var pauseButton = origin.GetComponentInChildren<PauseButton>();
                    if (!pauseButton)
                        return;
                    button = pauseButton.transform;
                }

                var col = button.GetComponentInParent<Collider>();
                if (!col)
                    col = button.GetComponentInChildren<Collider>();
                if (!Enabled(col))
                    return;
                var cam = CameraFor(col.gameObject.layer);
                if (!cam)
                    return;
                var pos = Project(cam, col.bounds.center);
                if (!InScreen(pos))
                    return;
                var beforePanel = OnHandCard(focus) ? HandCard(keys[focus].col) : null;
                var pauseAction = pause ? button.GetComponent<AndroidBackButton>() : null;
                if (pauseAction && pauseAction.isActiveAndEnabled)
                {
                    if (!pauseAction.TryActivate())
                        return;
                }
                else
                    SendUpper(pos);
                if (beforePanel != null)
                {
                    overlayCard = beforePanel;
                    overlayEntered = false;
                    overlayDeadline = now + 1f;
                }
                lockUntil = now + .25f;
                return;
            }
        }

        if (Input.GetKeyDown(KeyCode.JoystickButton1))
        {
            if (selected)
            {
                Cancel();
                scanAt = 0;
                navigation.AfterAction();
                return;
            }

            for (int i = 0; i < keys.Count; i++)
            {
                if (!Enabled(keys[i].col))
                    continue;
                var c = keys[i].col;
                if (BackKey(c) || c.GetComponent<CWDeckZoom>() || c.GetComponent<CWLeaderZoom>() || c.GetComponent<CWHandCardZoom>())
                {
                    if (now < lockUntil) return;
                    CancelPaging();
                    Choose(i);
                    break;
                }
            }

            return;
        }

        if (PagingBusy) return;
        float h, v;
        int pressed = PadDirection(out h, out v);
        bool l = Input.GetKeyDown(KeyCode.JoystickButton4), r = Input.GetKeyDown(KeyCode.JoystickButton5);
        int shoulder = l == r ? 0 : l ? -1 : 1;
        int d = navigation.Step(now, h, v, pressed, shoulder, confirm || now < lockUntil);
        if (d != 0)
        {
            PadMode(true);
            Move(d, shoulder != 0);
        }
        if (selected && Input.GetKeyDown(KeyCode.JoystickButton2))
        {
            Choose(KeyIndex(selected.GetComponent<Collider>()), true);
            return;
        }

        if (confirm && now >= lockUntil && ResultConfirm())
        {
            showFocus = float.PositiveInfinity;
            if (selected)
                Drop(target);
            else
                Choose(focus);
        }

        if (!hand && Input.GetKeyDown(KeyCode.JoystickButton2) && focus >= 0 && focus < keys.Count && keys[focus].group == Group.Top && keys[focus].col && UpperCell(keys[focus].col))
            Choose(focus, true);
    }

    void UpperDrop()
    {
        if (selected && topOrder == 1 && Input.touchCount > 0)
        {
            UnityEngine.Touch finger = Input.GetTouch(0);
            if (finger.phase == TouchPhase.Began)
            {
                queuedLane = -1;
                fingerId = finger.fingerId;
                began = finger.position;
                if (Input.touchCount == 1 && tileVisible)
                    queuedLane = selected.ThorLaneAt(finger.position);
            }

            if (Input.touchCount != 1 || finger.phase == TouchPhase.Canceled || finger.fingerId != fingerId || (began - finger.position).magnitude > Screen.height * .055f)
                queuedLane = -1;
            if (finger.phase == TouchPhase.Ended)
            {
                if (queuedLane >= 0 && selected.ThorLaneAt(finger.position) == queuedLane && SameSelection() && selected.ThorCanTarget(queuedLane))
                    Drop(queuedLane);
                queuedLane = -1;
                fingerId = -1;
            }
        }
    }
}
#endif
