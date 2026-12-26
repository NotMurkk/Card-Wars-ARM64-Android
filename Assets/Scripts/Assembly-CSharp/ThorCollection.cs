#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine;

public sealed partial class ThorHand
{
    // A placement is shared by the native widget vertices, controller focus,
    // and both corners of the touch collider. Pivot against the live transform:
    // the additive deck camera and its SLOTUIAnchors settle after OnEnable.
    struct CollectionPlacement
    {
        public Group group;
        public Transform root;
        public Vector2 destination, scale;

        public CollectionPlacement(Group g, Transform anchor, float x, float y, float size, float height = 0f)
        {
            group = g;
            root = anchor;
            destination = new Vector2(x, y);
            scale = new Vector2(size, height > 0f ? height : size);
        }
    }

    static bool DeckCameraLive()
    {
        var deck = PanelManagerDeck.GetInstance();
        return deck && deck.uiCamera && deck.uiCamera.isActiveAndEnabled;
    }

    static bool DeckPage(Transform t)
    {
        return t && t.parent && t.parent.name == "DeckManager UI Panel";
    }

    static CollectionPlacement CollectionNode(Transform t)
    {
        var none = default(CollectionPlacement);
        var parent = t.parent;
        if (!parent) return none;
        var n = t.name;
        var owner = parent.name;
        var page = parent.parent;
        const Group main = Group.Collection;
        const Group edit = Group.CollectionEdit;
        const Group prompt = Group.CollectionSort;
        const Group modal = Group.CollectionModal;

        if (n == "0. Back" && owner == "B_1_BackToMenu")
            return new CollectionPlacement(main, t, 146, 903, 1.26f);

        if (owner == "DeckManager UI Panel" && (n == "B_2_ZoomCard" || n == "B_2_ZoomLeader"))
            return new CollectionPlacement(modal, t, 620, 540, 1.22f);

        // Move the actual tab roots. Their ScaleRoot children keep all selected,
        // pressed, new-card, and localization changes made by the game.
        if (owner == "UIGrid" && page && page.name == "Tabs" && page.parent && page.parent.name == "TopTabs")
        {
            var table = page.parent.parent;
            if (!DeckPage(table)) return none;
            bool sell = table.name == "E_0_SellCards";
            if (!sell && table.name != "D_0_Inventory") return none;
            switch (n)
            {
                case "1_Creature": return new CollectionPlacement(main, t, 748, 385, 1.2f);
                case "2_Spell": return new CollectionPlacement(main, t, 1026, 385, 1.2f);
                case "3_Building": return new CollectionPlacement(main, t, sell ? 887 : 748, 619, 1.2f);
                case "5_Hero": return new CollectionPlacement(main, t, 1026, 619, 1.2f);
            }
        }
        if (owner == "LeftPane" && DeckPage(page))
        {
            if (page.name == "D_0_Inventory" || page.name == "E_0_SellCards")
            {
                switch (n)
                {
                    case "InventoryTitle":
                    case "SellCardsTitle": return new CollectionPlacement(main, t, 620, 146, 1.32f);
                    case "CardCounts": return new CollectionPlacement(Group.ObsoleteHint, t, 0, 0, 1);
                    case "SortButton": return new CollectionPlacement(main, t, page.name == "E_0_SellCards" ? 428 : 887, 903, 1.29f);
                    case "SellButton": return new CollectionPlacement(main, t, 887, 903, 1.17f);
                }
            }
            if (page.name == "B_0_BuildDeck" && n == "Nameplate_Root")
                return new CollectionPlacement(main, t, 620, 174, 1.67f);
        }
        if (owner == "BottomButtons" && DeckPage(page) && page.name == "B_0_BuildDeck")
        {
            switch (n)
            {
                case "LandscapeButton": return new CollectionPlacement(main, t, 353, 469, 1.42f);
                case "EditDeckButton": return new CollectionPlacement(main, t, 865, 469, 1.42f);
                case "SortButton": return new CollectionPlacement(main, t, 434, 903, 1.43f);
            }
        }
        if (owner == "HeroPanel" && page && DeckPage(page.parent) && page.parent.name == "B_0_BuildDeck")
        {
            if (n == "Label_BattleDeck") return new CollectionPlacement(main, t, 865, 733, 1.31f);
            if (n == "BattleDeckButton") return new CollectionPlacement(main, t, 865, 903, 1.43f);
        }
        if (owner == "LeftSide" && n == "HeaderRoot" && DeckPage(page) && page.name == "C_0_Fuse")
            return new CollectionPlacement(main, t, 620, 160, 1.18f);
        if ((owner == "SortRoot" || owner == "Needed") && page && DeckPage(page.parent) && page.parent.name == "C_0_Fuse")
        {
            // Keep the three ingredients, target, recipe table and scroll bar together.
            if (n == "SortBy") return new CollectionPlacement(main, t, 409, 691, 1.15f);
            if (n == "SortButton") return new CollectionPlacement(main, t, 409, 903, 1.21f);
            if (n == "Cost") return new CollectionPlacement(main, t, 645, 372, 1.65f);
            if (n == "CraftButton") return new CollectionPlacement(main, t, 892, 892, 1.28f);
        }

        if (owner == "Buttons" && DeckPage(page))
        {
            switch (page.name)
            {
                case "B_1_AddPanel":
                    switch (n)
                    {
                        case "Title": return new CollectionPlacement(edit, t, 620, 165, 1.34f);
                        case "CloseButton": return new CollectionPlacement(edit, t, 1085, 165, 1.16f);
                        case "CreaturesButton": return new CollectionPlacement(edit, t, 243, 418, 1.42f);
                        case "SpellsButton": return new CollectionPlacement(edit, t, 620, 418, 1.42f);
                        case "BuildingsButton": return new CollectionPlacement(edit, t, 997, 418, 1.42f);
                        case "Total": return new CollectionPlacement(edit, t, 620, 639, 1.24f);
                        case "SortButton": return new CollectionPlacement(edit, t, 216, 894, 1.29f);
                        case "CancelButton": return new CollectionPlacement(edit, t, 588, 894, 1.22f);
                        case "ConfirmButton": return new CollectionPlacement(edit, t, 995, 894, 1.22f);
                    }
                    break;
                case "B_4_SelectHero":
                    if (n == "Title") return new CollectionPlacement(edit, t, 620, 306, 1.54f);
                    if (n == "CloseButton") return new CollectionPlacement(edit, t, 366, 706, 1.43f);
                    if (n == "SelectButton") return new CollectionPlacement(edit, t, 874, 706, 1.43f);
                    break;
                case "B_5_SortPanel":
                case "B_6_SortPanelB1":
                case "D_5_SortPanel":
                case "E_3_SortPanel":
                    return CollectionSortPlacement(t, n, page.name == "B_5_SortPanel");
                case "E_1_SellConfirm":
                    // The review list is a separate scrollable panel. Keep it and
                    // its two frame sprites on top while the player reviews the sale.
                    if (n == "Title") return new CollectionPlacement(prompt, t, 620, 204, 1.47f);
                    if (n == "Desc" || n == "Desc_BG") return new CollectionPlacement(prompt, t, 620, 491, 1.14f);
                    if (n == "CloseButton") return new CollectionPlacement(prompt, t, 341, 816, 1.18f);
                    if (n == "SellButton") return new CollectionPlacement(prompt, t, 899, 816, 1.18f);
                    break;
                case "B_3_Confirm":
                    if (n == "Background")
                    {
                        // The wide popup has a centre pivot. The inset frame uses top centre.
                        if (t.localScale.x > 1300f) return new CollectionPlacement(prompt, t, 620, 540, .795f, 1.041f);
                        return new CollectionPlacement(prompt, t, 620, 331, 1.032f);
                    }
                    if (n == "Title") return new CollectionPlacement(prompt, t, 620, 156, 1.14f);
                    if (n == "Prompt" || n == "Background_Box") return new CollectionPlacement(prompt, t, 620, 249, 1.02f);
                    if (n == "CloseButton") return new CollectionPlacement(prompt, t, 350, 896, 1.08f);
                    if (n == "OKButton") return new CollectionPlacement(prompt, t, 890, 896, 1.08f);
                    break;
            }
        }
        if (n == "Cards" && owner == "B_3_Confirm" && DeckPage(parent))
            return new CollectionPlacement(prompt, t, 674, 557, 1.04f);
        if ((owner == "B_7_BattleDeckError" || owner == "E_2_ErrorPopup") && DeckPage(parent) && (n == "Button" || n == "Text" || n == "Title"))
            return new CollectionPlacement(modal, parent, 620, 585, 1.16f);
        if (owner == "Background" && DeckPage(page) && (page.name == "B_7_BattleDeckError" || page.name == "E_2_ErrorPopup") &&
            (n == "Frame" || n == "BG" || n == "BG_Title"))
            return new CollectionPlacement(modal, page, 620, 585, 1.16f);
        return none;
    }

