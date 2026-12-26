using System;
using System.Collections;
using UnityEngine;

public class GachaMenu : MonoBehaviour
{
	public UITweener partyBar;

	public UILabel partyLabel;

	public UILabel descriptionLabel;

	public UILabel expiration;

	private PartyInfo current;

	private DateTime? end;

	private bool clear;

	private float checkAt;
	private CWGachaChestModelPicker picker;
	internal static int DisplayVersion { get; private set; }

	// Keep an already-open chest room current across midnight, resume and
	// overlapping festivals. An open offer retains its original quote until
	// it is closed or revalidated by CWGachaOpenChest.
	private void RefreshLocal(bool opening)
	{
		checkAt = Time.unscaledTime + 1f;
		var menu = CWGachaController.GetInstance();
		if (!menu || (!opening && !menu.canChooseChest)) return;
		var next = GachaManager.Instance.GetCurrentPartyInfo();
		if (!opening && current == next && (next == null || end == next.end)) return;
		current = next;
		end = next == null ? (DateTime?)null : next.end;
		menu.carnivalString = next == null ? null : next.title;
		clear = next == null;
		descriptionLabel.text = KFFLocalization.Get(next == null ? "!!E_0_INFOBAR" : next.description);
		if (next != null)
		{
			partyLabel.text = KFFLocalization.Get(next.title);
			expiration.text = Expiry(next);
			partyBar.gameObject.SetActive(true);
			partyBar.Play(true);
		}
		else if (partyBar.gameObject.activeSelf) partyBar.Play(false);
		if (!opening)
		{
			if (!picker) picker = GetComponentInChildren<CWGachaChestModelPicker>(true);
			if (picker) picker.RefreshParty(next);
		}
		++DisplayVersion;
	}

	internal static string Expiry(PartyInfo party)
	{
		return string.Format(KFFLocalization.Get("!!PARTY_EXPIRATION_DATE"),
			party.end.ToLocalTime().ToString("MMM d h:mm tt"));
	}

	public IEnumerator SetupForParty(PartyInfo info)
	{
		if (info != null && current != info)
		{
			if (current != null)
			{
				clear = true;
				partyBar.Play(false);
				yield return new WaitForSeconds(partyBar.duration);
			}
			CWGachaController.GetInstance().carnivalString = info.title;
			descriptionLabel.text = KFFLocalization.Get(info.description);
			partyLabel.text = KFFLocalization.Get(info.title);
			expiration.text = string.Format(KFFLocalization.Get("!!PARTY_EXPIRATION_DATE"), info.end.ToLocalTime().ToString("MMM d h:mm tt"));
			clear = false;
			partyBar.gameObject.SetActive(true);
			partyBar.Play(true);
			current = info;
			end = info.end;
		}
	}

	public void Update()
	{
		if (ThorProfile.LocalPlay)
		{
			if (Time.unscaledTime >= checkAt) RefreshLocal(false);
			return;
		}
		if (end.HasValue && TFUtils.ServerTime.CompareTo(end.Value) > 0)
		{
			CWGachaController.GetInstance().carnivalString = null;
			current = null;
			end = null;
			clear = true;
			partyBar.Play(false);
			descriptionLabel.text = KFFLocalization.Get("!!E_0_INFOBAR");
		}
	}

	public void OnEnable()
	{
		if (ThorProfile.LocalPlay)
		{
			RefreshLocal(true);
			return;
		}
		GachaManager instance = GachaManager.Instance;
		PartyInfo currentPartyInfo = instance.GetCurrentPartyInfo();
		if (currentPartyInfo != null)
		{
			StartCoroutine(SetupForParty(currentPartyInfo));
		}
		else
		{
			descriptionLabel.text = KFFLocalization.Get("!!E_0_INFOBAR");
		}
	}

	public void ToggleTweenCompleted()
	{
		partyBar.gameObject.SetActive(!clear);
	}

	public void CheckPartyStatus()
	{
		if (current != null)
		{
			partyBar.gameObject.SetActive(true);
			partyBar.Play(true);
		}
	}
}
