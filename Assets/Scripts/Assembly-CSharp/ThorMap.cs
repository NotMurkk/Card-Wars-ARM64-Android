#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThorHand
{
    // QuestMapScene/MainQuestMap_Controller (CWMapController) and
    // QuestMapScene/FCQuestMap_Controller (FCMapController) share
    // QuestMap_UI_Panel/F_QuestInfo and the AdventureTime scene footer
    // Menu UI Panel/F_1_QuestsMap_BottomInfo/{BackButton,DeckButton}.
    // Resources/maps/QuestMap_Main and QuestMap_FC contain Q#### anchors. Their active
    // {low_}QuestMap_Node_{Normal,Hero,Stamina,TCat}/QuestMap_Node children
    // own the BoxCollider, CWMapQuestInfoSet and QuestNodeController. A bonus
    // quest replaces this child, but keeps the original anchor's route order.
    readonly List<Collider> mapRoute = new List<Collider>();
    MapInfo mapOwner;
    Collider mapPreview, mapPending;
    float mapRefresh, mapDeadline;
    enum MapFollow { Player, Preview, Camera }
    MapFollow mapFollow;
    readonly Dictionary<Collider, Transform> mapAnchors = new Dictionary<Collider, Transform>();
    Collider mapShown;
    QuestData mapShownQuest;
    int mapShownProgress;
    Vector2 mapTouchOrigin;
    int mapTouchId = -1;

    // CWMapController.UpdatePlayerPosition moves the marker to the next
    // unlocked anchor without changing the saved quest. A manual selection
    // instead places it at the prefab child. Match either actual destination,
    // never the closest node on a path while the marker is still walking.
    bool MarkerAt(MapControllerBase map, Collider col)
    {
        if (!map.playerIcon || !map.playerIcon.activeInHierarchy || !col) return false;
        Transform anchor;
        if (!mapAnchors.TryGetValue(col, out anchor) || !anchor) return false;
        var position = map.playerIcon.transform.position;
        return (position - anchor.position).sqrMagnitude < .001f ||
               (position - col.transform.position).sqrMagnitude < .001f;
    }

    static bool MarkerWalking(MapControllerBase map)
    {
        if (!map.playerIcon || !map.playerIcon.activeInHierarchy) return false;
        var tween = map.playerIcon.GetComponent<TweenTransform>();
        return tween && tween.isActiveAndEnabled && tween.to &&
            (map.playerIcon.transform.position - tween.to.position).sqrMagnitude >= .001f;
    }

    void ClearMapFocus()
    {
        mapPreview = mapPending = mapShown = null;
        mapShownQuest = null;
        mapRoute.Clear();
        mapAnchors.Clear();
        mapFollow = MapFollow.Player;
        mapTouchId = -1;
        mapRefresh = 0;
    }

    bool MapReady(MapControllerBase map)
    {
        return !hand && topOrder == 1 && map && map.isActiveAndEnabled &&
            map.QuestMapInfo && map.mainCameraMap && map.mainCameraMap.isActiveAndEnabled &&
            map.QuestMapInfo.Regions != null && (!UICamera.useInputEnabler || TutorialMapTarget) &&
            GlobalFlags.Instance.enableMapDrag && !(map.questPanel && map.questPanel.activeInHierarchy);
    }

    bool PlayableNode(Collider col)
    {
        if (!Enabled(col)) return false;
        var model = col.GetComponent<CWMapQuestInfoSet>();
        // MapControllerBase.UpdateQuestNode enables the collider for PLAYABLE
        // nodes only. The original tween can be disabled until the icon moves.
        return model && model.questData != null && col.GetComponent<QuestNodeController>();
    }

    void RefreshMapRoute(MapControllerBase map, float now)
    {
        mapRoute.Clear();
        mapAnchors.Clear();
        var manager = QuestManager.Instance;
        foreach (var region in mapOwner.Regions)
        {
            int end = region.FirstQuestIndex + region.NumQuests;
            for (int j = region.FirstQuestIndex; j < end; ++j)
            {
                var quest = manager.GetQuestByIndex(map.MapQuestType, j);
                if (quest == null) continue;
                var anchor = mapOwner.GetQuestMapNode(quest);
                if (!anchor || !anchor.activeInHierarchy || anchor.transform.childCount == 0) continue;
                var model = anchor.GetComponentInChildren<CWMapQuestInfoSet>();
                if (!model) continue;
                var col = model.GetComponent<Collider>();
                if (!PlayableNode(col)) continue;
                mapRoute.Add(col);
                mapAnchors[col] = anchor.transform;
            }
        }
        mapRefresh = now + (mapRoute.Count == 0 ? .2f : 1f);
    }

    void ScanMap()
    {
        bool footer = false;
        for (int i = keys.Count - 1; i >= 0; --i)
        {
            var key = keys[i];
            if (key.group == Group.MapBar) footer = true;
            // Keep exactly one interactive preview. The upper map still owns
            // its original colliders and accepts native taps and gestures.
            if (key.group == Group.Node || (key.group == Group.Top && key.col && MapCell(key.col)))
                keys.RemoveAt(i);
        }
        var map = MapControllerBase.GetInstance();
        if ((!footer && !TutorialMapTarget) || !MapReady(map))
        {
            if (mapOwner || mapRoute.Count > 0) ClearMapFocus();
            mapOwner = null;
            return;
        }
        float now = Time.unscaledTime;
        if (mapOwner != map.QuestMapInfo)
        {
            mapOwner = map.QuestMapInfo;
            ClearMapFocus();
        }
        if (now >= mapRefresh || !PlayableNode(mapPreview)) RefreshMapRoute(map, now);
        var player = PlayerInfoScript.GetInstance();
        if (!player || mapRoute.Count == 0) return;
        if (!mapRoute.Contains(mapPreview) || !PlayableNode(mapPreview))
        {
            mapPending = mapPreview = null;
            if (mapFollow == MapFollow.Preview) mapFollow = MapFollow.Player;
        }

        Collider current = null, nearest = null, marked = null;
        // The icon's two-second walk can outlast the one-second input gate.
        // Show its actual playable destination, but hold confirmation until
        // the tween settles. Never select an intermediate node on its path.
        Transform walkingTo = mapFollow == MapFollow.Player && MarkerWalking(map)
            ? map.playerIcon.GetComponent<TweenTransform>().to : null;
        float best = float.MaxValue;
        int id = player.GetCurrentQuestID();
        foreach (var col in mapRoute)
        {
            if (!Enabled(col)) continue;
            var model = col.GetComponent<CWMapQuestInfoSet>();
            if (!model || model.questData == null) continue;
            var data = model.questData;
            if (data.iQuestID == id && data.QuestType == player.CurrentQuestType) current = col;
            if (mapFollow == MapFollow.Player &&
                (walkingTo ? mapAnchors[col] == walkingTo : MarkerAt(map, col))) marked = col;
            var p = Project(map.mainCameraMap, col.bounds.center);
            float distance = (p - new Vector2(960, 540)).sqrMagnitude;
            if (InScreen(p) && distance < best) { nearest = col; best = distance; }
        }
        if (walkingTo)
        {
            mapPending = null;
            if (!marked) { mapRefresh = 0; return; }
        }
        var prior = mapPreview;
        if (mapFollow == MapFollow.Camera && nearest && !mapPending) mapPreview = nearest;
        if (mapFollow == MapFollow.Player) mapPreview = marked ? marked : current;
        if (!mapPreview) mapPreview = current ? current : nearest ? nearest : mapRoute[0];
        if (mapPreview != prior)
        {
            mapPending = null;
            repaint = true;
        }
        if (!PlayableNode(mapPreview)) return;
        var previewData = mapPreview.GetComponent<CWMapQuestInfoSet>().questData;
        if (previewData != mapShownQuest || player.GetQuestProgress(previewData) != mapShownProgress)
            repaint = true;
        keys.Add(new Key { col = mapPreview, group = Group.Node, order = 1,
            top = Project(map.mainCameraMap, mapPreview.bounds.center), bottom = QuestBox().center });
    }

    static void PanToNode(MapControllerBase map, Collider col)
    {
        var pan = map.tbPanScript;
        if (!pan || !pan.isActiveAndEnabled) return;
        if (pan is CWMapPan motion) motion.ResetMomentum();
        pan.FlyTo(pan.ConstrainToMoveArea(col.bounds.center));
        GlobalFlags.Instance.lastQuestMapCameraIdealPos = pan.idealPos;
    }

    bool MapMove(int d, bool shoulder)
    {
        if (!mapOwner || !mapPreview || mapRoute.Count == 0) return false;
        var map = MapControllerBase.GetInstance();
        if (!MapReady(map) || map.QuestMapInfo != mapOwner) return false;
        int key = KeyIndex(mapPreview);
        if (key < 0 || (!shoulder && focus != key)) return false;
        int index = mapRoute.IndexOf(mapPreview);
        if (index < 0 || !PlayableNode(mapPreview)) return false;
        var cam = map.mainCameraMap;
        var p = Project(cam, mapPreview.bounds.center);
        Collider next = null;
        if (shoulder)
        {
            // Step through the map's own region order, including offscreen
            // encounters. Never cycle through locked or hidden locations.
            for (int i = index + d; i >= 0 && i < mapRoute.Count; i += d)
                if (PlayableNode(mapRoute[i])) { next = mapRoute[i]; break; }
        }
        else
        {
            float best = float.MaxValue;
            foreach (var candidate in mapRoute)
            {
                if (candidate == mapPreview || !Enabled(candidate)) continue;
                var site = Project(cam, candidate.bounds.center);
                Vector2 v = site - p;
                float forward = (Mathf.Abs(d) == 1 ? v.x : v.y) * Mathf.Sign(d);
                float across = Mathf.Abs(Mathf.Abs(d) == 1 ? v.y : v.x);
                if (forward < 1 || forward < across * .5f || (d == 2 && !InScreen(site))) continue;
                float score = forward + 2f * across;
                if (score < best) { best = score; next = candidate; }
            }
            // Let Down reach the two native footer controls.
            if (!next && d == 2) return false;
        }
        if (!next || !PlayableNode(next)) next = mapPreview;
        mapPreview = next;
        mapPending = null;
        mapFollow = MapFollow.Preview;
        PanToNode(map, next);
        keys[key] = new Key { col = next, group = Group.Node, order = 1,
            top = Project(cam, next.bounds.center), bottom = QuestBox().center };
        focus = key;
        showFocus = float.PositiveInfinity;
        repaint = true;
        return true;
    }

    void ChooseMap(Collider col)
    {
        var map = MapControllerBase.GetInstance();
        if (!MapReady(map) || mapOwner != map.QuestMapInfo || col != mapPreview || !PlayableNode(col)) return;
        if (!MapConfirmationValid(map, col)) return;
        mapPending = col;
        mapDeadline = Time.unscaledTime + 1.75f;
        var site = Project(map.mainCameraMap, col.bounds.center);
        if (!InScreen(site) || site.y < 128 || site.y > 990) PanToNode(map, col);
    }

    bool MapConfirmationValid(MapControllerBase map, Collider col)
    {
        if (col != mapShown || col.GetComponent<CWMapQuestInfoSet>().questData != mapShownQuest ||
            MarkerWalking(map)) return false;
        if (mapFollow != MapFollow.Player || MarkerAt(map, col)) return true;
        // Reject a stale press in the interval between a move and ScanMap,
        // including an unlock whose collider has not yet joined the route.
        if (map.playerIcon && map.playerIcon.activeInHierarchy)
        {
            var tween = map.playerIcon.GetComponent<TweenTransform>();
            if (tween && tween.to && (map.playerIcon.transform.position - tween.to.position).sqrMagnitude < .001f)
            {
                mapRefresh = scanAt = 0f;
                return false;
            }
        }
        foreach (var candidate in mapRoute)
        {
            if (!Enabled(candidate) || !MarkerAt(map, candidate)) continue;
            scanAt = 0f;
            return false;
        }
        return true;
    }

    void TrackMapTouch()
    {
        var finger = Input.GetTouch(0);
        if (finger.phase == TouchPhase.Began || finger.fingerId != mapTouchId)
        {
            mapTouchOrigin = finger.position;
            mapTouchId = finger.fingerId;
        }
        if (Input.touchCount > 1 || (finger.position - mapTouchOrigin).sqrMagnitude > 16f * 16f)
            mapFollow = MapFollow.Camera;
        else if (finger.phase == TouchPhase.Began)
        {
            // A tap on a marker selects that specific node. A tap to dismiss
            // a reward or a synthetic confirm is not an instruction to pan.
            var saved = UICamera.currentCamera;
            try
            {
                RaycastHit hit;
                if (UICamera.Raycast(finger.position, out hit) && hit.collider != mapPreview &&
                    mapRoute.Contains(hit.collider) && PlayableNode(hit.collider))
                {
                    mapFollow = MapFollow.Preview;
                    mapPreview = hit.collider;
                    scanAt = 0;
                    repaint = true;
                }
            }
            finally { UICamera.currentCamera = saved; }
        }
    }

    void MapTick(float now)
    {
        if (!mapOwner || !mapPreview) return;
        var map = MapControllerBase.GetInstance();
        if (!MapReady(map) || mapOwner != map.QuestMapInfo || !Enabled(mapPreview))
        {
            mapPending = null;
            return;
        }
        if (Input.touchCount > 0)
        {
            mapPending = null;
            TrackMapTouch();
            return;
        }
        mapTouchId = -1;
        if (touchActive || now < lockUntil) return;
        Camera cam = map.mainCameraMap;
        var pan = map.tbPanScript;
        var axis = UICamera.useInputEnabler ? Vector2.zero : new Vector2(Input.GetAxisRaw("ThorMapX"), Input.GetAxisRaw("ThorMapY"));
        if (axis.sqrMagnitude > .22f * .22f && pan && pan.isActiveAndEnabled)
        {
            mapPending = null;
            mapFollow = MapFollow.Camera;
            if (pan is CWMapPan motion) motion.ResetMomentum();
            axis = Vector2.ClampMagnitude(axis, 1f);
            var movement = cam.transform.right * axis.x + cam.transform.up * axis.y;
            pan.idealPos = pan.ConstrainToMoveArea(pan.idealPos +
                movement * (cam.orthographicSize * 1.75f * Mathf.Min(.05f, Time.unscaledDeltaTime)));
            GlobalFlags.Instance.lastQuestMapCameraIdealPos = pan.idealPos;
        }
        float amount = UICamera.useInputEnabler ? 0f :
            (Input.GetKey(KeyCode.JoystickButton3) ? 1 : 0) - (Input.GetKey(KeyCode.JoystickButton2) ? 1 : 0);
        if (amount != 0)
        {
            var zoom = cam.GetComponent<CWMapZoom>();
            if (zoom && zoom.isActiveAndEnabled && zoom.DefaultOrthoSize > 0)
            {
                zoom.ZoomAmount = zoom.DefaultOrthoSize - cam.orthographicSize +
                    amount * 16f * Mathf.Min(.05f, Time.unscaledDeltaTime);
                GlobalFlags.Instance.lastQuestMapCameraFOV = cam.orthographicSize;
            }
        }
        if (!mapPending) return;
        if (focus < 0 || focus >= keys.Count || keys[focus].col != mapPending ||
            mapPending != mapPreview || !PlayableNode(mapPending) || now > mapDeadline ||
            !MapConfirmationValid(map, mapPending) ||
            Input.GetKeyDown(KeyCode.JoystickButton1) || Input.GetKeyDown(KeyCode.JoystickButton4) ||
            Input.GetKeyDown(KeyCode.JoystickButton5))
        {
            mapPending = null;
            return;
        }
        if (pan && pan.isActiveAndEnabled && (pan.idealPos - cam.transform.position).sqrMagnitude > .04f) return;
        Vector2 pixel = Project(cam, mapPending.bounds.center);
        if (!InScreen(pixel)) return;
        var saved = UICamera.currentCamera;
        bool visible;
        try { visible = HitUpper(mapPending, ScreenPixel(pixel)); }
        finally { UICamera.currentCamera = saved; }
        mapPending = null;
        if (!visible) return;
        // Only this tap may start the game's own quest selection coroutine.
        // It owns progress, moving the player, saving and opening quest setup.
        bridge.CallStatic("tap", activity, pixel.x / 1920f, pixel.y / 1080f);
        lockUntil = now + .45f;
        scanAt = now + .25f;
    }

    static bool MapSprite(UISprite sprite, Vector2 center, float scale)
    {
        if (!sprite || !sprite.enabled) return false;
        Rect uv, inner;
        if (!Source(sprite.atlas, sprite.spriteName, out uv, out inner)) return false;
        var size = sprite.transform.localScale;
        Graphics.DrawTexture(Around(center, Mathf.Abs(size.x) * scale, Mathf.Abs(size.y) * scale),
            sprite.atlas.texture, uv, 0, 0, 0, 0);
        return true;
    }

    string mapGoalText, mapGoalFirst, mapGoalSecond;
    UIFont mapGoalFont;
    float mapGoalWidth;

    // Keep short objectives on one line. For longer translations, split at
    // the space nearest the measured midpoint instead of stranding the final
    // word on the bottom rim. Measure only when the visible objective changes.
    void DrawMapGoal(string text, Vector2 center, float width)
    {
        if (!menuFont || string.IsNullOrEmpty(text)) return;
        if (text != mapGoalText || width != mapGoalWidth || mapGoalFont != menuFont)
        {
            mapGoalText = text;
            mapGoalWidth = width;
            mapGoalFont = menuFont;
            mapGoalFirst = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
            mapGoalSecond = null;
            float full = menuFont.CalculatePrintedSize(mapGoalFirst, false, UIFont.SymbolStyle.None).x;
            if (full * 33f > width)
            {
                int split = -1;
                float best = float.MaxValue;
                for (int i = 1; i < mapGoalFirst.Length - 1; ++i)
                {
                    if (mapGoalFirst[i] != ' ') continue;
                    float lead = menuFont.CalculatePrintedSize(mapGoalFirst.Substring(0, i), false, UIFont.SymbolStyle.None).x;
                    float delta = Mathf.Abs(lead - full * .5f);
                    if (delta < best) { split = i; best = delta; }
                    if (lead >= full * .5f) break;
                }
                if (split > 0)
                {
                    mapGoalSecond = mapGoalFirst.Substring(split + 1).TrimStart();
                    mapGoalFirst = mapGoalFirst.Substring(0, split).TrimEnd();
                }
            }
        }
        if (mapGoalSecond == null)
            Letter(mapGoalFirst, Around(center, width, 41));
        else
        {
            Letter(mapGoalFirst, Around(new Vector2(center.x, center.y - 22), width, 34));
            Letter(mapGoalSecond, Around(new Vector2(center.x, center.y + 22), width, 34));
        }
    }

    void DrawMapChoice(Collider col, bool hot)
    {
        if (!mapOwner || !PlayableNode(col)) return;
        var model = col.GetComponent<CWMapQuestInfoSet>();
        var data = model.questData;
        var player = PlayerInfoScript.GetInstance();
        if (!player) return;
        mapShown = col;
        mapShownQuest = data;
        var box = QuestBox();
        var card = Pad(box, -13);
        if (hot) Art("uiButtonGreen", box, true);
        Art("uiButtonBlue", card, true);
        var center = card.center;
        var portrait = new Vector2(center.x - card.width * .266f, center.y - 49f);
        float diameter = Mathf.Min(256f, card.width * .3f);
        float width = model.unlockedFrameIcon ? model.unlockedFrameIcon.transform.localScale.x : 0f;
        float scale = diameter / Mathf.Max(128f, width);
        if (MapSprite(model.charIcon, portrait, scale))
            MapSprite(model.unlockedFrameIcon, portrait, scale);
        else Art("uiMap", Around(portrait, diameter, diameter));

        int progress = player.GetQuestProgress(data);
        mapShownProgress = progress;
        bool stars = data.QuestType == mapOwner.MapQuestType;
        float textX = center.x + card.width * .147f;
        float textWidth = card.width * .49f;
        string opponent = data.Opponent == null ? "" : data.Opponent.Name;
        if (string.IsNullOrEmpty(opponent) && data.Opponent != null) opponent = data.Opponent.ID;
        Letter(QuestName(model), Around(new Vector2(textX, center.y - 135), textWidth, 57), true);
        Letter(opponent, Around(new Vector2(textX, center.y - 48), textWidth, 66));
        if (stars)
        {
            for (int i = 0; i < 3; ++i)
                Art(i < progress ? "UI_Star_Full" : "UI_Star_Empty",
                    Around(new Vector2(textX + (i - 1) * 79, center.y + 43), 66, 66));
        }
        else Letter("Lvl " + data.LeaderLevel, Around(new Vector2(textX, center.y + 43), textWidth, 50), true);

        string goal = null;
        if (progress >= 3) goal = KFFLocalization.Get("!!GOT_ALL_THREE_STARS");
        else if (progress >= 0 && data.Condition != null && data.Condition.Length > progress &&
            !string.IsNullOrEmpty(data.Condition[progress])) goal = data.GetConditionDescription(progress);
        DrawMapGoal(goal, new Vector2(center.x, center.y + 131), card.width - 96);
    }
}
#endif
