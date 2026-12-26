using System.Collections;
using UnityEngine;

public class CWResultTapDelegate : MonoBehaviour
{
	public GameObject buttonObj;

	public string functionName;

	public bool disableFlag = true;

	private void Start()
	{
	}

	private void OnEnable()
	{
	}

	private IEnumerator WaitTweenToEnd()
	{
		TweenTransform tw = GetComponent<TweenTransform>();
		float waitTime = tw.duration + tw.delay;
		yield return new WaitForSeconds(waitTime);
		disableFlag = false;
	}

	private void Update()
	{
		bool pressed = Input.GetMouseButtonDown(0);
#if UNITY_ANDROID && !UNITY_EDITOR
		pressed |= ThorHand.ConsumeResultPress(this);
#endif
		if (pressed && !disableFlag)
		{
			buttonObj.SendMessage(functionName, SendMessageOptions.DontRequireReceiver);
			disableFlag = true;
		}
	}
}
