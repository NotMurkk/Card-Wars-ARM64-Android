using System.Collections.Generic;

public class FlatFloopCost : SpellScript
{
	private static bool Locked;

	public new static bool CanPlay(PlayerType player, int lane, CardForm card)
	{
		if (Locked)
		{
			return false;
		}
		if (!CardScript.CanPlay(player, lane, card)) return false;
		if (player != PlayerType.Opponent) return true;

		// A legal-move probe is speculative. SetFlatFloopCost also clears the
		// additive modifier, so restore both even if another card fails to score.
		GameState game = GameState.Instance;
		int previousCost = game.GetFlatFloopCost(player);
		int previousModifier = game.GetFloopCostMod(player);
		Locked = true;
		try
		{
			game.SetFlatFloopCost(player, card.BaseVal1);
			return game.HasLegalMove(player);
		}
		finally
		{
			Locked = false;
			game.SetFlatFloopCost(player, previousCost);
			game.AddFloopCostMod(player, previousModifier);
		}
	}

	public new static int EvaluateLanePlacement(PlayerType player, Lane lane, CardItem item)
	{
		List<Lane> lanes = GameState.Instance.GetLanes(player);
		int num = 0;
		foreach (Lane item2 in lanes)
		{
			if (item2.HasCreature())
			{
				CreatureScript creature = item2.GetCreature();
				int num2 = creature.DetermineFloopCost();
				int num3 = creature.Data.Form.BaseVal1 - num2;
				num += num3;
			}
		}
		return GameState.Instance.ScoreBoard() + num * 1 - item.Form.DetermineCost(player) * 1;
	}

	public override void Cast()
	{
		CWFloopActionManager.GetInstance().DoEffect(this, base.Owner);
	}

	public override bool DoResult(CardScript target)
	{
		GameState.Instance.SetFlatFloopCost(base.Owner, base.Data.Form.BaseVal1);
		return true;
	}
}
