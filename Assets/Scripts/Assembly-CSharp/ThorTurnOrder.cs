#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    BattlePhaseManager turnOrderPhase;
    CWKetchupBottleScript turnOrder;
    CWTapDelegate turnOrderTap;
    Collider turnOrderCollider;
    TweenPosition turnOrderTween;
    bool turnOrderDown, turnOrderResult, turnOrderSwiped;
    Vector2 turnOrderOrigin;
    float turnOrderTime;
    int turnOrderSurface = -1;

    bool TurnOrderInput(float now, int ev, bool confirm)
    {
        var phase = BattlePhaseManager.GetInstance();
        if (!phase || phase.Phase != BattlePhase.ArrowSpinStart)
        {
            turnOrderDown = false;
            return false;
        }
        // The landscape ready button activates the spinner and enters ArrowSpinStart.
        // Resolve the scene's one spinner once per battle, including its entrance tween.
        if (turnOrderPhase != phase)
        {
            turnOrderPhase = phase;
            turnOrder = FindObjectOfType<CWKetchupBottleScript>(true);
            if (!turnOrder) return false;
            turnOrderTap = turnOrder.GetComponent<CWTapDelegate>();
            turnOrderCollider = turnOrder.GetComponent<Collider>();
            turnOrderTween = turnOrder.GetComponent<TweenPosition>();
            turnOrderDown = false;
        }
        // A release from an old Surface must not dismiss the new result.
        if (turnOrderSurface != surfaceVersion)
        {
            turnOrderSurface = surfaceVersion;
            turnOrderDown = false;
        }
        var battle = BattleManagerScript.GetInstance();
        if (!turnOrder || !turnOrder.isActiveAndEnabled || !turnOrderTap || !turnOrderTap.isActiveAndEnabled ||
            !battle || battle.BattlePaused || Time.timeScale <= 0f || topOrder >= 4 || !Enabled(turnOrderCollider))
        {
            turnOrderDown = false;
            return false;
        }

        touchKey = -1;
        // The world-space sprite rotates around its own center. Its UVs and
        // projected origin can stay fixed for the entire spin.
        if (turnOrder.Spin) repaint = true;
        bool result = !turnOrderTap.disableFlag;
        if (UICamera.InputLocked || UICamera.inputHasFocus || !VisibleKeys(Group.TurnOrder) ||
            turnOrder.Spin || (!result && !turnOrder.ThorCanSpin) ||
            (turnOrderTween && turnOrderTween.enabled) || now < lockUntil)
        {
            turnOrderDown = false;
            return true;
        }
        if (confirm)
        {
            turnOrderDown = false;
            ConfirmTurnOrder(result, now);
            return true;
        }
        if (ev == 0) return true;
        int action = (ev >> 24) - 1;
        var pos = new Vector2(((ev >> 12) & 4095) - W * .5f, H * .5f - (ev & 4095));
        if (action == 0)
        {
            turnOrderOrigin = pos;
            turnOrderTime = now;
            turnOrderResult = result;
            turnOrderSwiped = false;
            turnOrderDown = true;
        }
        else if (action == 3 || !turnOrderDown || result != turnOrderResult || now - turnOrderTime > 2f)
        {
            turnOrderDown = false;
        }
        else if (action == 1 || action == 2)
        {
            float travel = (pos - turnOrderOrigin).sqrMagnitude;
            if (result)
            {
                // Only a fresh tap on the result can dismiss it.
                if (travel > 76f * 76f) turnOrderDown = false;
                else if (action == 1) ConfirmTurnOrder(true, now);
            }
            else if (travel >= 32f * 32f)
            {
                // Same angular impulse, physics, sound and tutorial decision as the top.
                turnOrderSwiped = true;
                turnOrder.SpinDrag(turnOrderOrigin, pos);
                turnOrderOrigin = pos;
                if (turnOrder.Spin) turnOrderDown = false;
            }
            if (action == 1)
            {
                // A radial swipe can impart zero angular velocity. Use the same
                // spin action as A only if the drag never started a spin.
                if (!result && turnOrderSwiped && !turnOrder.Spin) ConfirmTurnOrder(false, now);
                turnOrderDown = false;
            }
        }
        return true;
    }

    void ConfirmTurnOrder(bool result, float now)
    {
        if (result)
        {
            // The arrow is routed off the upper display. Send the same click to
            // its delegate, which checks time, tutorial permission and disableFlag
            // before firing BattleReady once. Never invoke BattleReady directly.
            turnOrderTap.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
        }
        else
        {
            // The same linked button is invoked by CWKetchupBottleScript.CheckSpin.
            turnOrder.spinButton.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
        }
        repaint = true;
        scanAt = lockUntil = now + .23f;
    }
}
#endif
