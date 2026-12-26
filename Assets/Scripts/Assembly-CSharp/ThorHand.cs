#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Text;
using UnityEngine;

// The board owns all game actions. The second display only inspects the user's hand.
public sealed class ThorHand : MonoBehaviour
{
    private AndroidJavaClass bridge;
    private AndroidJavaObject activity;
    private float next;
    private bool paused;
    private string prior;
    private float refresh;

    private void OnEnable()
    {
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge = new AndroidJavaClass("io.notmurkk.dual.HandPanel");
            next = refresh = 0;
            prior = null;
        }
        catch (Exception e) { DisablePanel(e); }
    }

    private void DisablePanel(Exception e)
    {
        Debug.LogWarning("Hand panel unavailable: " + e.Message);
        enabled = false;
    }

    private void OnApplicationPause(bool value)
    {
        paused = value;
        if (paused) Close();
        else { prior = null; next = refresh = 0; }
    }

    private void Close()
    {
        if (bridge == null || activity == null) return;
        try { bridge.CallStatic("close", activity); }
        catch (Exception e) { Debug.LogWarning(e.Message); }
    }

    private void OnDisable()
    {
        Close();
        if (bridge != null) bridge.Dispose();
        if (activity != null) activity.Dispose();
        bridge = null;
        activity = null;
    }

    private static string Clean(string s)
    {
        return (s ?? "").Replace('\u001e', ' ').Replace('\u001f', ' ');
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (paused || bridge == null || activity == null || now < next) return;
        next = now + 0.25f;
        try
        {
            var game = GameState.Instance;
            var cards = game.GetHand(PlayerType.User);
            if (cards == null) return;
            var buffer = new StringBuilder();
            buffer.Append(game.GetMagicPoints(PlayerType.User));
            foreach (var card in cards)
            {
                if (card == null || card.Form == null) continue;
                var form = card.Form;
                buffer.Append('\u001e').Append(Clean(form.Name)).Append('\u001f')
                    .Append(form.DetermineCost(PlayerType.User)).Append('\u001f')
                    .Append(form.Type).Append("   ·   ").Append(form.Faction);
                if (card.ATK != 0 || card.DEF != 0)
                    buffer.Append("   ·   ATK ").Append(card.ATK).Append("   DEF ").Append(card.DEF);
                buffer.Append('\u001f').Append(Clean(form.RawDescription == null ? "" : card.Description));
            }
            string data = buffer.ToString();
            if (prior == data && now < refresh) return;
            bridge.CallStatic("render", activity, data);
            prior = data;
            refresh = now + 2f;
        }
        catch (Exception e) { DisablePanel(e); }
    }
}
#endif
