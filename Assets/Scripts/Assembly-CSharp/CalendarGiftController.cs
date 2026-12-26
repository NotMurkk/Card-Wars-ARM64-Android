#define ASSERTS_ON
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class CalendarGiftController : MonoBehaviour
{
	private class UpsellInfo
	{
		public int NumGiftsTotalLastMonth;

		public int NumGiftsClaimedLastMonth;

		public int CatchupDayIndex;

		public int UnclaimedDays;

		public int TotalCost;

		public UpsellInfo()
		{
			Clear();
		}

		public void Clear()
		{
			NumGiftsTotalLastMonth = 0;
			NumGiftsClaimedLastMonth = 0;
			CatchupDayIndex = -1;
			UnclaimedDays = 0;
			TotalCost = 0;
		}
	}

	public UISprite IconReward;

	public UISprite CalendarFrame;

	public UISprite CountdownBG;

	public UISprite HeaderBG;

	public UILabel GiftRewardText;

	public GameObject Card;

	public GameObject[] Days;

	public GameObject Special;

	public GameObject CalendarButtonClose;

	public UIButtonTween CalendarHide;

	public UIButtonTween CalendarRewardShow;

	public UIButtonTween CalendarCatchupShow;

	public UIButtonTween CalendarCatchupHide;

	public UILabel CalendarCatchupText;

	public UIButtonTween NotEnoughGemsShow;

	public AudioClip RewardClip;

	public AudioClip ClaimDayClip;

	public UILabel TimeLeftText;

	public GameObject FirstTimePopupTemplate;

	public GameObject GachaButton;

	public PopupTapDelegate FirstGachaKeyPopup;

	public UIButtonTween FirstGachaKeyShow;

	public UILabel DaysClaimedText;

	private UpsellInfo upsellInfo;

	private bool mWasKeyAwarded;

	private bool localLabels;
	private long lastCalendarSecond;
	private int lastCalendarMonth;
	private string lastCalendarOverride;

	private enum GiftStage { Idle, Catchup, Funds, Revealing, Showing }
	private GiftStage stage;
	private int rewardSequence;
	private PlayerInfoScript offeredPlayer;
	private ScheduleData offeredCalendar;

	private void OnDisable()
	{
		if (!ThorProfile.LocalPlay) return;
		StopAllCoroutines();
		rewardSequence++;
		stage = GiftStage.Idle;
		offeredPlayer = null;
		offeredCalendar = null;
		upsellInfo = null;
	}

	private static void SetCoinPreview(Transform reward, UISprite icon, UILabel dayLabel, CalendarGift gift)
	{
		if (dayLabel == null || icon == null) return;
		bool coins = gift.GiftType == "Coins";
		Transform child = reward.Find("CoinQuantity");
		if (!coins && child == null) return;
		UILabel number = child != null ? child.GetComponent<UILabel>() : NGUITools.AddWidget<UILabel>(reward.gameObject);
		number.name = "CoinQuantity";
		number.gameObject.SetActive(coins);
		Vector3 position = icon.transform.localPosition;
		position.y = coins ? 30f : 17f;
		icon.transform.localPosition = position;
		icon.transform.localScale = coins ? new Vector3(76f, 76f, 1f) : new Vector3(100f, 100f, 1f);
		if (!coins) return;
		number.font = dayLabel.font;
		number.color = dayLabel.color;
		number.effectStyle = dayLabel.effectStyle;
		number.depth = dayLabel.depth;
		number.transform.localPosition = new Vector3(0f, -28f, -1f);
		IAPButtonScript.SetFittedText(number, gift.Quantity.ToString("N0"), 126f, 30f);
	}

	private bool CommitLocalGift(PlayerInfoScript player, ScheduleData calendar, int index, int price,
		out CalendarGift gift, out CardItem card, out KeyRingItem key)
	{
		gift = null;
		card = null;
		key = null;
		if (player == null || player != PlayerInfoScript.GetInstance() || calendar == null ||
			price < 0 || index < 0 || index >= 31) return false;
		var manager = CalendarGiftDataManager.Instance;
		var gifts = manager.GetCalendarGifts(calendar);
		if (index >= gifts.Count || player.GetCalendarGiftClaimHistory(calendar)[index]) return false;
		if (price > 0)
		{
			if (!player.NeedsCalendarReset() || calendar != manager.GetPreviousCalendar() ||
				index != manager.GetCatchupDayIndex(calendar)) return false;
			int cost = 0;
			for (int i = player.GetNumCalendarGiftsClaimed(calendar); i <= index; ++i)
			{
				if (gifts[i].CatchupCost < 0 || gifts[i].CatchupCost > price - cost) return false;
				cost += gifts[i].CatchupCost;
			}
			if (cost != price) return false;
		}
		else if (player.NeedsCalendarReset() || !player.HasUnclaimedCalendarGift() ||
			calendar != manager.GetActiveCalendar() || index != player.GetCurrentCalendarGiftIndex()) return false;
		gift = gifts[index];
		if (gift == null || !LocalGiftAward.TryGrant(player, gift.GiftType, gift.Quantity,
			price, null, out card, out key)) return false;
		// A catch-up grants the previous calendar's final prize. Retire that
		// calendar now so a restart cannot offer the same prize a second time.
		if (price > 0) player.ResetCalendar();
		else player.ClaimCalendarGiftDay(index);
		player.Save();
		return true;
	}

	private void StartLocalGift(ScheduleData calendar, int index, int price)
	{
		if (!isActiveAndEnabled || stage != GiftStage.Idle) return;
		stage = GiftStage.Revealing;
		var player = PlayerInfoScript.GetInstance();
		CalendarGift gift;
		CardItem card;
		KeyRingItem key;
		if (!CommitLocalGift(player, calendar, index, price, out gift, out card, out key))
		{
			stage = GiftStage.Idle;
			if (CalendarButtonClose != null) CalendarButtonClose.SetActive(true);
			if (Card != null) Card.SetActive(false);
			if (IconReward != null) IconReward.enabled = false;
			if (GiftRewardText != null) GiftRewardText.text = LocalGiftAward.Failure(player);
			if (CalendarRewardShow != null) CalendarRewardShow.Play(true);
			return;
		}
		mWasKeyAwarded = key != null;
		if (CalendarButtonClose != null) CalendarButtonClose.SetActive(false);
		StartCoroutine(PresentLocalGift(gift, card, key, price == 0 ? index : -1));
	}

	private IEnumerator PresentLocalGift(CalendarGift gift, CardItem card, KeyRingItem key, int day)
	{
		lastCalendarSecond = -1; // A grant has just changed the claimed day count.
		yield return new WaitForSeconds(0.5f);
		if (Card != null)
		{
			Card.SetActive(card != null);
			if (card != null)
			{
				PanelManagerBattle.FillCardInfo(Card, card);
				var script = Card.GetComponent<CWDeckCard>();
				if (script != null) script.card = card;
			}
		}
		if (GiftRewardText != null)
		{
			string amount = card == null && key == null ? gift.Quantity.ToString("N0") + " " : "";
			GiftRewardText.text = amount + KFFLocalization.Get(key != null ? key.Name : gift.Name);
		}
		if (IconReward != null)
		{
			IconReward.enabled = card == null;
			IconReward.spriteName = gift.Icon;
		}
		// The 0.5s lead-in above already covers the 0.4s calendar or catch-up tween.
		yield return new WaitForSeconds(0.1f);
		ThorLoad.Mark("calendar-stamp");
		if (day >= 0) SetDayClaimed(day, true, true);
		else Init();
		yield return StartCoroutine(ShowReward());
	}

	private void ConfirmLocalCatchup()
	{
		if (!isActiveAndEnabled || stage != GiftStage.Catchup || upsellInfo == null) return;
		var quote = upsellInfo;
		var player = PlayerInfoScript.GetInstance();
		stage = GiftStage.Idle;
		upsellInfo = null;
		if (CalendarCatchupHide != null) CalendarCatchupHide.Play(true);
		if (player == null || player != offeredPlayer || quote.TotalCost <= 0) return;
		if (quote.TotalCost > player.Gems)
		{
			stage = GiftStage.Funds;
			if (NotEnoughGemsShow != null) NotEnoughGemsShow.Play(true);
			return;
		}
		StartLocalGift(offeredCalendar, quote.CatchupDayIndex, quote.TotalCost);
	}

	private void OnEnable()
	{
		localLabels = ThorProfile.LocalPlay;
		lastCalendarSecond = -1;
		if (localLabels && CalendarButtonClose != null) CalendarButtonClose.SetActive(true);
		Init();
		PopupGift();
	}

	private void Update()
	{
		if (localLabels)
		{
			// The clock shows whole seconds remaining. An exact second still
			// belongs to the preceding display interval until the next tick.
			DateTime now = TFUtils.ServerTime;
			long second = (now.Ticks - 1) / TimeSpan.TicksPerSecond;
			var debug = DebugFlagsScript.GetInstance();
			string dateOverride = debug != null ? debug.specifyCalendarDate : null;
			if (second == lastCalendarSecond && now.Month == lastCalendarMonth &&
				dateOverride == lastCalendarOverride) return;
			lastCalendarSecond = second;
			lastCalendarMonth = now.Month;
			lastCalendarOverride = dateOverride;
		}
		UpdateTimeLeft();
	}

	private void PopupGift()
	{
		if (ThorProfile.LocalPlay && (!isActiveAndEnabled || stage != GiftStage.Idle)) return;
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (!(null != instance))
		{
			return;
		}
		if (instance.NeedsCalendarReset())
		{
			if (ThorProfile.LocalPlay)
			{
				offeredPlayer = instance;
				offeredCalendar = CalendarGiftDataManager.Instance.GetPreviousCalendar();
				DateTime previous = TFUtils.ServerTime.AddMonths(-1);
				upsellInfo = null;
				if (instance.FirstCalendarTimestamp.Year == previous.Year &&
					instance.FirstCalendarTimestamp.Month == previous.Month) InitUpsellInfo();
			}
			else InitUpsellInfo();
			if (upsellInfo != null && upsellInfo.TotalCost > 0)
			{
				if (ThorProfile.LocalPlay) stage = GiftStage.Catchup;
				StartCoroutine(CalendarUpsell());
				return;
			}
			ResetCalendar();
		}
		if (instance.HasUnclaimedCalendarGift())
		{
			if (null != CalendarButtonClose)
			{
				CalendarButtonClose.SetActive(false);
			}
			if (ThorProfile.LocalPlay)
				StartLocalGift(CalendarGiftDataManager.Instance.GetActiveCalendar(), instance.GetCurrentCalendarGiftIndex(), 0);
			else StartCoroutine(GiftAndShowReward());
		}
	}

	private void Init()
	{
		List<CalendarGift> calendarGifts = CalendarGiftDataManager.Instance.GetCalendarGifts();
		if (calendarGifts.Any())
		{
			CalendarGift calendarGift = calendarGifts[0];
			if (null != HeaderBG && calendarGift.HeaderBG != null)
			{
				HeaderBG.spriteName = calendarGift.HeaderBG;
			}
			if (null != CountdownBG && calendarGift.CountdownBG != null)
			{
				CountdownBG.spriteName = calendarGift.CountdownBG;
			}
			if (null != CalendarFrame && calendarGift.CalendarFrame != null)
			{
				CalendarFrame.spriteName = calendarGift.CalendarFrame;
			}
			int num = 0;
			GameObject[] days = Days;
			foreach (GameObject gameObject in days)
			{
				TFUtils.Assert(calendarGifts.Count > num, "Something is wrong with the data, not enough days defined in schedule");
				if (num >= calendarGifts.Count)
				{
					break;
				}
				calendarGift = calendarGifts[num];
				Transform transform = gameObject.transform.Find("CellContent");
				if (!(transform != null))
				{
					continue;
				}
				Transform transform2 = transform.transform.Find("Label_Day");
				UILabel uILabel = ((!(null != transform2)) ? null : transform2.GetComponent<UILabel>());
				if (null != uILabel)
				{
					uILabel.text = KFFLocalization.Get("!!DAY") + " " + (num + 1);
				}
				if (calendarGift.IconBorder != null)
				{
					Transform transform3 = transform.transform.Find("Background");
					if (null != transform3)
					{
						UISprite component = transform3.gameObject.transform.Find("BG").GetComponent<UISprite>();
						component.spriteName = calendarGift.IconBorder;
					}
				}
				if (calendarGift.GiftType.Contains("Key") || ThorProfile.LocalPlay)
				{
					Transform transform4 = transform.transform.Find("StarsKey");
					if (transform4 != null)
					{
						transform4.gameObject.SetActive(calendarGift.GiftType.Contains("Key"));
					}
				}
				if (calendarGift.Icon != null)
				{
					Transform transform5 = transform.transform.Find("Reward");
					if (null != transform5)
					{
						UISprite component2 = transform5.gameObject.transform.Find("Icon_Reward").GetComponent<UISprite>();
						component2.spriteName = calendarGift.Icon;
						if (ThorProfile.LocalPlay) SetCoinPreview(transform5, component2, uILabel, calendarGift);
					}
				}
				num++;
			}
		}
		SetDaysClaimed();
	}

	private void InitUpsellInfo()
	{
		upsellInfo = null;
		CalendarGiftDataManager instance = CalendarGiftDataManager.Instance;
		ScheduleData previousCalendar = instance.GetPreviousCalendar();
		if (previousCalendar != null)
		{
			PlayerInfoScript instance2 = PlayerInfoScript.GetInstance();
			int numCalendarGifts = instance.GetNumCalendarGifts(previousCalendar);
			int numCalendarGiftsClaimed = instance2.GetNumCalendarGiftsClaimed(previousCalendar);
			int num = instance.GetCatchupDayIndex(previousCalendar);
			if (numCalendarGiftsClaimed > num)
			{
				num = numCalendarGifts - 1;
			}
			int unclaimedDays = num + 1 - numCalendarGiftsClaimed;
			int num2 = 0;
			List<CalendarGift> calendarGifts = instance.GetCalendarGifts(previousCalendar);
			for (int i = numCalendarGiftsClaimed; i <= num; i++)
			{
				num2 += calendarGifts[i].CatchupCost;
			}
			upsellInfo = new UpsellInfo();
			upsellInfo.NumGiftsTotalLastMonth = numCalendarGifts;
			upsellInfo.NumGiftsClaimedLastMonth = numCalendarGiftsClaimed;
			upsellInfo.CatchupDayIndex = num;
			upsellInfo.UnclaimedDays = unclaimedDays;
			upsellInfo.TotalCost = num2;
		}
	}

	private void ResetCalendar()
	{
		lastCalendarSecond = -1;
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (null != instance)
		{
			instance.ResetCalendar();
			instance.Save();
		}
		Init();
	}

	public void OnNoCatchup()
	{
		if (ThorProfile.LocalPlay)
		{
			if (!isActiveAndEnabled || stage != GiftStage.Catchup || offeredPlayer != PlayerInfoScript.GetInstance()) return;
			stage = GiftStage.Idle;
			upsellInfo = null;
		}
		ResetCalendar();
		PopupGift();
	}

	public void OnYesCatchup()
	{
		if (ThorProfile.LocalPlay)
		{
			ConfirmLocalCatchup();
			return;
		}
		TFUtils.Assert(null != upsellInfo, "Upsell info should not be null at this point");
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (upsellInfo.TotalCost > instance.Gems)
		{
			if (null != NotEnoughGemsShow)
			{
				if (null != CalendarHide)
				{
					CalendarHide.Play(true);
				}
				NotEnoughGemsShow.Play(true);
			}
		}
		else
		{
			ScheduleData previousCalendar = CalendarGiftDataManager.Instance.GetPreviousCalendar();
			if (previousCalendar != null)
			{
				instance.Gems -= upsellInfo.TotalCost;
				instance.Save();
				Singleton<AnalyticsManager>.Instance.LogCalendarPrizePurchase(upsellInfo.TotalCost);
				StartCoroutine(GiftAndShowAfterUpsell(previousCalendar, upsellInfo.CatchupDayIndex));
			}
		}
		if (null != CalendarCatchupHide)
		{
			CalendarCatchupHide.Play(true);
		}
	}

	public void OnYesBuyMoreGems()
	{
		if (ThorProfile.LocalPlay)
		{
			if (!isActiveAndEnabled || stage != GiftStage.Funds || offeredPlayer != PlayerInfoScript.GetInstance()) return;
			stage = GiftStage.Idle;
		}
		if (null != CalendarHide)
		{
			CalendarHide.Play(true);
		}
	}

	public void OnNoBuyMoreGems()
	{
		if (ThorProfile.LocalPlay)
		{
			if (!isActiveAndEnabled || stage != GiftStage.Funds || offeredPlayer != PlayerInfoScript.GetInstance()) return;
			stage = GiftStage.Idle;
		}
		ResetCalendar();
		PopupGift();
	}

	public void OnCloseReward()
	{
		if (ThorProfile.LocalPlay)
		{
			// The daily wheel shares this popup, and callers may also close it manually.
			if (!isActiveAndEnabled || stage != GiftStage.Showing) return;
			rewardSequence++;
			stage = GiftStage.Idle;
		}
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		if (instance.HasFirstTimeKeyAwarded() && mWasKeyAwarded)
		{
			instance.GatchaKeyAwarded();
			FirstGachaKeyShow.Play(true);
			if (FirstGachaKeyPopup != null)
			{
				CalendarHide.Play(true);
				FirstGachaKeyPopup.Init(KFFLocalization.Get("!!KEY_TUTORIAL"), new GameObject[1] { GachaButton }, null, "OnClick");
			}
		}
		if (instance.NeedsCalendarReset())
		{
			ResetCalendar();
		}
		PopupGift();
	}

	private void UpdateTimeLeft()
	{
		if (null != TimeLeftText)
		{
			TimeSpan timeLeftInCalendar = CalendarGiftDataManager.Instance.GetTimeLeftInCalendar();
			TimeLeftText.text = TFUtils.DurationToString((int)timeLeftInCalendar.TotalSeconds);
		}
		if (DaysClaimedText != null)
		{
			int numCalendarGiftsClaimed = PlayerInfoScript.GetInstance().GetNumCalendarGiftsClaimed();
			DaysClaimedText.text = KFFLocalization.Get("!!DAYS_CLAIMED") + ": " + numCalendarGiftsClaimed;
		}
	}

	private void SetDaysClaimed(int maxIndex = -1)
	{
		PlayerInfoScript instance = PlayerInfoScript.GetInstance();
		bool[] calendarGiftClaimHistory = instance.GetCalendarGiftClaimHistory();
		if (maxIndex == -1)
		{
			maxIndex = Days.Length - 1;
		}
		for (int i = 0; i <= maxIndex && i < calendarGiftClaimHistory.Length; i++)
		{
			SetDayClaimed(i, calendarGiftClaimHistory[i]);
		}
	}

	private void SetDayClaimed(int dayIndex, bool claimed, bool playAudio = false)
	{
		if (dayIndex >= Days.Length)
		{
			return;
		}
		GameObject gameObject = Days[dayIndex];
		GameObject gameObject2 = gameObject.transform.Find("Clear").gameObject;
		if (gameObject2 != null)
		{
			gameObject2.SetActive(claimed);
			if (claimed)
			{
				UITweener component = gameObject2.GetComponent<UITweener>();
				if (null != component)
				{
					component.Play(true);
				}
			}
		}
		GameObject gameObject3 = ((!(gameObject.transform.Find("CellContent") != null)) ? null : gameObject.transform.Find("CellContent").gameObject);
		if (gameObject3 != null)
		{
			UITweener[] componentsInChildren = gameObject3.GetComponentsInChildren<UITweener>();
			UITweener[] array = componentsInChildren;
			foreach (UITweener uITweener in array)
			{
				uITweener.Play(claimed);
			}
			Transform transform = gameObject3.transform.Find("StarsKey");
			if (transform != null && transform.gameObject.activeInHierarchy)
			{
				transform.gameObject.SetActive(!claimed);
			}
		}
		if (playAudio && null != ClaimDayClip)
		{
			SLOTGameSingleton<SLOTAudioManager>.GetInstance().PlaySound(GetComponent<AudioSource>(), ClaimDayClip);
		}
	}

	private IEnumerator CalendarUpsell()
	{
		if (upsellInfo != null)
		{
			if (null != CalendarCatchupText)
			{
				string text = KFFLocalization.Get("!!I_7_CALENDARCATCHUP", new string[2] { "<Val1>", "<Val2>" }, new string[2]
				{
					string.Empty + upsellInfo.UnclaimedDays,
					string.Empty + upsellInfo.TotalCost
				});
				CalendarCatchupText.text = text;
			}
			if (null != CalendarCatchupShow)
			{
				CalendarCatchupShow.Play(true);
			}
		}
		yield return null;
	}

	private IEnumerator GiftAndShowAfterUpsell(ScheduleData calendar, int giftIndex)
	{
		yield return new WaitForSeconds(0.5f);
		yield return StartCoroutine(GiftReward(calendar, giftIndex));
		yield return StartCoroutine(ShowReward());
		yield return new WaitForSeconds(0.5f);
	}

	private IEnumerator GiftAndShowReward()
	{
		yield return new WaitForSeconds(0.5f);
		yield return StartCoroutine(GiftReward());
		yield return StartCoroutine(ShowReward());
	}

	private IEnumerator GiftReward(ScheduleData calendar = null, int giftIndex = -1)
	{
		PlayerInfoScript pinfo = PlayerInfoScript.GetInstance();
		if (giftIndex == -1)
		{
			giftIndex = pinfo.GetCurrentCalendarGiftIndex();
		}
		List<CalendarGift> gifts = CalendarGiftDataManager.Instance.GetCalendarGifts(calendar);
		CalendarGift gift = gifts[giftIndex];
		if (null != Card)
		{
			Card.SetActive(false);
			mWasKeyAwarded = false;
			if (gift.GiftType.StartsWith("Card"))
			{
				Card.SetActive(true);
				string cardId = gift.GiftType.Substring("Card".Length);
				cardId = cardId.TrimStart(' ');
				switch (cardId)
				{
				case "normal":
					cardId = GachaManager.Instance.PickColumn("DailyGiftStandard");
					break;
				case "gold":
					cardId = GachaManager.Instance.PickColumn("DailyGiftGold");
					break;
				case "obsidian":
					cardId = GachaManager.Instance.PickColumn("DailyGiftObsidian");
					break;
				case "halloween":
					cardId = GachaManager.Instance.PickColumn("DailyGiftHalloween");
					break;
				}
				CardItem cardItem = new CardItem(CardDataManager.Instance.GetCard(cardId));
				PanelManagerBattle.FillCardInfo(Card, cardItem);
				CWDeckCard script = Card.GetComponent<CWDeckCard>();
				if (null != script)
				{
					script.card = cardItem;
				}
				if (null != GiftRewardText)
				{
					GiftRewardText.text = KFFLocalization.Get(gift.Name);
				}
				pinfo.DeckManager.AddCard(cardItem);
			}
			else if (gift.GiftType.StartsWith("Key"))
			{
				string keyId2 = gift.GiftType.Substring("Key".Length);
				keyId2 = keyId2.TrimStart(' ');
				KeyRingItem key = KeyRingDataManager.Instance.GetKeyRingItem(keyId2);
				if (key != null)
				{
					if (null != GiftRewardText)
					{
						GiftRewardText.text = KFFLocalization.Get(key.Name);
					}
					if (null != IconReward)
					{
						IconReward.spriteName = gift.Icon;
					}
					pinfo.GachaKeys.AddKey(key.Type);
					mWasKeyAwarded = true;
				}
			}
			else
			{
				if (null != GiftRewardText)
				{
					GiftRewardText.text = gift.Quantity + " " + KFFLocalization.Get(gift.Name);
				}
				if (null != IconReward)
				{
					IconReward.spriteName = gift.Icon;
				}
				switch (gift.GiftType)
				{
				case "Hearts":
					pinfo.Stamina += gift.Quantity;
					break;
				case "Gems":
					pinfo.Gems += gift.Quantity;
					break;
				case "Coins":
					pinfo.Coins += gift.Quantity;
					break;
				}
			}
		}
		pinfo.ClaimCalendarGiftDay(giftIndex);
		pinfo.Save();
		if (giftIndex != 0)
		{
			SetDaysClaimed(giftIndex - 1);
		}
		yield return new WaitForSeconds(1f);
		SetDayClaimed(giftIndex, true, true);
	}

	private IEnumerator ShowReward()
	{
		int sequence = rewardSequence;
		// Let the 0.4s day stamp finish before the full-length reward popup.
		yield return new WaitForSeconds(ThorProfile.LocalPlay ? 0.55f : 1.5f);
		if (null != CalendarButtonClose)
		{
			CalendarButtonClose.SetActive(true);
		}
		if (null != CalendarRewardShow)
		{
			if (null != RewardClip)
			{
				SLOTGameSingleton<SLOTAudioManager>.GetInstance().PlaySound(GetComponent<AudioSource>(), RewardClip);
			}
			if (ThorProfile.LocalPlay) stage = GiftStage.Showing;
			ThorLoad.Mark("calendar-reward");
			CalendarRewardShow.Play(true);
			DebugFlagsScript debug = DebugFlagsScript.GetInstance();
			if (null != debug && debug.autoIncrementCalendar)
			{
				DateTime now = TFUtils.ServerTime;
				if (!string.IsNullOrEmpty(debug.specifyCalendarDate))
				{
					try
					{
						now = Convert.ToDateTime(debug.specifyCalendarDate);
					}
					catch (FormatException)
					{
					}
				}
				DateTime tomorrow = now.AddDays(1.0);
				debug.specifyCalendarDate = string.Format("{0}/{1}/{2}", tomorrow.Month, tomorrow.Day, tomorrow.Year);
			}
			if (null != CalendarRewardShow.tweenTarget)
			{
				TweenPosition tweenPos = CalendarRewardShow.tweenTarget.GetComponent<TweenPosition>();
				float delay = ((!(null != tweenPos)) ? 5.5f : (tweenPos.delay + 0.5f));
				yield return new WaitForSeconds(delay);
				if (!ThorProfile.LocalPlay || rewardSequence == sequence) OnCloseReward();
			}
		}
		yield return null;
	}
}
