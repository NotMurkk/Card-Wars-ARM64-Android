#if THOR_DEVICE_QA && THOR_QA_COLLECTION && UNITY_ANDROID && !UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

// Call from the disposable QA package at the main menu, before the collection opens.
internal static class ThorCollectionProbe
{
    const int Expected = 416;
    const string Marker = "ThorQA.Collection.415.v1";
    static bool attempted;

    internal static void Seed(PlayerInfoScript player)
    {
        if (attempted || Application.identifier != "io.notmurkk.cardwars.thor.qa" || Application.identifier != ThorRuntime.TestId || !ThorProfile.LocalPlay ||
            PlayerPrefs.GetInt(Marker, 0) != 0 || !player || player != PlayerInfoScript.GetInstance()) return;
        var session = SessionManager.GetInstance();
        var menu = MenuController.GetInstance();
        if (!session || !player.IsReady() || !menu || menu.MenuState != MenuController.MenuStates.MainMenu) return;
        var deck = player.DeckManager;
        var cards = CardDataManager.Instance;
        int limit = Math.Min(500, CardBoxManager.Instance.MaxBoxCapacity);
        if (deck == null || deck.Inventory == null || deck.CardCount() == 0 || deck.Decks == null ||
            deck.Decks.Count == 0 || !cards.Loaded || limit == 0) return;
        var gacha = GachaManager.Instance;
        int coins = 0, gems = 0;
        gacha.GetChestCost(false, ref coins, ref gems);
        if (coins <= 0 || gems != 0) return;

        attempted = true;
        var random = UnityEngine.Random.state;
        try
        {
            var unowned = new HashSet<string>(StringComparer.Ordinal);
            foreach (var form in cards.GetCards())
            {
                if (form == null || string.IsNullOrEmpty(form.ID) || form.Rarity < 1 || form.Rarity > 5 ||
                    (form.Type != CardType.Creature && form.Type != CardType.Building && form.Type != CardType.Spell) ||
                    cards.GetCard(form.ID, false) != form || !unowned.Add(form.ID))
                    throw new InvalidOperationException("Invalid playable catalog");
            }
            if (unowned.Count != Expected) throw new InvalidOperationException("Unexpected catalog size");

            // Stage the picks off-profile. Existing duplicates occupy slots, but count once for ownership.
            var staged = new PlayerDeckManager();
            foreach (var item in deck.Inventory)
            {
                if (item == null || item.Form == null || string.IsNullOrEmpty(item.Form.ID) ||
                    cards.GetCard(item.Form.ID, false) != item.Form)
                    throw new InvalidOperationException("Unknown inventory item");
                unowned.Remove(item.Form.ID);
                staged.AddCard(item);
            }
            if (unowned.Count == 0)
            {
                UnityEngine.Debug.Log("ThorQA collection already complete, no changes");
                return;
            }
            int capacity = Math.Max(player.MaxInventory, deck.CardCount() + unowned.Count);
            if (capacity > limit) throw new InvalidOperationException("Insufficient card slots");
            int original = staged.CardCount();
            while (unowned.Count > 1)
            {
                bool complete;
                string id = gacha.PickCoinChest(staged, out complete);
                if (complete || !unowned.Remove(id)) throw new InvalidOperationException("Invalid coin pick");
                staged.AddCard(new CardItem(cards.GetCard(id, false)));
            }
            bool done;
            string last = gacha.PickCoinChest(staged, out done);
            if (done || !unowned.Contains(last) || !gacha.CanAwardCoinChest(staged, last, false))
                throw new InvalidOperationException("Last missing card unavailable");

            // One free slot unless this QA box was already larger. Never rebuild or replace a player deck.
            var additions = staged.Inventory.GetRange(original, staged.CardCount() - original);
            player.MaxInventory = capacity;
            deck.AddCards(additions);
            deck.PrecacheCounts();

            // Use only the local save route and mark success after readback. No upload coroutine.
            string json = player.Serialize();
            session.SetGameStateJson(json);
            if (!string.Equals(json, session.GetGameStateJson(), StringComparison.Ordinal))
                throw new InvalidOperationException("Local readback failed");
            PlayerPrefs.SetInt(Marker, 1);
            PlayerPrefs.Save();
            UnityEngine.Debug.Log("ThorQA collection 415/416 missing=" + last + " added=" + additions.Count +
                " cards=" + deck.CardCount() + " capacity=" + capacity);
        }
        catch (Exception error)
        {
            UnityEngine.Debug.LogError("ThorQA collection stopped: " + error.GetType().Name +
                (error is InvalidOperationException ? " " + error.Message : ""));
        }
        finally
        {
            UnityEngine.Random.state = random;
        }
    }
}
#endif
