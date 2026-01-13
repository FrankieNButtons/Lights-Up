using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[RequireComponent(typeof(MeshFilter))]
public class CaveLightCoverage : MonoBehaviour
{
    [Header("Surface Sampling")]
    [Min(50)] public int maxSamples = 2000;
    [Min(0.001f)] public float surfaceOffset = 0.03f;

    [Header("Lighting Thresholds")]
    [Min(0f)] public float lightThreshold = 0.35f;
    [Range(0f, 1f)] public float fullyLitThreshold = 0.95f;

    [Header("Natural Light")]
    public bool includeAmbient = true;
    [Min(0f)] public float ambientBoost = 0.1f;

    [Header("Sampling Runtime")]
    [Min(0.05f)] public float updateInterval = 0.5f;
    [Min(0.1f)] public float lightRefreshInterval = 1.5f;
    public bool useUnscaledTime = false;

    [Header("Occlusion")]
    public LayerMask occlusionMask = ~0;

    public float LitRatio { get; private set; }
    public bool IsFullyLit => LitRatio >= fullyLitThreshold;

    public event System.Action<float> OnLitRatioChanged;

    private struct Sample
    {
        public Vector3 localPos;
        public Vector3 localNormal;
        public float weight;
    }

    private readonly List<Sample> _samples = new();
    private readonly List<Light> _lights = new();

    private Mesh _lastMesh;
    private float _nextLightRefreshTime;

    private void Start()
    {
        RebuildSamplesIfNeeded();
        StartCoroutine(SampleLoop());
    }

    private IEnumerator SampleLoop()
    {
        while (true)
        {
            RebuildSamplesIfNeeded();
            RefreshLightsIfNeeded();
            if (_samples.Count > 0)
                EvaluateCoverage();

            if (useUnscaledTime)
                yield return new WaitForSecondsRealtime(updateInterval);
            else
                yield return new WaitForSeconds(updateInterval);
        }
    }

    private void RefreshLightsIfNeeded()
    {
        float now = useUnscaledTime ? Time.unscaledTime : Time.time;
        if (now < _nextLightRefreshTime)
            return;

        _lights.Clear();
        _lights.AddRange(FindObjectsByType<Light>(FindObjectsSortMode.None));
        _nextLightRefreshTime = now + lightRefreshInterval;
    }

    private void RebuildSamplesIfNeeded()
    {
        var mf = GetComponent<MeshFilter>();
        if (mf == null || mf.sharedMesh == null)
            return;

        if (mf.sharedMesh == _lastMesh && _samples.Count > 0)
            return;

        _lastMesh = mf.sharedMesh;
        BuildSamples(_lastMesh);
    }

    private void BuildSamples(Mesh mesh)
    {
        _samples.Clear();
        var verts = mesh.vertices;
        var tris = mesh.triangles;
        if (tris.Length < 3)
            return;

        int triCount = tris.Length / 3;
        int stride = Mathf.Max(1, triCount / Mathf.Max(1, maxSamples));

        float totalArea = 0f;
        for (int t = 0; t < triCount; t += stride)
        {
            int triIndex = t * 3;
            Vector3 v0 = verts[tris[triIndex]];
            Vector3 v1 = verts[tris[triIndex + 1]];
            Vector3 v2 = verts[tris[triIndex + 2]];

            Vector3 n = Vector3.Cross(v1 - v0, v2 - v0);
            float area = n.magnitude * 0.5f;
            if (area <= 0f)
                continue;

            n.Normalize();
            Vector3 c = (v0 + v1 + v2) / 3f;
            _samples.Add(new Sample { localPos = c, localNormal = n, weight = area });
            totalArea += area;
        }

        if (totalArea <= 0f)
            return;

        for (int i = 0; i < _samples.Count; i++)
        {
            var s = _samples[i];
            s.weight /= totalArea;
            _samples[i] = s;
        }
    }

    private void EvaluateCoverage()
    {
        float litWeight = 0f;

        for (int i = 0; i < _samples.Count; i++)
        {
            var s = _samples[i];
            Vector3 worldPos = transform.TransformPoint(s.localPos);
            Vector3 worldNormal = transform.TransformDirection(s.localNormal).normalized;
            Vector3 rayStart = worldPos + worldNormal * surfaceOffset;

            float lightValue = includeAmbient ? RenderSettings.ambientIntensity + ambientBoost : ambientBoost;

            for (int l = 0; l < _lights.Count; l++)
            {
                var light = _lights[l];
                if (light == null || !light.enabled || light.intensity <= 0f)
                    continue;

                switch (light.type)
                {
                    case LightType.Point:
                    {
                        if (!TryPointLight(light, rayStart, out float contrib))
                            continue;
                        lightValue += contrib;
                        break;
                    }
                    case LightType.Spot:
                    {
                        if (!TrySpotLight(light, rayStart, out float contrib))
                            continue;
                        lightValue += contrib;
                        break;
                    }
                    case LightType.Directional:
                    {
                        if (!TryDirectionalLight(light, rayStart))
                            continue;
                        lightValue += light.intensity;
                        break;
                    }
                }

                if (lightValue >= lightThreshold)
                    break;
            }

            if (lightValue >= lightThreshold)
                litWeight += s.weight;
        }

        if (!Mathf.Approximately(LitRatio, litWeight))
        {
            LitRatio = litWeight;
            OnLitRatioChanged?.Invoke(LitRatio);
        }
    }

    private bool TryPointLight(Light light, Vector3 rayStart, out float contribution)
    {
        contribution = 0f;
        Vector3 toLight = light.transform.position - rayStart;
        float dist = toLight.magnitude;
        if (dist > light.range || dist <= 0.001f)
            return false;

        if (Physics.Raycast(rayStart, toLight / dist, dist, occlusionMask, QueryTriggerInteraction.Ignore))
            return false;

        float atten = 1f - (dist / light.range);
        contribution = light.intensity * atten;
        return true;
    }

    private bool TrySpotLight(Light light, Vector3 rayStart, out float contribution)
    {
        contribution = 0f;
        Vector3 toLight = light.transform.position - rayStart;
        float dist = toLight.magnitude;
        if (dist > light.range || dist <= 0.001f)
            return false;

        Vector3 dirToLight = toLight / dist;
        float angle = Vector3.Angle(-light.transform.forward, dirToLight);
        float halfAngle = light.spotAngle * 0.5f;
        if (angle > halfAngle)
            return false;

        if (Physics.Raycast(rayStart, dirToLight, dist, occlusionMask, QueryTriggerInteraction.Ignore))
            return false;

        float atten = 1f - (dist / light.range);
        float cone = Mathf.Clamp01(1f - (angle / halfAngle));
        contribution = light.intensity * atten * cone;
        return true;
    }

    private bool TryDirectionalLight(Light light, Vector3 rayStart)
    {
        Vector3 rayDir = -light.transform.forward;
        if (Physics.Raycast(rayStart, rayDir, 1000f, occlusionMask, QueryTriggerInteraction.Ignore))
            return false;
        return true;
    }
}
