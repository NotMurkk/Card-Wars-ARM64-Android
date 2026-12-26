using System;
using UnityEngine;

public class DailyGiftController : MonoBehaviour
{
	public GameObject[] Wheel;

	public UIButtonTween ShowGiftTween;

	public UIButtonTween AreYouSureTween;

	public UIButtonTween NotEnoughGemsTween;

	public GameObject RefreshTimeBox;

	public UILabel RefreshTime;

	public UILabel GiftLabel;

	public UISprite GiftIcon;

	public UILabel ButtonText;

	public UILabel RetryCost;

	public AudioClip WheelClip;

	public AudioClip RewardClip;

	public float WheelClipPitchRange;

	public float startSpeed = 0.05f;

	public float endSpeed = 0.5f;

	public float speedDuration = 9f;

	public int numCells = 12;

	public GameObject CardObj;

	public GameObject ActivateButton;

	public static int refreshDurationSec = 86400;

	private WheelState State = WheelState.Ready;

	private int CurrentCell;

	private float timer;

	private float currentSpeed;

	private int dailyGiftID;

	private DailyGift dailyGift;

	private int numFreeGifts;

	private int secondsLeft;

	private AudioSource WheelAudioSource;

	private float AudioPitch;

	private string ObsidianCardID;

	private string GoldCardID;

	private string StandardCardID;

	private string ActivateButtonString;

	private bool MetricsGemsSpent;

	private bool localLabels;
	private int displayedCount, displayedPrice, displayedSeconds;
	private string retryFormat;
	private Collider spinCollider;

	private CardItem localCard;
	internal string RevealedGift { get; private set; }
	private PlayerInfoScript retryPlayer;
	private int retryPrice;

	private void OnEnable()
	{
		localLabels = ThorProfile.LocalPlay;
		displayedCount = displayedPrice = displayedSeconds = int.MinValue;
		if (!localLabels || WheelAudioSource == null) return;
		numFreeGifts = InitNumFreeGifts();
		Reset();
	}

	private void OnDisable()
	{
		if (!ThorProfile.LocalPlay) return;
		CancelInvoke("FinishWheel");
		retryPlayer = null;
		localCard = null;
		RevealedGift = null;
		State = WheelState.Ready;
	}

	private static bool FreeSpinAvailable(PlayerInfoScript player)
	{
		return player.LastGiftTimestamp == DateTime.MinValue ||
			(TFUtils.ServerTime - player.LastGiftTimestamp).TotalSeconds >= refreshDurationSec;
	}

	private bool CanStartSpin()
	{
		return isActiveAndEnabled && (State == WheelState.Ready || State == WheelState.Inactive);
	}

	private bool CommitLocalSpin(PlayerInfoScript player, int price)
	{
		if (player == null || player != PlayerInfoScript.GetInstance() ||
			(price == 0) != FreeSpinAvailable(player) || price < 0 ||
			(price != 0 && price != DailyGiftDataManager.Instance.RetyGemCost) ||
			dailyGift == null || dailyGiftID < 0 || dailyGiftID >= numCells ||
			dailyGift != DailyGiftDataManager.Instance.GetGift(dailyGiftID)) return false;
		string id = null;
		switch (dailyGift.Type)
		{
			case "Card normal": id = StandardCardID; break;
			case "Card gold": id = GoldCardID; break;
			case "Card obsidian": id = ObsidianCardID; break;
		}
		if (dailyGift.Type != null && dailyGift.Type.StartsWith("Card") && string.IsNullOrEmpty(id)) return false;
		KeyRingItem unused;
		if (!LocalGiftAward.TryGrant(player, dailyGift.Type, dailyGift.Quantity, price, id, out localCard, out unused))
			return false;
		if (price == 0)
		{
			if (player.LastGiftTimestamp == DateTime.MinValue)
			{
				player.DailyGiftTimestamp = TFUtils.ServerTime;
				player.NumUsedFreeGifts = -1;
			}
			player.LastGiftTimestamp = TFUtils.ServerTime;
			player.NumUsedFreeGifts++;
		}
		numFreeGifts = 0;
		player.Save();
		return true;
	}

	private void StartLocalSpin(PlayerInfoScript player, int price)
	{
		if (!CanStartSpin() || player == null) return;
		retryPlayer = null;
		Reset();
		State = WheelState.Active;
		if (CommitLocalSpin(player, price)) return;
		State = WheelState.Ready;
		numFreeGifts = FreeSpinAvailable(player) ? 1 : 0;
		if (CardObj != null) CardObj.SetActive(false);
		if (GiftIcon != null) GiftIcon.enabled = false;
		if (GiftLabel != null) GiftLabel.text = LocalGiftAward.Failure(player);
		if (ShowGiftTween != null) ShowGiftTween.Play(true);
	}

