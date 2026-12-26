using System.Collections;
using UnityEngine;

public class CWBattleEndWinnerStats : MonoBehaviour
{
	public UILabel questIDLabel;

	public UILabel cardCountLabel;

	public UILabel earnedCoinLabel;

	public UILabel statCoinLabel;

	public UILabel earnedXPLabel;

	public UILabel currentXPLabel;

	public UILabel xpToNextLabel;

	public UISprite xpBar;

	public UILabel statCurrentXPLabel;

	public UILabel statXPToNextLabel;

	public UISprite statXPBar;

	public UILabel statRankLabel;

	public float DelayInterval;

	public GameObject[] TweenControllers;

	public GameObject lvlUpTween;

	public GameObject lvlUpDismissTween;

	public GameObject questConditionTween;

	public UISprite[] stars;

	public Transform targetTr;

	public GameObject starFX;

	public UILabel descOnPanel;

	private QuestEarningManager earningMgr;

	private SLOTAudioManager audioMgr;

	private QuestData qd;

	private LeaderItem leaderCard;

	private CWBattleEndPlayerStats battleSts;

	private int earnedCoinCount;

	private int currentCoin;

	private int coinToAdd;

	private int xpTotalToPrev;

	private int xpTotalToNext;

	private int earnedXP;

	private int currentXP;

	public int currentHP;

	public int currentRank;

	private UISprite currentSp;

	private bool conditionComplete;

	public float XPBarInterval = 2f;

	public UILabel debugConterLabel;

	public UILabel debugXPAnimateFlag;

	private bool _keyPressed;

	private void Start()
	{
		earningMgr = QuestEarningManager.GetInstance();
		audioMgr = SLOTGameSingleton<SLOTAudioManager>.GetInstance();
	}

	private void OnEnable()
	{
		earningMgr = QuestEarningManager.GetInstance();
		battleSts = CWBattleEndPlayerStats.GetInstance();
		qd = GameState.Instance.ActiveQuest;
		leaderCard = GameState.Instance.GetLeader(PlayerType.User);
		RefreshUI();
		StartCoroutine(StepForward());
		Singleton<AnalyticsManager>.Instance.LogEndResultsEvents();
	}

	private IEnumerator StepForward()
	{
		yield return new WaitForSeconds(DelayInterval);
		yield return StartCoroutine(TriggerTween(TweenControllers[0]));
		yield return StartCoroutine(AnimateCoinEarned());
		yield return StartCoroutine(TriggerTween(TweenControllers[1]));
		yield return StartCoroutine(AnimateXpEarned());
		yield return StartCoroutine(TriggerTween(TweenControllers[2]));
		if (conditionComplete)
		{
			yield return StartCoroutine(MeetCondition());
		}
		else
		{
			yield return new WaitForSeconds(1f);
		}
		yield return StartCoroutine(TriggerTween(TweenControllers[3]));
	}

	private IEnumerator AnimateCoinEarned()
	{
		// Include any first-win reward settled after this panel was enabled.
		earnedCoinCount = earningMgr.earnedCoin + qd.CoinsRewarded + earningMgr.FirstClearCoins;
		float seconds = Mathf.Max(0f, XPBarInterval);
		float elapsed = 0f;
		var sound = GetComponent<AudioSource>();
		if (earnedCoinCount > 0) audioMgr.PlaySound(sound);
		do
		{
			elapsed += Time.deltaTime;
			float t = seconds <= 0f ? 1f : Mathf.Clamp01(elapsed / seconds);
			coinToAdd = t >= 1f ? earnedCoinCount : Mathf.RoundToInt(t * earnedCoinCount);
			earnedCoinLabel.text = coinToAdd.ToString();
			statCoinLabel.text = (currentCoin + coinToAdd).ToString();
			if (coinToAdd == earnedCoinCount) break;
			yield return null;
		} while (elapsed < seconds);
		sound.Stop();
	}

	private IEnumerator AnimateXpEarned()
	{
		// This is presentation only. RewardsWinner already owns the persistent
		// grant. Start from the pre-battle snapshot and use the leader's XP cap.
		currentRank = battleSts.ssRank;
		currentHP = battleSts.ssHP;
		currentXP = battleSts.ssXP;
		int target = currentXP + earnedXP;
		RefreshXPvariables();
		ShowXP();
		if (currentXP >= target) yield break;

		float elapsed = 0f;
		var sound = GetComponent<AudioSource>();
		audioMgr.PlaySound(sound);
		while (currentXP < target)
		{
			elapsed += Time.deltaTime;
			// One absolute timeline carries any overshoot through the level-up
			// pause. Every threshold gets exactly one prompt, even on a long frame.
			int projected = elapsed >= XPBarInterval ? target :
				battleSts.ssXP + Mathf.FloorToInt(earnedXP * (elapsed / XPBarInterval));
			int next = Mathf.Min(Mathf.Min(projected, target), xpTotalToNext);
			if (next <= currentXP)
			{
				yield return null;
				continue;
			}
			currentXP = next;
			bool levelUp = currentXP == xpTotalToNext;
			if (levelUp)
			{
				currentRank++;
				currentHP += 5;
				RefreshXPvariables();
			}
			ShowXP();
			if (levelUp || currentXP == target) sound.Stop();
			if (levelUp)
			{
				lvlUpTween.SendMessage("OnClick");
				yield return StartCoroutine(WaitForKeyPress(lvlUpDismissTween));
				if (currentXP < target) audioMgr.PlaySound(sound);
			}
			yield return null;
		}
	}