    static CollectionPlacement CollectionSortPlacement(Transform t, string n, bool filters)
    {
        const Group g = Group.CollectionSort;
        // These four panels have slightly different anchor offsets. Reassemble
        // each from its live buttons so the same action always occupies one slot.
        if (n == "Background") return new CollectionPlacement(g, t, 620, 31, 1.09f, 1.07f);
        if (n == "CloseButton") return new CollectionPlacement(g, t, 1070, 125, 1.1f);
        if (n == "Title") return new CollectionPlacement(g, t, 620, 125, 1.08f);
        float y = filters ? 279 : 309;
        float dy = filters ? 163 : 194;
        switch (n)
        {
            case "SortButton_ATK": return new CollectionPlacement(g, t, 377, y, 1f);
            case "SortButton_NONE":
            case "SortButton_MP": return new CollectionPlacement(g, t, 863, y, 1f);
            case "SortButton_DEF": return new CollectionPlacement(g, t, 377, y + dy, 1f);
            case "SortButton_TYPE": return new CollectionPlacement(g, t, 863, y + dy, 1f);
            case "SortButton_NAME": return new CollectionPlacement(g, t, 377, y + 2 * dy, 1f);
            case "SortButton_RARITY": return new CollectionPlacement(g, t, 863, y + 2 * dy, 1f);
            case "SortButton_FACTION": return new CollectionPlacement(g, t, filters ? 377 : 620, y + 3 * dy, 1f);
            case "FilterButton_CREATURES": return new CollectionPlacement(g, t, 863, y + 3 * dy, 1f);
            case "FilterButton_BUILDINGS": return new CollectionPlacement(g, t, 377, y + 4 * dy, 1f);
            case "FilterButton_SPELLS": return new CollectionPlacement(g, t, 863, y + 4 * dy, 1f);
            default: return default(CollectionPlacement);
        }
    }