	private void Start()
	{
		numFreeGifts = InitNumFreeGifts();
		Reset();
		WheelAudioSource = GetComponent<AudioSource>();
		AudioPitch = WheelAudioSource.pitch;
		ActivateButtonString = KFFLocalization.Get(ButtonText.text);
		if (localLabels && RetryCost != null) retryFormat = KFFLocalization.Get(RetryCost.text);
	}

	private void Update()
	{
		if (null != ActivateButton)
		{
			bool available = State == WheelState.Ready || State == WheelState.Inactive;
			if (!localLabels) ActivateButton.GetComponent<Collider>().enabled = available;
			else
			{
				if (spinCollider == null || spinCollider.gameObject != ActivateButton)
					spinCollider = ActivateButton.GetComponent<Collider>();
				if (spinCollider != null && spinCollider.enabled != available) spinCollider.enabled = available;
			}
		}
		switch (State)
		{
		case WheelState.Active:
		{
			timer -= Time.deltaTime;
			float num = Time.deltaTime * (endSpeed - startSpeed) / speedDuration;
			currentSpeed += num;
			if (currentSpeed > endSpeed)
			{
				currentSpeed = endSpeed;
			}
			if (timer <= 0f)
			{
				if (CurrentCell > -1)
				{
					Wheel[CurrentCell].transform.Find("Highlight").gameObject.SetActive(false);
				}
				CurrentCell = (CurrentCell + 1) % numCells;
				Wheel[CurrentCell].transform.Find("Highlight").gameObject.SetActive(true);
				if ((bool)WheelAudioSource && (bool)WheelClip)
				{
					WheelAudioSource.pitch = AudioPitch + UnityEngine.Random.Range(0f - WheelClipPitchRange, WheelClipPitchRange);
					SLOTGameSingleton<SLOTAudioManager>.GetInstance().PlaySound(WheelAudioSource, WheelClip);
				}
				timer = currentSpeed;
			}
			if (CurrentCell == dailyGiftID && currentSpeed == endSpeed)
			{
				Invoke("FinishWheel", 0.5f);
				State = WheelState.Finished;
			}
			break;
		}
		}
		if (localLabels)
		{
			RefreshLocalLabels();
			return;
		}
		if ((bool)ButtonText)
		{
			ButtonText.text = ActivateButtonString.Replace("<Val1>", numFreeGifts.ToString());
		}
		if ((bool)RetryCost)
		{
			RetryCost.text = RetryCost.text.Replace("<Val1>", DailyGiftDataManager.Instance.RetyGemCost.ToString());
		}
		UpdateTime();
	}

	private void RefreshLocalLabels()
	{
		// Check the actual clock every frame, including after a suspend or
		// claim. Only rebuild text when the value on screen changes.
		PlayerInfoScript player = PlayerInfoScript.GetInstance();
		if (player == null) return;
		DateTime last = player.LastGiftTimestamp;
		double elapsed = (TFUtils.ServerTime - last).TotalSeconds;
		bool free = last == DateTime.MinValue || elapsed >= refreshDurationSec;
		numFreeGifts = free ? 1 : 0;
		if (ButtonText != null && displayedCount != numFreeGifts)
		{
			ButtonText.text = ActivateButtonString.Replace("<Val1>", numFreeGifts.ToString());
			displayedCount = numFreeGifts;
		}
		int price = DailyGiftDataManager.Instance.RetyGemCost;
		if (RetryCost != null && displayedPrice != price)
		{
			if (retryFormat == null) retryFormat = KFFLocalization.Get(RetryCost.text);
			RetryCost.text = retryFormat.Replace("<Val1>", price.ToString());
			displayedPrice = price;
		}
		int remaining = free ? 0 : (int)Math.Min(int.MaxValue, Math.Ceiling(refreshDurationSec - elapsed));
		if (remaining == displayedSeconds) return;
		displayedSeconds = remaining;
		if (!free && RefreshTime != null) RefreshTime.text = TimeSpan.FromSeconds(remaining).ToString();
		if (RefreshTimeBox != null && RefreshTimeBox.activeSelf == free) RefreshTimeBox.SetActive(!free);
	}