	private void ShowXP()
	{
		earnedXPLabel.text = (currentXP - battleSts.ssXP).ToString();
		statCurrentXPLabel.text = currentXP.ToString();
		if (currentXPLabel != null) currentXPLabel.text = statCurrentXPLabel.text;
		statRankLabel.text = currentRank.ToString();
		statXPToNextLabel.text = xpTotalToNext.ToString();
		xpToNextLabel.text = Mathf.Max(xpTotalToNext - currentXP, 0).ToString();
		int span = xpTotalToNext - xpTotalToPrev;
		statXPBar.fillAmount = xpBar.fillAmount = span > 0
			? Mathf.Clamp01((float)(currentXP - xpTotalToPrev) / span) : 1f;
	}

	private void RefreshUI()
	{
		currentCoin = battleSts.ssCoin;
		earnedCoinLabel.text = "0";
		int count = earningMgr.earnedCards.Count;
		cardCountLabel.text = count.ToString();
		if (qd.IsQuestType("elfisto"))
		{
			questIDLabel.text = KFFLocalization.Get("!!FC_EL_FISTO_ROUND", "<val>", qd.QuestLabel);
		}
		else
		{
			questIDLabel.text = string.Format(KFFLocalization.Get("!!FORMAT_QUEST"), qd.QuestLabel);
		}
		earnedXP = Mathf.Clamp(qd.XPRewarded, 0, Mathf.Max(0, leaderCard.Form.MaxXP - battleSts.ssXP));
		earnedXPLabel.text = "0";
		RefreshQuestCondition();
	}

	private void RefreshQuestCondition()
	{
		int ssNumStars = battleSts.ssNumStars;
		string text = string.Empty;
		if (ssNumStars >= 0)
		{
			Singleton<AnalyticsManager>.Instance.LogQuestStars(ssNumStars);
			QuestConditionManager instance = QuestConditionManager.Instance;
			string text2 = ((ssNumStars >= qd.Condition.Length) ? string.Empty : qd.Condition[ssNumStars]);
			if (instance != null && text2 != string.Empty)
			{
				conditionComplete = instance.StatsMeetCondition(text2);
				text = instance.ConditionDescription(text2);
			}
		}
		else
		{
			conditionComplete = false;
		}
		descOnPanel.text = text;
		for (int i = 0; i < qd.Condition.Length; i++)
		{
			stars[i].spriteName = ((i >= ssNumStars) ? "UI_Star_Empty" : "UI_Star_Full");
			if (i == ssNumStars)
			{
				currentSp = stars[i];
			}
		}
	}

	private IEnumerator MeetCondition()
	{
		yield return new WaitForSeconds(0.5f);
		currentSp.spriteName = "UI_Star_Full";
		iTweenEvent tweenEvent2 = iTweenEvent.GetEvent(currentSp.gameObject, "PunchScale");
		if (tweenEvent2 != null)
		{
			tweenEvent2.Play();
		}
		tweenEvent2 = iTweenEvent.GetEvent(currentSp.gameObject, "Spin");
		if (tweenEvent2 != null)
		{
			tweenEvent2.Play();
		}
		targetTr.localPosition = currentSp.transform.localPosition;
		SpawnFX(targetTr);
		yield return new WaitForSeconds(0.5f);
		questConditionTween.SendMessage("OnClick");
		yield return new WaitForSeconds(2f);
	}

	private void SpawnFX(Transform targetTr)
	{
		if (starFX != null)
		{
			GameObject gameObject = SLOTGame.InstantiateFX(starFX, targetTr.position, starFX.transform.rotation) as GameObject;
			gameObject.transform.parent = targetTr.parent;
		}
	}

	private void Update()
	{
	}

	private void RefreshXPvariables()
	{
		string scheme = leaderCard.Form.LvUpSchemeID;
		xpTotalToPrev = XPManager.Instance.FindRequiredXP(scheme, currentRank);
		xpTotalToNext = currentXP >= leaderCard.Form.MaxXP ? leaderCard.Form.MaxXP :
			XPManager.Instance.FindRequiredXP(scheme, currentRank + 1);
	}

#if UNITY_ANDROID && !UNITY_EDITOR
	// The authored OK widgets are disabled. The real action is the waiting
	// XP coroutine, which can span a display detach or repeat for several ranks.
	internal static CWBattleEndWinnerStats ThorLevelWait { get; private set; }
	internal Transform ThorLevelPanel { get; private set; }
	internal int ThorLevelSerial { get; private set; }

	private void ClearLevelWait()
	{
		if (ThorLevelWait == this) ThorLevelWait = null;
		ThorLevelPanel = null;
	}

	private void OnDisable()
	{
		ClearLevelWait();
	}
#endif

	private IEnumerator WaitForKeyPress(GameObject tween)
	{
#if UNITY_ANDROID && !UNITY_EDITOR
		var entrance = lvlUpTween.GetComponent<UIButtonTween>();
		ThorLevelPanel = entrance && entrance.tweenTarget
			? entrance.tweenTarget.transform : transform.parent.Find("M_1_LevelUp");
		ThorLevelSerial++;
		ThorLevelWait = this;
#endif
		while (!_keyPressed)
		{
			bool pressed = Input.GetMouseButtonDown(0);
#if UNITY_ANDROID && !UNITY_EDITOR
			pressed |= ThorHand.ConsumeResultPress(this);
#endif
			if (pressed)
			{
#if UNITY_ANDROID && !UNITY_EDITOR
				ClearLevelWait();
#endif
				if (tween != null)
				{
					tween.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
				}
				yield return null;
				break;
			}
			yield return 0;
		}
#if UNITY_ANDROID && !UNITY_EDITOR
		if (_keyPressed) ClearLevelWait();
#endif
	}

	private IEnumerator TriggerTween(GameObject obj)
	{
		yield return 0;
		obj.SendMessage("OnClick");
	}
}
