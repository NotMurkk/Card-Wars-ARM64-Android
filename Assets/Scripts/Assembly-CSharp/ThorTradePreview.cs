#if UNITY_ANDROID && !UNITY_EDITOR
using System.Globalization;
using UnityEngine;

public sealed partial class ThorHand
{
    const string TradePreviewRoot = "Trade preview";
    TradePreview tradePreview;

    void RestoreTradePreview()
    {
        if (tradePreview != null && tradePreview.root)
        {
            tradePreview.root.SetActive(false);
            Destroy(tradePreview.root);
        }
        tradePreview = null;
    }

    void SyncTradePreview()
    {
        if (tradePreview != null && !tradePreview.root) tradePreview = null;
        UIWidget source = null;
        if (live && !paused && !hand && topOrder == 3 && ThorProfile.LocalPlay &&
            UIPanel.OnSecondaryDisplay != null && gameAtlas && extraAtlas)
        {
            foreach (var item in draws)
            {
                if (item.group != Group.Exchange || !item.widget || !item.widget.isActiveAndEnabled ||
                    !InScreen(item.origin)) continue;
                source = item.widget;
                break;
            }
        }
        if (!source)
        {
            if (tradePreview != null && tradePreview.root.activeSelf) tradePreview.root.SetActive(false);
            return;
        }

        if (tradePreview == null || !tradePreview.market || !tradePreview.market.isActiveAndEnabled ||
            !source.transform.IsChildOf(tradePreview.market.transform))
        {
            RestoreTradePreview();
            var market = source.GetComponentInParent<MarketGems>();
            if (!market || !market.isActiveAndEnabled || market.name != "D_2_MarketGems_New" ||
                market.gameObject.scene.name != "AdventureTime" || !market.PreviewHeader ||
                !market.PreviewHeader.font || market.IAPScripts == null) return;
            tradePreview = new TradePreview(market, gameAtlas, extraAtlas);
        }

        Collider cursor = null;
        if (focus >= 0 && focus < keys.Count && ControllerFocus(focus) && keys[focus].group == Group.Exchange)
            cursor = keys[focus].col;
        tradePreview.Sync(cursor);
    }

    // Only passive NGUI widgets. The original menu's scale tween owns the
    // lifetime, and the six real buttons retain all input and purchase logic.
    sealed class TradePreview
    {
        internal readonly GameObject root;
        internal readonly MarketGems market;
        readonly UISprite picture;
        readonly UILabel heading, quantity, price, note, coins, gems;
        IAPButtonScript shown;
        PurchaseManager.DbProductInfo shownOffer;
        string shownFeedback;
        int shownCoins, shownGems, shownTotal;
        float nextBalanceCheck;
        bool shownPending;

        internal TradePreview(MarketGems owner, UIAtlas hud, UIAtlas shop)
        {
            market = owner;
            root = NGUITools.AddChild(owner.gameObject);
            root.name = TradePreviewRoot;
            root.SetActive(false);
            Sprite(shop, "GsTitle", 0, 211, 748, 120, -5);
            Sprite(shop, "GsFrame", 0, -65, 1040, 480, -1);
            picture = Sprite(shop, "GsGems", -308, -33, 200, 170, 4);
            Sprite(hud, "UI_Coin_Icon", -101, -174, 74, 74, 4);
            Sprite(hud, "UI_Gem_Icon", 238, -174, 68, 73, 4);
            heading = Label(0, 211);
            heading.color = ink;
            quantity = Label(-308, -199);
            price = Label(142, 38);
            note = Label(142, -65);
            coins = Label(70, -174);
            gems = Label(354, -174);
        }

        UISprite Sprite(UIAtlas atlas, string sprite, float x, float y, float w, float h, int depth)
        {
            var s = NGUITools.AddSprite(root, atlas, sprite);
            s.pivot = UIWidget.Pivot.Center;
            s.depth = depth;
            s.transform.localPosition = new Vector3(x, y, -depth);
            s.transform.localScale = new Vector3(w, h, 1);
            return s;
        }