	private void UpdateTime()
	{
		DateTime lastGiftTimestamp = PlayerInfoScript.GetInstance().LastGiftTimestamp;
		int num = (int)(TFUtils.ServerTime - lastGiftTimestamp).TotalSeconds;
		int num2 = refreshDurationSec - num;
		if (secondsLeft > 0 && num2 <= 0)
		{
			numFreeGifts = 1;
		}
		secondsLeft = num2;
		if (num2 < 0)
		{
			RefreshTimeBox.SetActive(false);
			return;
		}
		TimeSpan timeSpan = new TimeSpan((long)num2 * 10000000L);
		if (RefreshTime != null)
		{
			RefreshTime.text = timeSpan.ToString();
		}
		RefreshTimeBox.SetActive(true);
	}

	public static int TimeToNextDailyGift()
	{
		DateTime lastGiftTimestamp = PlayerInfoScript.GetInstance().LastGiftTimestamp;
		int num = (int)(TFUtils.ServerTime - lastGiftTimestamp).TotalSeconds;
		int val = refreshDurationSec - num;
		return Math.Max(0, val);
	}

	private int InitNumFreeGifts()
	{
		if (ThorProfile.LocalPlay) return FreeSpinAvailable(PlayerInfoScript.GetInstance()) ? 1 : 0;
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		DateTime lastGiftTimestamp = instance.LastGiftTimestamp;
		if (lastGiftTimestamp != DateTime.MinValue)
		{
			return ((int)(TFUtils.ServerTime - lastGiftTimestamp).TotalSeconds / refreshDurationSec > 0) ? 1 : 0;
		}
		instance.DailyGiftTimestamp = TFUtils.ServerTime;
		instance.NumUsedFreeGifts = -1;
		instance.Save();
		return 1;
	}

	private void Reset()
	{
		RevealedGift = null;
		State = WheelState.Ready;
		CurrentCell = -1;
		currentSpeed = startSpeed;
		timer = currentSpeed;
		GachaManager instance = GachaManager.Instance;
		ObsidianCardID = instance.PickDailyGift(Quality.Obsidian);
		GoldCardID = instance.PickDailyGift(Quality.Gold);
		StandardCardID = instance.PickDailyGift(Quality.Standard);
		int num = 0;
		GameObject[] wheel = Wheel;
		foreach (GameObject gameObject in wheel)
		{
			gameObject.transform.Find("Highlight").gameObject.SetActive(false);
			UISprite component = gameObject.transform.Find("Icon").GetComponent<UISprite>();
			UILabel component2 = gameObject.transform.Find("Label_Item_Val").GetComponent<UILabel>();
			DailyGift gift = DailyGiftDataManager.Instance.GetGift(num);
			component.spriteName = gift.Icon;
			if (ThorProfile.LocalPlay) IAPButtonScript.SetFittedText(component2, gift.Quantity.ToString("N0"), 102f, 30f);
			else component2.text = gift.Quantity.ToString();
			num++;
		}
		PickGift();
	}

	private void FinishWheel()
	{
		if (ThorProfile.LocalPlay)
		{
			if (State != WheelState.Finished || !isActiveAndEnabled) return;
			State = WheelState.Inactive;
			if (GiftIcon != null) GiftIcon.enabled = true;
		}
		if ((bool)CardObj)
		{
			if (dailyGift.Type.StartsWith("Card"))
			{
				CardObj.SetActive(true);
			}
			else
			{
				CardObj.SetActive(false);
			}
		}
		if (GiftLabel != null)
		{
			GiftLabel.text = (ThorProfile.LocalPlay ? dailyGift.Quantity.ToString("N0") : dailyGift.Quantity.ToString())
				+ " " + KFFLocalization.Get(dailyGift.Name);
		}
		if (GiftIcon != null)
		{
			GiftIcon.spriteName = dailyGift.Icon;
		}
		if (ShowGiftTween != null)
		{
			if ((bool)WheelAudioSource && (bool)RewardClip)
			{
				SLOTGameSingleton<SLOTAudioManager>.GetInstance().PlaySound(WheelAudioSource, RewardClip);
			}
			ShowGiftTween.Play(true);
		}
		if (ThorProfile.LocalPlay)
		{
			// Settlement happens before the animation. Only expose the prize
			// once the original wheel has finished revealing it.
			RevealedGift = localCard != null && localCard.Form != null ? localCard.Form.Name :
				GiftLabel != null ? GiftLabel.text : null;
			if (localCard != null && CardObj != null) FillCardInfo(CardObj, localCard);
			localCard = null;
			var stats = CWUpdatePlayerStats.GetInstance();
			if (stats != null) stats.holdUpdateFlag = false;
		}
		else GrantGift();
		if (CurrentCell > -1)
		{
			Wheel[CurrentCell].transform.Find("Highlight").gameObject.SetActive(false);
		}
		State = WheelState.Inactive;
	}

