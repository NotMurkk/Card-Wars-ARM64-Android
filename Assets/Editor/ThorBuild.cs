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
                    if (type.IsAbstract || !typeof(CardScript).IsAssignableFrom(type) ||
                        !(Activator.CreateInstance(type) is CardScript))
                        throw new InvalidOperationException("Not a concrete card script");
                    var can = type.GetMethod("CanPlay",flags);
                    var cost = type.GetMethod("DetermineCost",flags);
                    if (can == null || can.ReturnType != typeof(bool) ||
                        !can.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(PlayerType),typeof(int),typeof(CardForm)}) ||
                        cost == null || cost.ReturnType != typeof(int) ||
                        !cost.GetParameters().Select(p=>p.ParameterType).SequenceEqual(new[]{typeof(PlayerType),typeof(CardForm)}))
                        throw new InvalidOperationException("Incompatible play or cost method");
                    scripts.Add(type);
                }
                catch (Exception e) { problems.Add(id+" ("+binding+"): "+e.GetBaseException().Message); }
            }
        }
        if (problems.Count != 0) throw new BuildFailedException(string.Join("\n",problems));
        if (ids.Count == 0) throw new BuildFailedException("No cards");
        Debug.Log("THOR_CARD_CHECK: "+ids.Count+" cards, "+scripts.Count+" distinct scripts");
    }

    [MenuItem("Tools/Thor/Build Android ARM64")]
    public static void Build()
    {
        ValidateCards();
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch to the Android target first.");
        var target = BuildTargetGroup.Android;
        var id = PlayerSettings.GetApplicationIdentifier(target);
        var title = PlayerSettings.productName;
        var backend = PlayerSettings.GetScriptingBackend(target);
        var arch = PlayerSettings.Android.targetArchitectures;
        var sdk = PlayerSettings.Android.targetSdkVersion;
        var min = PlayerSettings.Android.minSdkVersion;
        bool bundle = EditorUserBuildSettings.buildAppBundle;
        string dest = Environment.GetEnvironmentVariable("THOR_APK");
        if (string.IsNullOrWhiteSpace(dest)) dest = Path.GetFullPath("Build/CardWars-Thor.apk");
        Directory.CreateDirectory(Path.GetDirectoryName(dest));
        try
        {
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.SetApplicationIdentifier(target, "io.notmurkk.cardwars.thor");
            PlayerSettings.productName = "Card Wars Thor";
            PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)26;
            PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = EditorBuildSettings.scenes.Where(s=>s.enabled).Select(s=>s.path).ToArray(),
                locationPathName = dest, target = BuildTarget.Android, options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new BuildFailedException("Android build: "+report.summary.result);
            Debug.Log("THOR_APK_READY: " + dest);
        }
        finally
        {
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
