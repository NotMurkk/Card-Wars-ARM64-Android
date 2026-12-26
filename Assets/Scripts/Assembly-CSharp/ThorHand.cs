#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Globalization;
using System.Text;
using UnityEngine;

// Own the lower display across scene changes. Unity stays the sole authority for game input.
public sealed class ThorHand : MonoBehaviour
{
    private AndroidJavaClass bridge;
    private AndroidJavaObject activity;
    private float next, refresh;
    private bool paused, warned;
    private string prior;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Install()
    {
        if (FindObjectOfType<ThorHand>() != null) return;
        var owner = new GameObject("Thor display");
        DontDestroyOnLoad(owner);
        owner.AddComponent<ThorHand>();
    }

    private void OnEnable()
    {
        try
        {
            using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                activity = player.GetStatic<AndroidJavaObject>("currentActivity");
            bridge = new AndroidJavaClass("io.notmurkk.dual.HandPanel");
        }
        catch (Exception e) { Debug.LogWarning("Thor panel unavailable: " + e.Message); enabled=false; }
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

    private static string Hand()
    {
        var view = CWPlayerHandsController.GetInstance();
        if (view == null || !view.isActiveAndEnabled || view.playerHands == null) return "";
        var game = GameState.Instance;
        var cards = game.GetHand(PlayerType.User);
        if (cards == null) return "";
        var buffer = new StringBuilder();
        buffer.Append(game.GetMagicPoints(PlayerType.User));
        for (int i=0; i<cards.Count && i<view.playerHands.Length; ++i)
        {
            var card = cards[i];
            var obj = view.playerHands[i];
            if (card==null || card.Form==null || obj==null || !obj.activeInHierarchy) continue;
            var cam = NGUITools.FindCameraForLayer(obj.layer);
            var hit = obj.GetComponent<Collider>();
            if (cam == null || hit == null || !hit.enabled) continue;
            var point = cam.WorldToScreenPoint(hit.bounds.center);
            if (point.z<=0 || point.x<0 || point.x>=Screen.width || point.y<0 || point.y>=Screen.height) continue;
            var form = card.Form;
            buffer.Append('\u001e').Append(Clean(form.Name)).Append('\u001f')
                .Append(form.DetermineCost(PlayerType.User)).Append('\u001f')
                .Append(form.Type).Append("   ·   ").Append(form.Faction);
            if (form.Type==CardType.Creature)
                buffer.Append("   ·   ATK ").Append(card.ATK).Append("   DEF ").Append(card.DEF);
            buffer.Append('\u001f').Append(Clean(form.RawDescription == null ? "" : card.Description))
                .Append('\u001f').Append((point.x / Screen.width).ToString("F4",CultureInfo.InvariantCulture))
                .Append('\u001f').Append((1f - point.y / Screen.height).ToString("F4",CultureInfo.InvariantCulture));
        }
        return buffer.ToString();
    }

    private void Update()
    {
        if (paused || bridge==null || activity==null) return;
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");
        int b = (Input.GetKeyDown(KeyCode.JoystickButton0) ? 1 : 0)
              | (Input.GetKeyUp(KeyCode.JoystickButton0) ? 2 : 0)
              | (Input.GetKeyDown(KeyCode.JoystickButton1) ? 4 : 0)
              | (Input.GetKeyDown(KeyCode.JoystickButton4) ? 8 : 0)
              | (Input.GetKeyDown(KeyCode.JoystickButton5) ? 16 : 0);
        if (x*x+y*y<0.04f) x=y=0;
        if (x==0 && y==0 && b==0) return;
        float step=Mathf.Min(0.05f,Time.unscaledDeltaTime)*0.75f;
        try { bridge.CallStatic("pad",activity,x*Mathf.Abs(x)*step,-y*Mathf.Abs(y)*step*1.77f,b); }
        catch (Exception e) { Debug.LogWarning(e.Message); enabled=false; }
    }

    private void LateUpdate()
    {
        float now = Time.unscaledTime;
        if (paused || bridge==null || activity==null || now<next) return;
        next=now+0.15f;
        string data="";
        try { data=Hand(); }
        catch (Exception ex) {
            if (!warned) Debug.LogWarning("Hand not yet ready: "+ex.Message);
            warned=true;
        }
        if (prior==data && now<refresh) return;
        try {
            bridge.CallStatic("render", activity, data);
            prior=data;
            refresh=now+1;
        }
        catch (Exception ex) { Debug.LogWarning("Panel disabled: "+ex.Message); enabled=false; }
    }
}
#endif