	public void FillCardInfo(GameObject obj, CardItem card)
	{
		obj.SetActive(true);
		UISprite[] componentsInChildren = obj.GetComponentsInChildren<UISprite>(true);
		FactionData factionData = FactionManager.Instance.GetFactionData(card.Form.Faction);
		Color factionColor = factionData.FactionColor;
		UISprite[] array = componentsInChildren;
		foreach (UISprite uISprite in array)
		{
			switch (uISprite.name)
			{
			case "Card_Art":
				SQUtils.SetIcon(uISprite.gameObject, card.Form.IconAtlas, card.Form.SpriteName, Color.white);
				break;
			case "Card_Frame_Gold":
				uISprite.spriteName = card.Form.GetCardQualityFrameSprite();
				uISprite.enabled = uISprite.spriteName.Length > 0;
				break;
			case "Card_Frame":
				uISprite.enabled = true;
				SQUtils.SetIcon(uISprite.gameObject, factionData.CardFrameAtlas, factionData.CardFrameSprite, factionData.CardFrameColor);
				break;
			case "Icon_ATK":
			case "Icon_DEF":
				uISprite.enabled = ((card.Form.Type == CardType.Creature) ? true : false);
				break;
			case "Frame_ATK":
			case "Frame_DEF":
			{
				Color color2 = Color.Lerp(factionColor, Color.white, 0.5f);
				uISprite.color = color2;
				uISprite.enabled = ((card.Form.Type == CardType.Creature) ? true : false);
				break;
			}
			case "Icon_FACT":
				uISprite.spriteName = factionData.LandscapeIcon;
				uISprite.enabled = uISprite.spriteName.Length > 0;
				break;
			case "Icon_Magic":
				uISprite.enabled = true;
				break;
			case "BG_Name":
			case "BG_Type":
			{
				uISprite.enabled = true;
				Color color = Color.Lerp(factionColor, Color.white, 0.5f);
				uISprite.color = color;
				break;
			}
			case "star1":
				uISprite.enabled = card.Form.Rarity >= 1;
				break;
			case "star2":
				uISprite.enabled = card.Form.Rarity >= 2;
				break;
			case "star3":
				uISprite.enabled = card.Form.Rarity >= 3;
				break;
			case "star4":
				uISprite.enabled = card.Form.Rarity >= 4;
				break;
			case "star5":
				uISprite.enabled = card.Form.Rarity >= 5;
				break;
			case "ATK_BG":
				uISprite.enabled = card.Form.Type == CardType.Creature;
				break;
			case "HPBarFront":
				uISprite.enabled = card.Form.Type == CardType.Creature;
				break;
			}
		}
		UILabel[] componentsInChildren2 = obj.GetComponentsInChildren<UILabel>(true);
		UILabel[] array2 = componentsInChildren2;
		foreach (UILabel uILabel in array2)
		{
			switch (uILabel.name)
			{
			case "ATK_Label":
				uILabel.enabled = true;
				uILabel.text = ((card.Form.Type != 0) ? string.Empty : card.ATK.ToString());
				break;
			case "Cost_Label":
				uILabel.color = new Color(0.9098039f, 0.6156863f, 0.99607843f);
				uILabel.enabled = true;
				uILabel.text = card.Form.Cost.ToString();
				break;
			case "Floop_Cost_Label":
				uILabel.enabled = true;
				uILabel.text = ((card.Form.Type != 0) ? string.Empty : card.Form.FloopCost.ToString());
				break;
			case "Floop_Desc_Label":
				uILabel.enabled = true;
				uILabel.text = ((card.Form.Type != 0) ? string.Empty : card.Form.RawDescription.ToString());
				break;
			case "DEF_Label":
				uILabel.enabled = true;
				uILabel.text = ((card.DEF != 0) ? card.DEF.ToString() : string.Empty);
				break;
			case "Floop_Label":
				uILabel.enabled = true;
				uILabel.text = ((card.Form.Type != 0) ? string.Empty : card.Form.CostDescription);
				break;
			case "Desc_Label":
				uILabel.enabled = true;
				uILabel.text = card.Description;
				break;
			case "Name_Label":
				uILabel.enabled = true;
				uILabel.text = card.Form.Name;
				break;
			case "Faction_Label":
				uILabel.enabled = true;
				uILabel.text = card.Form.Faction.ToString();
				break;
			case "Type_Label":
				uILabel.enabled = true;
				uILabel.text = KFFLocalization.Get("!!" + card.Form.Type.ToString().ToUpper());
				break;
			case "LevelNum_Label":
				uILabel.enabled = true;
				uILabel.text = card.Level.ToString();
				break;
			}
		}
		UITexture[] componentsInChildren3 = obj.GetComponentsInChildren<UITexture>(true);
		string text = ((card.Form.Type == CardType.Creature) ? ("Creatures/" + card.Form.Faction.ToString() + "/") : ((card.Form.Type == CardType.Building) ? "Buildings/" : ((card.Form.Type != CardType.Spell) ? string.Empty : "Spells/")));
		UITexture[] array3 = componentsInChildren3;
		foreach (UITexture uITexture in array3)
		{
			switch (uITexture.name)
			{
			case "Card_Art":
			{
				uITexture.enabled = true;
				Texture2D mainTexture = SLOTGameSingleton<SLOTResourceManager>.GetInstance().LoadResource("Textures/CardArt/" + text + card.Form.SpriteName) as Texture2D;
				uITexture.mainTexture = mainTexture;
				break;
			}
			case "Card_Art_Glimmer":
			case "Card_Glimmer":
				if (card != null && card.Form != null && card.Form.HasGlimmer())
				{
					uITexture.enabled = true;
					uITexture.gameObject.SetActive(true);
				}
				else
				{
					uITexture.gameObject.SetActive(false);
				}
				break;
			}
		}
	}

