#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

// The original NGUI hierarchy, materials and animation clocks remain authoritative.
// Project a subset of their existing quads into the lower display's coordinate space.
[DefaultExecutionOrder(-300)]
public sealed partial class ThorHand : MonoBehaviour
{
    const int W = 1240, H = 1080;
    enum Group
    {
        Top,
        Options,
        Extra,
        Deck,
        Store,
        Chest,
        Battle,
        Tray,
        Quest,
        Bar,
        Detail,
        Modal,
        Ring,
        Pointer,
        Ability,
        Creature,
        ObsoleteHint,
        MapBar,
        Room,
        Node,
        Exchange,
        InventorySpace,
        ChestWindow,
        Reward,
        KeyChoice,
        Landscape,
        TurnOrder,
        Effect,
        Activate,
        Floop,
        LootAction,
        Collection,
        CollectionEdit,
        CollectionSort,
        CollectionModal,
        ExtrasPage,
        ExtrasPopup,
        ExtrasConfirm,
        ExtrasAlert,
        OptionsPage,
        OptionsPopup,
        Title,
        ResultLoot,
        ResultMap,
        ResultDeck,
        ResultLose,
        ResultQuit,
        ResultGems,
        ResultLevel,
        ResultChests,
        ResultTip,
        ResultTap
    }

    struct Item
    {
        public UIWidget widget;
        public Group group;
        public Camera camera;
        public int order;
        public float distance;
        public int ordinal;
        public int slot, layer;
        public Vector2 origin;
    }

    struct Key
    {
        public Collider col;
        public Vector2 top, bottom;
        public Group group;
        public int order, lane;
    }

    readonly List<Key> keys = new List<Key>();
    readonly List<Item> draws = new List<Item>();
    readonly Dictionary<Transform, Group> hierarchy = new Dictionary<Transform, Group>();
    readonly Dictionary<int, Camera> cameras = new Dictionary<int, Camera>();
    // These properties depend on the original widget hierarchy, not the tween clock.
    // Resolve once when the widget is routed and keep poses and visibility live.
    struct Route
    {
        public Group group;
        public int layer;
        public bool hidden;
        public Route(UIWidget w, Group g)
        {
            var t = w.transform;
            group = g;
            hidden = g == Group.ObsoleteHint || (g == Group.Bar && !FooterAction(t)) || (g == Group.Quest && ThorQuestLayout.Hidden(t));
            if (g == Group.Tray)
                layer = HandLayer(w);
            else if (g == Group.OptionsPage || g == Group.OptionsPopup)
                layer = OptionsLayer(t);
            else if (ExtrasOrder(g) > 0)
                layer = ExtrasLayer(t);
            // The Sell sprite is fractionally behind the inventory frame in
            // the source scene. Give all actions the same foreground layer.
            else if (g == Group.Modal && (Ancestor(t, "E_3_TooManyCards") || Ancestor(t, "J_TooManyCards")) &&
                (Ancestor(t, "Button_Fuse") || Ancestor(t, "Button_Sell") || Ancestor(t, "Button_Cancel")))
                layer = 1;
            else if (g == Group.InventorySpace && t.parent && t.parent.name == "PopupMessage")
                layer = 2;
            else if (g == Group.Landscape && w.name == "PlaceLabel_Sprite")
                layer = 1;
            else if (g == Group.Quest)
                layer = ThorQuestLayout.DrawLayer(t);
            else
                layer = g == Group.Pointer ? 1 : 0;
        }
    }

    readonly Dictionary<UIWidget, Route> routed = new Dictionary<UIWidget, Route>();
    readonly List<UIWidget> stale = new List<UIWidget>();
    readonly BetterList<Vector3> verts = new BetterList<Vector3>();
    readonly BetterList<Vector2> uvs = new BetterList<Vector2>();
    readonly BetterList<Color32> colors = new BetterList<Color32>();
    readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
    AndroidJavaClass bridge;
    AndroidJavaObject activity;
    IntPtr frameMethod, pollMethod, generationMethod;
    static readonly jvalue[] NoArguments = new jvalue[0];
    int ReadBridge(IntPtr method) => AndroidJNI.CallStaticIntMethod(bridge.GetRawClass(), method, NoArguments);
    readonly jvalue[] args = new jvalue[3];
    Texture2D pixels;
    RenderTexture canvas;
    bool live, paused, playingWheel, diagnosed;
    int focus, target = -1;
    readonly ThorNavigation navigation = new ThorNavigation();
    int navigationOrder = -1;
    bool requestHandFocus;
    float connectAt, scanAt, showFocus, lockUntil;
    int activeSceneHandle = int.MinValue;
#if THOR_DEVICE_QA
    string scene = "";
    bool wheelWasReady;
#endif
    CWTBDragToMove selected;
    CWPlayerHandsController hand;
    int topOrder;
    bool tileVisible, abilityVisible, activationVisible;
    UIButtonColor hover;
    UILabel placeHint;
    string originalHint;
    Vector2 pressed;
    int touchKey = -1;
    int pressedLane = -1;
    Collider captured;
    CardItem capturedCard, selectedCard;
    UISlider heldSlider;
    int downOrder;
    bool touchActive;
    float buttonDown;
    int queuedLane = -1;
    int fingerId = -1;
    Vector2 began;
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Install()
    {
        if (!ThorProfile.LocalPlay || FindObjectOfType<ThorHand>() != null)
            return;
        var obj = new GameObject("Thor display");
        DontDestroyOnLoad(obj);
        obj.AddComponent<ThorHand>();
    }