    static Group CollectionGroup(Transform t)
    {
        if (!t || !DeckCameraLive()) return Group.Top;
        return CollectionNode(t).group;
    }

    static int CollectionOrder(Group g)
    {
        switch (g)
        {
            case Group.Collection: return 1;
            case Group.CollectionEdit: return 2;
            case Group.CollectionSort: return 3;
            case Group.CollectionModal: return 4;
            default: return 0;
        }
    }

    static Transform collectionWidget;
    static int collectionFrame;
    static CollectionPlacement collectionPlacement;
    static Vector2 collectionOrigin;

    static Vector2 CollectionMap(Group g, Vector2 p, Transform t)
    {
        if (!t) return p;
        // NGUI submits all vertices of one widget consecutively. Avoid walking
        // the hierarchy, projecting the root and looking up cameras per glyph.
        if (collectionWidget != t || collectionFrame != Time.frameCount || collectionPlacement.group != g)
        {
            var node = t;
            if (t.name.StartsWith("Tutorial_Arrow"))
            {
                var arrow = t.GetComponent<CWTutorialArrow>();
                if (arrow && arrow.Target) node = arrow.Target.transform;
            }
            CollectionPlacement placed = default(CollectionPlacement);
            for (; node; node = node.parent)
            {
                placed = CollectionNode(node);
                if (placed.group == g) break;
            }
            if (!placed.root) return p;
            // Inventory, Sell and Craft group their layer-20 widgets under
            // empty layer-0 transforms. A world camera cannot project their UI
            // anchor. Use the camera of the visible sprite or tap target.
            var ownerCamera = UICamera.FindCameraForLayer(t.gameObject.layer);
            if (!ownerCamera || !ownerCamera.cachedCamera) return p;
            var camera = ownerCamera.cachedCamera;
            collectionOrigin = Project(camera, placed.root.position);
            // Keep the native sort panel's slide as a single movement. Its
            // original anchor stops 290 (or 300) units from the right edge.
            var panel = placed.root.parent;
            if (g == Group.CollectionSort && panel && panel.name == "Buttons" && panel.parent)
            {
                var owner = panel.parent;
                var name = owner.name;
                if (name == "B_5_SortPanel" || name == "B_6_SortPanelB1" || name == "D_5_SortPanel" || name == "E_3_SortPanel")
                {
                    float rest = 1920f - (name == "D_5_SortPanel" ? 300 : 290) * (1080f / 640f);
                    float offset = Project(camera, owner.position).x - rest;
                    if (offset > 1f) placed.destination.x += offset * 1.09f;
                }
            }
            // Several original colliders extend far beyond their art. Trim only
            // the oversized hit regions, leaving the original world bounds intact.
            if (t == placed.root)
            {
                if (g == Group.CollectionSort && (t.name.StartsWith("SortButton_") || t.name.StartsWith("FilterButton_")))
                    placed.scale = new Vector2(.86f, .624f);
                else if (t.name == "SortButton" && t.parent && t.parent.name == "SortRoot")
                    placed.scale = new Vector2(.76f, .68f);
                else if (t.parent && t.parent.name == "UIGrid" && t.parent.parent && t.parent.parent.parent &&
                         t.parent.parent.parent.parent && t.parent.parent.parent.parent.name == "E_0_SellCards")
                    placed.scale.x *= .72f;
            }
            // The two sale captions originally touch the bevel of the button.
            if (g == Group.Collection && placed.root.name == "SellButton")
            {
                if (t.name == "Sell") placed = new CollectionPlacement(g, placed.root, 887, 905, .91f);
                if (t.name == "z_SellPriceLabel") placed = new CollectionPlacement(g, placed.root, 887, 905, 1.02f);
            }
            collectionPlacement = placed;
            collectionWidget = t;
            collectionFrame = Time.frameCount;
        }
        return collectionPlacement.destination + Vector2.Scale(p - collectionOrigin, collectionPlacement.scale);
    }

