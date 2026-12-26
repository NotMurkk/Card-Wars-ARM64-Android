using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

// Operate exclusively on the scene copy supplied to a Thor Android player build.
public sealed class ThorBattleSceneProcessor : IPreprocessBuildWithReport, IProcessSceneWithReport, IPostprocessBuildWithReport
{
    const string BattleScene = "Assets/Scene/_hirez/Scenes/BattleScene.unity";
    // A missing script appears as null in Unity and its fields are inaccessible.
    // This normalized source revision was checked for absent fields and incoming
    // links by test_battle_scene_processor.py. Re-audit before changing the pin.
    const string AuditedScene = "928aafae0831b829a0872803ceff34f27eb37026803d3c87d8eb6077d7a47cb8";
    static readonly Type[] Star = { typeof(Transform), typeof(UISlicedSprite), null, typeof(TweenAlpha) };
    static readonly Type[] Back = {
        typeof(Transform), typeof(BoxCollider), typeof(ButtonReactionScript), null,
        typeof(UIButtonSound), typeof(CWiTweenCamTrigger), typeof(UIButtonTween),
        typeof(UIButtonTween), typeof(UIButtonMessage), typeof(UIButtonTween)
    };

    public int callbackOrder => 0;
    static int processedScenes;
    static bool sawBattle;

    static bool IsThorBuild(BuildReport report)
    {
        if (report == null || report.summary.platform != BuildTarget.Android) return false;
        string package = PlayerSettings.GetApplicationIdentifier(BuildTargetGroup.Android);
        return package == ThorRuntime.GameId || package == ThorRuntime.TestId || package == ThorRuntime.TutorialId;
    }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (!IsThorBuild(report)) return;
        processedScenes = 0;
        sawBattle = false;
        bool clean = (report.summary.options & BuildOptions.CleanBuildCache) != 0;
        UnityEngine.Debug.Log($"THOR_BATTLE_SCENE registered, clean player data requested={clean}");
    }

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        if (!IsThorBuild(report)) return;
        processedScenes++;
        if (scene.path != BattleScene) return;
        sawBattle = true;

        // Checking the source as well as the running component types protects
        // a later revision with serialized fields or references on a null slot.
        string source = File.ReadAllText(BattleScene).Replace("\r\n", "\n");
        using (var sha = SHA256.Create())
        {
            var digest = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(source))).Replace("-", "");
            if (!string.Equals(digest, AuditedScene, StringComparison.OrdinalIgnoreCase))
            {
                UnityEngine.Debug.LogWarning("THOR_BATTLE_SCENE source changed. Leaving all components intact pending a fresh audit.");
                return;
            }
        }

        var panel = Array.Find(scene.GetRootGameObjects(), root => root.name == "Battle UI Panel");
        if (!panel)
        {
            UnityEngine.Debug.LogWarning("THOR_BATTLE_SCENE original panel missing. No components changed.");
            return;
        }
        int removed = StripEmptySlot(panel.transform.Find("_E_Back/BackButton"), Back);
        for (int pack = 2; pack <= 6; ++pack)
        for (int star = 3; star <= 6; ++star)
            removed += StripEmptySlot(panel.transform.Find($"P/R_MarketGems/Gems_{pack}/Stars/Star_{star}"), Star);
        UnityEngine.Debug.Log($"THOR_BATTLE_SCENE: {removed} empty component slots removed from the build copy (21 audited)");
    }

    static int StripEmptySlot(Transform t, Type[] expected)
    {
        if (!t || EditorUtility.IsPersistent(t.gameObject) ||
            GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) != 1) return 0;
        var parts = t.GetComponents<Component>();
        if (parts.Length != expected.Length) return 0;
        for (int i = 0; i < parts.Length; i++)
        {
            Type type = parts[i] == null ? null : parts[i].GetType();
            if (type != expected[i]) return 0;
        }
        return GameObjectUtility.RemoveMonoBehavioursWithMissingScript(t.gameObject);
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        if (!IsThorBuild(report) || sawBattle) return;
        UnityEngine.Debug.Log($"THOR_BATTLE_SCENE BattleScene was not processed ({processedScenes} scene callbacks). " +
                  "Use BuildOptions.CleanBuildCache after changing the processor to regenerate cached player data.");
    }
}
