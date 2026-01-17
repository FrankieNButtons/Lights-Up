using UnityEngine;

public class LogoImpulse : MonoBehaviour
{
    [Header("Pulse")]
    [Min(0f)] public float amplitude = 0.08f;
    [Min(0.01f)] public float frequency = 1f;

    Vector3 _baseScale;

    void Awake()
    {
        _baseScale = transform.localScale;
    }

    void Update()
    {
        float t = Time.unscaledTime * Mathf.PI * 2f * frequency;
        float scale = 1f + Mathf.Sin(t) * amplitude;
        transform.localScale = _baseScale * scale;
    }
}
