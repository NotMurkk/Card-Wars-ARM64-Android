using UnityEngine;

// Shared with the Android plugins in the first-pass assembly.
public static class ThorRuntime
{
    public const string GameId = "io.notmurkk.cardwars.thor";
    public const string TutorialId = "io.notmurkk.cardwars.thor.qa.tutorial";
#if THOR_DEVICE_QA && THOR_QA_TUTORIAL
    public const string TestId = TutorialId;
#else
    public const string TestId = "io.notmurkk.cardwars.thor.qa";
#endif
    public static bool LocalPlay
    {
        get
        {
#if THOR_DEVICE_QA
            return Application.identifier == TestId;
#else
            return Application.identifier == GameId;
#endif
        }
    }
}
