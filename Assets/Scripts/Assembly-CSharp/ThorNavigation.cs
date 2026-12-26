using System;

// Call once per input frame, with an unscaled clock in seconds. Stick Y is
// positive up. The returned direction follows screen coordinates:
// left -1, right 1, up -2, down 2, or 0 when no movement is due.
public sealed class ThorNavigation
{
    const float Engage = .55f;
    const float Release = .35f;
    const float SwitchMargin = .12f;
    const double FirstDelay = .34;
    const double RepeatDelay = .16;
    const double MaxFrameSlip = .05;

    int held;
    double repeatAt;
    bool waitForNeutral;

    // Call after changing panels or accepting a selection. A neutral stick
    // should not cost the player the next deliberate press.
    public void AfterAction()
    {
        if (held != 0) waitForNeutral = true;
        held = 0;
    }

    public void Reset()
    {
        held = 0;
        waitForNeutral = false;
        repeatAt = 0;
    }

    // pressed is a fresh D-pad/arrow edge in the return convention.
    // shoulderDown is a fresh LB (-1) or RB (+1) edge. Both are zero when
    // absent. Include held D-pad values in h/v for normal key repeat.
    public int Step(float now, float h, float v, int pressed = 0,
        int shoulderDown = 0, bool blocked = false)
    {
        if (float.IsNaN(now) || float.IsInfinity(now)) return 0;
        if (float.IsNaN(h) || float.IsInfinity(h)) h = 0;
        if (float.IsNaN(v) || float.IsInfinity(v)) v = 0;
        float magnitude = Math.Max(Math.Abs(h), Math.Abs(v));
        if (magnitude <= Release) Reset();

        if (blocked || shoulderDown != 0)
        {
            // Do not resume a held stick immediately after a page jump.
            if (held != 0 || magnitude >= Engage) waitForNeutral = true;
            held = 0;
            return blocked ? 0 : Math.Sign(shoulderDown);
        }

        bool fresh = pressed == 1 || pressed == -1 || pressed == 2 || pressed == -2;
        if (waitForNeutral && !fresh) return 0;
        if (fresh)
        {
            // Android may deliver both edges of a short D-pad tap in one
            // frame. Report the press without inventing a held direction.
            if (magnitude <= Release) return pressed;
            waitForNeutral = false;
        }
        int next = fresh ? pressed : Direction(h, v);
        if (next == 0)
        {
            held = 0;
            return 0;
        }
        if (fresh || next != held)
        {
            held = next;
            repeatAt = now + FirstDelay;
            return next;
        }
        if (now < (float)repeatAt) return 0;
        // Anchor repeats to the original deadline so rounding to the next
        // display frame does not accumulate. After a hitch start a new
        // interval instead of delivering missed repeats in a burst.
        repeatAt = (now - repeatAt > MaxFrameSlip ? now : repeatAt) + RepeatDelay;
        return held;
    }

    // The Thor exposes its D-pad as two joystick axes. Treat it as one
    // digital input so stick drift cannot turn a D-pad tap into a diagonal.
    // Vertical has already been inverted to Unity's positive-up convention.
    public static void MergeHat(ref float h, ref float v, float hatX, float hatY)
    {
        int x = hatX >= Engage ? 1 : hatX <= -Engage ? -1 : 0;
        int y = hatY >= Engage ? 1 : hatY <= -Engage ? -1 : 0;
        if (x == 0 && y == 0) return;
        h = x;
        v = y;
    }

    // The scene and the editor reachability sweep share this comparison.
    // Smaller scores win. Screen coordinates increase rightward and down.
    public static float DirectionCost(float x, float y, int direction)
    {
        bool horizontal = Math.Abs(direction) == 1;
        float forward = horizontal ? x : y;
        if (forward * Math.Sign(direction) < 12f) return float.PositiveInfinity;
        return Math.Abs(forward) + 2f * Math.Abs(horizontal ? y : x);
    }

    public static int Wrap(int index, int direction, int count)
    {
        return count == 0 ? -1 : (index + count + Math.Sign(direction)) % count;
    }

    int Direction(float h, float v)
    {
        float x = Math.Abs(h), y = Math.Abs(v);
        // Retain the active axis near a diagonal. A deliberate turn or a
        // reversal takes effect immediately, without waiting for a repeat.
        if (Math.Abs(held) == 1 && h * held > Release &&
            (y < Engage || y < x + SwitchMargin)) return held;
        if (Math.Abs(held) == 2 && -v * Math.Sign(held) > Release &&
            (x < Engage || x < y + SwitchMargin)) return held;
        if (Math.Max(x, y) < Engage) return 0;
        return x >= y ? Math.Sign(h) : -2 * Math.Sign(v);
    }
}
