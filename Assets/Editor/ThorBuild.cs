using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using JsonFx.Json;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

// Invoked only by explicit batch or menu builds, never on editor startup.
public static class ThorBuild
{
    [MenuItem("Tools/Thor/Validate card bindings")]
    public static void ValidateCards()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new BuildFailedException("Exit play mode before validating cards.");
        // The play predicates read the global decks. Use an empty match and restore editor state.
        var field = typeof(GameState).GetField("instance", BindingFlags.NonPublic | BindingFlags.Static);
        var saved = field.GetValue(null);
        var manager = QuestConditionManager.Instance;
        var stats = manager.currentStats;
        try
        {
            field.SetValue(null, new GameState());
            manager.currentStats = new QuestStats();
            var deck = new Deck();
            GameState.Instance.SetDecks(deck, new Deck());
            GameState.Instance.SetMagicPoints(PlayerType.User, 10);
            ValidateTables(deck);
        }
        finally
        {
            field.SetValue(null, saved);
            manager.currentStats = stats;
        }
    }

    private static void ValidateTables(Deck deck)
    {
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var scripts = new HashSet<Type>();
        var problems = new List<string>();
        var flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.FlattenHierarchy;
        foreach (string category in new [] {"Creatures", "Buildings", "Spells"})
        {
            string file = Path.Combine(Application.streamingAssetsPath, "Blueprints", "db_" + category + ".json");
            var rows = JsonReader.Deserialize<Dictionary<string, object>[]>(File.ReadAllText(file));
            foreach (var row in rows)
            {
                string id = (string)row["ID"];
                string binding = (string)row["ScriptName"];
                if (!ids.Add(id)) problems.Add("Duplicate card: " + id);
                try
                {
                    var type = typeof(CardScript).Assembly.GetType(binding, true);
                    CardForm card = category == "Creatures" ? (CardForm)new CreatureCard() :
                        category == "Spells" ? (CardForm)new SpellCard() : new BuildingCard();
                    card.ID = id;
                    card.ScriptName = binding;
                    card.Cost = int.Parse((string)row["Cost"]);
                    card.Faction = (Faction)Enum.Parse(typeof(Faction),(string)row["Faction"],true);
                    card.Rarity = int.Parse((string)row["Rarity"]);
                    if (card.InstanceScript()?.GetType() != type)
                        throw new InvalidOperationException("Runtime resolved the wrong card script");
                    var can = type.GetMethod("CanPlay",flags);
                    var cost = type.GetMethod("DetermineCost",flags);
                    if (can == null || can.ReturnType != typeof(bool) ||
                        !can.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(PlayerType),typeof(int),typeof(CardForm)}) ||
                        cost == null || cost.ReturnType != typeof(int) ||
                        !cost.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(PlayerType),typeof(CardForm)}))
                        throw new InvalidOperationException("Incompatible play or cost method");
                    if (card.DetermineCost(PlayerType.User) < 0)
                        throw new InvalidOperationException("Negative play cost");
                    for (int lane=0; lane<4; ++lane) card.CanPlay(PlayerType.User,lane);
                    scripts.Add(type);
                }
                catch (Exception e) { problems.Add(id+" ("+binding+"): "+e.GetBaseException().Message); }
            }
        }
        var leaders = new HashSet<string>(StringComparer.Ordinal);
        var abilities = new HashSet<Type>();
        var path = Path.Combine(Application.streamingAssetsPath,"Blueprints","db_Leaders.json");
        foreach (var row in JsonReader.Deserialize<Dictionary<string, object>[]>(File.ReadAllText(path)))
        {
            string id = (string)row["ID"];
            string binding = (string)row["ScriptName"];
            if (!leaders.Add(id)) problems.Add("Duplicate leader: " + id);
            try
            {
                var type = typeof(LeaderScript).Assembly.GetType(binding, true);
                var form = new LeaderForm { ID = id, ScriptName = binding };
                Faction faction;
                LandscapeType land;
                CardType kind;
                if (Enum.TryParse((string)row["forFaction"],true,out faction)) form.forFaction = faction;
                if (Enum.TryParse((string)row["forLandscape"],true,out land)) form.forLandscape = land;
                if (Enum.TryParse((string)row["forCardType"],true,out kind)) form.forCardType = kind;
                var leader = new LeaderItem(form);
                deck.Leader = leader;
                if (leader.InstanceScript()?.GetType() != type || !typeof(LeaderScript).IsAssignableFrom(type))
                    throw new InvalidOperationException("Runtime resolved the wrong leader ability");
                leader.CanPlay(PlayerType.User);
                abilities.Add(type);
            }
            catch (Exception e) { problems.Add(id+" ("+binding+"): "+e.GetBaseException().Message); }
        }
        if (problems.Count != 0) throw new BuildFailedException(string.Join("\n",problems));
        if (ids.Count == 0 || leaders.Count == 0) throw new BuildFailedException("Empty card or leader table");
        UnityEngine.Debug.Log("THOR_CARD_CHECK: "+ids.Count+" cards, "+scripts.Count+" distinct scripts, "+
            leaders.Count+" leaders, "+abilities.Count+" distinct abilities");
    }

    [MenuItem("Tools/Thor/Build Android ARM64")]
    public static void Build() => BuildPackage(false);

    // A completely separate install, with no access to the shipping save.
    [MenuItem("Tools/Thor/Build isolated device test")]
    public static void BuildQA() => BuildPackage(true);

    // Explicit, isolated device harness. Never part of a player or standard test build.
    public static void BuildWalletTest() => BuildPackage(true,true);

    public static void BuildCollectionTest() => BuildPackage(true, testCollection: true);

    // Launch under a third package to exercise original first-run tutorial gates.
    public static void BuildTutorialTest() => BuildPackage(true, tutorial: true);

    private static void BuildPackage(bool qa, bool testCoins=false, bool testCollection=false, bool tutorial=false)
    {
        ValidateCards();
        ThorCardTests.Validate();
        ThorLayoutTests.Validate();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch to the Android target first.");
        var target = BuildTargetGroup.Android;
        var id = PlayerSettings.GetApplicationIdentifier(target);
        var existing = PlayerSettings.GetPreloadedAssets();
        var title = PlayerSettings.productName;
        var backend = PlayerSettings.GetScriptingBackend(target);
        var arch = PlayerSettings.Android.targetArchitectures;
        var sdk = PlayerSettings.Android.targetSdkVersion;
        var min = PlayerSettings.Android.minSdkVersion;
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        string dest = Environment.GetEnvironmentVariable("THOR_APK");
        if (string.IsNullOrWhiteSpace(dest)) dest = Path.GetFullPath(qa ? "Build/Thor-QA.apk" : "Build/CardWars-Thor.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.SetApplicationIdentifier(target, !qa ? ThorRuntime.GameId :
                tutorial ? ThorRuntime.TutorialId : ThorRuntime.TestId);
            PlayerSettings.productName = !qa ? "Card Wars Thor" : tutorial ? "Thor Tutorial QA" : "Thor QA";
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            // Keep the original table and landscape sheets available in every scene.
            var art = new[] {"DarkForest_Table","LandscapeAtlas"}
                .Select(n=>AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Texture2D/"+n+".png")).ToArray();
            if (art.Any(t=>t==null)) throw new BuildFailedException("Missing table or landscape atlas");
            PlayerSettings.SetPreloadedAssets(existing.Concat(art).Distinct().ToArray());
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                locationPathName = dest, target = BuildTarget.Android,
                // Force a fresh player data pass when changing the scene processor.
                options = Environment.GetEnvironmentVariable("THOR_REBUILD_PLAYER_DATA") == "1"
                    ? BuildOptions.CleanBuildCache : BuildOptions.None,
                extraScriptingDefines = !qa ? Array.Empty<string>() :
                    tutorial ? new [] { "THOR_DEVICE_QA", "THOR_QA_TUTORIAL" } :
                    testCollection ? new [] { "THOR_DEVICE_QA", "THOR_QA_COLLECTION" } :
                    testCoins ? new [] { "THOR_DEVICE_QA", "THOR_QA_TEST_WALLET" } : new [] { "THOR_DEVICE_QA" }
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Android build: "+report.summary.result);
            UnityEngine.Debug.Log("THOR_APK_READY: " + dest);
        }
        finally
        {
            PlayerSettings.SetPreloadedAssets(existing);
            PlayerSettings.SetApplicationIdentifier(target,id);
            PlayerSettings.productName = title;
            PlayerSettings.SetScriptingBackend(target,backend);
            PlayerSettings.Android.targetArchitectures = arch;
            PlayerSettings.Android.minSdkVersion = min;
            PlayerSettings.Android.targetSdkVersion = sdk;
            EditorUserBuildSettings.buildAppBundle = bundle;
        }
    }
}
