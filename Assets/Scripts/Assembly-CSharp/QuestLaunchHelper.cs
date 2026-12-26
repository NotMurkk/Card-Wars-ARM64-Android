using System.Collections;
using UnityEngine;

[RequireComponent(typeof(NisLaunchHelper))]
public class QuestLaunchHelper : MonoBehaviour
{
	private string launchingQuestId;

	public bool isLaunching
	{
		get
		{
			return launchingQuestId != null;
		}
	}

	public void LaunchQuest(string questId, Deck playerDeckCopy, Deck opponentDeckCopy = null, BattleResolver questBattleResolver = null)
	{
		StartCoroutine(CoroutineLaunchQuest(questId, playerDeckCopy, opponentDeckCopy, questBattleResolver));
	}

	private IEnumerator CoroutineLaunchQuest(string questId, Deck playerDeckCopy, Deck opponentDeckCopy, BattleResolver questBattleResolver)
	{
		if (launchingQuestId != null)
		{
			TFUtils.DebugLog("Busy launching quest " + launchingQuestId + ". Ignoring request to launch quest " + questId);
			yield break;
		}
		QuestData qd = QuestManager.Instance.GetQuest(questId);
		if (qd == null)
		{
			TFUtils.DebugLog("Failed to launch quest " + questId);
			yield break;
		}
		launchingQuestId = questId;
		ThorLoad.Mark("quest-launch");
		if (qd.NisPreLaunch != null && (qd.NisPlayAlways || PlayerInfoScript.GetInstance().GetQuestProgress(qd) <= 0))
		{
			bool nisComplete = false;
			NisLaunchHelper nisLauncher = GetComponent<NisLaunchHelper>();
			nisLauncher.OnceComplete(delegate
			{
				nisComplete = true;
			});
			nisLauncher.LaunchNis(qd.NisPreLaunch);
			while (!nisComplete)
			{
				yield return null;
			}
		}
		if (DebugFlagsScript.GetInstance().stopTutorial)
		{
			GlobalFlags.Instance.stopTutorial = true;
		}
		GameState gameState = GameState.Instance;
		gameState.ResetFromQuestData(qd, playerDeckCopy, opponentDeckCopy);
		gameState.BattleResolver = questBattleResolver;
		yield return StartCoroutine(PlayVO(gameState.GetCharacter(PlayerType.Opponent)));
		if (!ThorProfile.LocalPlay) yield return Resources.UnloadUnusedAssets();
		ThorLoad.Mark("quest-loading-screen");
		SLOTGameSingleton<SLOTSceneManager>.GetInstance().LoadLevel("LoadingScreen");
		yield return new WaitForSeconds(0.05f);
		CleanupNisHelper();
		launchingQuestId = null;
	}

	private IEnumerator PlayVO(CharacterData charDataVO)
	{
		UICamera.useInputEnabler = true;
		AudioClip charVO = SLOTGameSingleton<SLOTResourceManager>.GetInstance().LoadResource("GoVO/" + charDataVO.GoVO) as AudioClip;
		if (charVO == null)
		{
			charVO = SLOTGameSingleton<SLOTResourceManager>.GetInstance().LoadResource("VO/GoVO/" + charDataVO.GoVO) as AudioClip;
		}
		AudioSource source = null;
		if (charVO != null)
		{
			source = SLOTGameSingleton<SLOTAudioManager>.GetInstance().PlayVO(GetComponent<AudioSource>(), charVO);
		}
		if (ThorProfile.LocalPlay)
		{
			// PlayVO keeps the clip on the source. Reclaim unused assets while
			// the line plays and finish both jobs before the scene transition.
			ThorLoad.Mark("quest-voice");
			float deadline = Time.realtimeSinceStartup + (charVO == null ? 0f : charVO.length + 0.25f);
			var cleanup = Resources.UnloadUnusedAssets();
			if (!cleanup.isDone) yield return cleanup;
			ThorLoad.Mark("quest-cleanup-done");
			while (source && source.clip == charVO && source.isPlaying && Time.realtimeSinceStartup < deadline)
			{
				yield return null;
			}
		}
		else if (charVO != null)
		{
			yield return new WaitForSeconds(1.7f);
		}
		UICamera.useInputEnabler = false;
	}

	private void CleanupNisHelper()
	{
		GetComponent<NisLaunchHelper>().Reset();
	}
}
