using UnityEngine;

public class UpsightMonoBehavior : MonoBehaviour
{
	public string androidAppToken;

	public string androidAppSecret;

	public string gcmProjectNumber;

	public string iosAppToken;

	public string iosAppSecret;

	public bool registerForPushNotifications;

	private void Start()
	{
		if (ThorRuntime.LocalPlay) return;
		Upsight.init(androidAppToken, androidAppSecret, gcmProjectNumber);
		Upsight.requestAppOpen();
		if (registerForPushNotifications)
		{
			Upsight.registerForPushNotifications();
		}
	}
}
