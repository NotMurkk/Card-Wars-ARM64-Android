using System;
using UnityEngine;

public class IAPButtonScript : MonoBehaviour
{
	public string PurchaseID;

	public string PurchaseAndroidID;

	public bool AllowPurchase;

	private string AbstractPurchaseID;

	private KFFNetwork.WWWInfo wwwVerifyPurchase;

	private UIButtonTween SuccessfulPurchase;

	private MarketGems market;
	private PurchaseManager.DbProductInfo offer;
	private UILabel priceLabel;
	private UILabel amountLabel;

#if UNITY_ANDROID && !UNITY_EDITOR
	internal PurchaseManager.DbProductInfo PreviewOffer => offer;
#endif

	internal static void SetFittedText(UILabel label, string value, float width, float maxScale)
	{
		if (label == null) return;
		// This NGUI version can truncate dynamic fonts before shrinkToFit sees
		// the complete string. Measure the full text in the label's parent units.
		label.shrinkToFit = false;
		label.lineWidth = 0;
		label.lineHeight = 0;
		label.maxLineCount = 0;
		label.text = value;
		if (label.font == null || string.IsNullOrEmpty(value)) return;
		Vector2 size = label.font.CalculatePrintedSize(value, label.supportEncoding, label.symbolStyle);
		float scale = Mathf.Min(maxScale, Mathf.Floor(width / Mathf.Max(1f, size.x)));
		label.transform.localScale = new Vector3(scale, scale, 1f);
		label.MarkAsChanged();
	}

	internal void BindTrade(MarketGems owner)
	{
		AllowPurchase = false;
		market = owner;
		// The old panel has one label. The other panels split quantity and cost.
		Transform cost = transform.Find("Gem_Cost");
		Transform amount = transform.parent != null ? transform.parent.Find("Gem_Amount") : null;
		Transform legacy = transform.Find("Label");
		priceLabel = cost != null ? cost.GetComponent<UILabel>() :
			legacy != null ? legacy.GetComponent<UILabel>() : null;
		amountLabel = amount == null ? null : amount.GetComponent<UILabel>();
		offer = null;
		if (owner != null && priceLabel != null && (amountLabel != null || legacy != null))
			offer = Singleton<PurchaseManager>.Instance.LocalOffer(PurchaseAndroidID);
		SetFittedText(amountLabel, offer == null ? "" : GemText(offer.gems), 318f, 50f);
		ShowTradePrice();
	}

	internal static string GemText(int gems)
	{
		return gems + " " + KFFLocalization.Get(gems == 1 ? "!!GEM" : "!!GEMS");
	}

	internal void ShowTradePrice(string prompt = null)
	{
		if (priceLabel == null) return;
		bool split = amountLabel != null;
		if (offer == null) prompt = "Offline";
		else if (prompt == null)
		{
			string cost = ((int)offer.price).ToString("N0", System.Globalization.CultureInfo.InvariantCulture);
			// The split panel names the currency in its header. Keep every digit
			// legible within the green face, even for the seven-digit offers.
			prompt = split ? cost : GemText(offer.gems) + "\n" + cost + " C";
		}
		SetFittedText(priceLabel, prompt, split ? 196f : 134f, split ? 46f : 24f);
	}

	private void Start()
	{
		if (SuccessfulPurchase == null)
		{
			GameObject gameObject = GameObject.Find("G_PlayerStats_GemsPurchased");
			if (gameObject != null)
			{
				SuccessfulPurchase = gameObject.GetComponent<UIButtonTween>();
			}
		}
	}

	public void Setup(bool allowPurchase = true)
	{
		if (ThorProfile.LocalPlay)
		{
			BindTrade(GetComponentInParent<MarketGems>());
			return;
		}
		AllowPurchase = allowPurchase;
		AbstractPurchaseID = PurchaseAndroidID;
		GameObject gameObject = base.gameObject.transform.parent.Find("Gem_Amount").gameObject;
		if ((bool)gameObject)
		{
			UILabel component = gameObject.GetComponent<UILabel>();
			if ((bool)component)
			{
				int gemCountForProductID = Singleton<PurchaseManager>.Instance.GetGemCountForProductID(AbstractPurchaseID);
				if (gemCountForProductID == 1)
				{
					component.text = gemCountForProductID + " " + KFFLocalization.Get("!!GEM");
				}
				else
				{
					component.text = gemCountForProductID + " " + KFFLocalization.Get("!!GEMS");
				}
			}
		}
		gameObject = base.gameObject.transform.Find("Gem_Cost").gameObject;
		if ((bool)gameObject)
		{
			UILabel component2 = gameObject.GetComponent<UILabel>();
			if (component2 != null)
			{
				string Price;
				Singleton<PurchaseManager>.Instance.GetformattedPrice(AbstractPurchaseID, out Price);
				component2.text = ((!AllowPurchase) ? "..." : Price);
			}
		}
	}

	private void OnClick()
	{
		if (ThorProfile.LocalPlay)
		{
			if (market != null && market.isActiveAndEnabled && isActiveAndEnabled && offer != null)
				market.SelectTrade(this, offer);
			return;
		}
		if (AllowPurchase)
		{
			Setup();
			Purchase();
		}
	}

	private void Purchase()
	{
		if (AbstractPurchaseID != null)
		{
			Singleton<PurchaseManager>.Instance.PurchaseProduct(AbstractPurchaseID, PurchaseCallback);
		}
	}

	private void PurchaseCallback(PurchaseManager.ProductPurchaseResult result, PurchaseManager.TransactionData transaction, string err)
	{
		switch (result)
		{
		case PurchaseManager.ProductPurchaseResult.Success:
			wwwVerifyPurchase = Singleton<PurchaseManager>.Instance.VerifyIAPReceipt(transaction, VerifyIAPReceiptCallback);
			break;
		case PurchaseManager.ProductPurchaseResult.Failed:
			break;
		case PurchaseManager.ProductPurchaseResult.Cancelled:
			break;
		}
	}

	private void VerifyIAPReceiptCallback(KFFNetwork.WWWInfo wwwinfo, object resultObj, string err, object para)
	{
		if (wwwVerifyPurchase == wwwinfo || Singleton<PurchaseManager>.Instance.IsAmazon)
		{
			wwwVerifyPurchase = null;
			KFFNetwork.WWWRequestResult wWWRequestResult = resultObj as KFFNetwork.WWWRequestResult;
			if (wWWRequestResult != null && wWWRequestResult.IsValid())
			{
				CompletePurchase();
				Singleton<PurchaseManager>.Instance.ConsumeProduct(AbstractPurchaseID);
			}
		}
	}

	private void CompletePurchase()
	{
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (instance != null)
		{
			instance.Gems += Singleton<PurchaseManager>.Instance.GetGemCountForProductID(AbstractPurchaseID);
			instance.Coins += Singleton<PurchaseManager>.Instance.GetCoinCountForProductID(AbstractPurchaseID);
			float priceForProductID = Singleton<PurchaseManager>.Instance.GetPriceForProductID(AbstractPurchaseID);
			Singleton<AnalyticsManager>.Instance.LogIAPByBattle(AbstractPurchaseID, priceForProductID);
			try
			{
				instance.Save();
			}
			catch (Exception)
			{
			}
		}
		if ((bool)SuccessfulPurchase)
		{
			SuccessfulPurchase.Play(true);
		}
	}
}
