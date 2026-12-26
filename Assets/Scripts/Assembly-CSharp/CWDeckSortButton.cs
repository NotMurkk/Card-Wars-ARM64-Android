using System;
using UnityEngine;

public class CWDeckSortButton : MonoBehaviour
{
	public SortType currentSort;

	public GameObject GridObject;

	public bool StaticSort;

	public void OnEnable()
	{
		// The Inventory and Sell scenes label this static entry MP Cost,
		// but their serialized value is NONE. Edit already uses MP.
		if (ThorProfile.LocalPlay && StaticSort && currentSort == SortType.NONE &&
			name == "SortButton_NONE" && GetComponentInParent<DeckManagerNavigation>())
		{
			currentSort = SortType.MP;
		}
		if (!StaticSort)
		{
			currentSort = SortType.NONE;
			SetSort();
		}
		UpdateLabel();
	}

	private void SetSort()
	{
		switch (currentSort)
		{
		case SortType.NONE:
			PlayerDeckManager.ResetSort();
			break;
		case SortType.NAME:
			PlayerDeckManager.SetSort(currentSort, SortType.NONE);
			break;
		case SortType.ATK:
			PlayerDeckManager.SetSort(currentSort, SortType.NAME);
			break;
		case SortType.DEF:
			PlayerDeckManager.SetSort(currentSort, SortType.NAME);
			break;
		case SortType.TYPE:
			PlayerDeckManager.SetSort(currentSort, SortType.NAME);
			break;
		case SortType.FACT:
			PlayerDeckManager.SetSort(currentSort, SortType.NAME);
			break;
		case SortType.RARE:
			PlayerDeckManager.SetSort(currentSort, SortType.NAME);
			break;
		case SortType.MP:
			PlayerDeckManager.SetSort(currentSort, SortType.NAME);
			break;
		}
	}

	internal static string SortTitle(SortType mode)
	{
		switch (mode)
		{
		case SortType.ATK: return KFFLocalization.Get("!!DM_SORT_ATK");
		case SortType.DEF: return KFFLocalization.Get("!!DM_SORT_DEF");
		case SortType.TYPE: return KFFLocalization.Get("!!DM_SORT_TYPE");
		case SortType.NAME: return KFFLocalization.Get("!!DM_SORT_NAME");
		case SortType.FACT: return KFFLocalization.Get("!!DM_SORT_FACT");
		case SortType.RARE: return KFFLocalization.Get("!!DM_SORT_RARE");
		case SortType.MP: return KFFLocalization.ReturnLang() == LanguageCode.EN ? "Magic Cost" : KFFLocalization.Get("!!DM_SORT_NONE");
		default: return string.Empty;
		}
	}

	internal static void ShowMagicCost(Transform button)
	{
		if (!ThorProfile.LocalPlay || KFFLocalization.ReturnLang() != LanguageCode.EN) return;
		Transform child = button.Find("Label");
		UILabel label = child ? child.GetComponent<UILabel>() : null;
		if (label) label.text = SortTitle(SortType.MP);
	}

	private void UpdateLabel()
	{
		if (StaticSort && currentSort == SortType.MP) ShowMagicCost(transform);
	}

	public void OnClick()
	{
		if (!StaticSort)
		{
			currentSort = (SortType)((int)(currentSort + 1) % Enum.GetValues(typeof(SortType)).Length);
		}
		SetSort();
		UpdateLabel();
		if (GridObject != null)
		{
			GridObject.BroadcastMessage("Sort", null, SendMessageOptions.DontRequireReceiver);
		}
	}
}
