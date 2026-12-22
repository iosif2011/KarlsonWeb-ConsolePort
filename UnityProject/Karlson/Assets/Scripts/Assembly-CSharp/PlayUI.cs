using TMPro;
using UnityEngine;

public class PlayUI : MonoBehaviour
{
	public TextMeshProUGUI[] maps;

	private void Start()
	{
		float[] times = SaveManager.Instance.state.times;
		for (int i = 0; i < maps.Length; i++)
		{
			maps[i].text = times[i] > 0f
				? Timer.Instance.GetFormattedTime(times[i]) : "--:--:--";
		}
	}
}
