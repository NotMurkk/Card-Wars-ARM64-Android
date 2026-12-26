$ErrorActionPreference = 'Stop'
$helper = Join-Path -Path $PSScriptRoot -ChildPath '../../../Assets/Scripts/Assembly-CSharp/ThorNavigation.cs'
$source = Get-Content -LiteralPath $helper -Raw
# Read the shipped legacy Input Manager. A correct MergeHat implementation
# cannot compensate for a missing, duplicated or inverted Android binding.
$inputPath = Join-Path $PSScriptRoot '../../../ProjectSettings/InputManager.asset'
$entries = (Get-Content -LiteralPath $inputPath -Raw) -split '(?m)^[ \t]*-[ \t]+serializedVersion:[ \t]*\d+[ \t]*\r?$'
$mappingChecks = 0
$bindings = [ordered]@{ ThorMapX = 2; ThorMapY = 3; ThorHatX = 4; ThorHatY = 5 }
foreach ($binding in $bindings.GetEnumerator()) {
    $name = $binding.Key
    $pattern = '(?m)^[ \t]+m_Name:[ \t]*' + $name + '[ \t]*\r?$'
    $entry = @($entries -cmatch $pattern)
    if ($entry.Count -ne 1) { throw "Expected exactly one $name axis, found $($entry.Count)." }
    $mappingChecks++
    $expected = @{
        axis = $binding.Value
        invert = [int]$name.EndsWith('Y')
        type = 2
        joyNum = 0
        dead = 0.19
        sensitivity = 1
    }
    foreach ($field in $expected.GetEnumerator()) {
        $pattern = '(?m)^[ \t]+' + $field.Key + ':[ \t]*([^ \t\r\n]+)[ \t]*\r?$'
        $values = [regex]::Matches($entry[0], $pattern)
        if ($values.Count -ne 1) { throw "Missing or repeated $name.$($field.Key)." }
        $value = [double]::Parse($values[0].Groups[1].Value, [Globalization.CultureInfo]::InvariantCulture)
        if ($value -ne $field.Value) { throw "$name.$($field.Key) expected $($field.Value), got $value." }
        $mappingChecks++
    }
}
$tests = @'
public static class ThorNavigationChecks
{
    static int passed;
    static void Expect(int expected, int actual, string name)
    {
        if (actual != expected)
            throw new System.Exception(name + " expected " + expected + ", got " + actual);
        passed++;
    }

    // Hat inputs are Unity values, after the Y inversion in InputManager.
    static int Hat(ThorNavigation n, float now, float hatX, float hatY,
                   float h = 0, float v = 0, int pressed = 0, bool blocked = false)
    {
        ThorNavigation.MergeHat(ref h, ref v, hatX, hatY);
        return n.Step(now, h, v, pressed, blocked: blocked);
    }

    static void CheckHat()
    {
        // Check every pair around both thresholds against a non-neutral stick.
        // A single active hat axis must override the other stick axis too.
        float[] samples = { -1f, -.83f, -.55f, -.549f, 0, .549f, .55f, .83f, 1f };
        int[] digital = { -1, -1, -1, 0, 0, 0, 1, 1, 1 };
        for (int x = 0; x < samples.Length; x++)
        for (int y = 0; y < samples.Length; y++)
        {
            float h = .81f, v = -.92f;
            bool idle = digital[x] == 0 && digital[y] == 0;
            float expectedH = idle ? h : digital[x];
            float expectedV = idle ? v : digital[y];
            ThorNavigation.MergeHat(ref h, ref v, samples[x], samples[y]);
            if (h != expectedH || v != expectedV)
                throw new System.Exception("Hat pair " + samples[x] + "," + samples[y] +
                    " expected " + expectedH + "," + expectedV + " got " + h + "," + v);
            passed++;
        }

        var n = new ThorNavigation();
        Expect(1, Hat(n, 0, 1, 0, -1, 1, pressed: 1), "hat plus matching key emits once");
        Expect(0, Hat(n, .01f, 1, 0, -1, 1), "held hat beats perpendicular stick");
        Expect(0, Hat(n, .33f, 1, 0), "hat repeat waits");
        Expect(1, Hat(n, .34f, 1, 0), "first hat repeat");
        Expect(0, Hat(n, .34f, 1, 0), "no duplicate repeat");
        Expect(1, Hat(n, .50f, 1, 0), "second hat repeat");
        Expect(0, Hat(n, .51f, 1, 1), "roll through up-right");
        Expect(-2, Hat(n, .52f, 0, 1), "up");
        Expect(0, Hat(n, .53f, -1, 1), "roll through up-left");
        Expect(-1, Hat(n, .54f, -1, 0), "left");
        Expect(0, Hat(n, .55f, -1, -1), "roll through down-left");
        Expect(2, Hat(n, .56f, 0, -1), "Android positive hat Y goes down");
        Expect(0, Hat(n, .57f, 1, -1), "roll through down-right");
        Expect(1, Hat(n, .58f, 1, 0), "right");
        Expect(-1, Hat(n, .59f, -1, 0), "immediate horizontal reversal");
        Expect(-2, Hat(n, .60f, 0, 1), "up after left");
        Expect(2, Hat(n, .61f, 0, -1), "immediate vertical reversal");
        Expect(0, Hat(n, .62f, 0, 0), "hat released");
        Expect(2, Hat(n, .63f, 0, -1), "quick hat re-press");
        Expect(0, Hat(n, .64f, 0, 0, 0, -.91f), "matching stick continues without duplicate");
        Expect(-1, Hat(n, .65f, 0, 0, -.95f), "hat release restores stick");
        Expect(0, Hat(n, .66f, 0, 0), "stick released");

        Expect(0, Hat(n, 1, 1, 0, blocked: true), "hat blocked on transition");
        Expect(0, Hat(n, 2, 1, 0), "no queued hat movement");
        Expect(0, Hat(n, 2.1f, 0, 0), "unlock on neutral");
        Expect(1, Hat(n, 2.11f, 1, 0), "first fresh hat tap");
        n.AfterAction();
        Expect(0, Hat(n, 3, 1, 0), "held hat blocked after confirm");
        Expect(0, Hat(n, 3.1f, 0, 1), "turn without neutral stays blocked");
        Expect(0, Hat(n, 3.2f, .01f, -.03f), "noise counts as release");
        Expect(-2, Hat(n, 3.21f, 0, 1), "new target after confirm");
    }

