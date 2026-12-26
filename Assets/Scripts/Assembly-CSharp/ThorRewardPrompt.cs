using UnityEngine;

// Map leader and recipe unlocks, gem rewards and crafted-card reveals all
// wait for the primary mouse button in their own coroutines. Keep that input
// path and let the lower surface acknowledge only the active wait.
internal static class ThorRewardPrompt
{
    static MonoBehaviour owner;
    static bool waiting;
    static int frame = -1;
    static int serial;
    internal static bool Active => owner && owner.isActiveAndEnabled;
    internal static bool Ready => Active && waiting;
    internal static int State => Active ? (waiting ? serial : -serial) : 0;

    internal static void Begin(MonoBehaviour current, bool ready = false)
    {
        if (!ThorProfile.LocalPlay) return;
        owner = current;
        frame = -1;
        waiting = ready;
        ++serial;
    }

    internal static void Press()
    {
        if (Ready) frame = Time.frameCount;
    }

    internal static bool Accept(MonoBehaviour current)
    {
        bool native = Input.GetMouseButtonDown(0);
        if (!Ready || current != owner) return native;
        if (!native && frame != Time.frameCount) return false;
        owner = null;
        waiting = false;
        frame = -1;
        return true;
    }
}

#if UNITY_ANDROID && !UNITY_EDITOR
public sealed partial class ThorHand
{
    int promptState;
    int promptSurface;
    bool promptDown;

    static Rect ContinueBox() { return new Rect(336, 417, 568, 246); }

    void DrawRewardPrompt()
    {
        if (!ThorRewardPrompt.Ready) return;
        var box = ContinueBox();
        Art("uiButtonGreen",box,true);
        Letter("Continue",Around(box.center,415,73));
    }

    bool RewardInput(float now, int ev, bool confirm)
    {
        int state = ThorRewardPrompt.State;
        if (state != promptState || promptSurface != surfaceVersion)
        {
            promptSurface = surfaceVersion;
            promptState = state;
            promptDown = false;
            // Reopening the display without a reward must not hide the
            // selected card while the rest of the tray re-registers.
            showFocus = padMode && state == 0 ? float.PositiveInfinity : 0;
            scanAt = 0;
            ReleaseCapture();
            repaint = true;
        }
        if (state == 0) return false;
        bool ready = ThorRewardPrompt.Ready && now >= lockUntil && !UICamera.inputHasFocus;
        bool press = ready && confirm;
        for (int i=0; ev>0 && i<InputBatch; ++i)
        {
            var point = new Vector2((ev>>12)&4095,ev&4095);
            int action = (ev>>24)-1;
            bool over = ready && ContinueBox().Contains(point);
            if (action == 0) promptDown = over;
            else if (action == 3 || !over) promptDown = false;
            else if (action == 1)
            {
                press |= promptDown;
                promptDown = false;
            }
            if (i+1<InputBatch) ev = ReadBridge(pollMethod);
        }
        if (press)
        {
            ThorRewardPrompt.Press();
            lockUntil = now + .28f;
        }
        return true;
    }
}
#endif
