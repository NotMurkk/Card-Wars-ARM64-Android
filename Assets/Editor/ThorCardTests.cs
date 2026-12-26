using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

// Invoked by ThorBuild in edit mode. No scene, player profile or test package required.
public static class ThorCardTests
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance;
    const BindingFlags Global = BindingFlags.NonPublic | BindingFlags.Static;

    public static void Validate()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
            throw new BuildFailedException("Run the Thor hand checks outside play mode.");

        var instance = typeof(GameState).GetField("instance", Global);
        var count = typeof(GameState).GetField("refCount", Global);
        var manager = typeof(CardManagerScript).GetField("g_cardManager", Global);
        var controller = typeof(CWPlayerHandsController).GetField("g_handsController", Global);
        var savedGame = instance.GetValue(null);
        var savedCount = count.GetValue(null);
        var savedManager = manager.GetValue(null);
        var savedController = controller.GetValue(null);
        var random = UnityEngine.Random.state;
        GameObject host = null;
        try
        {
            // The real user-side insert calls CardManager.NewCard. Keep its UI
            // notification isolated from any scene the editor already has open.
            controller.SetValue(null, null);
            host = EditorUtility.CreateGameObjectWithHideFlags("Thor hand validation", HideFlags.HideAndDontSave);
            host.SetActive(false);
            var state = new GameState { CardManager = host.AddComponent<CardManagerScript>() };
            instance.SetValue(null, state);
            // SetDecks also writes global quest statistics. Only seed the fixture's own decks.
            var decks = (Deck[])typeof(GameState).GetField("Decks", Hidden).GetValue(state);
            decks[0] = new Deck();
            decks[1] = new Deck();

            CheckFloopCosts(state);
            CheckRedrawBonus(state);
            Require(GameState.MAX_HAND == 7, "The native tray has seven slots.");
            int cases = 0;
            foreach (var side in new[] { PlayerType.User, PlayerType.Opponent })
            {
                CheckCreatureKills(state, side);
                CheckSphinxDestruction(state, side);
                CheckScore(state, side);
                CheckClonedDeck(state, side);
                for (int size = 0; size <= GameState.MAX_HAND; size++)
                {
                    foreach (Transfer path in Enum.GetValues(typeof(Transfer)))
                    {
                        CheckTransfer(state, side, size, path);
                        cases++;
                    }
                }
            }
            UnityEngine.Debug.Log("THOR_HAND_CHECK: " + cases + " transfer cases with repeat callbacks, both players, cloned decks, empty and recursive spell scoring");
        }
        finally
        {
            if (host) UnityEngine.Object.DestroyImmediate(host);
            instance.SetValue(null, savedGame);
            count.SetValue(null, savedCount);
            manager.SetValue(null, savedManager);
            controller.SetValue(null, savedController);
            UnityEngine.Random.state = random;
        }
    }

    static void CheckFloopCosts(GameState game)
    {
        // Tax Reduction must leave a pre-existing discount or enemy penalty
        // intact after both unsuccessful and successful AI move searches.
        var ai = PlayerType.Opponent;
        var hand = game.GetHand(ai);
        var tax = new SpellCard { ScriptName = "FlatFloopCost", Faction = Faction.Universal, Cost = 0, BaseVal1 = 0 };
        foreach (int previous in new[] { -1, 2 })
        {
            int modifier = previous < 0 ? 1 : -1;
            game.SetFlatFloopCost(ai, previous);
            game.AddFloopCostMod(ai, modifier);
            hand.Clear();
            hand.Add(new CardItem(tax));
            for (int i = 0; i < 2; i++)
            {
                Require(!FlatFloopCost.CanPlay(ai, -1, tax), "Tax Reduction cannot enable another copy of itself");
                Require(game.GetFlatFloopCost(ai) == previous && game.GetFloopCostMod(ai) == modifier,
                    "An unsuccessful AI probe changed FLOOP costs");
            }
            hand.Add(new CardItem(new SpellCard { ScriptName = "SpellScript", Faction = Faction.Universal }));
            Require(FlatFloopCost.CanPlay(ai, -1, tax), "A legal follow-up spell was missed");
            Require(game.GetFlatFloopCost(ai) == previous && game.GetFloopCostMod(ai) == modifier,
                "A successful AI probe changed FLOOP costs");
        }
        hand.Clear();
        var spell = new FlatFloopCost { GameInstance = game, Owner = ai, Data = new CardItem(tax) };
        spell.DoResult(null);
        Require(game.GetFlatFloopCost(ai) == 0 && game.GetFloopCostMod(ai) == 0,
            "Resolving Tax Reduction must set the actual flat cost");
        game.ResetTurnFloopCosts(ai);
        Require(game.GetFlatFloopCost(ai) == -1, "Flat cost survived turn end");

        foreach (var side in new[] { PlayerType.User, PlayerType.Opponent })
        {
            var lane = game.GetLane(side, 1);
            var opposite = lane.OpponentLane;
            var source = new IncreaseFloopCost { GameInstance = game, Owner = side, CurrentLane = lane,
                Data = new CardItem(new CreatureCard { BaseVal1 = 1, FloopCost = 3 }) };
            var target = new CreatureScript { GameInstance = game, Owner = !side, CurrentLane = opposite,
                Data = new CardItem(new CreatureCard { FloopCost = 3 }) };
            lane.FloopMod = 1;
            opposite.FloopMod = -1;
            source.DoResult(source);
            Require(source.DetermineFloopCost() == 4 && target.DetermineFloopCost() == 3,
                "Infinite Figure must change only the enemy cost and retain both lane modifiers");
            game.ResetTurnFloopCosts(side);
            Require(source.DetermineFloopCost() == 4 && target.DetermineFloopCost() == 3,
                "The enemy penalty expired at the caster's turn end");
            game.ResetTurnFloopCosts(!side);
            Require(source.DetermineFloopCost() == 4 && target.DetermineFloopCost() == 2,
                "The enemy penalty must expire at the affected player's turn end");
            lane.FloopMod = opposite.FloopMod = 0;
        }
        UnityEngine.Debug.Log("THOR_FLOOP_CHECK: AI cost probes, spell resolution and both sides' turn resets passed");
    }

    static void CheckRedrawBonus(GameState game)
    {
        var otherBonuses = (int[])typeof(GameState).GetField("BonusPoints", Hidden).GetValue(game);
        foreach (var side in new[] { PlayerType.User, PlayerType.Opponent })
        {
            var enemy = !side;
            var deck = new Deck();
            deck.AddCard(new CardItem(new CreatureCard { ScriptName = "ReturnHandsDrawCardsAddMP", BaseVal1 = 2, BaseVal2 = 2 }));
            var first = new ReturnHandsDrawCardsAddMP { GameInstance = game, Owner = side, Data = deck.GetCard(0) };
            var second = new ReturnHandsDrawCardsAddMP { GameInstance = game, Owner = enemy, Data = deck.Clone().DealCard() };
            game.SetMagicPoints(side, 4);
            game.SetMagicPoints(enemy, 3);
            game.AddBonusPoints(side, 5);
            Require(first.CanFloop() && game.TryQueueRedrawBonus(side, first.Data.Form.BaseVal2),
                "Bad Rose should queue a bonus for its owner");
            Require(!first.CanFloop() && !game.TryQueueRedrawBonus(side, 9) && second.CanFloop(),
                "Bad Rose should block duplicate bonuses for its owner only");
            // Neither source is on the board. Starting the other player's turn
            // must not take the bonus from the removed creature's owner.
            game.ApplyRedrawBonus(enemy);
            Require(game.GetMagicPoints(enemy) == 3 && game.GetMagicPoints(side) == 4 && !first.CanFloop(),
                "A cloned opposing Bad Rose claimed the wrong bonus");
            Require(game.TryQueueRedrawBonus(enemy, second.Data.Form.BaseVal2), "Independent enemy bonus");
            game.ApplyRedrawBonus(side);
            game.ApplyRedrawBonus(side);
            Require(game.GetMagicPoints(side) == 6 && first.CanFloop() && !second.CanFloop(),
                "Bad Rose should pay its caster exactly once");
            game.ApplyRedrawBonus(enemy);
            Require(game.GetMagicPoints(enemy) == 5 && second.CanFloop(), "Independent enemy payout");
            game.TryQueueRedrawBonus(side, 2);
            game.TryQueueRedrawBonus(enemy, 2);
            game.ResetExtraMagicPoints();
            Require(first.CanFloop() && second.CanFloop() && otherBonuses[(int)side] == 5,
                "New-game redraw reset must preserve unrelated point sources");
            game.AddBonusPoints(side, -5);
            game.SetMagicPoints(side, 0);
            game.SetMagicPoints(enemy, 0);
        }
        UnityEngine.Debug.Log("THOR_REDRAW_CHECK: owner, removal, cloned deck, simultaneous bonuses and reset passed");
    }

    static void CheckCreatureKills(GameState game, PlayerType side)
    {
        var lane = game.GetLane(side, 0);
        var opposing = lane.OpponentLane;
        var hand = game.GetHand(side);
        var discard = game.GetDiscardPile(!side);
        hand.Clear();
        discard.Clear();
        var attacker = new CreatureScript { GameInstance = game, Owner = side, CurrentLane = lane, Damage = 6,
            Data = new CardItem(new CreatureCard { BaseATK = 4, BaseDEF = 10, Faction = Faction.Sand }) };
        var victim = new CreatureScript { GameInstance = game, Owner = !side, CurrentLane = opposing,
            Data = new CardItem(new CreatureCard { BaseDEF = 4 }) };
        var pyramid = new HealOnVictory { GameInstance = game, Owner = side, CurrentLane = lane,
            Data = new CardItem(new BuildingCard { BaseVal1 = 5 }) };
        pyramid.StopTriggerEffects(); // Exercise the heal without spawning scene effects.
        lane.Scripts[0] = attacker;
        lane.Scripts[1] = pyramid;
        opposing.Scripts[0] = victim;
        var tome = new AttackCreatureSand { GameInstance = game, Owner = side };
        victim.DamageReduction = 1;
        tome.DoResult(victim);
        Require(victim.Health == 1 && attacker.Damage == 6, "Nonlethal Tome of Ankhs triggered a victory");
        tome.DoResult(victim);
        Require(victim.Health == 0 && attacker.Damage == 1, "A creature kill with Tome of Ankhs missed Sand Pyramid");

        var ghost = new DamageAndTakeCard { GameInstance = game, Owner = side, CurrentLane = lane,
            Data = new CardItem(new CreatureCard { BaseVal1 = 4 }) };
        lane.Scripts[0] = ghost;
        lane.Scripts[1] = null;
        victim.Damage = 0;
        victim.DamageReduction = 5;
        ghost.DoResult(victim);
        Require(victim.Health == 4, "Sphinx failed to block Vamp Ghost damage");
        discard.Add(victim.Data);
        ghost.OnCreatureDied(victim.Data);
        Require(hand.Count == 0 && discard.Count == 1, "Vamp Ghost claimed a later unrelated death");
        discard.Clear();

        victim.Data = new CardItem(new CreatureCard { BaseDEF = 6 });
        victim.DamageReduction = 0;
        victim.DamageFactor = 2f;
        ghost.DoResult(victim);
        Require(victim.Health == 0, "Amplified Vamp Ghost hit should kill");
        discard.Add(victim.Data);
        ghost.OnCreatureDied(victim.Data);
        ghost.OnCreatureDied(victim.Data);
        Require(hand.Count == 1 && hand[0] == victim.Data && discard.Count == 0,
            "A post-mitigation kill must transfer its card exactly once");
        hand.Clear();
        lane.Scripts[0] = opposing.Scripts[0] = null;
    }

    static void CheckSphinxDestruction(GameState game, PlayerType side)
    {
        var lane = game.GetLane(!side, 2);
        var sphinx = new DamageReduction { GameInstance = game, Owner = !side, CurrentLane = lane,
            Data = new CardItem(new BuildingCard { BaseVal1 = 5 }) };
        sphinx.StopTriggerEffects();
        lane.Scripts[1] = sphinx;
        var attacker = new CreatureScript { GameInstance = game, Owner = side, CurrentLane = lane.OpponentLane };
        foreach (var spell in new SpellScript[] { new DestroyHigherRarity(), new DestroyLowerRarity(), new KillLoneOpponent() })
        {
            spell.Owner = side;
            spell.GameInstance = game;
            foreach (int health in new[] { 4, 12 })
            {
                var victim = new CreatureScript { GameInstance = game, Owner = !side, CurrentLane = lane,
                    Data = new CardItem(new CreatureCard { BaseDEF = health }) };
                lane.Scripts[0] = victim;
                sphinx.OnCardEnterPlay(victim);
                victim.TakeDamage(attacker, 6);
                Require(victim.Health == health - 1, "Sphinx should still prevent five points of normal damage");
                spell.DoResult(victim);
                Require(victim.Health == 0 && victim.DamageLastTurn == health - 1 && victim.DamageReduction == 5,
                    spell.GetType().Name + " failed to destroy a shielded target");
                Require(lane.GetCreature() == victim && !victim.MarkedForDeath,
                    "The game's death pass must still own removal and discard");
                sphinx.OnCardLeftPlay(sphinx);
                Require(victim.DamageReduction == 0, "Destruction disturbed Sphinx modifier cleanup");
            }
        }
        lane.Scripts[0] = lane.Scripts[1] = null;
    }

    enum Transfer { Board, Discard, OpponentDiscard, Deck }

    static void CheckTransfer(GameState game, PlayerType side, int size, Transfer path)
    {
        foreach (var player in new[] { side, !side })
        {
            game.GetHand(player).Clear();
            game.GetDiscardPile(player).Clear();
            game.GetCardsInDeck(player).Clear();
        }
        var form = new CreatureCard();
        var item = new CardItem(form);
        var hand = game.GetHand(side);
        for (int i = 0; i < size; i++) hand.Add(new CardItem(form));
        var initial = hand.ToArray();
        var discard = game.GetDiscardPile(side);
        var other = game.GetDiscardPile(!side);
        var deck = game.GetCardsInDeck(side);
        List<CardItem> origin;
        Action resolve;
        switch (path)
        {
            case Transfer.Board:
                origin = discard;
                resolve = () => game.PlaceCardInHand(side, item);
                break;
            case Transfer.Discard:
                origin = discard;
                game.DiscardCard(side, item);
                resolve = () => game.ReturnCardToHand(side, CardType.Creature);
                break;
            case Transfer.OpponentDiscard:
                origin = other;
                game.DiscardCard(!side, item);
                var steal = new DamageAndTakeCard { GameInstance = game, Owner = side };
                var marked = typeof(DamageAndTakeCard).GetField("card", Hidden);
                resolve = () =>
                {
                    // Repeat the original claim, even if the previous callback cleared the mark.
                    marked.SetValue(steal, item);
                    steal.OnCreatureDied(item);
                };
                break;
            default:
                origin = deck;
                game.GetDeck(side).AddCard(item);
                var draw = new RandomCard { GameInstance = game, Owner = side,
                    Data = new CardItem(new SpellCard { BaseVal1 = (int)CardType.Creature }) };
                resolve = () => draw.DoResult(null);
                break;
        }

        bool full = size == GameState.MAX_HAND;
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            resolve();
            string context = path + ", side " + side.IntValue + ", size " + size + ", attempt " + attempt;
            Require(hand.Count == size + (full ? 0 : 1), context + " changed hand size incorrectly");
            for (int i = 0; i < size; i++)
                Require(hand[i] == initial[i], context + " replaced or reordered another card");
            Require(full ? origin.Count == 1 && origin[0] == item : hand[size] == item,
                context + " lost the transferred card");
            Require(deck.Count + discard.Count + other.Count == (full ? 1 : 0) &&
                game.GetHand(!side).Count == 0, context + " left a duplicate or changed ownership");
        }
    }

    static void CheckClonedDeck(GameState game, PlayerType side)
    {
        var original = new Deck();
        original.AddCard(new CardItem(new CreatureCard()));
        var clone = original.Clone();
        var left = original.DealCard();
        var right = clone.DealCard();
        foreach (var player in new[] { side, !side })
        {
            game.GetHand(player).Clear();
            game.GetDiscardPile(player).Clear();
        }
        game.GetHand(!side).Add(left);
        game.DiscardCard(side, right);
        game.ReturnCardToHand(side, CardType.Creature);
        game.ReturnCardToHand(side, CardType.Creature);
        Require(game.GetHand(!side).Count == 1 && game.GetHand(!side)[0] == left &&
            game.GetHand(side).Count == 1 && game.GetHand(side)[0] == right &&
            game.GetDiscardPile(side).Count == 0, "A cloned deck blocked a valid discard transfer");

        // Two death listeners can claim the same discard. The second must see
        // that the first listener already consumed it, even after the hand changes.
        game.GetHand(!side).Clear();
        var steal = new DamageAndTakeCard { GameInstance = game, Owner = !side };
        typeof(DamageAndTakeCard).GetField("card", Hidden).SetValue(steal, right);
        steal.OnCreatureDied(right);
        Require(game.GetHand(!side).Count == 0 && game.GetHand(side).Count == 1,
            "The second death callback claimed a card already returned");
    }

    static void CheckScore(GameState game, PlayerType side)
    {
        var deck = game.GetCardsInDeck(side);
        deck.Clear();
        var form = new SpellCard { ScriptName = "RandomCard", BaseVal1 = (int)CardType.Spell, Cost = 2 };
        var item = new CardItem(form);
        int baseline = game.ScoreBoard() - form.DetermineCost(side) * GameState.ACTION_POINT_VALUE;
        Require(RandomCard.EvaluateLanePlacement(side, null, item) == baseline, "Empty RandomCard score");
        deck.Add(new CardItem(form));
        Require(RandomCard.EvaluateLanePlacement(side, null, item) == baseline, "Recursive RandomCard score");
        deck.Clear();
    }

    static void Require(bool ok, string reason)
    {
        if (!ok) throw new BuildFailedException("Thor hand validation failed. " + reason);
    }
}