	private void PickGift()
	{
		dailyGiftID = DailyGiftDataManager.Instance.PickGift();
		dailyGift = DailyGiftDataManager.Instance.GetGift(dailyGiftID);
	}

	private void GrantGift()
	{
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		CWUpdatePlayerStats instance2 = CWUpdatePlayerStats.GetInstance();
		if (instance2 != null)
		{
			instance2.holdUpdateFlag = false;
		}
		CardObj.SetActive(false);
		switch (dailyGift.Type)
		{
		case "Coins":
			instance.Coins += dailyGift.Quantity;
			break;
		case "Gems":
			instance.Gems += dailyGift.Quantity;
			break;
		case "Trophies":
			instance.TotalTrophies += dailyGift.Quantity;
			break;
		case "Hearts":
			instance.Stamina += dailyGift.Quantity;
			break;
		case "Card normal":
		{
			CardItem card = new CardItem(CardDataManager.Instance.GetCard(StandardCardID));
			FillCardInfo(CardObj, card);
			instance.DeckManager.AddCard(card);
			break;
		}
		case "Card gold":
		{
			CardItem card = new CardItem(CardDataManager.Instance.GetCard(GoldCardID));
			FillCardInfo(CardObj, card);
			instance.DeckManager.AddCard(card);
			break;
		}
		case "Card obsidian":
		{
			CardItem card = new CardItem(CardDataManager.Instance.GetCard(ObsidianCardID));
			FillCardInfo(CardObj, card);
			instance.DeckManager.AddCard(card);
			break;
		}
		}
		instance.Save();
		if (MetricsGemsSpent)
		{
			MetricsGemsSpent = false;
			Singleton<AnalyticsManager>.Instance.LogExtraDailySpinPurchase(DailyGiftDataManager.Instance.RetyGemCost);
		}
	}

	private void OnConfirm()
	{
		if (ThorProfile.LocalPlay)
		{
			if (!CanStartSpin()) return;
			PlayerInfoScript player = PlayerInfoScript.GetInstance();
			if (player == null || !player.IsReady()) return;
			if (FreeSpinAvailable(player)) StartLocalSpin(player, 0);
			else if (AreYouSureTween != null)
			{
				retryPlayer = player;
				retryPrice = DailyGiftDataManager.Instance.RetyGemCost;
				AreYouSureTween.Play(true);
			}
			return;
		}
		if (State != 0)
		{
			if (numFreeGifts > 0)
			{
				OnActivate();
			}
			else if (AreYouSureTween != null)
			{
				AreYouSureTween.Play(true);
			}
		}
	}