    // Expand the two-row browsing area on the upper display without changing
    // panel-local grid geometry. The frame and table share the same transform,
    // so NGUI's clipping, native drag deltas and pooled hit targets stay aligned.
    sealed class CollectionViewport
    {
        readonly Transform page, bar;
        readonly SLOTUIAnchor frame, table, barAnchor;
        readonly Vector2 frameOffset, tableOffset;
        readonly Vector3 frameScale, tableScale, barPosition, barScale;
        readonly float widthScale;
        const float Magnification = 1.26f;
        const float PixelsPerOffset = 1080f / 640f;
        const float PixelsPerUnit = 1080f * .01f / 11.6f;

        public CollectionViewport(Transform root, SLOTUIAnchor border, SLOTUIAnchor cards, SLOTUIAnchor scroll)
        {
            page = root;
            frame = border;
            table = cards;
            barAnchor = scroll;
            bar = scroll.transform;
            frameOffset = frame.screenOffset;
            tableOffset = table.screenOffset;
            frameScale = frame.transform.localScale;
            tableScale = table.transform.localScale;
            barPosition = bar.localPosition;
            barScale = bar.localScale;
            widthScale = barAnchor.syncWidthScale;
        }

        public bool Current(Transform active)
        {
            return active && active == page && frame && table && barAnchor;
        }

        public void Expand()
        {
            // Clear the trophy counter above the first card. Sell's original
            // frame has a left-centre pivot, Inventory's is top-left.
            var target = new Vector2(52, page.name == "D_0_Inventory" ? -34 : -24);
            frame.screenOffset = target;
            table.screenOffset = target + (tableOffset - frameOffset) * Magnification;
            var scale = new Vector3(Magnification, Magnification, 1);
            frame.transform.localScale = Vector3.Scale(frameScale, scale);
            table.transform.localScale = Vector3.Scale(tableScale, scale);

            // The horizontal bar is parented to LeftPane instead of the table.
            // Apply the same parent-space mapping around the old frame origin.
            var pane = bar.parent.GetComponent<SLOTUIAnchor>();
            var paneOffset = pane.screenOffset;
            var oldOrigin = (frameOffset - paneOffset) * (PixelsPerOffset / PixelsPerUnit);
            var newOrigin = (target - paneOffset) * (PixelsPerOffset / PixelsPerUnit);
            var position = newOrigin + (new Vector2(barPosition.x, barPosition.y) - oldOrigin) * Magnification;
            bar.localPosition = new Vector3(position.x, position.y, barPosition.z);
            barAnchor.syncWidthScale = widthScale * Magnification;
            bar.localScale = Vector3.Scale(barScale, scale);
        }

        public void Restore()
        {
            if (frame)
            {
                frame.screenOffset = frameOffset;
                frame.transform.localScale = frameScale;
            }
            if (table)
            {
                table.screenOffset = tableOffset;
                table.transform.localScale = tableScale;
            }
            if (barAnchor)
            {
                barAnchor.syncWidthScale = widthScale;
                bar.localPosition = barPosition;
                bar.localScale = barScale;
            }
        }
    }

    CollectionViewport collectionViewport;

    void RefreshCollectionViewport()
    {
        var deck = DeckManagerNavigation.GetInstance();
        Transform active = null;
        if (deck && DeckCameraLive())
        {
            var inventory = deck.transform.Find("D_0_Inventory");
            var sell = deck.transform.Find("E_0_SellCards");
            if (inventory && inventory.gameObject.activeInHierarchy) active = inventory;
            else if (sell && sell.gameObject.activeInHierarchy) active = sell;
        }
        RefreshCollectionDetails(deck, active);
        if (collectionViewport != null && collectionViewport.Current(active)) return;
        if (collectionViewport != null) collectionViewport.Restore();
        collectionViewport = null;
        if (!active) return;
        var border = active.Find("CardGrid_Root");
        var cards = active.Find(active.name == "D_0_Inventory" ? "Table" : "CardTable");
        var scroll = active.Find("LeftPane/ScrollBarHorizontal");
        if (!border || !cards || !scroll || !scroll.parent || !scroll.parent.GetComponent<SLOTUIAnchor>()) return;
        var frame = border.GetComponent<SLOTUIAnchor>();
        var table = cards.GetComponent<SLOTUIAnchor>();
        var bar = scroll.GetComponent<SLOTUIAnchor>();
        if (!frame || !table || !bar) return;
        collectionViewport = new CollectionViewport(active, frame, table, bar);
        collectionViewport.Expand();
    }

