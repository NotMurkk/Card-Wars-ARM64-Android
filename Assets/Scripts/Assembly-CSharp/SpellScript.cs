public class SpellScript : CardScript
{
	// Explicit destruction bypasses damage modifiers. Leave the creature in its
	// lane for GameState.CheckForDeaths to process its discard and death effects.
	protected static void DestroyCreature(CreatureScript creature)
	{
		int remaining = creature.Health;
		if (remaining > 0)
		{
			creature.Damage += remaining;
			creature.DamageLastTurn = remaining;
		}
	}

	public virtual void Cast()
	{
		CWFloopActionManager.GetInstance().DoEffect(this, base.Owner);
	}
}
