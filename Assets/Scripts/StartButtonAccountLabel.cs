using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StartButtonAccountLabel : MonoBehaviour {

	// Use this for initialization
	void Start () {

		if (ThorRuntime.LocalPlay)
		{
			GetComponent<UILabel>().text = string.Empty;
			var start = transform.parent ? transform.parent.Find("Start_Label") : null;
			if (start)
			{
				var position = start.localPosition;
				start.localPosition = new Vector3(position.x, 0, position.z);
				var label = start.GetComponent<UILabel>();
				if (label && KFFLocalization.ReturnLang() == LanguageCode.EN)
					label.text = "Tap or press A to start";
			}
			return;
		}

		var PlayerName = PlayerInfoScript.GetInstance().GetPlayerCode();

		if (PlayerName == "ua" || PlayerName == string.Empty)
		{
			PlayerName = "Guest";
		}
		GetComponent<UILabel>().text = "Logged in as " + PlayerName;

	}
	
}
