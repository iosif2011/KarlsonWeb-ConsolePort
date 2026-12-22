using UnityEngine;
using UnityEngine.SceneManagement;

public class Managers : MonoBehaviour
{
	public static Managers Instance { get; private set; }

	private void Start()
	{
		UnityEngine.Object.DontDestroyOnLoad(base.gameObject);
		SceneManager.LoadScene("MainMenu");
		Time.timeScale = 1f;
		QualitySettings.vSyncCount = 0;
#if UNITY_WEBGL && !UNITY_EDITOR
		Application.targetFrameRate = -1;
#else
		Application.targetFrameRate = 240;
#endif
	}
}
