using UnityEngine;

public class CWGachaOpenChest : MonoBehaviour
{
	public CWMenuCameraTarget cameraTarget;

	public GameObject NormalCard;

	public GameObject PremiumCard;

	public GameObject VFX_RarityLow;

	public GameObject VFX_RarityMed;

	public GameObject VFX_RarityHigh;

	public GameObject VFX_Premium_Open;

	public GameObject VFX_Normal_Open;

	// The original Yes button also starts two animations, several messages and
	// a collision mask. Hold those click handlers until settlement succeeds.
	private readonly System.Collections.Generic.List<Behaviour> effects = new System.Collections.Generic.List<Behaviour>();
	private ActivateObjectScript mask;
	private GameObject maskTarget;
	private bool presenting;

	private PlayerInfoScript buyer;
	private CWGachaController.ChestType chest;
	private KeyListController keyList;
	private GachaKey key;
	private PartyInfo eventParty;
	private bool tutorial;
	private bool completeAtOffer;
	private string prize;
	private int coins, gems;
	private CardItem awardedCard;
	private LeaderItem awardedLeader;

	private void Awake()
	{
		if (!ThorProfile.LocalPlay) return;
		foreach (MonoBehaviour component in GetComponents<MonoBehaviour>())
		{
			if (component == null || !component.enabled) continue;
			if (component is UIButtonMessage || component is UIButtonPlayAnimation || component is UIButtonTween)
			{
				component.enabled = false;
				effects.Add(component);
			}
		}
		// ActivateObjectScript doesn't check enabled before handling SendMessage.
		mask = GetComponent<ActivateObjectScript>();
		if (mask != null)
		{
			maskTarget = mask.GameObj;
			mask.GameObj = null;
		}
	}

	internal void Offer(CWGachaController menu, PlayerInfoScript player, PartyInfo party, KeyListController keys, bool complete = false)
	{
		buyer = player;
		completeAtOffer = complete;
		chest = menu.activeChest;
		keyList = keys;
		key = keys != null ? keys.SelectedKey() : null;
		eventParty = party;
		tutorial = menu.OpenPremiumChestForFree;
		prize = menu.cardID;
		coins = menu.costCoins;
		gems = menu.costGems;
	}

	private bool CanConfirm(CWGachaController menu, PlayerInfoScript player)
	{
		if (player == null || !player.IsReady() || player.DeckManager.CardCount() >= player.MaxInventory ||
			menu.activeChest != chest || menu.OpenPremiumChestForFree != tutorial ||
			string.IsNullOrEmpty(prize) || menu.cardID != prize) return false;
		bool premium = chest == CWGachaController.ChestType.Premium;
		if (keyList != null || key != null || menu.OpenPremiumChestWithKey)
		{
			return premium && !tutorial && menu.OpenPremiumChestWithKey && player.IsKeyGatchaUnlocked() &&
				keyList != null && key != null && keyList.SelectedKey() == key;
		}
		if (tutorial) return premium && prize == "Building_ComfyCave";
		int currentCoins = 0, currentGems = 0;
		var manager = GachaManager.Instance;
		manager.GetChestCost(premium, ref currentCoins, ref currentGems);
		return (premium || coins <= 0 || manager.CanAwardCoinChest(player.DeckManager, prize, completeAtOffer)) &&
			(!premium || manager.GetCurrentPartyInfo() == eventParty) &&
			coins == currentCoins && gems == currentGems && coins >= 0 && gems >= 0 &&
			(coins > 0) != (gems > 0) && player.Coins >= coins && player.Gems >= gems;
	}

	private bool Commit(CWGachaController menu, PlayerInfoScript player)
	{
		if (!CanConfirm(menu, player)) return false;
		if (SQUtils.StartsWith(prize, "leader_"))
		{
			var leaders = LeaderManager.Instance;
			if (!leaders.leaderForms.ContainsKey(prize)) return false;
			awardedLeader = leaders.AddNewLeaderIfUnique(prize);
			if (awardedLeader == null) return false;
		}
		else
		{
			// The compatibility lookup substitutes a pig for unknown IDs.
			CardForm form = CardDataManager.Instance.GetCard(prize, false);
			if (form == null || form.Rarity < 1 || form.Rarity > 5) return false;
			awardedCard = new CardItem(form);
			player.DeckManager.AddCard(awardedCard);
		}
		if (key != null)
		{
			if (--key.Count == 0) player.GachaKeys._GachaKeys.Remove(key);
		}
		else if (!tutorial)
		{
			player.Coins -= coins;
			player.Gems -= gems;
		}
		menu.OpenPremiumChestForFree = false;
		menu.OpenPremiumChestWithKey = false;

		// The last tutorial step already saves synchronously with its flow flag.
		var step = TutorialManager.Instance.Find(TutorialTrigger.GatchaTutorialSave);
		if (step == null || !TutorialMonitor.Instance.TriggerTutorial(step) ||
			!step.IsLastInFlow || string.IsNullOrEmpty(step.Flow)) player.Save();
		return true;
	}

