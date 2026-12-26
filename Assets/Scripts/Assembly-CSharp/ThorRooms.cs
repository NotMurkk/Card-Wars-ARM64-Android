#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThorHand
{
    // NGUI excludes these branches from upper raycasts and the controller
    // scan. Leave each supported prop, collider and its click chain in place.
    bool RoomDecoration(Transform t)
    {
        if (UIPanel.OnSecondaryDisplay == null || !t || !t.parent) return false;
        string name = t.name;
        if (name == "YourID") return t.parent.name == "A_0_OptionsMenu";
        if (name == "QuestMenu_Multiplayer" || name == "QuestMenu_LeaderBoards")
            return t.parent.name == "F_0_QuestsMenu";
        if (name == "ButtonFriends" || name == "ButtonStamina") return t.parent.name == "D_0_MarketMenu";
        if (name != "Label" && name != "Label_Dungeon" && name != "Label_DailyGift") return false;
        if (!roomCaptionOwners.Contains(t.parent)) return false;
        switch (RoomFor(t.parent))
        {
            case Room.Deck:
            case Room.Market:
            case Room.Chests:
                return name == "Label";
            case Room.Extras:
                return name == "Label_Dungeon" || name == "Label_DailyGift";
            case Room.Options:
                // Keep the cube's name in the room, but prevent its caption
                // bleeding through a reader. The cube and the legal page stay intact.
                return name == "Label" && (t.parent.name != "CartoonNetwork" || roomMasked);
            default: return false;
        }
    }

    MenuController decoratedMenu;
    readonly List<Canvas> roomCaptions = new List<Canvas>(4);
    readonly List<Renderer> onlineProps = new List<Renderer>(8);
    Camera roomCamera;
    Matrix4x4 roomOriginal, roomApplied;
    float roomBlend;
    Room roomView;
    bool lensApplied;
    Room rejectedRoom;

    // A reachable collider alone does not guarantee that the lower screen
    // already carries its caption. Keep the last submitted frame separate
    // from the keys currently being scanned during a menu transition.
    readonly HashSet<Transform> presentedRoomKeys = new HashSet<Transform>();
    readonly HashSet<Transform> roomCaptionOwners = new HashSet<Transform>();
    readonly HashSet<Transform> nextRoomOwners = new HashSet<Transform>();
    int presentedRoomSurface = -1;

    // A child page replaces the lower room keys. Keep the last complete
    // handoff from this room separately from the current surface contents.
    readonly HashSet<Transform> roomBeforeModal = new HashSet<Transform>();
    int roomBeforeModalSurface = -1;
    Room roomBeforeModalName;
    bool roomMasked;

    bool HasRoomModal(Room room)
    {
        if (room == Room.None || hand || topOrder < 1 || (topOrder == 1 && room != Room.Deck)) return false;
        foreach (var item in draws)
        {
            // Some scene panels begin active but parked offscreen. An actual
            // foreground widget is required, including inside nested popups.
            if (item.order != topOrder || !item.widget || !item.widget.isActiveAndEnabled ||
                !InScreen(item.origin)) continue;
            var g = item.group;
            if (g == Group.Modal) return true;
            switch (room)
            {
                case Room.Options:
                    if (g == Group.OptionsPage || g == Group.OptionsPopup ||
                        (g == Group.ExtrasPage && Ancestor(item.widget.transform, "A_1_SettingsAudio"))) return true;
                    break;
                case Room.Extras:
                    if (ExtrasOrder(g) > 0) return true;
                    break;
                case Room.Market:
                    if (g == Group.Exchange || g == Group.InventorySpace) return true;
                    break;
                case Room.Chests:
                    if (g == Group.ChestWindow || g == Group.KeyChoice || g == Group.Reward) return true;
                    break;
                case Room.Deck:
                    if (CollectionOrder(g) > 0) return true;
                    break;
            }
        }
        return false;
    }

    void ForgetRoomModal()
    {
        roomBeforeModal.Clear();
        roomBeforeModalName = Room.None;
        roomBeforeModalSurface = -1;
    }

    bool HasRoomSprite(string name)
    {
        Rect uv, inside;
        return Source(gameAtlas, name, out uv, out inside) || Source(extraAtlas, name, out uv, out inside);
    }

    bool RoomKeyReady(int index, Room room)
    {
        var k = keys[index];
        if (room == Room.None || k.group != Group.Room || !Enabled(k.col) ||
            !menuFont || !menuFont.isValid || !menuFont.material || !menuFont.material.mainTexture ||
            RoomFor(k.col.transform) != room) return false;
        var cam = CameraFor(k.col.gameObject.layer);
        if (!cam || !cam.isActiveAndEnabled || !InScreen(Project(cam, k.col.bounds.center))) return false;
        var a = RoomButton(room, k.col.name);
        return !string.IsNullOrEmpty(a.word) && a.box.width > 0 && a.box.height > 0 &&
            HasRoomSprite(ControllerFocus(index) ? "uiButtonGreen" : "uiButtonBlue") && HasRoomSprite(a.icon);
    }

    // Called only after Paint has submitted its texture to the current surface.
    void RoomKeysPresented()
    {
        presentedRoomKeys.Clear();
        presentedRoomSurface = surfaceVersion;
        if (!live || paused || !decoratedMenu || topOrder != 1 || hand) return;
        Room room = VisibleRoom(decoratedMenu.MenuState);
        if (room == Room.None || HasRoomModal(room)) return;
        for (int i = 0; i < keys.Count; ++i)
            if (RoomKeyReady(i, room)) presentedRoomKeys.Add(keys[i].col.transform);
        // The outgoing tween can retire individual keys one frame before
        // the foreground page becomes visible. Keep this visit's owners.
        if (roomBeforeModalName != room || roomBeforeModalSurface != surfaceVersion)
            roomBeforeModal.Clear();
        roomBeforeModal.UnionWith(presentedRoomKeys);
        roomBeforeModalName = room;
        roomBeforeModalSurface = surfaceVersion;
    }

    void SyncRoomCaptions(Room room)
    {
        nextRoomOwners.Clear();
        if (presentedRoomSurface != surfaceVersion || room == Room.None)
            presentedRoomKeys.Clear();
        if (hand || roomBeforeModalSurface != surfaceVersion ||
            roomBeforeModalName != MenuRoom(decoratedMenu.MenuState)) ForgetRoomModal();
        bool masked = roomBeforeModal.Count > 0 && HasRoomModal(roomBeforeModalName);
        if (masked)
        {
            foreach (var owner in roomBeforeModal)
                if (owner && RoomFor(owner) == roomBeforeModalName)
                    nextRoomOwners.Add(owner);
        }
        else if (room != Room.None)
        {
            for (int i = 0; i < keys.Count; ++i)
            {
                if (!RoomKeyReady(i, room)) continue;
                var owner = keys[i].col.transform;
                if (presentedRoomKeys.Contains(owner)) nextRoomOwners.Add(owner);
                else repaint = true;
            }
        }
        if (roomMasked != masked || !roomCaptionOwners.SetEquals(nextRoomOwners))
        {
            roomMasked = masked;
            // Resolve handles both directions, marking the original material
            // when routing starts and when the caption returns to the table.
            presentedRoomKeys.IntersectWith(nextRoomOwners);
            roomCaptionOwners.Clear();
            roomCaptionOwners.UnionWith(nextRoomOwners);
            hierarchy.Clear();
            nextResolve = 0f;
            repaint = true;
        }
        foreach (var caption in roomCaptions)
        {
            if (!caption || !caption.transform.parent) continue;
            var owner = caption.transform.parent;
            bool onlineOnly = owner.name == "QuestMenu_Multiplayer" || owner.name == "QuestMenu_LeaderBoards";
            bool show = !onlineOnly && !roomCaptionOwners.Contains(owner);
            if (caption.enabled != show) caption.enabled = show;
        }
    }

    void SuppressCaption(Transform root, string path)
    {
        var label = root.Find(path);
        if (!label) return;
        var canvas = label.GetComponent<Canvas>();
        if (canvas && canvas.enabled) roomCaptions.Add(canvas);
    }

    void SuppressOnlineProp(Transform root, string path)
    {
        var prop = root.Find(path);
        if (!prop) return;
        foreach (var renderer in prop.GetComponentsInChildren<Renderer>(true))
            if (renderer && renderer.enabled) onlineProps.Add(renderer);
    }

    void BindRoomDecorations(MenuController menu)
    {
        decoratedMenu = menu;
        // The inventory model shares this parent. Keep it visible.
        SuppressOnlineProp(menu.transform, "D_0_MarketMenu/ButtonStamina/MarketStamina");
        // These labels belong to four world-space uGUI canvases, separate
        // from the NGUI table and its upper-display character portraits.
        var room = menu.transform.Find("F_0_QuestsMenu");
        if (!room) return;
        SuppressCaption(room, "QuestMenu_Mapbutton_FionnaCake/Label");
        SuppressCaption(room, "QuestMenu_Mapbutton_Solo/Label_SP");
        SuppressCaption(room, "QuestMenu_Multiplayer/Label_MP");
        SuppressCaption(room, "QuestMenu_LeaderBoards/Label_LeaderBoards");
        SuppressOnlineProp(room, "QuestMenu_Multiplayer");
        SuppressOnlineProp(room, "QuestMenu_LeaderBoards");
    }

    void RestoreRoomDecorations()
    {
        ResetRoomLens();
        foreach (var caption in roomCaptions) if (caption) caption.enabled = true;
        foreach (var prop in onlineProps) if (prop) prop.enabled = true;
        roomCaptions.Clear();
        onlineProps.Clear();
        decoratedMenu = null;
        rejectedRoom = Room.None;
        presentedRoomSurface = -1;
        ForgetRoomModal();
        roomMasked = false;
        presentedRoomKeys.Clear();
        roomCaptionOwners.Clear();
        nextRoomOwners.Clear();
        hierarchy.Clear();
        nextResolve = 0f;
    }

    void SyncRoomDecorations()
    {
        var menu = MenuController.GetInstance();
        if (!live || paused || !ThorProfile.LocalPlay || UIPanel.OnSecondaryDisplay == null || !menu)
        {
            if (decoratedMenu || lensApplied || roomCaptions.Count != 0 || onlineProps.Count != 0)
                RestoreRoomDecorations();
            return;
        }
        if (menu != decoratedMenu)
        {
            RestoreRoomDecorations();
            BindRoomDecorations(menu);
        }
        Room visible = VisibleRoom(menu.MenuState);
        SyncRoomCaptions(visible);
        foreach (var prop in onlineProps) if (prop && prop.enabled) prop.enabled = false;
        UpdateRoomLens(visible);
    }

    // Ignore scene transitions, the quest map and in-game cameras. Only
    // request a crop if the menu's own currently reachable controls exist.
    static Room MenuRoom(MenuController.MenuStates state)
    {
        switch (state)
        {
            case MenuController.MenuStates.Options: return Room.Options;
            case MenuController.MenuStates.Deck: return Room.Deck;
            case MenuController.MenuStates.Market: return Room.Market;
            case MenuController.MenuStates.Gacha: return Room.Chests;
            case MenuController.MenuStates.Dungeon: return Room.Extras;
            case MenuController.MenuStates.Battle: return Room.Adventure;
            default: return Room.None;
        }
    }

    Room VisibleRoom(MenuController.MenuStates state)
    {
        if (hand || topOrder != 1) return Room.None;
        Room expected = MenuRoom(state);
        foreach (var key in keys)
        {
            if (key.group != Group.Room || !Enabled(key.col)) continue;
            if (RoomFor(key.col.transform) == expected) return expected;
        }
        return Room.None;
    }

    void ResetRoomLens()
    {
        // Only undo the projection that we own. Leave a subsequent camera
        // owner's custom projection untouched.
        if (roomCamera && lensApplied && roomCamera.projectionMatrix == roomApplied)
            roomCamera.ResetProjectionMatrix();
        lensApplied = false;
        roomBlend = 0f;
        roomView = Room.None;
        roomCamera = null;
    }

    bool RoomRaysAligned(Camera cam)
    {
        var saved = UICamera.currentCamera;
        try
        {
            bool checkedAny = false;
            foreach (var key in keys)
            {
                if (key.group != Group.Room || !Enabled(key.col)) continue;
                if (CameraFor(key.col.gameObject.layer) != cam) return false;
                var point = Project(cam, key.col.bounds.center);
                // Match Choose() exactly, including panel clipping, upper
                // overlays, active camera masks and the nearest collider.
                if (!InScreen(point) || !HitUpper(key.col, ScreenPixel(point))) return false;
                checkedAny = true;
            }
            return checkedAny;
        }
        finally { UICamera.currentCamera = saved; }
    }

    void UpdateRoomLens(Room next)
    {
        // A failed crop applies to this visit only. A clean re-entry can
        // succeed after a temporary overlay or a closing transition.
        if (rejectedRoom != Room.None && next == rejectedRoom) return;
        rejectedRoom = Room.None;
        var panel = PanelManager.GetInstance();
        if (!panel || !panel.newCamera || (roomCamera && panel.newCamera != roomCamera.gameObject))
        {
            ResetRoomLens();
            return;
        }
        if (next == Room.None && !lensApplied) return;
        if (!roomCamera)
        {
            Camera cam = panel.newCamera.GetComponent<Camera>();
            if (!cam || cam.name != "Menu Main Camera" || !cam.isActiveAndEnabled || cam.orthographic ||
                cam.targetTexture || !cam.GetComponent<UICamera>()) return;
            // The authored camera uses a standard symmetric perspective. Skip
            // external lens overrides rather than taking ownership of them.
            var standard = Matrix4x4.Perspective(cam.fieldOfView, cam.aspect, cam.nearClipPlane, cam.farClipPlane);
            roomOriginal = cam.projectionMatrix;
            if (roomOriginal != standard) return;
            roomCamera = cam;
        }
        if (!roomCamera.isActiveAndEnabled || roomCamera.orthographic || roomCamera.targetTexture ||
            (lensApplied && roomCamera.projectionMatrix != roomApplied))
        {
            ResetRoomLens();
            return;
        }
        if (next != Room.None && roomView != Room.None && next != roomView)
        {
            ResetRoomLens();
            return;
        }
        if (next != Room.None) roomView = next;

        // The unmodified UI camera owns the HUD. Recenter the 3D board below
        // it with an off-center projection shared by rendering and raycasts.
        float previous = roomBlend;
        roomBlend = Mathf.MoveTowards(roomBlend, next == Room.None ? 0f : 1f,
            Time.unscaledDeltaTime * (next == Room.None ? 5f : 3.4f));
        if (roomBlend <= 0f) { ResetRoomLens(); return; }
        if (roomBlend == previous) return;
        float growth = .16f, down = 110f;
        if (roomView == Room.Extras || roomView == Room.Chests) { growth = .10f; down = 42f; }
        else if (roomView == Room.Market || roomView == Room.Adventure) { growth = .26f; down = 130f; }
        float weight = Mathf.SmoothStep(0f, 1f, roomBlend);
        Matrix4x4 crop = Matrix4x4.identity;
        crop.m00 = crop.m11 = 1f + growth * weight;
        crop.m13 = -2f * down * weight / H;
        roomApplied = crop * roomOriginal;
        roomCamera.projectionMatrix = roomApplied;
        lensApplied = true;
        if (next != Room.None && !RoomRaysAligned(roomCamera))
        {
            ResetRoomLens();
            rejectedRoom = next;
        }
    }
}
#endif