    public static int Run()
    {
        passed = 0;
        CheckHat();
        var n = new ThorNavigation();
        Expect(0, n.Step(0, .54f, -.54f), "idle diagonal noise");
        Expect(0, n.Step(.01f, float.NaN, float.PositiveInfinity), "invalid sample");
        Expect(-2, n.Step(.02f, .60f, .95f), "dominant up");
        Expect(0, n.Step(.03f, .73f, .72f), "near diagonal sticks to up");
        Expect(1, n.Step(.04f, .88f, .55f), "deliberate turn right");
        Expect(0, n.Step(.05f, .70f, .74f), "near diagonal sticks to right");
        Expect(2, n.Step(.06f, .71f, -.90f), "dominant down");
        Expect(-2, n.Step(.07f, .58f, .97f), "vertical reversal");
        Expect(-1, n.Step(.08f, -.96f, .61f), "dominant left");
        Expect(1, n.Step(.09f, .95f, 0), "horizontal reversal");
        n.Reset();
        Expect(-1, n.Step(0, -.8f, .8f), "consistent exact diagonal tie");
        Expect(0, n.Step(.05f, -.49f, .10f), "stay held under engage");
        Expect(0, n.Step(.33f, -.58f, 0), "initial delay");
        Expect(-1, n.Step(.341f, -.46f, 0), "first repeat");
        Expect(0, n.Step(.49f, -.60f, 0), "repeat delay");
        Expect(-1, n.Step(.502f, -.64f, 0), "second repeat");
        Expect(-1, n.Step(5, -.94f, 0), "single repeat after hitch");
        Expect(0, n.Step(5.01f, -.99f, 0), "no catch-up burst");
        Expect(0, n.Step(5.02f, -.34f, 0), "release");
        Expect(-1, n.Step(5.03f, -.6f, 0), "fresh tap after release");

        n.AfterAction();
        Expect(0, n.Step(7, -.9f, 0), "held direction blocked on new panel");
        n.AfterAction();
        Expect(0, n.Step(8, 0, .96f), "latch survives rotation and nested panel");
        Expect(0, n.Step(8.1f, .25f, .20f), "neutral sample releases latch");
        n.AfterAction();
        Expect(1, n.Step(8.11f, .90f, 0), "neutral transition keeps first tap");
        n.AfterAction();
        Expect(1, n.Step(8.12f, 1, 0, 1), "fresh D-pad beats latch");
        Expect(1, n.Step(8.13f, 1, 0, 1), "rapid D-pad re-press");
        Expect(0, n.Step(8.14f, 1, 0), "D-pad hold starts a new delay");
        Expect(-2, n.Step(8.15f, .95f, .70f, -2), "digital edge wins over analog");
        Expect(0, n.Step(8.16f, 1, 0, 1, 1, true), "lock wins over every edge");
        Expect(0, n.Step(9, 1, 0), "lock release does not replay");
        Expect(-1, n.Step(9.01f, -1, 0, -1), "new digital press after lock");
        Expect(0, n.Step(9.02f, 0, 0, blocked: true), "blocked neutral clears latch");
        Expect(2, n.Step(9.03f, 0, -1), "new downward tap after lock");

        Expect(-1, n.Step(9.05f, 0, -1, shoulderDown: -1), "LB overrides held stick");
        Expect(0, n.Step(10, 0, -1), "no stale movement after shoulder");
        Expect(1, n.Step(10.01f, 0, -1, shoulderDown: 1), "RB bypasses latch");
        Expect(1, n.Step(10.02f, 0, -1, shoulderDown: 1), "rapid second RB");
        Expect(0, n.Step(10.03f, 0, 0), "shoulder release");
        Expect(1, n.Step(10.04f, 1, 0), "first horizontal landscape tap");
        n.AfterAction();
        Expect(0, n.Step(10.50f, 1, 0), "selected landscape stays put");
        Expect(-1, n.Step(10.51f, -1, 0, -1), "new landscape target tap");
        n.Reset();
        Expect(-1, n.Step(0, -1, 0), "fresh session has no stale delay");
        // Some Android button edges arrive after their analog sample has
        // already gone neutral. They must not poison the next panel.
        n.Reset();
        Expect(-1, n.Step(0, 0, 0, -1), "edge-only D-pad tap");
        n.AfterAction();
        Expect(-2, n.Step(.01f, 0, .95f), "neutral edge does not eat next stick tap");
        n.AfterAction();
        Expect(0, n.Step(.02f, 0, .88f), "true hold still latches");
        Expect(1, n.Step(.03f, 0, 0, 1), "quick opposite digital tap");
        Expect(1, n.Step(.04f, 0, 0, 1), "rapid second edge");
        n.AfterAction();
        Expect(-1, n.Step(.06f, -.84f, 0), "new left input after two rapid edges");

        // Movement thresholds and diagonal hysteresis mirror on each axis.
        foreach (int sign in new int[] { -1, 1 })
        {
            n.Reset();
            Expect(sign, n.Step(0, sign * .55f, 0), "engage at threshold");
            Expect(0, n.Step(.12f, sign * .35f, 0), "release at threshold");
            Expect(0, n.Step(.20f, sign * .52f, 0), "no repeat in dead zone");
            Expect(-2 * sign, n.Step(.21f, sign * .55f, sign * .81f), "vertical dominance");
            Expect(0, n.Step(.22f, sign * .82f, sign * .77f), "diagonal jitter");
            Expect(sign, n.Step(.23f, sign * .90f, sign * .66f), "switch to horizontal");
            Expect(0, n.Step(.56f, sign * .7f, sign * .72f), "fresh delay after turn");
            Expect(sign, n.Step(.58f, sign * .7f, sign * .72f), "repeat stable axis");
            Expect(-sign, n.Step(.59f, -sign, 0), "digital-style reversal");
            Expect(0, n.Step(.60f, -sign, 0, blocked: true), "blocked held direction");
            Expect(0, n.Step(1, -sign, 0), "no auto-repeat on unlock");
            Expect(0, n.Step(1.1f, 0, 0), "neutral after lock");
            Expect(sign, n.Step(1.11f, sign, 0), "first tap after lock");
        }

        // Exact due frames at common handheld refresh rates. Deadlines are
        // measured from the initial press rather than from the previous frame.
        foreach (int hz in new int[] { 24, 30, 60, 90, 120 })
        {
            n.Reset();
            int count = 0;
            for (int frame = 0; frame <= hz * 3; frame++)
            {
                float now = (float)frame / hz;
                int move = n.Step(now, 0, 1);
                if (move == 0) continue;
                double due = count == 0 ? 0 : .34 + (count - 1) * .16;
                Expect(-2, move, "held direction at " + hz + "Hz");
                Expect(1, now + .00001 >= due && now < due + 1.0 / hz + .00001 ? 1 : 0,
                    "repeat deadline at " + hz + "Hz pulse " + count);
                count++;
            }
            Expect(18, count, "three-second hold at " + hz + "Hz");
        }
        n.Reset();
        Expect(1, n.Step(0, 1, 0), "first movement before stall");
        Expect(1, n.Step(2.89f, 1, 0), "one event after stall");
        Expect(0, n.Step(2.89f, 1, 0), "same-frame duplicate suppressed");
        Expect(0, n.Step(3.04f, 1, 0), "no shortened post-stall interval");
        Expect(1, n.Step(3.06f, 1, 0), "post-stall repeat resumes");
        Expect(0, n.Step(float.NaN, 1, 0), "invalid clock cannot trigger movement");
        Expect(0, n.Step(float.PositiveInfinity, 1, 0), "infinite clock ignored");
        Expect(1, n.Step(3.23f, 1, 0), "clock recovery");
        return passed;
    }
}
'@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $tests) -Language CSharp
$passed = [ThorNavigationChecks]::Run() + $mappingChecks
Write-Output "Passed $passed navigation checks."
