using UnityEngine;

public static class GameSettings
{
    private const string MasterVolumeKey = "LightsUp_MasterVolume";
    private const string BodyVisibleKey = "LightsUp_BodyVisible";
    private const string TorchFlickerKey = "LightsUp_TorchFlicker";

    public static float MasterVolume { get; private set; } = 1f;
    public static bool BodyVisible { get; private set; } = true;
    public static bool TorchFlickerEnabled { get; private set; } = true;

    private static bool _loaded;

    public static void Load()
    {
        if (_loaded)
            return;

        MasterVolume = PlayerPrefs.GetFloat(MasterVolumeKey, 1f);
        BodyVisible = PlayerPrefs.GetInt(BodyVisibleKey, 1) == 1;
        TorchFlickerEnabled = PlayerPrefs.GetInt(TorchFlickerKey, 1) == 1;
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

    private static void ApplyAudio()
    {
        AudioListener.volume = MasterVolume;
    }
}
