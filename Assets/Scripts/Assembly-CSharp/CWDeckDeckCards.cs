using System.Collections;
using UnityEngine;

public class CWDeckDeckCards : MonoBehaviour
{
	public GameObject DeckCardPrefab;

	public GameObject SortButton;

	public UIDraggablePanel draggablePanel;

	public GameObject AddPanel;

	public GameObject SortPanel;

	public UILabel CreaturesStack;

	public UILabel SpellsStack;

	public UILabel BuildingsStack;

	private float scale = 0.75f;

	private CardType filterType = CardType.None;

	public void OnEnable()
	{
		CWDeckSortButton component = SortButton.GetComponent<CWDeckSortButton>();
		if (component == null)
		{
			PlayerDeckManager.SetSort(SortType.TYPE, SortType.FACT);
		}
		filterType = CardType.None;
		Sort();
	}

	public void Sort(CardType filter)
	{
		filterType = filter;
		Sort();
	}

	public void Sort()
	{
		if (AddPanel.activeInHierarchy && SortPanel.activeInHierarchy)
		{
			AddPanel.BroadcastMessage("Sort", null, SendMessageOptions.DontRequireReceiver);
			return;
		}
		reset();
		if (base.gameObject.activeInHierarchy)
		{
			StartCoroutine(FillTable());
		}
	}

	public void reset()
	{
		StopAllCoroutines();
		UIDraggablePanel component = base.transform.parent.GetComponent<UIDraggablePanel>();
		if (component != null)
		{
			component.ResetPosition();
		}
		// Destroy runs at frame end. Exclude the old deck from this frame's
		// layout even if the filtered replacement fits in a single batch.
		bool hideOldCards = ThorProfile.LocalPlay;
		foreach (Transform item in base.gameObject.transform)
		{
			if (hideOldCards) item.gameObject.SetActive(false);
			Object.Destroy(item.gameObject);
		}
	}

	public static void FillCard(CardItem card, GameObject itemObj, float scale, bool selectShowsX, bool responsive = true, CWDeckCardList cardList = null)
	{
		itemObj.transform.localScale = new Vector3(scale, scale, 1f);
		CWDeckCard component = itemObj.GetComponent<CWDeckCard>();
		if ((bool)component)
		{
			component.card = card;
			// Inventory, Edit and Sell share the same pooled card prefab. Detach
			// old actions before changing selection so no other list is edited.
			if (ThorProfile.LocalPlay)
			{
				component.clickedCallback = null;
				component.RadioParentObject = null;
				component.SelectList = null;
				component.isZoomed = false;
				if (component.Selected || component.Xed) component.Selected = false;
				if (component.Grayed) component.Grayed = false;
			}
			component.SelectShowsX = selectShowsX;
			component.Responsive = responsive;
			component.SelectList = cardList;
			component.InUse = false;
			int num = 0;
			if ((bool)cardList)
			{
				num = cardList.GetNum(card);
			}
			if (num > 0)
			{
				component.SetSequenceNum(num);
			}
			else
			{
				component.ClearSequenceNum();
			}
		}
		bool showSortInfo = PlayerDeckManager.GetSecondarySort() != SortType.FACT;
		if (PlayerDeckManager.GetPrimarySort() == SortType.NAME)
		{
			showSortInfo = false;
		}
		PanelManagerDeck instance = PanelManagerDeck.GetInstance();
		instance.FillCardInfo(itemObj, card, showSortInfo);
	}

	public static GameObject AddCard(CardItem card, GameObject parent, GameObject prefab, float scale, int curItemNum, bool selectShowsX, bool responsive = true, CWDeckCardList cardList = null)
	{
		GameObject gameObject = NGUITools.AddChild(parent, prefab);
		SQUtils.SetLayer(gameObject, parent.layer);
		gameObject.name = string.Format("DeckCard{0:D3}", curItemNum);
		gameObject.GetComponent<Collider>().enabled = true;
		UIPanel component = gameObject.GetComponent<UIPanel>();
		if (component != null)
		{
			Object.Destroy(component);
		}
		FillCard(card, gameObject, scale, selectShowsX, responsive, cardList);
		return gameObject;
	}

	private IEnumerator FillTable()
	{
		UIGrid grid = base.gameObject.GetComponent<UIGrid>();
		PlayerDeckManager deckMgr = PlayerInfoScript.GetInstance().DeckManager;
		int currentDeck = CWDeckController.GetInstance().currentDeck;
		Deck deck = deckMgr.GetSortedDeck(currentDeck);
		if (deck != null)
		{
			deck.PrecacheCounts();
			CreaturesStack.text = deck.GetCreatureCount().ToString();
			SpellsStack.text = deck.GetSpellCount().ToString();
			BuildingsStack.text = deck.GetBuildingCount().ToString();
			int curItemNum = 0;
			int pending = 0;
			bool batchCards = ThorProfile.LocalPlay;
			float batchStart = Time.realtimeSinceStartup;
			for (int ix = 0; ix < deck.CardCount(); ix++)
			{
				CardItem card = deck.GetCard(ix);
				if (filterType == CardType.None || card.Form.Type == filterType)
				{
					AddCard(card, base.gameObject, DeckCardPrefab, scale, curItemNum, false, false);
					curItemNum++;
					pending++;
					// Reposition traverses all children and recalculates the scroll
					// bounds. Do it before the frame is presented, once per batch.
					if (!batchCards || pending >= 4 || Time.realtimeSinceStartup - batchStart >= 0.003f)
					{
						grid.Reposition();
						pending = 0;
						yield return null;
						batchStart = Time.realtimeSinceStartup;
					}
				}
			}
			if (pending > 0) grid.Reposition();
		}
		if (draggablePanel != null)
		{
			draggablePanel.ResetPosition();
		}
	}
}
