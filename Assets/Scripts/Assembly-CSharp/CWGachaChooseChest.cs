using UnityEngine;

public class CWGachaChooseChest : MonoBehaviour
{
	public CWGachaController.ChestType activeChest;

	public KeyListController keyListController;

	private static string Shortfall(bool gems, int available, int required)
	{
		string message = KFFLocalization.Get(gems ? "!!D_3_CARDBOX_NOT_ENOUGH_GEMS" : "!!D_3_CARDBOX_NOT_ENOUGH_COINS");
		// The Italian and Portuguese tables have shifted entries here. Their
		// coin error mentions gems and the gem error reports a successful upgrade.
		switch (KFFLocalization.ReturnLang())
		{
		case LanguageCode.IT:
			message = gems ? "Gemme insufficienti!" : "Monete insufficienti!";
			break;
		case LanguageCode.PT:
			message = gems ? "Gemas insuficientes!" : "Moedas insuficientes!";
			break;
		}
		return string.Format("{0}\n{1:N0} / {2:N0}", message, available, required);
	}

	private void OnClick()
	{
		CWGachaController instance = CWGachaController.GetInstance();
		if (!instance.canChooseChest)
		{
			return;
		}
		instance.canChooseChest = false;
		instance.activeChest = activeChest;
		GachaManager instance2 = GachaManager.Instance;
		PlayerInfoScript instance3 = PlayerInfoScript.GetInstance();
		bool local = ThorProfile.LocalPlay;
		bool premium = activeChest == CWGachaController.ChestType.Premium;
		PartyInfo party = local && premium ? instance2.GetCurrentPartyInfo() : null;
		if (local)
		{
			instance.OpenPremiumChestWithKey = false;
			NGUITools.SetActive(instance.keyWindow, false);
			NGUITools.SetActive(instance.noButton, true);
			if (instance3.DeckManager.CardCount() >= instance3.MaxInventory ||
				!instance3.IsReady() || (!premium && instance.OpenPremiumChestForFree))
			{
				instance.normalWindow.SetActive(true);
				instance.gatchaCostLabel.text = instance3.DeckManager.CardCount() >= instance3.MaxInventory
					? KFFLocalization.Get("!!QM_J_DESC") : "Chest unavailable";
				NGUITools.SetActive(instance.yesButton, false);
				NGUITools.SetActive(instance.storeButton, false);
				return;
			}
		}
		if ((!local || (premium && !instance.OpenPremiumChestForFree)) &&
			keyListController != null && !keyListController.IsEmpty() && instance3.IsKeyGatchaUnlocked())
		{
			if (local)
			{
				instance.cardID = null;
				NGUITools.SetActive(instance.storeButton, false);
				NGUITools.SetActive(instance.yesButton, false);
			}
			keyListController.Show();
			NGUITools.SetActive(instance.keyWindow, false);
			NGUITools.SetActive(instance.keyInfoBar, false);
		}
		else
		{
			instance.normalWindow.SetActive(true);
			instance.activeChest = activeChest;
			if (!local) instance.cardID = premium ? instance2.PickPremium() : instance2.PickNormal();
			instance.costCoins = 0;
			instance.costGems = 0;
			instance2.GetChestCost(activeChest == CWGachaController.ChestType.Premium, ref instance.costCoins, ref instance.costGems);
			if (local && (instance.costCoins < 0 || instance.costGems < 0 ||
				(instance.costCoins > 0) == (instance.costGems > 0)))
			{
				instance.gatchaCostLabel.text = "Chest unavailable";
				NGUITools.SetActive(instance.yesButton, false);
				NGUITools.SetActive(instance.storeButton, false);
				return;
			}
			if (instance3.DeckManager.CardCount() >= instance3.MaxInventory)
			{
				NGUITools.SetActive(instance.yesButton, false);
				NGUITools.SetActive(instance.storeButton, false);
				return;
			}
			if (instance.costGems > 0)
			{
				if (!instance.OpenPremiumChestForFree && instance.costGems > instance3.Gems)
				{
					instance.gatchaCostLabel.text = local ? Shortfall(true, instance3.Gems, instance.costGems)
						: string.Format(KFFLocalization.Get("!!ERROR_GATCHACHOOSECHEST_GEMS"), instance.costGems);
					NGUITools.SetActive(instance.yesButton, false);
					NGUITools.SetActive(instance.storeButton, true);
				}
				else
				{
					string text = string.Format(KFFLocalization.Get((activeChest != CWGachaController.ChestType.Premium) ? "!!CONFIRM_GATCHACHOOSECHEST_GEMS_NORMAL" : "!!CONFIRM_GATCHACHOOSECHEST_GEMS_PREMIUM"), instance.costGems, activeChest.ToString());
					if (local && premium && !instance2.PremiumGuaranteesThreeStars(party))
						text = instance.costGems + " " + KFFLocalization.Get(instance.costGems == 1 ? "!!GEM" : "!!GEMS") + "?";
					instance.gatchaCostLabel.text = ((instance.carnivalString != null && !(instance.carnivalString == string.Empty) && activeChest != 0) ? string.Format("[FFEA00]{0}[FFFFFF]: {1}", KFFLocalization.Get(instance.carnivalString), text) : text);
					NGUITools.SetActive(instance.storeButton, false);
					NGUITools.SetActive(instance.yesButton, true);
				}
			}
			else if (instance.costCoins > instance3.Coins)
			{
				instance.gatchaCostLabel.text = local ? Shortfall(false, instance3.Coins, instance.costCoins)
					: string.Format(KFFLocalization.Get("!!ERROR_GATCHACHOOSECHEST_COINS"), instance.costCoins);
				NGUITools.SetActive(instance.yesButton, false);
				NGUITools.SetActive(instance.storeButton, false);
			}
			else
			{
				instance.gatchaCostLabel.text = string.Format(KFFLocalization.Get((activeChest != CWGachaController.ChestType.Premium) ? "!!CONFIRM_GATCHACHOOSECHEST_COINS_NORMAL" : "!!CONFIRM_GATCHACHOOSECHEST_COINS_PREMIUM"), instance.costCoins, activeChest.ToString());
				NGUITools.SetActive(instance.yesButton, true);
				NGUITools.SetActive(instance.storeButton, false);
			}
			if (local && instance.yesButton.activeSelf)
			{
				bool complete = false;
				if (instance.OpenPremiumChestForFree) instance.cardID = "Building_ComfyCave";
				else if (premium) instance.cardID = party != null ? instance2.PickPremium(party.gachaId) : instance2.PickPremium();
				else if (instance.costCoins > 0) instance.cardID = instance2.PickCoinChest(instance3.DeckManager, out complete);
				else instance.cardID = instance2.PickNormal();
				if (string.IsNullOrEmpty(instance.cardID))
				{
					instance.gatchaCostLabel.text = "Chest unavailable";
					NGUITools.SetActive(instance.yesButton, false);
					return;
				}
				if (!premium && instance.costCoins > 0 && KFFLocalization.ReturnLang() == LanguageCode.EN)
				{
					string benefit = complete ? "Your collection is complete.\nYou can now get extra copies."
						: "You'll get a card you don't own.";
					instance.gatchaCostLabel.text = "Open for " + instance.costCoins.ToString("N0") + " coins?\n" + benefit;
				}
				instance.yesButton.GetComponent<CWGachaOpenChest>().Offer(instance, instance3, party, null, complete);
			}
			if (instance.yesButtonTweener != null)
			{
				instance.yesButtonTweener.enabled = instance.OpenPremiumChestForFree;
				if (!instance.yesButtonTweener.enabled)
				{
					instance.yesButtonTweener.Reset();
					instance.yesButtonTweener.Play(true);
					instance.yesButtonTweener.Reset();
					instance.yesButtonTweener.enabled = false;
				}
			}
		}
		instance.flyCardScript.startTr = base.transform;
		switch (activeChest)
		{
		case CWGachaController.ChestType.Normal:
		{
			instance.openAnimScript.target = instance.normalChestAnim;
			instance.openAnimScript.clipName = "NChest_OpenLvl5_0";
			instance.closeAnimScript.target = instance.normalChestAnim;
			instance.closeAnimScript.clipName = "NChest_End";
			UIButtonPlayAnimation[] components2 = instance.openCameraScript.gameObject.GetComponents<UIButtonPlayAnimation>();
			UIButtonPlayAnimation[] array3 = components2;
			foreach (UIButtonPlayAnimation uIButtonPlayAnimation3 in array3)
			{
				uIButtonPlayAnimation3.clipName = "NChest_OpenLvl5_0";
			}
			components2 = instance.closeCameraScript.gameObject.GetComponents<UIButtonPlayAnimation>();
			UIButtonPlayAnimation[] array4 = components2;
			foreach (UIButtonPlayAnimation uIButtonPlayAnimation4 in array4)
			{
				uIButtonPlayAnimation4.clipName = "NChest_End";
			}
			break;
		}
		case CWGachaController.ChestType.Premium:
		{
			instance.openAnimScript.target = instance.premiumChestAnim;
			instance.openAnimScript.clipName = "PChest_OpenLvl5_0";
			instance.closeAnimScript.target = instance.premiumChestAnim;
			instance.closeAnimScript.clipName = "PChest_End";
			UIButtonPlayAnimation[] components = instance.openCameraScript.gameObject.GetComponents<UIButtonPlayAnimation>();
			UIButtonPlayAnimation[] array = components;
			foreach (UIButtonPlayAnimation uIButtonPlayAnimation in array)
			{
				uIButtonPlayAnimation.clipName = "PChest_OpenLvl5_0";
			}
			components = instance.closeCameraScript.gameObject.GetComponents<UIButtonPlayAnimation>();
			UIButtonPlayAnimation[] array2 = components;
			foreach (UIButtonPlayAnimation uIButtonPlayAnimation2 in array2)
			{
				uIButtonPlayAnimation2.clipName = "PChest_End";
			}
			break;
		}
		}
	}
}
