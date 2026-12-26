public class SwapATKDEFBuilding : BuildingScript
{
	private CreatureScript affected;
	private int attackDelta;
	private float attackFactor, defenseFactor;

	// Destroy, move and sacrifice scoring temporarily remove the building,
	// then re-enter with effects suppressed. Preserve any buffs gained since
	// it was built instead of swapping those buffs to the other stat.
	private CreatureScript suspended;
	private int savedAttackMod, savedDefenseMod;
	private float savedAttackFactor, savedDefenseFactor;

	public new static int EvaluateLanePlacement(PlayerType player, Lane lane, CardItem item)
	{
		CardScript.ResetMods();
		CreatureScript creature = lane.GetCreature();
		if (creature != null)
		{
			// The ATK getter mutates negative modifiers. Probes must be read-only.
			int attack = (int)((creature.Data.ATK + creature.ATKMod) * creature.ATKFactor);
			int defense = creature.DEF;
			CardScript.LaneMods[(int)player, lane.Index].ATK = System.Math.Max(0, defense) - System.Math.Max(0, attack);
			CardScript.LaneMods[(int)player, lane.Index].DEF = attack - defense;
		}
		CardScript.APMods[(int)player] = -item.Form.DetermineCost(player);
		return CardScript.ScoreBoard(player);
	}

	public override void OnCardEnterPlay(CardScript script)
	{
		CreatureScript creature = CurrentLane.GetCreature();
		if (script != this && script != creature) return;
		if (creature == null || creature.Owner != Owner || creature.CurrentLane != CurrentLane)
		{
			if (script == this) suspended = null;
			return;
		}
		if (affected == creature) return;
		if (affected != null) RemoveSwap();

		// A new status while detached is a fresh swap, not a probe rollback.
		if (!trigger && script == this && suspended == creature &&
			creature.ATKMod == savedAttackMod - attackDelta && creature.DEFMod == savedDefenseMod + attackDelta &&
			creature.ATKFactor == RestoreFactor(savedAttackFactor, defenseFactor, attackFactor) &&
			creature.DEFFactor == RestoreFactor(savedDefenseFactor, attackFactor, defenseFactor))
		{
			creature.ATKMod = savedAttackMod;
			creature.DEFMod = savedDefenseMod;
			creature.ATKFactor = savedAttackFactor;
			creature.DEFFactor = savedDefenseFactor;
		}
		else
		{
			// Swap the unrounded level-scaled stats and their factors as pairs.
			// Reading the displayed integers here would bake in status rounding.
			attackDelta = (creature.Data.DEF + creature.DEFMod) - (creature.Data.ATK + creature.ATKMod);
			attackFactor = creature.ATKFactor;
			defenseFactor = creature.DEFFactor;
			creature.ATKMod += attackDelta;
			creature.DEFMod -= attackDelta;
			creature.ATKFactor = defenseFactor;
			creature.DEFFactor = attackFactor;
		}
		suspended = null;
		affected = creature;
		TriggerEffects();
	}

	public override void OnCardLeftPlay(CardScript script)
	{
		if (affected == null || (script != this && script != affected)) return;
		if (script == this)
		{
			suspended = affected;
			savedAttackMod = affected.ATKMod;
			savedDefenseMod = affected.DEFMod;
			savedAttackFactor = affected.ATKFactor;
			savedDefenseFactor = affected.DEFFactor;
		}
		RemoveSwap();
	}

	private void RemoveSwap()
	{
		// Undo only this building's changes. Buffs and debuffs applied later
		// stay on the stat they targeted, and damage stays on the creature.
		affected.ATKMod -= attackDelta;
		affected.DEFMod += attackDelta;
		affected.ATKFactor = RestoreFactor(affected.ATKFactor, defenseFactor, attackFactor);
		affected.DEFFactor = RestoreFactor(affected.DEFFactor, attackFactor, defenseFactor);
		affected = null;
	}

	private static float RestoreFactor(float current, float applied, float original)
	{
		if (original == applied) return current;
		if (current == applied || applied == 0f) return original;
		return original * (current / applied);
	}
}
