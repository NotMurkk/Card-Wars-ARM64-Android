#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;

public sealed partial class ThorHand
{
    readonly List<Collider> keyChoices = new List<Collider>(5);
    int keyPosition;
    bool chestQuestion, spaceNotice;
    void ReadChestState()
    {
        chestQuestion = false;
        spaceNotice = false;
        foreach (var item in draws)
        {
            if (item.group == Group.InventorySpace && item.layer == 2)
                spaceNotice = true;
            if (item.group == Group.ChestWindow && item.widget is UILabel)
                chestQuestion = true;
        }
    }

    static Rect ClaimBox()
    {
        return new Rect(357, 716, 526, 196);
    }

    static Rect KeyChoiceBox()
    {
        return new Rect(206, 210, 828, 294);
    }

    static Rect KeyPrevious()
    {
        return new Rect(46, 281, 146, 149);
    }

    static Rect KeyNext()
    {
        return new Rect(1048, 281, 146, 149);
    }

    void AddKeyChoices()
    {
        if (topOrder != 4 || chestQuestion || keyChoices.Count == 0)
        {
            keyPosition = 0;
            return;
        }

        keyChoices.Sort((a, b) => a.transform.GetSiblingIndex().CompareTo(b.transform.GetSiblingIndex()));
        keyPosition = Mathf.Clamp(keyPosition, 0, keyChoices.Count - 1);
        var c = keyChoices[keyPosition];
        if (!Enabled(c))
            return;
        var camera = CameraFor(c.gameObject.layer);
        if (!camera)
            return;
        keys.Add(new Key { col = c, top = Project(camera, c.bounds.center), bottom = KeyChoiceBox().center, group = Group.KeyChoice, order = 4 });
    }

    bool StepKey(int d)
    {
        if (topOrder != 4 || chestQuestion || keyChoices.Count < 2)
            return false;
        keyPosition = (keyPosition + (d > 0 ? 1 : -1) + keyChoices.Count) % keyChoices.Count;
        scanAt = 0;
        repaint = true;
        return true;
    }

    void DrawKeyChoice(Key k, bool hot)
    {
        var item = k.col.GetComponent<KeyItemController>();
        if (!item || !item.Label)
            return;
        var r = KeyChoiceBox();
        Letter("Choose a key", new Rect(156, 68, 928, 72), true);
        Art(hot ? "uiButtonGreen" : "uiButtonBlue", r, true);
        Art("UI_Key", new Rect(r.x + 59, r.y + 62, 171, 170));
        Letter(item.Label.text.Replace("\n", " "), new Rect(r.x + 254, r.y + 111, r.width - 306, 61));
        if (keyChoices.Count > 1)
        {
            Art("Deck_ArrowLeft", KeyPrevious());
            Art("Deck_ArrowRight", KeyNext());
        }
    }

    void DrawPrize()
    {
        var menu = CWGachaController.GetInstance();
        if (!menu || string.IsNullOrEmpty(menu.cardID))
            return;
        bool leader = menu.cardID.StartsWith("leader_", System.StringComparison.Ordinal);
        string name = "";
        int stars = 0;
        if (leader)
        {
            LeaderForm hero;
            if (LeaderManager.Instance.leaderForms.TryGetValue(menu.cardID, out hero))
                name = hero.Name;
        }
        else
        {
            var form = CardDataManager.Instance.GetCard(menu.cardID, false);
            if (form != null)
            {
                name = form.Name;
                stars = form.Rarity;
            }
        }

        Letter(leader ? "Leader unlocked" : "Card collected", new Rect(110, 106, 1020, 77), true);
        Art(leader ? "IconLeaders" : "IconInventory", new Rect(470, 237, 300, 228));
        Letter(name, new Rect(130, 490, 980, 62));
        for (int i = 0; i < stars && i < 5; i++)
            Art("UI_Star_Full", Around(new Vector2(620 + 75 * (i - .5f * (stars - 1)), 636), 69, 69));
        var b = ClaimBox();
        Art("uiButtonGreen", b, true);
        Letter("Continue", Around(b.center, 390, 68));
    }

    static bool ChestAction(string name)
    {
        return name == "StoreButton" || name == "YesButton" || name == "NoButton";
    }

    // The upper table shows the actual seasonal chest. On the lower screen
    // the name, payment type and amount form one selectable offer.
    void DrawChestOffer(Key key, ActionArt art, bool hot)
    {
        bool premium = key.col.name == "PremiumChest";
        var menu = CWGachaController.GetInstance();
        if (!menu)
            return;
        if (premium)
        {
            var party = GachaManager.Instance.GetCurrentPartyInfo();
            if (party != null)
            {
                Art("FloopPanel_BG", new Rect(301, 765, 865, 238), true);
                Letter(KFFLocalization.Get(party.title), new Rect(338, 807, 791, 56), true);
                Letter(GachaMenu.Expiry(party), new Rect(338, 895, 791, 46));
            }
        }

        var controller = key.col.GetComponent<CWGachaChooseChest>();
        string amount = null, token = null;
        if (premium && menu.OpenPremiumChestForFree)
            amount = "Free";
        else if (premium && controller && controller.keyListController && !controller.keyListController.IsEmpty() && PlayerInfoScript.GetInstance().IsKeyGatchaUnlocked())
        {
            token = "UI_Key";
            amount = "Use key";
        }
        else
        {
            int coins = 0, gems = 0;
            GachaManager.Instance.GetChestCost(premium, ref coins, ref gems);
            if (coins > 0)
            {
                amount = coins.ToString("N0");
                token = "UI_Coin_Icon";
            }
            else if (gems > 0)
            {
                amount = gems.ToString();
                token = "UI_Gem_Icon";
            }
        }

        var box = art.box;
        float cx = box.center.x;
        Art(hot ? "uiButtonGreen" : "uiButtonBlue", hot ? Pad(box, 8) : box, true);
        Letter(art.word, Around(new Vector2(cx, box.yMin + 91), box.width - 74, 55));
        Art(token ?? "DailyGift", Around(new Vector2(cx, box.center.y + 4), 171, 171));
        if (!string.IsNullOrEmpty(amount))
            Letter(amount, Around(new Vector2(cx, box.yMax - 92), box.width - 103, 66), true);
    }
}
#endif
