using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class Options : MonoBehaviour
{
	public TextMeshProUGUI sens;

	public TextMeshProUGUI volume;

	public TextMeshProUGUI music;

	public TextMeshProUGUI fov;

	public TextMeshProUGUI[] sounds;

	public TextMeshProUGUI[] graphics;

	public TextMeshProUGUI[] shake;

	public TextMeshProUGUI[] slowmo;

	public TextMeshProUGUI[] blur;

	public Slider sensS;

	public Slider volumeS;

	public Slider musicS;

	public Slider fovS;

	public TextMeshProUGUI[] vibration;

	private Slider controllerSensSlider;
	private TextMeshProUGUI controllerSensValue;

	private void OnEnable()
	{
		EnsureControllerSensitivityControls();
		if (controllerSensSlider != null) controllerSensSlider.SetValueWithoutNotify(ControllerSupport.LookSensitivity);
		RefreshControllerSensitivityLabel(ControllerSupport.LookSensitivity);
		graphics[0].text = "Fancy";
		graphics[1].text = "Fast";
		UpdateList(graphics, GameState.Instance.GetGraphics());
		UpdateList(shake, GameState.Instance.shake);
		UpdateList(slowmo, GameState.Instance.slowmo);
		UpdateList(blur, GameState.Instance.blur);
		if (vibration != null && vibration.Length >= 2)
			UpdateList(vibration, ControllerSupport.VibrationEnabled);
		sensS.value = GameState.Instance.GetSensitivity();
		volumeS.value = GameState.Instance.GetVolume();
		musicS.value = GameState.Instance.GetMusic();
		fovS.value = GameState.Instance.GetFov();
		MonoBehaviour.print(GameState.Instance.GetMusic());
		UpdateSensitivity();
		UpdateFov();
		UpdateVolume();
		UpdateMusic();
	}

	private void EnsureControllerSensitivityControls()
	{
		if (controllerSensSlider != null || sensS == null) return;
		GameObject sliderObject = Instantiate(sensS.gameObject, sensS.transform.parent);
		sliderObject.name = "Controller Sensitivity Slider";
		controllerSensSlider = sliderObject.GetComponent<Slider>();
		RectTransform sourceRect = sensS.GetComponent<RectTransform>();
		RectTransform sliderRect = sliderObject.GetComponent<RectTransform>();
		sliderRect.anchoredPosition = sourceRect.anchoredPosition + new Vector2(0f, 42f);
		controllerSensSlider.minValue = 0.1f;
		controllerSensSlider.maxValue = 5f;
		controllerSensSlider.value = ControllerSupport.LookSensitivity;
		controllerSensSlider.onValueChanged = new Slider.SliderEvent();
		controllerSensSlider.onValueChanged.AddListener(ChangeControllerSensitivity);

		if (sens != null)
		{
			GameObject labelObject = Instantiate(sens.gameObject, sens.transform.parent);
			labelObject.name = "Controller Sensitivity Label";
			controllerSensValue = labelObject.GetComponent<TextMeshProUGUI>();
			RectTransform labelRect = labelObject.GetComponent<RectTransform>();
			labelRect.anchoredPosition = sens.GetComponent<RectTransform>().anchoredPosition + new Vector2(0f, 42f);
		}
		RefreshControllerSensitivityLabel(ControllerSupport.LookSensitivity);
	}

	public void ChangeControllerSensitivity(float value)
	{
		ControllerSupport.LookSensitivity = value;
		RefreshControllerSensitivityLabel(value);
	}

	private void RefreshControllerSensitivityLabel(float value)
	{
		if (controllerSensValue != null) controllerSensValue.text = "PAD " + value.ToString("F2");
	}

	public void ChangeVibration(bool enabled)
	{
		ControllerSupport.VibrationEnabled = enabled;
		if (SaveManager.Instance != null && SaveManager.Instance.state != null)
		{
			SaveManager.Instance.state.controllerVibration = enabled;
			SaveManager.Instance.Save();
		}
		if (vibration != null && vibration.Length >= 2) UpdateList(vibration, enabled);
	}

	public void ChangeGraphics(bool b)
	{
		GameState.Instance.SetGraphics(b);
		UpdateList(graphics, b);
	}

	public void ChangeBlur(bool b)
	{
		GameState.Instance.SetBlur(b);
		UpdateList(blur, b);
	}

	public void ChangeShake(bool b)
	{
		GameState.Instance.SetShake(b);
		UpdateList(shake, b);
	}

	public void ChangeSlowmo(bool b)
	{
		GameState.Instance.SetSlowmo(b);
		UpdateList(slowmo, b);
	}

	public void UpdateSensitivity()
	{
		float value = sensS.value;
		GameState.Instance.SetSensitivity(value);
		sens.text = $"{value:F2}";
	}

	public void UpdateVolume()
	{
		float num = (AudioListener.volume = volumeS.value);
		GameState.Instance.SetVolume(num);
		volume.text = $"{num:F2}";
	}

	public void UpdateMusic()
	{
		float value = musicS.value;
		GameState.Instance.SetMusic(value);
		music.text = $"{value:F2}";
	}

	public void UpdateFov()
	{
		float value = fovS.value;
		GameState.Instance.SetFov(value);
		fov.text = string.Concat(value);
	}

	private void UpdateList(TextMeshProUGUI[] list, bool b)
	{
		if (!b)
		{
			list[1].color = Color.white;
			list[0].color = (Color.clear + Color.white) / 2f;
		}
		else
		{
			list[1].color = (Color.clear + Color.white) / 2f;
			list[0].color = Color.white;
		}
	}
}