    void RestoreCollectionViewport()
    {
        RestoreCollectionDetails();
        if (collectionViewport != null) collectionViewport.Restore();
        collectionViewport = null;
        collectionWidget = null;
        collectionPlacement = default(CollectionPlacement);
    }

    // The original "Cards Collected" total includes heroes. Keep those labels
    // intact for single-screen mode. On Thor the upper inventory count should
    // agree with Copies, while Unique cards tracks the playable catalog.
    sealed class CollectionCounts
    {
        readonly System.Collections.Generic.HashSet<string> owned = new System.Collections.Generic.HashSet<string>();
        readonly int[] previous = new int[6];
        readonly int[] counts = new int[6];
        public readonly string[] labels = { "Unique cards", "Copies", "Creatures", "Spells", "Buildings", "Heroes" };
        public readonly string[] values = new string[6];
        CardDataManager catalog;
        int total;
        LanguageCode language;

        public bool Refresh(CardDataManager source, PlayerDeckManager deck, int heroes)
        {
            // GetCards creates a list. Read it once after loading, not on each
            // refresh. It excludes Dweebs and the separate leader database.
            bool changed = catalog != source;
            if (changed)
            {
                catalog = source;
                total = source.GetCards().Count;
            }
            owned.Clear();
            counts[2] = counts[3] = counts[4] = 0;
            foreach (var item in deck.Inventory)
            {
                var form = item == null ? null : item.Form;
                if (form == null || string.IsNullOrEmpty(form.ID) || source.GetCard(form.ID, false) == null) continue;
                switch (form.Type)
                {
                    case CardType.Creature: ++counts[2]; break;
                    case CardType.Spell: ++counts[3]; break;
                    case CardType.Building: ++counts[4]; break;
                    default: continue;
                }
                owned.Add(form.ID);
            }
            counts[0] = owned.Count;
            counts[1] = counts[2] + counts[3] + counts[4];
            counts[5] = heroes;
            var lang = KFFLocalization.ReturnLang();
            if (lang != language || values[0] == null)
            {
                language = lang;
                labels[2] = KFFLocalization.Get("!!DM_BUTTON_CREATURES");
                labels[3] = KFFLocalization.Get("!!DM_BUTTON_SPELLS");
                labels[4] = KFFLocalization.Get("!!DM_BUTTON_BUILDINGS");
                labels[5] = KFFLocalization.Get("!!DM_BUTTON_HEROES");
                changed = true;
            }
            for (int i = 0; i < counts.Length; ++i)
            {
                if (previous[i] == counts[i] && values[i] != null && !(i == 0 && changed)) continue;
                previous[i] = counts[i];
                values[i] = i == 0 ? counts[i] + " / " + total : counts[i].ToString();
                changed = true;
            }
            return changed;
        }
    }

    CollectionCounts collectionCounts;
    Transform countPage;

    void RefreshCollectionCounts(Transform page)
    {
        if (page)
        {
            var db = CardDataManager.Instance;
            var player = PlayerInfoScript.GetInstance();
            if (db == null || !db.Loaded || !player || player.DeckManager == null) page = null;
            else
            {
                if (collectionCounts == null) collectionCounts = new CollectionCounts();
                if (collectionCounts.Refresh(db, player.DeckManager, LeaderManager.Instance.leaders.Count)) repaint = true;
            }
        }
        if (page != countPage) repaint = true;
        countPage = page;
    }

    // Fit a complete row on one line regardless of catalog size or translated
    // tab width. Append both columns to the same NGUI buffers for one draw.
    void CountColumn(string text, float y, bool right, float width)
    {
        int start = verts.size;
        menuFont.Print(text, Color.white, verts, uvs, colors, false, UIFont.SymbolStyle.None, UIFont.Alignment.Left, 0, false);
        if (verts.size == start) return;
        var box = new Bounds(verts.buffer[start], Vector3.zero);
        for (int i = start + 1; i < verts.size; ++i) box.Encapsulate(verts.buffer[i]);
        float scale = Mathf.Min(52f, Mathf.Min(width / Mathf.Max(.01f, box.size.x), 45f / Mathf.Max(.01f, box.size.y)));
        float pivot = right ? box.max.x : box.min.x;
        for (int i = start; i < verts.size; ++i)
        {
            var v = verts.buffer[i];
            verts.buffer[i] = new Vector3((right ? 551f : 105f) + (v.x - pivot) * scale, y - (v.y - box.center.y) * scale, 0);
        }
    }

    static readonly float[] countRows = { 324, 384, 460, 520, 580, 665 };

