#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThorHand
{
    // The popup factory owns the exact targets, including the dynamically
    // selected deck card. Never guess them by name or scan for fading popups.
    static CWTutorialTapDelegate tutorialPopup;
    static List<GameObject> tutorialTargets;
    CWTutorialTapDelegate observedTutorial;

    internal static void TrackTutorial(GameObject popup, List<GameObject> targets)
    {
        tutorialPopup = popup ? popup.GetComponent<CWTutorialTapDelegate>() : null;
        tutorialTargets = tutorialPopup ? targets : null;
#if THOR_DEVICE_QA
        if (tutorialPopup && tutorialPopup.info != null)
            Debug.Log("ThorTutorial " + tutorialPopup.info.TutorialID + " targets=" + targets.Count);
#endif
    }

    static bool TutorialVisible()
    {
        if (!tutorialPopup || !tutorialPopup.isActiveAndEnabled || tutorialPopup.info == null ||
            !tutorialPopup.buttonObj || !tutorialPopup.buttonObj.activeInHierarchy) return false;
        var monitor = TutorialMonitor.Instance;
        return monitor && monitor.PopupActive;
    }

    // The Forge page is already populated underneath its locked notice.
    // Keep the original text, typewriter, and dismissal callback on the top display,
    // and expose only the single acknowledgement on the touch display.
    bool ForgeNotice => observedTutorial && observedTutorial.isActiveAndEnabled &&
        observedTutorial.info != null && observedTutorial.info.Trigger == TutorialTrigger.CardCraftingLocked;

    void DrawForgeNotice()
    {
        var box = ContinueBox();
        Art("uiButtonGreen", box, true);
        if (padHints) SetupHint(620, "A", "Continue", box.center.y, 232);
        else Letter("Continue", Around(box.center, 415, 73));
    }

    bool TutorialInput(float now, int ev, bool confirm)
    {
        var popup = TutorialVisible() ? tutorialPopup : null;
        if (!ReferenceEquals(observedTutorial, popup))
        {
            observedTutorial = popup;
            ReleaseCapture();
            Cancel();
            showFocus = 0;
            scanAt = 0;
            repaint = true;
        }
        if (!popup) return false;

        // A targeted instruction advances through the game's CWTutorialNext
        // on its original collider. An arrow alone can also be informational.
        var info = popup.info;
        if (info.Pointer1.ClickOnPointerTarget || info.Pointer2.ClickOnPointerTarget)
            return false;

        // LandscapeSelection is a non-modal VO. The first landscape gesture
        // can fast-forward it and still perform its normal placement.
        bool card = info.Trigger == TutorialTrigger.CardTutorial;
        bool modal = card || info.UseInputEnabler;
        if (ForgeNotice) confirm |= Input.GetKeyDown(KeyCode.JoystickButton1);
        bool press = modal ? ConsumePresses(ev, confirm) : confirm || (ev >> 24) == 1;
        if (!press || now < lockUntil || UICamera.InputLocked || UICamera.inputHasFocus ||
            Input.touchCount != 0 || Input.GetMouseButtonDown(0)) return modal;

        // Share the mouse handlers so typewriter, VO, skip delay, banner
        // timing and UIInputEnabler still belong to the native tutorial.
        if (card)
        {
            var explainer = TutorialMonitor.Instance.cardTutorial;
            if (explainer && explainer.isActiveAndEnabled) explainer.TutorialTap();
        }
        else popup.TutorialTap();
        if (modal) lockUntil = now + .20f;
        return modal;
    }

    Collider TutorialTarget(int i)
    {
        var obj = tutorialTargets[i];
        if (!obj) return null;
        var col = obj.GetComponent<Collider>();
        if (!Enabled(col)) return null;
        var next = obj.GetComponent<CWTutorialNext>();
        return next && next.isActiveAndEnabled && next.target == tutorialPopup.buttonObj ? col : null;
    }

    bool TutorialMapTarget
    {
        get
        {
            if (!UICamera.useInputEnabler || !TutorialVisible() || tutorialTargets == null) return false;
            for (int i = 0; i < tutorialTargets.Count; ++i)
            {
                var col = TutorialTarget(i);
                if (col && MapCell(col)) return true;
            }
            return false;
        }
    }

    void IncludeTutorialKey()
    {
        if (!UICamera.useInputEnabler || !TutorialVisible() || tutorialTargets == null) return;
        // The normal tray priority prunes upper controls like the hero
        // portrait. Restore only the exact permitted, unobscured upper target.
        // Map, room and lower controls keep their own layout and hit tests.
        var previous = UICamera.currentCamera;
        try
        {
            for (int i = 0; i < tutorialTargets.Count; ++i)
            {
                var col = TutorialTarget(i);
                if (!col || KeyIndex(col) >= 0 || MapCell(col) || Where(col.transform) != Group.Top ||
                    RoomFor(col.transform) != Room.None || !ResultCandidate(col, Group.Top)) continue;
                var cam = CameraFor(col.gameObject.layer);
                if (!cam || !cam.isActiveAndEnabled) continue;
                var point = Project(cam, col.bounds.center);
                if (!InScreen(point) || !HitUpper(col, ScreenPixel(point))) continue;
                keys.Add(new Key { col = col, group = Group.Top, top = point, bottom = point, order = topOrder });
            }
        }
        finally { UICamera.currentCamera = previous; }
    }
}
#endif
