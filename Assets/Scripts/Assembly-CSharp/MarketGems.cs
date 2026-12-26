using System.Collections.Generic;
using UnityEngine;

public class MarketGems : MonoBehaviour
{
	public IAPButtonScript[] IAPScripts;

	private UILabel header;
	private IAPButtonScript selected;
	private PurchaseManager.DbProductInfo quote;
	private PlayerInfoScript customer;
	private float confirmAfter;
	private float expires;
	private float nextInput;

#if UNITY_ANDROID && !UNITY_EDITOR
	internal UILabel PreviewHeader => header;
	internal IAPButtonScript PreviewSelection => selected;
	internal PurchaseManager.DbProductInfo PreviewQuote => quote;
#endif

	internal static void ConfigureLocalShop(Transform menu)
	{
		if (!ThorProfile.LocalPlay || menu == null || menu.name != "D_0_MarketMenu") return;
		// Both the obsolete stamina model and an invisible friends hit target
		// occupy the old top slot. Move the entire remaining button hierarchies.
		Transform stamina = menu.Find("ButtonStamina");
		Transform friends = menu.Find("ButtonFriends");
		if (stamina != null) stamina.gameObject.SetActive(false);
		if (friends != null) friends.gameObject.SetActive(false);
		Transform inventory = menu.Find("ButtonInventory");
		Transform gems = menu.Find("ButtonGems");
		if (inventory != null) inventory.localPosition = new Vector3(-105f, -38f, -2f);
		if (gems != null) gems.localPosition = new Vector3(105f, -38f, -2f);

		Transform info = menu.parent != null ? menu.parent.Find("D_0_MarketMenuBottomInfo/InfoBar/Label") : null;
		if (info == null) return;
		string inventoryText = KFFLocalization.Get("!!D_0_INVENTORY").Replace('\n', ' ');
		string gemsText = KFFLocalization.Get("!!D_0_GEMS").Replace('\n', ' ');
		string caption = gemsText == "Gems" ? "Expand your inventory or trade coins for gems"
			: inventoryText + "  /  " + gemsText;
		IAPButtonScript.SetFittedText(info.GetComponent<UILabel>(), caption, 820f, 45f);
	}

	private void SetTitle(string text)
	{
		// Reserve the right side of the frame for the original close button.
		IAPButtonScript.SetFittedText(header, text, 650f, 62f);
	}

	private void ResetTrade()
	{
		if (selected != null) selected.ShowTradePrice();
		selected = null;
		quote = null;
		customer = null;
		expires = 0f;
		SetTitle("Trade coins for gems");
	}

	private void OnDisable()
	{
		if (ThorProfile.LocalPlay) ResetTrade();
	}

	private void OnApplicationPause(bool paused)
	{
		if (paused && ThorProfile.LocalPlay) ResetTrade();
	}

	private void OnApplicationFocus(bool focused)
	{
		if (!focused && ThorProfile.LocalPlay) ResetTrade();
	}

	private void Update()
	{
		if (expires > 0f && (Time.unscaledTime >= expires || selected == null || !selected.isActiveAndEnabled))
			ResetTrade();
	}

	private void Feedback(IAPButtonScript button, string title, string caption)
	{
		selected = button;
		quote = null;
		customer = null;
		expires = Time.unscaledTime + 2f;
		nextInput = Time.unscaledTime + 0.6f;
		SetTitle(title);
		button.ShowTradePrice(caption);
	}

	internal void SelectTrade(IAPButtonScript button, PurchaseManager.DbProductInfo offer)
	{
		float now = Time.unscaledTime;
		if (!ThorProfile.LocalPlay || !isActiveAndEnabled || now < nextInput || offer == null) return;
		PlayerInfoScript player = PlayerInfoScript.GetInstance();
		bool confirm = selected == button && customer == player && quote == offer && now < expires;
		if (confirm && now < confirmAfter) return;
		ResetTrade();
		if (player == null || !player.IsReady())
		{
			Feedback(button, "Store unavailable", "Offline");
			return;
		}
		if (player.Coins < (int)offer.price)
		{
			Feedback(button, KFFLocalization.Get("!!D_3_CARDBOX_NOT_ENOUGH_COINS"), "Too few coins");
			return;
		}
		if (!confirm)
		{
			selected = button;
			customer = player;
			quote = offer;
			confirmAfter = now + 0.45f;
			expires = now + 8f;
			string price = ((int)offer.price).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
			string amount = IAPButtonScript.GemText(offer.gems);
			SetTitle("Trade " + price + " coins for " + amount + "?");
			button.ShowTradePrice(header != null ? "Confirm" : "Confirm " + amount + "\n" + price + " C?");
			return;
		}
		// ResetTrade consumed the pending choice before any player data can change.
		bool complete = Singleton<PurchaseManager>.Instance.ConfirmLocalTrade(offer, player);
		if (complete) Feedback(button, IAPButtonScript.GemText(offer.gems) + " received", "Done");
		else Feedback(button, "Trade unavailable", "Try later");
	}

	private void OnEnable()
	{
		if (ThorProfile.LocalPlay)
		{
			Transform title = transform.Find("Header_Label");
			header = title != null ? title.GetComponent<UILabel>() : null;
			if (header != null)
			{
				header.color = new Color(.094f, .045f, .031f, 1f);
				header.effectStyle = UILabel.Effect.None;
				Vector3 position = title.localPosition;
				position.x = -48f;
				title.localPosition = position;
			}
			ResetTrade();
			if (IAPScripts != null)
				foreach (IAPButtonScript button in IAPScripts)
					if (button != null) button.BindTrade(this);
			return;
		}
		PurchaseManager instance = Singleton<PurchaseManager>.Instance;
		bool allowPurchase = true;
		if (!instance.HasServerProductData)
		{
			allowPurchase = false;
			instance.GetProductData(ProductDataCallback);
		}
		IAPButtonScript[] iAPScripts = IAPScripts;
		foreach (IAPButtonScript iAPButtonScript in iAPScripts)
		{
			iAPButtonScript.Setup(allowPurchase);
		}
		Singleton<AnalyticsManager>.Instance.LogEnterShop();
	}

	private void ProductDataCallback(bool a_Success, List<PurchaseManager.ProductData> a_ProductList, string error)
	{
		if (!a_Success || a_ProductList == null || a_ProductList.Count <= 0)
		{
			return;
		}
		foreach (PurchaseManager.ProductData a_Product in a_ProductList)
		{
		}
		IAPButtonScript[] iAPScripts = IAPScripts;
		foreach (IAPButtonScript iAPButtonScript in iAPScripts)
		{
			iAPButtonScript.Setup();
		}
	}
}
