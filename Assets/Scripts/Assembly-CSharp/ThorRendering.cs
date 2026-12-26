#if UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

// Lay out the hand and render the lower display from the current Unity scene.
public sealed partial class ThorHand
{
    static readonly Comparison<Item> itemSort = CompareItems;
    static int CompareItems(Item a, Item b)
    {
        int d = a.order.CompareTo(b.order);
        if (d == 0)
            d = a.layer.CompareTo(b.layer);
        if (d == 0)
            d = a.camera.depth.CompareTo(b.camera.depth);
        if (d == 0)
            d = (a.slot >= 0 ? 1 : 0).CompareTo(b.slot >= 0 ? 1 : 0);
        if (d == 0)
            d = (a.widget is UILabel ? 1 : 0).CompareTo(b.widget is UILabel ? 1 : 0);
        if (d == 0)
            d = b.distance.CompareTo(a.distance);
        if (d == 0)
            d = a.widget.depth.CompareTo(b.widget.depth);
        if (d == 0)
            d = a.ordinal.CompareTo(b.ordinal);
        return d;
    }

    const int Capacity = ThorHandLayout.Limit;
    readonly Transform[] roots = new Transform[Capacity];
    readonly Vector2[] centers = new Vector2[Capacity];
    readonly float[] scales = new float[Capacity];
    readonly Rect[] handBoxes = new Rect[Capacity];
    int HandSlot(Transform t)
    {
        if (!hand)
            return -1;
        for (int i = 0; i < roots.Length; i++)
            if (roots[i] && (t == roots[i] || t.IsChildOf(roots[i])))
                return i;
        return -1;
    }

    void LayoutHand()
    {
        reader = -1;
        handCount = 0;
        for (int i = 0; i < roots.Length; i++)
        {
            roots[i] = null;
            handBoxes[i] = Rect.zero;
            if (!hand || hand.playerHands == null || i >= hand.playerHands.Length)
                continue;
            var o = hand.playerHands[i];
            if (!o || !o.activeInHierarchy)
                continue;
            var f = o.transform.Find("card/Card_Frame");
            if (!f)
                continue;
            var cam = CameraFor(f.gameObject.layer);
            if (!cam)
                continue;
            var center = Project(cam, f.position);
            if (!InScreen(center))
                continue;
            roots[i] = o.transform;
            centers[i] = center;
            scales[i] = Mathf.Max(1, Mathf.Abs(Project(cam, f.TransformPoint(Vector3.up)).y - center.y));
            if (selected && selected.transform == roots[i])
                reader = handCount;
            handCount++;
        }

        int index = 0;
        bool activeLift = false;
        for (int i = 0; i < roots.Length; i++)
        {
            if (!roots[i]) continue;
            var rect = ThorHandLayout.Slot(index++, reader, handCount);
            activeLift |= HandFocus(i);
            handBoxes[i] = Lift(rect, i);
        }
        if (!activeLift) lifted = null;
    }

    static int HandLayer(UIWidget w)
    {
        if (w is UILabel)
            return 17;
        switch (w.name)
        {
            case "Card_Art":
                return 10;
            case "BG_Name":
            case "BG_Type":
                return 11;
            case "Card_Frame":
            case "Card_Frame_Combat":
            case "Card_Frame_Gold":
                return 12;
            case "Icon_FACT":
            case "Icon_Magic":
            case "Icon_DEF":
            case "Icon_ATK":
                return 15;
            default:
                return 14;
        }
    }

    void BuildFrame()
    {
        padHints = padMode && menuFont && KFFLocalization.ReturnLang() == LanguageCode.EN;
        LayoutHand();
        int prior = topOrder;
        draws.Clear();
        topOrder = 0;
        abilityVisible = false;
        activationVisible = false;
        BeginResults();
        foreach (var kv in routed)
        {
            UIWidget w = kv.Key;
            if (kv.Value.hidden)
                continue;
            Group g = kv.Value.group;
            if (resultPhase && g == Group.Tray)
                continue;
            if (!w || !w.isActiveAndEnabled || !w.isVisible || !w.hasGeometry || !w.panel || !w.material)
                continue;
            var cam = CameraFor(w.panel.gameObject.layer);
            if (!cam || !cam.enabled)
                continue;
            Vector2 pos = Project(cam, w.transform.position);
            if (pos.x < -80 || pos.x > 2000 || pos.y < -80 || pos.y > 1150)
                continue;
            if ((int)g <= (int)Group.Battle && pos.y >= 1080)
                continue;
            int order = Priority(g);
            int slot = g == Group.Tray ? HandSlot(w.transform) : -1;
            draws.Add(new Item { widget = w, group = g, camera = cam, order = order, slot = slot, origin = pos, ordinal = w.GetInstanceID(), layer = slot < 0 && g == Group.Tray ? 0 : kv.Value.layer, distance = cam.transform.InverseTransformPoint(w.transform.position).z });
            if (g == Group.Ability && InScreen(pos))
                abilityVisible = true;
            if (g == Group.Activate && InScreen(pos))
                activationVisible = true;
            if (InScreen(pos))
                topOrder = Math.Max(order, topOrder);
        }

        ReadChestState();
        draws.Sort(itemSort);
        playingWheel = topOrder == 5;
        TrackOverlay();
        if (prior != topOrder)
        {
            focusQuestPlay = padMode && topOrder == 2 && !hand && VisibleKeys(Group.Quest);
            scanAt = 0;
            ReleaseCapture();
            focus = 0;
            keys.Clear();
        }
    }