    void DrawCollectionDetails()
    {
        DrawCollectionSort();
        if (topOrder != 1 || !countPage || !countPage.gameObject.activeInHierarchy || !DeckCameraLive() ||
            !menuFont || !menuFont.material) return;
        Art("PopUpSprite_1", Around(new Vector2(328, 495), 540, 474), true, .78f);
        Art("Frame_Indent", Around(new Vector2(328, 422), 450, 5), true);
        Art("Frame_Indent", Around(new Vector2(328, 622), 450, 5), true);
        verts.Clear(); uvs.Clear(); colors.Clear();
        for (int i = 0; i < countRows.Length; ++i)
        {
            CountColumn(collectionCounts.labels[i], countRows[i], false, i == 0 ? 245 : 280);
            CountColumn(collectionCounts.values[i], countRows[i], true, i == 0 ? 183 : 148);
        }
        if (verts.size == 0 || !menuFont.material.SetPass(0)) return;
        GL.Begin(GL.QUADS);
        GL.Color(ink);
        for (int i = 0; i < verts.size; ++i)
        {
            GL.TexCoord(uvs.buffer[i]);
            GL.Vertex3(verts.buffer[i].x, verts.buffer[i].y, 0);
        }
        GL.End();
    }

    // Keep the current sort off the face of each card. The indicator lives
    // immediately over the corresponding native control, including Edit.
    void DrawCollectionSort()
    {
        if (topOrder < 1 || topOrder > 2 || !DeckCameraLive()) return;
        SortType mode = PlayerDeckManager.GetPrimarySort();
        if (mode == SortType.NONE) return;
        foreach (var item in draws)
        {
            if (item.order != topOrder || (item.group != Group.Collection && item.group != Group.CollectionEdit)) continue;
            if (!(item.widget is UILabel) || item.widget.name != "Label") continue;
            Transform button = item.widget.transform.parent;
            if (!button || button.name != "SortButton") continue;
            var placement = CollectionNode(button);
            if (!placement.root) continue;
            float x = placement.destination.x;
            float y = item.group == Group.CollectionEdit ? 737f : 766f;
            string icon = mode == SortType.RARE ? "UI_Star_Full" : mode == SortType.MP ? "Frame_Cost" :
                          mode == SortType.ATK ? "Combat_Icon_ATK" : mode == SortType.DEF ? "Combat_Icon_DEF" : null;
            if (icon != null)
            {
                Art(icon, Around(new Vector2(x - 119, y), 60, 60));
                x += 34;
            }
            Letter(CWDeckSortButton.SortTitle(mode), Around(new Vector2(x, y), icon == null ? 284 : 221, 46));
            break;
        }
    }

    // Some labels originally sat on cream panels. Restore their exact colour and
    // outline when the game returns to its original single-display layout.
    sealed class DeckCaption
    {
        readonly UILabel label;
        readonly Color face, edge;
        readonly UILabel.Effect style;

        public DeckCaption(Transform parent, string path)
        {
            var child = parent.Find(path);
            label = child ? child.GetComponent<UILabel>() : null;
            if (!label) return;
            face = label.color;
            edge = label.effectColor;
            style = label.effectStyle;
            label.color = Color.white;
            label.effectColor = Color.black;
            label.effectStyle = UILabel.Effect.Outline;
        }

        public void Restore()
        {
            if (!label) return;
            label.color = face;
            label.effectColor = edge;
            label.effectStyle = style;
        }
    }

    sealed class CollectionRows
    {
        readonly Transform grid, page;
        readonly UIFastGrid fast;
        readonly UIGrid heroes;
        readonly UIDraggablePanel drag;
        readonly Vector2 reset;
        readonly Vector3 position, scale;
        readonly int rows;
        readonly float stride;
        readonly bool disableDrag;
        readonly Transform sortButton, sellButton;
        bool hiddenSort, hiddenSale;
        int previousCount = -1;
        GameObject empty;
        UILabel message;
        UISprite emptyIcon;

        public CollectionRows(Transform owner, Transform gridRoot, UIDraggablePanel scroll)
        {
            grid = gridRoot;
            page = owner;
            drag = scroll;
            fast = grid.GetComponent<UIFastGrid>();
            heroes = grid.GetComponent<UIGrid>();
            position = grid.localPosition;
            scale = grid.localScale;
            reset = drag.relativePositionOnReset;
            disableDrag = drag.disableDragIfFits;
            sortButton = page.Find("LeftPane/SortButton");
            sellButton = page.Find("LeftPane/SellButton");
            rows = fast ? fast.maxPerLine : heroes.maxPerLine;
            stride = fast ? fast.cellHeight : heroes.cellHeight;
        }

        public bool Current(Transform owner) { return owner && page == owner && grid && drag; }

        static void HideUnavailable(Transform button, bool hide, ref bool hidden)
        {
            if (!button || hide == hidden) return;
            if (hide && !button.gameObject.activeSelf) return;
            button.gameObject.SetActive(!hide);
            hidden = hide;
        }