        UILabel Label(float x, float y)
        {
            var label = NGUITools.AddWidget<UILabel>(root);
            label.font = market.PreviewHeader.font;
            label.pivot = UIWidget.Pivot.Center;
            label.depth = 10;
            label.color = ink;
            label.transform.localPosition = new Vector3(x, y, -10);
            return label;
        }

        IAPButtonScript Choice(Collider cursor)
        {
            IAPButtonScript single = null;
            foreach (var button in market.IAPScripts)
            {
                if (!button || !button.isActiveAndEnabled || button.PreviewOffer == null) continue;
                if (cursor && cursor.gameObject == button.gameObject) return button;
                if (button.PreviewOffer.gems == 1) single = button;
            }
            return market.PreviewSelection ? market.PreviewSelection : single;
        }

        static string Number(int value) => value.ToString("N0", CultureInfo.InvariantCulture);

        internal void Sync(Collider cursor)
        {
            var button = Choice(cursor);
            var player = PlayerInfoScript.GetInstance();
            if (!button || !player || !player.IsReady() || button.PreviewOffer == null)
            {
                if (root.activeSelf) root.SetActive(false);
                return;
            }
            bool selectedHere = button == market.PreviewSelection;
            bool pending = selectedHere && market.PreviewQuote != null;
            var offer = pending ? market.PreviewQuote : button.PreviewOffer;
            // Feedback is the original short-lived receipt or failure message.
            // Never infer a successful sale from a change to the wallet.
            string feedback = selectedHere && !pending ? market.PreviewHeader.text : null;
            // Currency getters decode the wallet. Refresh immediately on any
            // interaction, but avoid decoding on every idle render frame.
            bool unchanged = root.activeSelf && shown == button && shownOffer == offer &&
                shownFeedback == feedback && shownPending == pending;
            if (unchanged && Time.unscaledTime < nextBalanceCheck) return;
            nextBalanceCheck = Time.unscaledTime + 1f;
            int cash = player.Coins, jewels = player.Gems, total = player.GemsAccumulated;
            if (unchanged && shownCoins == cash && shownGems == jewels && shownTotal == total) return;

            shown = button;
            shownOffer = offer;
            shownFeedback = feedback;
            shownPending = pending;
            shownCoins = cash;
            shownGems = jewels;
            shownTotal = total;
            var art = button.transform.parent.Find("Icon");
            var original = art ? art.GetComponent<UISprite>() : null;
            picture.enabled = original && original.atlas;
            if (picture.enabled)
            {
                // The scene's Icon uses low_GUIAtlas_2. Keep the same named
                // artwork on the full-resolution sheet used by its frame.
                picture.spriteName = original.spriteName;
                var size = art.localScale;
                float scale = Mathf.Min(250f / size.x, 218f / size.y);
                picture.transform.localScale = new Vector3(size.x * scale, size.y * scale, 1);
            }

            int cost = (int)offer.price;
            bool enough = cash >= cost;
            bool fits = jewels <= int.MaxValue - offer.gems && total <= int.MaxValue - offer.gems;
            bool preview = feedback == null && enough && fits;
            string title = feedback ?? (!fits ? "Trade unavailable" : !enough ? "Not enough coins" :
                pending ? "Review trade" : "Trade preview");
            bool shortfall = !enough && (feedback == null ||
                feedback == KFFLocalization.Get("!!D_3_CARDBOX_NOT_ENOUGH_COINS"));
            string caption = shortfall ? Number(cost - cash) + " more coins needed" :
                preview ? "Balance after trade" : "Current balance";
            IAPButtonScript.SetFittedText(heading, title, 570, 62);
            IAPButtonScript.SetFittedText(quantity, IAPButtonScript.GemText(offer.gems), 274, 52);
            IAPButtonScript.SetFittedText(price, Number(cost) + " " + KFFLocalization.Get("!!COINS"), 564, 66);
            IAPButtonScript.SetFittedText(note, caption, 560, 43);
            IAPButtonScript.SetFittedText(coins, Number(preview ? cash - cost : cash), 244, 54);
            IAPButtonScript.SetFittedText(gems, Number(preview ? jewels + offer.gems : jewels), 141, 54);
            root.SetActive(true);
        }
    }
}
#endif