    void Draw(Item item)
    {
        var w = item.widget;
        if (padHints && item.group == Group.LootAction && w.name == "LootOpen_Label")
        {
            ButtonHint(520,"A","Collect",330);
            return;
        }
        if (padHints && item.group == Group.ResultTap && w.name == "TapTheScreen")
        {
            var anchor = Map(Group.ResultTap,item.origin,w.transform);
            ButtonHint(anchor.x - 100,"A","Continue",anchor.y);
            return;
        }
        if (item.group == Group.ChestWindow && w.name == "BG" && w.transform.parent && w.transform.parent.name == "Window")
        {
            Art("QuestInfo_BG", new Rect(62, 145, 1116, 362), true);
            return;
        }

        verts.Clear();
        uvs.Clear();
        colors.Clear();
        w.WriteToBuffers(verts, uvs, colors, null, null);
        if (verts.size == 0 || !w.material.SetPass(0))
            return;
        bool abilityHint = item.group == Group.Pointer && abilityVisible;
        bool outcome = item.group == Group.Ring && w.name == "Ring_Hit_Label";
        var m = Projection(w.panel, item.camera);
        GL.Begin(GL.QUADS);
        for (int i = 0; i < verts.size; i++)
        {
            Vector2 src = ScreenPoint(m, verts.buffer[i]);
            Vector2 xy = outcome ? new Vector2(620, 80) + (src - item.origin) * 1.25f : Map(item.group, src, w.transform);
            if (abilityHint)
                xy = src - new Vector2(960, 540) + new Vector2(1088, 540);
            if (item.slot >= 0)
            {
                var r = handBoxes[item.slot];
                xy = r.center + (src - centers[item.slot]) * (r.height / scales[item.slot]);
            }

            GL.Color(colors.buffer[i]);
            GL.TexCoord(uvs.buffer[i]);
            GL.Vertex3(xy.x, xy.y, 0);
        }

        GL.End();
    }

    Texture2D Tex(string n)
    {
        Texture2D t;
        return textures.TryGetValue(n, out t) ? t : null;
    }

    static void Image(Rect rect, Texture2D t, Rect uv)
    {
        if (t)
            Graphics.DrawTexture(rect, t, uv, 0, 0, 0, 0);
    }

    Rect Tile(int i)
    {
        return ThorHandLayout.Lane(i, selected ? target == i : FocusedFloop(i));
    }

    void Table()
    {
        var wood = Tex("DarkForest_Table");
        if (wood)
            Graphics.DrawTexture(new Rect(0, 0, W, H), wood, new Rect(.009f, .28323f, .798f, .69503f), 0, 0, 0, 0, new Color(.475f, .379f, .308f, .5f));
        DrawHandSlots();
    }

    static readonly string[] factionKeys =
    {
        "!!FACTION_CORN",
        "!!FACTION_PLAINS",
        "!!FACTION_SWAMP",
        "!!FACTION_COTTON",
        "!!FACTION_SAND"
    };
    void Caption(UIFont font, string label, Rect r)
    {
        if (!font || !font.material || string.IsNullOrEmpty(label))
            return;
        verts.Clear();
        uvs.Clear();
        colors.Clear();
        font.Print(label, Color.black, verts, uvs, colors, false, UIFont.SymbolStyle.None, UIFont.Alignment.Left, 0, false);
        if (verts.size == 0 || !font.material.SetPass(0))
            return;
        Bounds bounds = new Bounds(verts.buffer[0], Vector3.zero);
        for (int k = 1; k < verts.size; k++)
            bounds.Encapsulate(verts.buffer[k]);
        float scale = Mathf.Min((r.width - 10) / Mathf.Max(.01f, bounds.size.x), 16 / Mathf.Max(.01f, bounds.size.y));
        GL.Begin(GL.QUADS);
        for (int k = 0; k < verts.size; k++)
        {
            Vector3 offset = (verts.buffer[k] - bounds.center) * scale;
            GL.Color(Color.black);
            GL.TexCoord(uvs.buffer[k]);
            GL.Vertex3(r.center.x + offset.x, r.y + r.height * .88f - offset.y, 0);
        }

        GL.End();
    }