        public void Refresh()
        {
            int count = fast ? fast.BoundCount : LeaderManager.Instance.leaders.Count;
            if (count < 0) return;
            var inventory = fast ? grid.GetComponent<CWDeckInventory>() : null;
            HideUnavailable(sortButton, count < 2 || (inventory && inventory.GetShowHeroes()), ref hiddenSort);
            HideUnavailable(sellButton, count == 0, ref hiddenSale);
            if (count == 0 && fast) ShowEmpty();
            else if (empty && empty.activeSelf) empty.SetActive(false);
            if (count == previousCount) return;
            previousCount = count;
            // Large lists keep the original two-row horizontal scroller.
            // Small collections fit entirely, so use the available width.
            bool oneRow = count >= 1 && count <= 4;
            float size = !oneRow ? 1f : count <= 3 ? 1.72f : 1.36f;
            int currentRows = oneRow ? 1 : rows;
            Vector2 anchor = count > 0 && count <= 10 ? new Vector2(.5f, reset.y) : reset;
            bool changed = (fast ? fast.maxPerLine : heroes.maxPerLine) != currentRows ||
                           drag.relativePositionOnReset != anchor || grid.localScale.x != scale.x * size;
            if (!changed) return;
            drag.currentMomentum = Vector3.zero;
            drag.disableDragIfFits = true;
            drag.relativePositionOnReset = anchor;
            grid.localScale = Vector3.Scale(scale, new Vector3(size, size, 1));
            grid.localPosition = position - new Vector3(0, oneRow ? stride * .5f : 0, 0);
            Reflow(currentRows);
        }

        void Reflow(int lines)
        {
            if (fast)
            {
                fast.maxPerLine = lines;
                fast.ReflowBoundItems();
            }
            else if (heroes)
            {
                heroes.maxPerLine = lines;
                if (heroes.isActiveAndEnabled)
                {
                    heroes.Reposition();
                    drag.ResetPosition();
                }
            }
        }

        void ShowEmpty()
        {
            var frame = page.Find("CardGrid_Root/CardGrid_BG");
            if (!frame) return;
            var inventory = grid.GetComponent<CWDeckInventory>();
            var sale = grid.GetComponent<CWDeckSellCards>();
            if (!inventory && !sale) return;
            bool leaders = inventory && inventory.GetShowHeroes();
            var type = inventory ? inventory.panelType : sale.panelType;
            string tab = leaders ? "5_Hero" : type == CardType.Spell ? "2_Spell" :
                         type == CardType.Building ? "3_Building" : "1_Creature";
            var source = page.Find("TopTabs/Tabs/UIGrid/" + tab + "/ScaleRoot/BG");
            var icon = source ? source.GetComponent<UISprite>() : null;
            if (!empty)
            {
                var original = page.Find("LeftPane/SortButton/Label");
                var sample = original ? original.GetComponent<UILabel>() : null;
                if (!sample || !sample.font) return;
                empty = NGUITools.AddChild(frame.parent.gameObject);
                empty.name = "Empty collection";
                empty.layer = frame.gameObject.layer;
                emptyIcon = NGUITools.AddWidget<UISprite>(empty);
                emptyIcon.pivot = UIWidget.Pivot.Center;
                emptyIcon.transform.localPosition = new Vector3(0, 52, 0);
                emptyIcon.transform.localScale = new Vector3(98, 91, 1);
                emptyIcon.depth = 25;
                message = NGUITools.AddWidget<UILabel>(empty);
                message.font = sample.font;
                message.pivot = UIWidget.Pivot.Center;
                message.transform.localScale = new Vector3(43, 43, 1);
                message.transform.localPosition = new Vector3(0, -52, 0);
                message.color = Color.white;
                message.effectStyle = UILabel.Effect.Outline;
                message.effectColor = Color.black;
                message.depth = 26;
            }
            if (!empty.activeSelf) empty.SetActive(true);
            emptyIcon.enabled = icon && icon.atlas;
            if (icon && icon.atlas)
            {
                emptyIcon.atlas = icon.atlas;
                emptyIcon.spriteName = icon.spriteName;
                emptyIcon.color = icon.color;
            }
            string key = leaders ? "!!DM_BUTTON_HEROES" : type == CardType.Spell ? "!!DM_BUTTON_SPELLS" :
                         type == CardType.Building ? "!!DM_BUTTON_BUILDINGS" : "!!DM_BUTTON_CREATURES";
            message.text = KFFLocalization.ReturnLang() != LanguageCode.EN ? KFFLocalization.Get(key) + "  0" :
                           leaders ? "No heroes collected yet" : type == CardType.Spell ? "No spells collected yet" :
                           type == CardType.Building ? "No buildings collected yet" : "No creatures collected yet";
            Vector3 center = frame.localPosition;
            center.x += frame.localScale.x * .5f;
            if (inventory) center.y -= frame.localScale.y * .5f;
            center.z -= 12f;
            empty.transform.localPosition = center;
        }

