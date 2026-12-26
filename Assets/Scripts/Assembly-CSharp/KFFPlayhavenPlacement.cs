using UnityEngine;

public class KFFPlayhavenPlacement : MonoBehaviour
{
	public string placementTag;

	public string CustomAndroidURL;

	private void OnEnable()
	{
		// This is the existing shop entry component on the 3D Gems button.
		if (ThorProfile.LocalPlay && placementTag == "game_shop")
			MarketGems.ConfigureLocalShop(transform.parent);
	}

	public void OnClick()
	{
		if (ThorProfile.LocalPlay) return;
		string text = SystemInfo.deviceModel.ToLower();
		if (text.IndexOf("amazon") >= 0 && CustomAndroidURL != null)
		{
			Application.OpenURL(CustomAndroidURL);
		}
		else if ((bool)KFFRequestorController.GetInstance())
		{
			KFFRequestorController.GetInstance().RequestContent(placementTag);
		}
	}
}
