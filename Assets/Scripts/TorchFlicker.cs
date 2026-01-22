using UnityEngine;

[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    public static bool FlickerEnabled = true;

    public float baseIntensity = 3f;
    public float flickerAmount = 0.35f;
    public float flickerSpeed = 6f;
    public Color color = new Color(1f, 0.55f, 0.1f, 1f);

    private Light _light;
    private float _seed;

    private void Awake()
    {
        _light = GetComponent<Light>();
        _seed = Random.Range(0f, 100f);
    }

    private void Update()
    {
        if (_light == null) return;
        if (!FlickerEnabled)
        {
            _light.intensity = baseIntensity;
            _light.color = color;
            return;
        }
        float n = Mathf.PerlinNoise(_seed, Time.time * flickerSpeed);
        float flicker = (n - 0.5f) * 2f * flickerAmount;
        _light.intensity = Mathf.Max(0f, baseIntensity + flicker);
        _light.color = color;
    }

    public static void SetGlobalFlickerEnabled(bool enabled)
    {
        FlickerEnabled = enabled;
    }
}