        public void Restore()
        {
            HideUnavailable(sortButton, false, ref hiddenSort);
            HideUnavailable(sellButton, false, ref hiddenSale);
            if (empty) { empty.SetActive(false); Object.Destroy(empty); }
            if (!grid || !drag) return;
            bool changed = grid.localScale != scale || drag.relativePositionOnReset != reset;
            grid.localPosition = position;
            grid.localScale = scale;
            drag.relativePositionOnReset = reset;
            drag.disableDragIfFits = disableDrag;
            if (changed) Reflow(rows);
        }
    }

    // Sale review is a vertical, five-column UIGrid, unlike the horizontal
    // collection and hero chooser. Center one row without changing card order.
    sealed class SalePreview
    {
        readonly Transform grid;
        readonly UIDraggablePanel drag;
        readonly UIGrid layout;
        readonly Vector3 position, scale;
        readonly Vector2 reset;

        public SalePreview(Transform cells, UIDraggablePanel scroll, UIGrid table, int count)
        {
            grid = cells;
            drag = scroll;
            layout = table;
            position = grid.localPosition;
            scale = grid.localScale;
            reset = drag.relativePositionOnReset;
            float size = count <= 2 ? 1.66f : count == 3 ? 1.5f : count == 4 ? 1.22f : 1f;
            grid.localScale = Vector3.Scale(scale, new Vector3(size, size, 1));
            grid.localPosition = new Vector3(-.5f * (count - 1) * layout.cellWidth * grid.localScale.x, 0, position.z);
            drag.relativePositionOnReset = new Vector2(.5f, .5f);
            drag.currentMomentum = Vector3.zero;
            layout.Reposition();
            drag.ResetPosition();
        }

        public bool Active { get { return grid && grid.gameObject.activeInHierarchy; } }

        public void Restore()
        {
            if (!grid || !drag) return;
            grid.localPosition = position;
            grid.localScale = scale;
            drag.relativePositionOnReset = reset;
            if (layout && layout.isActiveAndEnabled)
            {
                layout.Reposition();
                drag.ResetPosition();
            }
        }
    }

    SalePreview salePreview;

    void RefreshSalePreview(Transform deck)
    {
        if (salePreview != null)
        {
            if (salePreview.Active) return;
            salePreview.Restore();
            salePreview = null;
        }
        var table = deck.Find("E_1_SellConfirm/Table/UITable");
        if (!table || !table.gameObject.activeInHierarchy) return;
        var review = table.GetComponent<CWDeckConfirmSell>();
        var layout = table.GetComponent<UIGrid>();
        var drag = table.parent.GetComponent<UIDraggablePanel>();
        if (!layout || !drag || !review || !review.cardList) return;
        int count = review.cardList.chosenList.Count;
        if (count < 1 || count > layout.maxPerLine || table.childCount != count) return;
        salePreview = new SalePreview(table, drag, layout, count);
    }

    Transform captionRoot;
    DeckCaption[] captions;
    CollectionRows collectionRows;

    void RefreshCollectionDetails(DeckManagerNavigation deck, Transform owner)
    {
        if (!deck || !DeckCameraLive())
        {
            RestoreCollectionDetails();
            return;
        }
        if (captionRoot != deck.transform)
        {
            RestoreCollectionDetails();
            captionRoot = deck.transform;
            captions = new [] {
                new DeckCaption(captionRoot, "B_0_BuildDeck/LeftPane/HeroPanel/Label_BattleDeck"),
                new DeckCaption(captionRoot, "B_1_AddPanel/Buttons/Total/CardsLabel"),
                new DeckCaption(captionRoot, "B_1_AddPanel/Buttons/Total/DeckSize")
            };
        }
        RefreshCollectionCounts(owner);
        RefreshSalePreview(captionRoot);
        var chooser = captionRoot.Find("B_4_SelectHero");
        if (chooser && chooser.gameObject.activeInHierarchy) owner = chooser;
        if (collectionRows != null && !collectionRows.Current(owner))
        {
            collectionRows.Restore();
            collectionRows = null;
        }
        if (!owner) return;
        if (collectionRows == null)
        {
            string path = owner == chooser ? "TableRoot/Table/UITable" :
                owner.name == "D_0_Inventory" ? "Table/Table/UIGrid" : "CardTable/CardTable/UIGrid";
            var root = owner.Find(path);
            if (!root || !root.parent || (!root.GetComponent<UIFastGrid>() && !root.GetComponent<UIGrid>())) return;
            var scroll = root.parent.GetComponent<UIDraggablePanel>();
            if (!scroll) return;
            collectionRows = new CollectionRows(owner, root, scroll);
        }
        collectionRows.Refresh();
    }

    void RestoreCollectionDetails()
    {
        if (salePreview != null) salePreview.Restore();
        salePreview = null;
        if (captions != null) foreach (var caption in captions) caption.Restore();
        captions = null;
        captionRoot = null;
        RefreshCollectionCounts(null);
        if (collectionRows != null) collectionRows.Restore();
        collectionRows = null;
    }
}
#endif
