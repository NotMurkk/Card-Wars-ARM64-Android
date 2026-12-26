using UnityEngine;

public class CardBoxIncreaseDialog : MonoBehaviour
{
	public GameObject PurchasePanel;

	public UILabel PurchasePromptLabel;

	public string PurchasePromptStringID = "!!D_3_CARDBOX_PURCHASE_PROMPT";

	public UILabel CurrentBoxSizeLabel;

	public UILabel CoinPriceLabel;

	public UILabel GemPriceLabel;

	public UILabel PopupMessageLabel;

	public string InventoryUpdateStringID = "!!D_3_CARDBOX_INVENTORY_UPDATED";

	public string NotEnoughGemsStringID = "!!D_3_CARDBOX_NOT_ENOUGH_GEMS";

	public string NotEnoughCoinsStringID = "!!D_3_CARDBOX_NOT_ENOUGH_COINS";

	public UIButtonTween PoupShowButtonTween;

	public GameObject MaxReachedPanel;

	public UILabel MaxReachedLabel;

	public string MaxReachedStringID = "!!D_3_CARDBOX_MAX_REACHED";

	private CardBoxTier CurrentTier;

	private int displayedCapacity;
	private bool purchasing;
	private int purchaseFrame = -1;

	private static CardBoxTier AvailableTier(int capacity)
	{
		var manager = CardBoxManager.Instance;
		var tier = manager.GetTier(capacity);
		if (tier == null || tier.Gain <= 0 || (long)capacity + tier.Gain > manager.MaxBoxCapacity)
			return null;
		return tier;
	}

	private void OnEnable()
	{
		UpdateDialogInfo();
	}

	private void UpdateDialogInfo()
	{
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (!instance) return;
		displayedCapacity = instance.MaxInventory;
		CurrentTier = AvailableTier(displayedCapacity);
		if (CurrentTier != null)
		{
			if (PurchasePromptLabel != null)
			{
				PurchasePromptLabel.text = string.Format(KFFLocalization.Get(PurchasePromptStringID), CurrentTier.Gain.ToString());
			}
			if (CurrentBoxSizeLabel != null)
			{
				CurrentBoxSizeLabel.text = displayedCapacity.ToString();
			}
			if (CoinPriceLabel != null)
			{
				CoinPriceLabel.text = CurrentTier.CoinPrice.ToString();
			}
			if (GemPriceLabel != null)
			{
				GemPriceLabel.text = CurrentTier.GemPrice.ToString();
			}
			if (PurchasePanel != null)
			{
				PurchasePanel.SetActive(true);
			}
			if (MaxReachedPanel != null)
			{
				MaxReachedPanel.SetActive(false);
			}
		}
		else
		{
			if (MaxReachedLabel != null)
			{
				MaxReachedLabel.text = KFFLocalization.Get(MaxReachedStringID);
			}
			if (MaxReachedPanel != null)
			{
				MaxReachedPanel.SetActive(true);
			}
			if (PurchasePanel != null)
			{
				PurchasePanel.SetActive(false);
			}
		}
	}

	private void DisplayMessage(bool success, GameCurrency currency)
	{
		if (!(PopupMessageLabel != null))
		{
			return;
		}
		if (success)
		{
			PlayerInfoScript instance = PlayerInfoScript.GetInstance();
			PopupMessageLabel.text = string.Format(KFFLocalization.Get(InventoryUpdateStringID), instance.MaxInventory);
			if ((bool)PoupShowButtonTween)
			{
				PoupShowButtonTween.SendMessage("OnClick");
			}
			return;
		}
		if (currency == GameCurrency.Gems)
		{
			PopupMessageLabel.text = KFFLocalization.Get(NotEnoughGemsStringID);
		}
		else
		{
			PopupMessageLabel.text = KFFLocalization.Get(NotEnoughCoinsStringID);
		}
		if ((bool)PoupShowButtonTween)
		{
			PoupShowButtonTween.SendMessage("OnClick");
		}
	}

	private void OnClickGems()
	{
		Purchase(GameCurrency.Gems);
	}

	private void OnClickCoins()
	{
		Purchase(GameCurrency.Coins);
	}

	private bool ReceiptVisible()
	{
		return PoupShowButtonTween && PoupShowButtonTween.tweenTarget &&
			PoupShowButtonTween.tweenTarget.activeInHierarchy;
	}

	private void Purchase(GameCurrency currency)
	{
		// Native touch and controller activation both arrive here. The receipt
		// calls UpdateDialogInfo before its tween actually hides PopupMessage.
		if (!isActiveAndEnabled || !PurchasePanel || !PurchasePanel.activeInHierarchy ||
			purchasing || purchaseFrame == Time.frameCount || ReceiptVisible()) return;

		purchaseFrame = Time.frameCount;
		var player = PlayerInfoScript.GetInstance();
		if (!player) return;
		int capacity = player.MaxInventory;
		var tier = AvailableTier(capacity);
		if (tier == null || capacity != displayedCapacity || tier != CurrentTier)
		{
			// Refresh the quote. Never apply a different price to this click.
			UpdateDialogInfo();
			return;
		}

		bool gems = currency == GameCurrency.Gems;
		int price = gems ? tier.GemPrice : tier.CoinPrice;
		if (price <= 0) return;

		purchasing = true;
		try
		{
			if ((gems ? player.Gems : player.Coins) < price)
			{
				DisplayMessage(false, currency);
				return;
			}
			var stats = CWUpdatePlayerStats.GetInstance();
			if (stats) stats.holdUpdateFlag = false;
			if (gems) player.Gems -= price;
			else player.Coins -= price;
			player.MaxInventory = capacity + tier.Gain;
			player.Save();
			Singleton<AnalyticsManager>.Instance.LogBoxSpacePurchase();
			DisplayMessage(true, currency);
		}
		finally
		{
			// Without a receipt tween there is no completion callback.
			purchasing = false;
			if (isActiveAndEnabled && !ReceiptVisible()) UpdateDialogInfo();
		}
	}

	private void OnTweenFinished()
	{
		UpdateDialogInfo();
	}
}
