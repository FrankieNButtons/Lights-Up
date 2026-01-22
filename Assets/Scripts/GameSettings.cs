using UnityEngine;

public static class GameSettings
{
    private const string MasterVolumeKey = "LightsUp_MasterVolume";
    private const string BodyVisibleKey = "LightsUp_BodyVisible";
    private const string TorchFlickerKey = "LightsUp_TorchFlicker";
    private const string MouseSensitivityKey = "LightsUp_MouseSensitivity";

    public static float MasterVolume { get; private set; } = 1f;
    public static bool BodyVisible { get; private set; } = true;
    public static bool TorchFlickerEnabled { get; private set; } = true;
    public static float MouseSensitivity { get; private set; } = 1000f;
    public const float MouseSensitivityMin = 500f;
    public const float MouseSensitivityMax = 1500f;

    private static bool _loaded;

    public static void Load()
    {
        if (_loaded)
            return;

        MasterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
        BodyVisible = PlayerPrefs.GetInt(BodyVisibleKey, 1) == 1;
        TorchFlickerEnabled = PlayerPrefs.GetInt(TorchFlickerKey, 1) == 1;
        MouseSensitivity = Mathf.Clamp(PlayerPrefs.GetFloat(MouseSensitivityKey, 1000f), MouseSensitivityMin, MouseSensitivityMax);
        ApplyAudio();
        TorchFlicker.SetGlobalFlickerEnabled(TorchFlickerEnabled);
        _loaded = true;
    }

    public static void SetMasterVolume(float value)
    {
        MasterVolume = Mathf.Clamp01(value);
        ApplyAudio();
        PlayerPrefs.SetFloat(MasterVolumeKey, MasterVolume);
    }

    public static void SetBodyVisible(bool visible)
    {
        BodyVisible = visible;
        PlayerPrefs.SetInt(BodyVisibleKey, visible ? 1 : 0);
    }

    public static void SetTorchFlickerEnabled(bool enabled)
    {
        TorchFlickerEnabled = enabled;
        TorchFlicker.SetGlobalFlickerEnabled(enabled);
        PlayerPrefs.SetInt(TorchFlickerKey, enabled ? 1 : 0);
    }

    public static void SetMouseSensitivity(float value)
    {
        MouseSensitivity = Mathf.Clamp(value, MouseSensitivityMin, MouseSensitivityMax);
        PlayerPrefs.SetFloat(MouseSensitivityKey, MouseSensitivity);
    }

    private static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;
    }
}
