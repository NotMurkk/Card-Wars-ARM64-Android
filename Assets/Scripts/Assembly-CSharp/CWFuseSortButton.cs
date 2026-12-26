using System;
using UnityEngine;

public class CWFuseSortButton : MonoBehaviour
{
	public FusionSortType currentSort;

	public UILabel SortLabel;

	public CWFuseFuseCards FuseCardsScript;

	private string DisplayName()
	{
		if (!ThorProfile.LocalPlay) return currentSort.ToString();
		switch (currentSort)
		{
		case FusionSortType.NEW: return KFFLocalization.Get("!!DM_C_0_NEW");
		case FusionSortType.CRAFT: return KFFLocalization.ReturnLang() == LanguageCode.EN ? "Craftable" : KFFLocalization.Get("!!DM_C_0_CRAFT");
		case FusionSortType.ABC: return CWDeckSortButton.SortTitle(SortType.NAME);
		case FusionSortType.TYPE: return CWDeckSortButton.SortTitle(SortType.TYPE);
		case FusionSortType.ATK: return CWDeckSortButton.SortTitle(SortType.ATK);
		case FusionSortType.DEF: return CWDeckSortButton.SortTitle(SortType.DEF);
		case FusionSortType.SPELL: return KFFLocalization.Get("!!DM_BUTTON_SPELLS");
		case FusionSortType.CRET: return KFFLocalization.Get("!!DM_BUTTON_CREATURES");
		case FusionSortType.BLDG: return KFFLocalization.Get("!!DM_BUTTON_BUILDINGS");
		default: return string.Empty;
		}
	}

	public void OnEnable()
	{
		currentSort = FusionSortType.NEW;
		SortLabel.text = DisplayName();
	}

	public void OnClick()
	{
		currentSort = (FusionSortType)((int)(currentSort + 1) % Enum.GetValues(typeof(FusionSortType)).Length);
		FusionManager.SetSort(currentSort);
		SortLabel.text = DisplayName();
		FuseCardsScript.Populate(null);
	}
}