	internal bool TakePrize(out CardItem card, out LeaderItem leader)
	{
		card = awardedCard;
		leader = awardedLeader;
		awardedCard = null;
		awardedLeader = null;
		return card != null || leader != null;
	}

	private void Present()
	{
		presenting = true;
		try
		{
			if (keyList != null) keyList.Hide();
			if (mask != null) mask.GameObj = maskTarget;
			foreach (Behaviour effect in effects) effect.enabled = true;
			// Use the original animation targets and serialized callback order.
			gameObject.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
		}
		finally
		{
			foreach (Behaviour effect in effects) effect.enabled = false;
			if (mask != null) mask.GameObj = null;
			presenting = false;
		}
	}

	private void OnClick()
	{
		CWGachaController instance = CWGachaController.GetInstance();
		PlayerInfoScript instance2 = PlayerInfoScript.GetInstance();
		if (ThorProfile.LocalPlay)
		{
			if (presenting || !isActiveAndEnabled || instance.canChooseChest ||
				buyer == null || buyer != instance2 || awardedCard != null || awardedLeader != null) return;
			buyer = null; // one attempt per quote, including reentrant click messages
			if (!Commit(instance, instance2))
			{
				// A stale quote follows the normal cancellation path and unlocks the chooser.
				instance.noButton.SendMessage("OnClick", SendMessageOptions.DontRequireReceiver);
				return;
			}
			instance.SetWorldChestCollider(false);
			Present();
		}
		else
		{
			instance.SetWorldChestCollider(false);
			if (!((instance2.Gems >= instance.costGems && instance2.Coins >= instance.costCoins) || instance.OpenPremiumChestForFree || instance.OpenPremiumChestWithKey)) return;
			if (!instance.OpenPremiumChestForFree && !instance.OpenPremiumChestWithKey)
			{
				instance2.Coins -= instance.costCoins;
				instance2.Gems -= instance.costGems;
			}
			GachaManager instance3 = GachaManager.Instance;
			PartyInfo currentPartyInfo = instance3.GetCurrentPartyInfo();
			if (currentPartyInfo != null && instance.activeChest == CWGachaController.ChestType.Premium && !instance.OpenPremiumChestWithKey)
			{
				instance.cardID = instance3.PickPremium(currentPartyInfo.gachaId);
			}
		}
		ShowEffects(instance);
	}

	private void ShowEffects(CWGachaController instance)
	{
		if (cameraTarget != null)
		{
			cameraTarget.followFlag = false;
		}
		if (!ThorProfile.LocalPlay && instance.activeChest == CWGachaController.ChestType.Normal)
		{
			Singleton<AnalyticsManager>.Instance.LogNormalChestPurchase();
		}
		else if (!ThorProfile.LocalPlay)
		{
			Singleton<AnalyticsManager>.Instance.LogPremiumChestPurchase();
		}
		if (instance.activeChest == CWGachaController.ChestType.Premium && instance.vfx != null)
		{
			instance.vfx.useCustomCoords = false;
			instance.vfx.VFX = VFX_Premium_Open;
			instance.vfx.SpawnVFX();
		}
		if (instance.activeChest == CWGachaController.ChestType.Normal && instance.vfx != null)
		{
			instance.vfx.useCustomCoords = true;
			instance.vfx.VFX = VFX_Normal_Open;
			instance.vfx.SpawnVFX();
		}
		if (instance.activeChest == CWGachaController.ChestType.Premium && PremiumCard != null)
		{
			GameObject gameObject = (GameObject)SLOTGame.InstantiateFX(VFX_RarityHigh);
			gameObject.transform.parent = PremiumCard.transform;
			gameObject.transform.position = PremiumCard.transform.position;
			gameObject.transform.localScale = new Vector3(1f, 1f, 1f);
		}
		if (instance.activeChest == CWGachaController.ChestType.Normal && NormalCard != null)
		{
			GameObject gameObject2 = (GameObject)SLOTGame.InstantiateFX(VFX_RarityLow);
			gameObject2.transform.parent = NormalCard.transform;
			gameObject2.transform.position = NormalCard.transform.position;
			gameObject2.transform.localScale = new Vector3(1f, 1f, 1f);
		}
	}
}
