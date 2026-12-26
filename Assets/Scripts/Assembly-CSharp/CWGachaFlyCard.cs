using System.Collections;
using UnityEngine;

public class CWGachaFlyCard : MonoBehaviour
{
	public GameObject flyingObj;

	public Transform parentTr;

	public Transform startTr;

	public Transform destTr;

	public float time;

	public AudioClip earnSound;

	private PanelManager panelMgr;

	private CWUpdatePlayerStats playerStats;

	private PlayerInfoScript pInfo;

	private Coroutine localFlight;

	private GameObject localEffect;

	private void Start()
	{
		panelMgr = PanelManager.GetInstance();
		playerStats = CWUpdatePlayerStats.GetInstance();
		pInfo = PlayerInfoScript.GetInstance();
	}

	private void OnClick()
	{
		if (ThorProfile.LocalPlay)
		{
			// Commit already saved the prize and payment. A leader doesn't add a card.
			// Keep the flight cosmetic so it never owns the shared quest/crafting hold.
			if (!isActiveAndEnabled) return;
			CancelLocalFlight();
			var stats = CWUpdatePlayerStats.GetInstance();
			if (stats != null) stats.RefreshLocalBalances();
			panelMgr = PanelManager.GetInstance();
			localFlight = StartCoroutine(FlyingCard(true));
			return;
		}
		playerStats.holdUpdateFlag = true;
		playerStats.inventoryLabel.text = pInfo.DeckManager.CardCount() - 1 + "/" + pInfo.MaxInventory;
		StartCoroutine(FlyingCard(false));
	}

	private void OnDisable()
	{
		CancelLocalFlight();
	}

	private void CancelLocalFlight()
	{
		if (localFlight != null) StopCoroutine(localFlight);
		ClearLocalFlight();
	}

	private void ClearLocalFlight()
	{
		localFlight = null;
		if (localEffect != null) Destroy(localEffect);
		localEffect = null;
	}

	private IEnumerator FlyingCard(bool local)
	{
		bool arrived = false;
		try
		{
			yield return new WaitForSeconds(0.5f);
			if (local && (!panelMgr || !panelMgr.newCamera || !panelMgr.uiCamera || !startTr || !destTr || !flyingObj))
				yield break;
			Camera source = panelMgr.newCamera.GetComponent<Camera>();
			if (local && !source) yield break;
			Vector3 pos = source.WorldToViewportPoint(startTr.position);
			Vector3 newPos = panelMgr.uiCamera.ViewportToWorldPoint(pos);
			GameObject spawnObj = GetSpawnObj(newPos);
			if (local)
			{
				if (!spawnObj) yield break;
				localEffect = spawnObj;
			}
			iTween.MoveTo(spawnObj, iTween.Hash("position", destTr, "time", time));
			Vector3 sc = new Vector3(0.1f, 0.1f, 0.1f);
			iTween.ScaleTo(spawnObj, iTween.Hash("scale", sc, "time", time));
			yield return new WaitForSeconds(time);
			if (!local) playerStats.holdUpdateFlag = false;
			if (local && !destTr) yield break;
			iTweenEvent tweenEvent = iTweenEvent.GetEvent(destTr.gameObject, "PunchScale");
			if (tweenEvent != null)
			{
				tweenEvent.Play();
			}
			SLOTGameSingleton<SLOTAudioManager>.GetInstance().PlayOneShot(earnSound);
			arrived = true;
		}
		finally
		{
			if (local)
			{
				// A successful prefab has its own three-second lifetime for the trail.
				localFlight = null;
				if (!arrived) ClearLocalFlight();
			}
		}
	}

	private GameObject GetSpawnObj(Vector3 startPos)
	{
		GameObject gameObject = null;
		if (parentTr == null)
		{
			parentTr = base.transform;
		}
		if (flyingObj != null)
		{
			gameObject = SLOTGame.InstantiateFX(flyingObj, startPos, Quaternion.Euler(Vector3.zero)) as GameObject;
			if (gameObject == null) return null;
			gameObject.transform.parent = parentTr;
			gameObject.layer = parentTr.gameObject.layer;
		}
		return gameObject;
	}
}
