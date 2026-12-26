using UnityEngine;

public class TipPanelScript : MonoBehaviour
{
	public UILabel HeaderLabel;

	public UILabel MessageLabel;

	public TipContext Context;

	private TipManager tipMgr;

	private Tip tip;

	private void OnEnable()
	{
		tipMgr = TipManager.Instance;
		tip = tipMgr.GetRandomTipWithContext(Context);
		if (tip != null)
		{
			if (HeaderLabel != null)
			{
				HeaderLabel.text = KFFLocalization.Get(tip.Header);
			}
			if (MessageLabel != null)
			{
				MessageLabel.text = LocalBattleGuidance.Message(tip.Message, KFFLocalization.Get(tip.Message));
			}
		}
	}
}

// Keep the original tutorial flow and tip weights. Only the obsolete heart advice changes.
internal static class LocalBattleGuidance
{
	internal static string Message(string id, string original)
	{
		if (!ThorProfile.LocalPlay) return original;
		bool reward;
		switch (id)
		{
		case "B7":
		case "C1":
		case "!!TIP_Battle_End_004":
			reward = false;
			break;
		case "B8":
		case "!!TIP_Battle_End_012":
			reward = true;
			break;
		default:
			return original;
		}

		switch (KFFLocalization.ReturnLang())
		{
		case LanguageCode.DE:
			return reward ? "Bei manchen Missionen gibt es beim ersten Sieg 1.000 Münzen pro Herz."
				: "Kämpfe sind kostenlos. Deine Herzen bleiben bei 5/5.";
		case LanguageCode.ES:
		case LanguageCode.LatAm:
			return reward ? "En algunas misiones, tu primera victoria te da 1000 monedas por corazón."
				: "Las batallas son gratis. Tus corazones se mantienen en 5/5.";
		case LanguageCode.FR:
			return reward ? "Certaines quêtes rapportent 1 000 pièces par cœur à la première victoire."
				: "Les combats sont gratuits. Tes cœurs restent à 5/5.";
		case LanguageCode.IT:
			return reward ? "In alcune missioni, la prima vittoria vale 1.000 monete per cuore."
				: "Le battaglie sono gratis. I tuoi cuori restano a 5/5.";
		case LanguageCode.PT:
			return reward ? "Em algumas missões, a primeira vitória rende 1.000 moedas por coração."
				: "As batalhas são grátis. Seus corações ficam em 5/5.";
		default:
			return reward ? "Some quests give a first-win bonus of 1,000 coins per heart."
				: "Battles are free. Your hearts stay at 5/5.";
		}
	}
}
