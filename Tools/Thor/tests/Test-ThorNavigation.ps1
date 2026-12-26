$ErrorActionPreference = 'Stop'
$helper = Join-Path -Path $PSScriptRoot -ChildPath '../../../Assets/Scripts/Assembly-CSharp/ThorNavigation.cs'
$source = Get-Content -LiteralPath $helper -Raw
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

    public static int Run()
    {
        passed = 0;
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
        return passed;
    }
}
'@
Add-Type -TypeDefinition ($source + [Environment]::NewLine + $tests) -Language CSharp
$passed = [ThorNavigationChecks]::Run()
Write-Output "Passed $passed navigation checks."
