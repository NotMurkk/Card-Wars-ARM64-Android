using UnityEngine;

public class CWMenuCameraTarget : MonoBehaviour
{
	public Camera gameCamera;

	public bool followFlag = true;

	// The hand normally covers the front of the table. Frame the whole board
	// on the upper screen while the second display owns the hand.
	private static readonly Vector3 ThorEye = new Vector3(-27.5f, 27f, 0f);
	private static readonly Vector3 ThorAim = new Vector3(-9f, -0.38f, 0f);
	private iTweenEvent boardEye;
	private iTweenEvent boardAim;
	private Vector3 currentEye;
	private Vector3 currentAim;
	private bool dualBoard;

	private bool placingLandscapes;

	private static bool IsBoardPhase(bool landscape)
	{
		BattlePhaseManager phases = BattlePhaseManager.GetInstance();
		return phases != null && phases.Phase == (landscape ? BattlePhase.LandScape : BattlePhase.P1Setup);
	}

	public bool TryPlayBoardView(GameObject source, string eventName, bool follow)
	{
		boardEye = null;
		boardAim = null;
		// The landscape entrance is fired by Continue in the same frame that
		// queues the phase change. The phase itself changes on the next frame.
		bool landscape = eventName == "ToLandscape";
		if (!follow || !gameCamera || gameCamera.gameObject != source ||
			(!landscape && (eventName != "ToP1Setup" || !IsBoardPhase(false))))
		{
			return false;
		}

		iTweenEvent eye = iTweenEvent.GetEvent(source, eventName);
		iTweenEvent aim = iTweenEvent.GetEvent(gameObject, eventName);
		if (!IsBoardMove(eye, landscape ? "Pos_Landscape" : "Pos_P1SetupPosition") ||
			!IsBoardMove(aim, landscape ? "Pos_Landscape" : "Pos_P1SetupTarget"))
		{
			return false;
		}
		placingLandscapes = landscape;
		boardEye = eye;
		boardAim = aim;
		followFlag = true;
		PlayBoardView(UIPanel.OnSecondaryDisplay != null);
		return true;
	}

	private static bool IsBoardMove(iTweenEvent move, string anchorName)
	{
		object position;
		if (!move || move.type != iTweenEvent.TweenType.MoveTo || move.delay != 0f ||
			!move.Values.TryGetValue("position", out position))
		{
			return false;
		}
		Transform anchor = position as Transform;
		return anchor && anchor.name == anchorName;
	}

	private void PlayBoardView(bool dual)
	{
		dualBoard = dual;
		currentEye = MoveBoardCamera(boardEye, dual, ThorEye);
		currentAim = MoveBoardCamera(boardAim, dual, ThorAim);
	}

	private static Vector3 MoveBoardCamera(iTweenEvent move, bool dual, Vector3 destination)
	{
		Transform anchor = (Transform)move.Values["position"];
		if (!dual)
		{
			move.Play();
			return anchor.position;
		}

		// Zero-delay iTween events copy their options synchronously. Restore the
		// original reference immediately so no other transition sees this pose.
		try
		{
			move.Values["position"] = destination;
			move.Play();
			return destination;
		}
		finally
		{
			move.Values["position"] = anchor;
		}
	}

	public void setFollowFlagTrue()
	{
		followFlag = true;
	}

	private void LateUpdate()
	{
		if (followFlag)
		{
			// A display can reconnect in the middle of a turn. Only reframe
			// a settled board shot. Summons and split battle cameras take priority.
			bool dual = UIPanel.OnSecondaryDisplay != null;
			if (dual != dualBoard && boardEye && boardAim && gameCamera.isActiveAndEnabled &&
				(gameCamera.transform.position - currentEye).sqrMagnitude < 0.001f &&
				(transform.position - currentAim).sqrMagnitude < 0.001f &&
				IsBoardPhase(placingLandscapes))
			{
				if (placingLandscapes)
				{
					// Reconnects must not replay ToLandscape's TriggerTutorial callback.
					dualBoard = dual;
					currentEye = dual ? ThorEye : ((Transform)boardEye.Values["position"]).position;
					currentAim = dual ? ThorAim : ((Transform)boardAim.Values["position"]).position;
					iTween.MoveTo(gameCamera.gameObject, currentEye, .35f);
					iTween.MoveTo(gameObject, currentAim, .35f);
				}
				else PlayBoardView(dual);
			}
			gameCamera.transform.LookAt(base.transform);
		}
	}
}