    void DrawLanes()
    {
        tileVisible = false;
        if (!hand || topOrder != 1 || !GameState.Instance.IsSetUp)
            return;
        UIFont font = null;
        bool tray = false;
        foreach (var item in draws)
        {
            if (item.group != Group.Tray)
                continue;
            if (item.widget.name == "CardTray_BG")
                tray = true;
            if (!font && item.widget is UILabel text)
                font = text.font;
        }

        var sheet = Tex("LandscapeAtlas");
        if (!tray || !sheet)
            return;
        tileVisible = hand.CanPlay();
        for (int i = 0; i < 4; i++)
        {
            var terrain = GameState.Instance.GetLandscapeType(PlayerType.User, i);
            int type = (int)terrain;
            if (type < 0 || type >= 5)
                continue;
            int cell = type == 0 ? 2 : type == 1 ? 0 : type == 2 ? 4 : type == 3 ? 3 : 1;
            var r = Tile(i);
            var color = FactionManager.Instance.GetFactionData(terrain).FactionColor;
            if (halo && (FocusedFloop(i) || (selected && i == target && (legalLanes & (1 << i)) != 0)))
                Image(Pad(r, 9), halo, new Rect(0, 0, 1, 1));
            Image(r, sheet, new Rect(.331055f * (cell % 3), cell < 3 ? .60254f : .203125f, .3291f, .39746f));
            Graphics.DrawTexture(r, sheet, new Rect(.6621094f, .209961f, .2744141f, .390625f), 0, 0, 0, 0, color * .5f);
            if (menuFont)
                Letter(KFFLocalization.Get(factionKeys[type]), Around(new Vector2(r.center.x, r.yMin + 181), 137, 24));
            else
                Caption(font, KFFLocalization.Get(factionKeys[type]), r);
            DrawLaneAction(i, r);
        }
    }

    IEnumerator Present()
    {
        var wait = new WaitForEndOfFrame();
        while (true)
        {
            yield return wait;
            if (!live || paused)
                continue;
            try
            {
#if THOR_DEVICE_QA
                double begin = Stamp;
#endif
                BuildFrame();
                int signature = VisualSignature();
                bool changed = playingWheel || repaint || signature != lastSignature;
#if THOR_DEVICE_QA
                frameMs += Stamp - begin;
#endif
                if (changed)
                {
                    projections.Clear();
                    Paint();
                    RoomKeysPresented();
                    repaint = false;
                    lastSignature = signature;
                }

#if THOR_DEVICE_QA
                Sample(changed);
#endif
            }
            catch (Exception e)
            {
                Fault(e);
            }
        }
    }

    void Paint()
    {
#if THOR_DEVICE_QA
        double step = Stamp;
#endif
        var prev = RenderTexture.active;
        RenderTexture.active = canvas;
        GL.PushMatrix();
        try
        {
            GL.Clear(true, true, new Color(.08f, .08f, .05f));
            GL.LoadPixelMatrix(0, 1240, 1080, 0);
            Table();
            if (ThorRewardPrompt.Active)
                DrawRewardPrompt();
            else if (ForgeNotice)
                DrawForgeNotice();
            else
            {
                DrawTitleCards();
                DrawLandscapeSlots();
                foreach (var it in draws)
                    if (ShouldDraw(it))
                        Draw(it);
                DrawLanes();
                DimBattleDuringPlacement();
                DrawPadHints();
                DrawRoom();
                DrawContext();
                DrawBattleLoot();
                DrawLevelDismiss();
                DrawCollectionDetails();
                DrawExtrasDetails();
                DrawOptionDetails();
                DrawCursor();
            }

#if THOR_DEVICE_QA
            renderMs += Stamp - step;
            step = Stamp;
#endif
            pixels.ReadPixels(new Rect(0, 0, W, H), 0, 0, false);
        }
        finally
        {
            GL.PopMatrix();
            RenderTexture.active = prev;
        }

#if THOR_DEVICE_QA
        pixelsMs += Stamp - step;
        step = Stamp;
#endif
        var data = AndroidJNI.NewDirectByteBuffer(pixels.GetRawTextureData<byte>());
        try
        {
            args[0].l = data;
            AndroidJNI.CallStaticVoidMethod(bridge.GetRawClass(), frameMethod, args);
        }
        finally
        {
            AndroidJNI.DeleteLocalRef(data);
        }

#if THOR_DEVICE_QA
        javaMs += Stamp - step;
#endif
    }
}
#endif