    void Start()
    {
        try
        {
            Open();
        }
        catch (Exception e)
        {
            UnityEngine.Debug.LogWarning(e.Message);
            enabled = false;
        }
    }

    void Open()
    {
        using (var p = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
            activity = p.GetStatic<AndroidJavaObject>("currentActivity");
        bridge = new AndroidJavaClass("io.notmurkk.dual.HandPanel");
        frameMethod = AndroidJNI.GetStaticMethodID(bridge.GetRawClass(), "frame", "(Ljava/nio/ByteBuffer;II)V");
        pollMethod = AndroidJNI.GetStaticMethodID(bridge.GetRawClass(), "poll", "()I");
        generationMethod = AndroidJNI.GetStaticMethodID(bridge.GetRawClass(), "generation", "()I");
        args[1].i = W;
        args[2].i = H;
        canvas = new RenderTexture(W, H, 0, RenderTextureFormat.ARGB32);
        pixels = new Texture2D(W, H, TextureFormat.RGBA32, false);
        foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
            if (t.name == "DarkForest_Table" || t.name == "LandscapeAtlas")
                textures[t.name] = t;
        StartCoroutine(Present());
    }

    void Mark(UIWidget w)
    {
        if (w && w.isActiveAndEnabled && w.panel && w.material)
            w.panel.MarkMaterialAsChanged(w.material, false);
    }

    void Restore()
    {
        RememberFocus();
        CancelPaging();
        lifted = null;
        syntheticUntil = 0;
        queuedLane = fingerId = -1;
        if (hover)
        {
            hover.OnHover(false);
            hover = null;
        }

        if (placeHint)
            placeHint.text = originalHint;
        placeHint = null;
        UIPanel.OnSecondaryDisplay = null;
        UICamera.MovedToSecondary = null;
        UICamera.IndependentSecondaryHit = null;
        RestoreRoomDecorations();
        RestoreGiftFooter();
        RestoreTradePreview();
        RestoreCollectionViewport();
        ResetLandscape();
        ReleaseCapture();
        foreach (var kv in routed)
            Mark(kv.Key);
        routed.Clear();
        draws.Clear();
        keys.Clear();
        ResetFrame();
        live = false;
        connectAt = 0;
        Cancel();
        navigation.Reset();
        navigationOrder = -1;
        requestHandFocus = false;
        touchKey = -1;
        playingWheel = false;
        topOrder = 0;
        tileVisible = false;
    }

    void OnApplicationPause(bool value)
    {
        paused = value;
        if (value)
        {
            Restore();
            if (bridge != null)
                bridge.CallStatic("close", activity);
        }
    }

    void OnDisable()
    {
        Restore();
        if (bridge != null)
        {
            try
            {
                bridge.CallStatic("close", activity);
            }
            catch (Exception)
            {
            }

            bridge.Dispose();
            bridge = null;
        }

        activity?.Dispose();
        if (canvas)
        {
            canvas.Release();
            Destroy(canvas);
        }

        if (pixels)
            Destroy(pixels);
        if (vacant)
            Destroy(vacant);
        if (shade)
            Destroy(shade);
        if (halo)
            Destroy(halo);
        if (buttonRing)
            Destroy(buttonRing);
    }

    void Fault(Exception e)
    {
        if (!diagnosed)
            UnityEngine.Debug.LogWarning("Thor routing: " + e);
        diagnosed = true;
        Restore();
        connectAt = Time.unscaledTime + 1;
    }

    // Drain one bounded batch per frame. A press belongs to the active mode
    // even when that mode ends during the batch.
    const int InputBatch = 8;
    bool ConsumePresses(int ev, bool button)
    {
        for (int i = 1; ev > 0; i++)
        {
            if ((ev >> 24) == 1)
                button = true;
            if (i == InputBatch)
                break;
            ev = ReadBridge(pollMethod);
        }

        return button;
    }

    void Update()
    {
        if (paused || bridge == null)
            return;
        try
        {
            float now = Time.unscaledTime;
            if (now > connectAt)
            {
                bridge.CallStatic("render", activity);
                connectAt = now + 1;
            }

            int ev = ReadBridge(pollMethod);
            if (ev < 0)
            {
                if (live)
                    Restore();
                return;
            }

            int generation = ReadBridge(generationMethod);
            var current = SceneManager.GetActiveScene();
            bool newScene = activeSceneHandle != current.handle;
            if (surfaceVersion != generation || newScene)
            {
                if (hover)
                {
                    hover.OnHover(false);
                    hover = null;
                }

                if (newScene)
                {
                    overlayCard = null;
                    menuEntry = null;
                    ForgetFocus();
                }
                else RememberFocus();
                CancelPaging();
                Cancel();
                lifted = null;
                syntheticUntil = 0;
                ResetFrame();
                ResetLandscape();
                ReleaseCapture();
                keys.Clear();
                activeSceneHandle = current.handle;
                surfaceVersion = generation;
                focus = 0;
                navigation.Reset();
                navigationOrder = -1;
                requestHandFocus = false;
#if THOR_DEVICE_QA
                scene = current.name;
#endif
            }

            if (!live)
            {
                live = true;
                UIPanel.OnSecondaryDisplay = Moved;
                UICamera.MovedToSecondary = MovedTarget;
                UICamera.IndependentSecondaryHit = IndependentTarget;
                scanAt = 0;
            }

            hand = CWPlayerHandsController.GetInstance();
#if THOR_DEVICE_QA
            QAController();
            double started = Stamp;
#endif
            SyncRoomDecorations();
            RouteIfChanged(now);
            MenuAssets(now);
            SyncTradePreview();
#if THOR_DEVICE_QA
            resolveMs += Stamp - started;
#endif
            var ring = CWBattleSequenceController.GetInstance();
            bool a = Input.GetKeyDown(KeyCode.JoystickButton0);
            bool panelTouch = ev > 0;
            bool topTouch = RealTopTouch(now);
            if (panelTouch || topTouch || touchActive)
            {
                menuEntry = null;
                overlayCard = null;
                PadMode(false);
                a = false;
            }
            else if (a || Input.GetKeyDown(KeyCode.JoystickButton1) || Input.GetKeyDown(KeyCode.JoystickButton2) ||
                Input.GetKeyDown(KeyCode.JoystickButton3) || Input.GetKeyDown(KeyCode.JoystickButton4) ||
                Input.GetKeyDown(KeyCode.JoystickButton5) || Input.GetKeyDown(KeyCode.JoystickButton7))
                PadMode(true);
            if (navigationOrder != topOrder || a || ev > 0 || Input.GetKeyDown(KeyCode.JoystickButton1) || Input.GetKeyDown(KeyCode.JoystickButton2))
            {
                navigationOrder = topOrder;
                navigation.AfterAction();
            }

            if (RewardInput(now, ev, a))
                return;
            if (TutorialInput(now, ev, a))
                return;
            bool timing = ring && ring.animateFlag;
#if THOR_DEVICE_QA
            if (timing && !wheelWasReady)
                UnityEngine.Debug.Log("ThorWheel ready " + BattlePhaseManager.GetInstance().Phase);
            wheelWasReady = timing;
#endif
            if (timing || playingWheel)
            {
                if (selected)
                    Cancel();
                bool press = ConsumePresses(ev, a);
                if (timing && press && !ring.ThorTimingInput)
                {
                    ring.ThorTimingInput = true;
                    bridge.CallStatic("confirm", activity);
#if THOR_DEVICE_QA
                    UnityEngine.Debug.Log("ThorTiming " + (a ? "A" : "touch") + " " + BattlePhaseManager.GetInstance().Phase);
#endif
                }

                ReleaseCapture();
                return;
            }

            bool turnOrder = TurnOrderInput(now, ev, a);
            if (turnOrder || LandscapeInput(now, ev, a))
            {
                for (int i = 1; i < InputBatch && ev > 0; i++)
                {
                    ev = ReadBridge(pollMethod);
                    if (ev <= 0)
                        break;
                    if (turnOrder)
                        TurnOrderInput(now, ev, false);
                    else
                        LandscapeInput(now, ev, false);
                }

                return;
            }

            if (ResultPress(now, ev, a))
                return;
            if (ExtrasTapActive || DungeonScreenController.ThorRewardActive)
            {
                ReleaseCapture();
                if (ConsumePresses(ev, a) && now >= lockUntil)
                {
                    SendUpper(new Vector2(960, 540));
                    lockUntil = now + .32f;
                }

                return;
            }

            if (selected && !SameSelection())
                Cancel();
            if (touchActive && now - buttonDown > 5f)
                ReleaseCapture();
            if (now >= scanAt && !touchActive)
            {
                Scan();
                scanAt = now + .18f;
            }

            MapTick(now);
            for (int j = 0; j < InputBatch && ev > 0; j++)
            {
                Touch((ev >> 24) - 1, new Vector2((ev >> 12) & 4095, ev & 4095));
                if (j + 1 < InputBatch)
                    ev = ReadBridge(pollMethod);
            }

            if (!touchActive && !panelTouch && !UICamera.inputHasFocus && !UICamera.InputLocked)
            {
                if (topTouch) UpperDrop();
                else if (Input.touchCount == 0) Controller(now, a);
            }
#if THOR_DEVICE_QA
            QAUpdate(now);
#endif
        }
        catch (Exception e)
        {
            Fault(e);
        }
    }
}

#endif
internal static class ThorProfile
{
    internal static bool LocalPlay => ThorRuntime.LocalPlay;
}