	public void CheckGems()
	{
		if (ThorProfile.LocalPlay)
		{
			var player = retryPlayer;
			retryPlayer = null;
			if (!CanStartSpin() || player == null || player != PlayerInfoScript.GetInstance() ||
				retryPrice <= 0 || retryPrice != DailyGiftDataManager.Instance.RetyGemCost) return;
			if (FreeSpinAvailable(player)) StartLocalSpin(player, 0);
			else if (player.Gems >= retryPrice) StartLocalSpin(player, retryPrice);
			else if (NotEnoughGemsTween != null) NotEnoughGemsTween.Play(true);
			return;
		}
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (instance.Gems - DailyGiftDataManager.Instance.RetyGemCost < 0)
		{
			if (NotEnoughGemsTween != null)
			{
				NotEnoughGemsTween.Play(true);
			}
		}
		else
		{
			OnActivate();
		}
	}

	private void OnActivate()
	{
		if (ThorProfile.LocalPlay) return;
		Reset();
		State = WheelState.Active;
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (numFreeGifts > 0)
		{
			numFreeGifts--;
			instance.LastGiftTimestamp = TFUtils.ServerTime;
			instance.NumUsedFreeGifts++;
		}
		else
		{
			instance.Gems -= DailyGiftDataManager.Instance.RetyGemCost;
			MetricsGemsSpent = true;
		}
	}
}

// Synchronous settlement shared by the offline wheel and calendar. The caller
// validates its claim first, then saves the claim and the award together.
internal static class LocalGiftAward
{
	// Convert at load so the same quantity, name and icon drive the preview,
	// the reward panel and the actual inventory update.
	internal static int CoinReplacement(string type, int quantity)
	{
		return ThorProfile.LocalPlay && type == "Hearts" && quantity > 0 && quantity <= int.MaxValue / 1000
			? quantity * 1000 : 0;
	}

	internal static bool TryGrant(PlayerInfoScript player, string type, int quantity, int price,
		string pickedCard, out CardItem card, out KeyRingItem key)
	{
		card = null;
		key = null;
		if (!ThorProfile.LocalPlay || player == null || !player.IsReady() || string.IsNullOrEmpty(type) ||
			price < 0 || player.Gems < price || quantity <= 0) return false;

		if (type.StartsWith("Card ", StringComparison.Ordinal))
		{
			if (quantity != 1 || player.DeckManager.CardCount() >= player.MaxInventory) return false;
			string id = type.Substring(5).Trim();
			if (pickedCard != null) id = pickedCard;
			else switch (id)
			{
				case "normal": id = GachaManager.Instance.PickColumn("DailyGiftStandard"); break;
				case "gold": id = GachaManager.Instance.PickColumn("DailyGiftGold"); break;
				case "obsidian": id = GachaManager.Instance.PickColumn("DailyGiftObsidian"); break;
				case "halloween": id = GachaManager.Instance.PickColumn("DailyGiftHalloween"); break;
			}
			if (string.IsNullOrEmpty(id)) return false;
			CardForm form = CardDataManager.Instance.GetCard(id, false);
			if (form == null) return false;
			card = new CardItem(form);
			player.DeckManager.AddCard(card);
		}
		else if (type.StartsWith("Key ", StringComparison.Ordinal))
		{
			if (quantity != 1) return false;
			key = KeyRingDataManager.Instance.GetKeyRingItem(type.Substring(4).Trim());
			if (key == null || player.GachaKeys == null) return false;
			var keys = player.GachaKeys._GachaKeys;
			if (keys != null)
			{
				foreach (var held in keys)
					if (held == null || (held.Type == key.Type && (held.Count < 0 || held.Count == int.MaxValue))) return false;
			}
			player.GachaKeys.AddKey(key.Type);
		}
		else switch (type)
		{
			case "Gems":
				if (player.Gems - price > int.MaxValue - quantity || player.GemsAccumulated > int.MaxValue - quantity) return false;
				player.Gems -= price;
				player.Gems += quantity;
				return true;
			case "Coins":
				if (player.Coins > int.MaxValue - quantity || player.CoinsAccumulated > int.MaxValue - quantity) return false;
				player.Coins += quantity;
				break;
			case "Trophies":
				if (player.TotalTrophies > int.MaxValue - quantity) return false;
				player.TotalTrophies += quantity;
				break;
			default: return false;
		}
		if (price != 0) player.Gems -= price;
		return true;
	}

	internal static string Failure(PlayerInfoScript player)
	{
		return player != null && player.DeckManager.CardCount() >= player.MaxInventory
			? KFFLocalization.Get("!!QM_J_DESC") : "Reward unavailable";
	}
}
