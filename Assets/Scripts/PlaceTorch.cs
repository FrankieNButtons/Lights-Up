using UnityEngine;

public class PlaceTorch : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Camera used to cast the ray (usually the player camera)")]
    public Camera playerCamera;

    [Header("Settings")]
    [Tooltip("Max distance for placing a torch")]
    public float maxPlaceDistance = 20f;

    [Tooltip("Small offset along the hit normal to avoid z-fighting with terrain")]
    public float surfaceOffset = 0.05f;

    [Tooltip("Intensity of the torch light")]
    public float lightIntensity = 20f;
    [Tooltip("Warm torch color")]
    public Color torchColor = new Color(1f, 0.55f, 0.1f, 1f);

    [Header("Flicker")]
    public float flickerSpeed = 5f;
    public float flickerAmount = 5f;

    [Header("Sparks")]
    public bool enableSparks = true;
    public float sparksRate = 25f;
    public float sparksLifetime = 0.6f;
    public float sparksSpeed = 0.1f;
    public float sparksSize = 0.25f;
    public float sparksRadius = 0.15f;
    public Texture2D fireTexture;
    public Material fireParticleMaterial;
    public string fireTextureResource = "fire";
    public float riseSpeed = 0.6f;
    public float riseRandom = 0.3f;

    [Header("Audio")]
    public AudioSource torchSource;
    public AudioClip torchClip;

    private Material _cachedFireMaterial;

    private void Update()
    {
        // Right mouse button (1) = place torch
        if (Input.GetMouseButtonDown(1))
        {
            TryPlaceTorch();
        }
    }

    private void TryPlaceTorch()
    {
        if (playerCamera == null)
        {
            return;
        }

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, maxPlaceDistance))
        {
            Vector3 spawnPos = hit.point + hit.normal * surfaceOffset;

            GameObject lightObj = new GameObject("TorchLight");
            Light pt = lightObj.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.range = 8f;
            pt.intensity = lightIntensity;
            pt.shadows = LightShadows.Soft;
            pt.color = torchColor;

            lightObj.transform.position = spawnPos;
            lightObj.transform.rotation = Quaternion.LookRotation(-hit.normal, Vector3.up);
            lightObj.transform.SetParent(hit.collider.transform);

            var flicker = lightObj.AddComponent<TorchFlicker>();
            flicker.baseIntensity = lightIntensity;
            flicker.color = torchColor;
            flicker.flickerSpeed = flickerSpeed;
            flicker.flickerAmount = flickerAmount;

            if (enableSparks)
                BuildSparks(lightObj.transform);

            PlayTorchAudio();
        }
    }

    private void Awake()
    {
        if (torchSource == null)
            torchSource = gameObject.AddComponent<AudioSource>();
        torchSource.playOnAwake = false;
        torchSource.spatialBlend = 0f;
        torchSource.volume = 1f;
    }

    private void PlayTorchAudio()
    {
        if (torchSource == null || torchClip == null) return;
        torchSource.PlayOneShot(torchClip);
    }

    private void BuildSparks(Transform parent)
    {
        GameObject go = new GameObject("TorchSparks");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = sparksLifetime;
        main.startSpeed = sparksSpeed;
        main.startSize = sparksSize;
        main.startColor = torchColor;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 256;
        main.startRotation = 0f;
        main.startRotation3D = false;

        var emission = ps.emission;
        emission.rateOverTime = sparksRate;
        emission.enabled = true;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 18f;
        shape.radius = sparksRadius;
        shape.radiusThickness = 0.6f;
        shape.rotation = new Vector3(-90f, 0f, 0f);

        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(riseSpeed, riseSpeed + riseRandom);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        var limit = ps.limitVelocityOverLifetime;
        limit.enabled = true;
        limit.limit = riseSpeed + riseRandom;
        limit.dampen = 0.1f;

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 0.4f;
        noise.scrollSpeed = 0.25f;

        var colorOverLifetime = ps.colorOverLifetime;
        colorOverLifetime.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] {
                new GradientColorKey(torchColor, 0f),
                new GradientColorKey(Color.yellow, 0.6f),
                new GradientColorKey(Color.black, 1f)
            },
            new[] {
                new GradientAlphaKey(1f, 0f),
                new GradientAlphaKey(0f, 1f)
            }
        );
        colorOverLifetime.color = g;

        var renderer = ps.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = ResolveFireMaterial();

        ps.Play();
    }

    private Material ResolveFireMaterial()
    {
        if (fireParticleMaterial != null) return fireParticleMaterial;
        if (_cachedFireMaterial != null) return _cachedFireMaterial;

        if (fireTexture == null && !string.IsNullOrEmpty(fireTextureResource))
            fireTexture = Resources.Load<Texture2D>(fireTextureResource);
        if (fireTexture == null)
            fireTexture = Resources.Load<Texture2D>("fire");

        if (fireTexture == null) return null;

        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Additive");
        if (shader == null) shader = Shader.Find("Legacy Shaders/Particles/Additive");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) return null;

        _cachedFireMaterial = new Material(shader);
        _cachedFireMaterial.renderQueue = 3000;
        if (_cachedFireMaterial.HasProperty("_BaseMap")) _cachedFireMaterial.SetTexture("_BaseMap", fireTexture);
        else if (_cachedFireMaterial.HasProperty("_MainTex")) _cachedFireMaterial.SetTexture("_MainTex", fireTexture);
        _cachedFireMaterial.name = "TorchFireParticleMat_Runtime";
        return _cachedFireMaterial;
    }
}
