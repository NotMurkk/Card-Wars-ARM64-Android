using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LogoPanelScript : MonoBehaviour
{
	public UITexture CNLogo;

	public UITexture D3Logo;

	public UITexture KFFLogo;

	public UITexture Loading;

	public UITexture Background;

	public TweenColor backGroundTween;

	public bool IsComplete;

	private float Alpha;

	private float Timer;

	private bool isReturn;
	private bool shortIntro;

	private void Start()
	{
		if (CNLogo != null)
		{
			CNLogo.enabled = true;
			CNLogo.color = new Color(1f, 1f, 1f, 0f);
		}
		if (D3Logo != null)
		{
			D3Logo.enabled = true;
			D3Logo.color = new Color(1f, 1f, 1f, 0f);
		}
		if (KFFLogo != null)
		{
			KFFLogo.enabled = true;
			KFFLogo.color = new Color(1f, 1f, 1f, 0f);
		}
		if (Background != null)
		{
			Background.enabled = true;
			backGroundTween = Background.GetComponent<TweenColor>();
		}
		shortIntro = ThorProfile.LocalPlay;
		isReturn = GlobalFlags.Instance.ReturnToMainMenu || GlobalFlags.Instance.ReturnToBuildDeck;
		if (isReturn)
		{
			IsComplete = true;
			if (Loading != null)
			{
				Loading.enabled = true;
				Loading.color = new Color(1f, 1f, 1f, 1f);
			}
			if (CNLogo != null)
			{
				CNLogo.enabled = false;
			}
			if (D3Logo != null)
			{
				D3Logo.enabled = false;
			}
			if (KFFLogo != null)
			{
				KFFLogo.enabled = false;
			}
			if (Background != null)
			{
				Background.enabled = false;
			}
		}
		else
		{
			if (Loading != null)
			{
				Loading.enabled = false;
			}
			if (!AuthScreenController.AuthStarted)
			{
				PlayerInfoScript.GetInstance().Login();
			}
		}
	}

	private void CleanupAndDestroy()
	{
		CNLogo = null;
		D3Logo = null;
		KFFLogo = null;
		Background = null;
		Loading = null;
		Object.Destroy(base.gameObject);
		SLOTGame.GetInstance().StartCoroutine(DelayedResourceUnload());
	}

	private IEnumerator DelayedResourceUnload()
	{
		yield return 0;
		yield return 0;
		Resources.UnloadUnusedAssets();
	}

	public void Complete()
	{
		if ((bool)Loading)
		{
			Loading.enabled = false;
		}
		CleanupAndDestroy();
	}

	// Give each bundled logo one second, including a short fade at either end.
	// Cap individual steps so a slow asset frame cannot skip a logo.
	private void UpdateShortIntro()
	{
		float previous = Timer;
		Timer += Mathf.Min(Time.unscaledDeltaTime, 0.1f);
		if (previous < 1f && Timer >= 1f && backGroundTween != null)
		{
			backGroundTween.duration = 0.25f;
			backGroundTween.Play(true);
		}
		FadeLogo(CNLogo, Timer);
		FadeLogo(D3Logo, Timer - 1f);
		FadeLogo(KFFLogo, Timer - 2f);
		if (Timer >= 3f)
		{
			IsComplete = true;
			ThorLoad.Mark("logos-complete");
			CleanupAndDestroy();
		}
	}

	private static void FadeLogo(UITexture logo, float elapsed)
	{
		if (logo == null) return;
		float alpha = Mathf.Clamp01(Mathf.Min(elapsed, 1f - elapsed) / 0.18f);
		if (logo.color.a != alpha) logo.color = new Color(1f, 1f, 1f, alpha);
	}

	private void Update()
	{
		if (shortIntro && !isReturn && !IsComplete)
		{
			UpdateShortIntro();
			return;
		}
		if (!isReturn)
		{
			Timer += Time.deltaTime;
			if (Timer < 2f)
			{
				Alpha += Time.deltaTime;
				CNLogo.color = new Color(1f, 1f, 1f, Mathf.Clamp(Alpha, 0f, 1f));
			}
			else if (Timer < 4f)
			{
				Alpha -= Time.deltaTime;
				CNLogo.color = new Color(1f, 1f, 1f, Mathf.Clamp(Alpha, 0f, 1f));
			}
			else if (Timer < 6f)
			{
				backGroundTween.Play(true);
				CNLogo.color = new Color(1f, 1f, 1f, 0f);
				Alpha += Time.deltaTime;
				D3Logo.color = new Color(1f, 1f, 1f, Mathf.Clamp(Alpha, 0f, 1f));
			}
			else if (Timer < 8f)
			{
				Alpha -= Time.deltaTime;
				D3Logo.color = new Color(1f, 1f, 1f, Mathf.Clamp(Alpha, 0f, 1f));
			}
			else if (Timer < 10f)
			{
				D3Logo.color = new Color(1f, 1f, 1f, 0f);
				Alpha += Time.deltaTime;
				KFFLogo.color = new Color(1f, 1f, 1f, Mathf.Clamp(Alpha, 0f, 1f));
			}
			else if (Timer < 12f)
			{
				Alpha -= Time.deltaTime;
				KFFLogo.color = new Color(1f, 1f, 1f, Mathf.Clamp(Alpha, 0f, 1f));
			}
			else
			{
				IsComplete = true;
				CleanupAndDestroy();
			}
		}
	}
}

// Only fixed stage names, Unity scene names and an elapsed clock go to logcat.
internal static class ThorLoad
{
	[RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
	private static void Install()
	{
		if (!ThorProfile.LocalPlay) return;
		SceneManager.sceneLoaded -= OnSceneLoaded;
		SceneManager.sceneLoaded += OnSceneLoaded;
		Mark("boot");
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		Mark("scene-" + scene.name);
	}

	internal static void Mark(string stage)
	{
		if (ThorProfile.LocalPlay)
			UnityEngine.Debug.Log("ThorLoad " + stage + " " + (long)(Time.realtimeSinceStartupAsDouble * 1000.0) + "ms");
	}
}
