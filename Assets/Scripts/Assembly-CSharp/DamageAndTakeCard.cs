using System;

public class DamageAndTakeCard : CreatureScript
{
	private CardItem card;

	public override bool CanFloop()
	{
		return base.GameInstance.GetCardsInHand(base.Owner) < 7 && GameState.Instance.LaneHasCreature(!base.Owner, base.CurrentLane.OpponentLane.Index);
	}

	public override void Floop()
	{
		card = null;
		TargetList.Add(base.CurrentLane.OpponentLane.GetCreature());
		DoEffect();
	}

	public override void PopulateLaneMods()
	{
		CreatureScript creature = base.CurrentLane.OpponentLane.GetCreature();
		CardScript.LaneMods[(int)(!base.Owner), creature.CurrentLane.Index].DEF = -Math.Min(creature.Health, base.Data.Val1);
	}

	public override bool DoResult(CardScript target)
	{
		CreatureScript creatureScript = target as CreatureScript;
		if (creatureScript == null || creatureScript.Health <= 0) return true;
		creatureScript.TakeDamage(this, base.Data.Val1);
		// The death callback arrives after damage reduction and multipliers.
		// Only the creature actually killed by this hit can be claimed.
		card = creatureScript.Health <= 0 ? target.Data : null;
		return true;
	}

	public override void OnCreatureDied(CardItem deadCard)
	{
		if (deadCard == card)
		{
			base.GameInstance.MoveCardToHand(base.Owner, deadCard, base.GameInstance.GetDiscardPile(!base.Owner));
			card = null;
		}
	}
}
