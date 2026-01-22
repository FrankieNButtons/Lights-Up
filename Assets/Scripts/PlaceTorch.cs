using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlaceTorch : MonoBehaviour
{
    [Header("References")]
    [Tooltip("Camera used to cast the ray (usually the player camera)")]
    public Camera playerCamera;
    public RoundManager roundManager;
    public StartMenuController startMenu;
    public Canvas playingCanvas;
    public TMP_FontAsset fallbackFont;
    public bool blockWhenOutOfTorches = true;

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

    [Header("Torch Inventory")]
    public int startingTorches = 100;
    public int torchBuyCost = 1;
    public int torchSellValue = 1;
    public float uiUpdateInterval = 0.25f;

    private Material _cachedFireMaterial;
    private int _torchCount;
    private bool _torchInitialized;
    private float _uiTimer;
    private TextMeshProUGUI _torchText;
    private TextMeshProUGUI _upgradeTorchText;
    private Button _buyTorchButton;
    private Button _sellTorchButton;
    private GameObject _upgradeTorchRoot;
    private readonly List<GameObject> _placedTorchesThisRound = new List<GameObject>();
    private int _torchesPlacedThisRound;

    private void Update()
    {
        // Right mouse button (1) = place torch
        if (Input.GetMouseButtonDown(1))
        {
            TryPlaceTorch();
        }

        ResolveReferences();
        UpdateTorchUI();
    }

    private void TryPlaceTorch()
    {
        if (playerCamera == null)
        {
            return;
        }

        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();

        if (blockWhenOutOfTorches && _torchCount <= 0)
            return;
        // if (blockWhenOutOfTorches && roundManager != null && !roundManager.TryConsumeTorch())
        //     return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        RaycastHit hit;

        if (Physics.Raycast(ray, out hit, maxPlaceDistance))
        {
            if (blockWhenOutOfTorches && !TryConsumeTorch())
                return;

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
            RegisterPlacedTorch(lightObj);
        }
    }

    private void Awake()
    {
        GameProgress.Load();
        if (torchSource == null)
            torchSource = gameObject.AddComponent<AudioSource>();
        torchSource.playOnAwake = false;
        torchSource.spatialBlend = 0f;
        torchSource.volume = 1f;

        if (!_torchInitialized)
        {
            _torchCount = GameProgress.Torches;
            _torchInitialized = true;
        }
    }

    private void Start()
    {
        ResolveReferences();
        EnsureTorchHud();
        EnsureUpgradeTorchUI();
        UpdateTorchUI(true);
    }

    private void PlayTorchAudio()
    {
        if (torchSource == null || torchClip == null) return;
        torchSource.PlayOneShot(torchClip);
    }

    private void ResolveReferences()
    {
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();
        if (startMenu == null)
            startMenu = Object.FindAnyObjectByType<StartMenuController>();
        if (playingCanvas == null)
        {
            var playingUi = GameObject.Find("PlayingUI");
            if (playingUi != null)
                playingCanvas = playingUi.GetComponent<Canvas>();
        }
    }

    private void EnsureTorchHud()
    {
        if (_torchText != null || playingCanvas == null)
            return;

        var torchGo = new GameObject("TorchCounter");
        torchGo.transform.SetParent(playingCanvas.transform, false);
        var torchRect = torchGo.AddComponent<RectTransform>();
        torchRect.anchorMin = new Vector2(1f, 0f);
        torchRect.anchorMax = new Vector2(1f, 0f);
        torchRect.pivot = new Vector2(1f, 0f);
        torchRect.anchoredPosition = new Vector2(-20f, 20f);
        torchRect.sizeDelta = new Vector2(220f, 36f);

        _torchText = torchGo.AddComponent<TextMeshProUGUI>();
        _torchText.font = ResolveFont();
        _torchText.fontSize = 24;
        _torchText.alignment = TextAlignmentOptions.Right;
        _torchText.color = Color.white;
        _torchText.raycastTarget = false;
        _torchText.enableWordWrapping = false;
    }

    private void EnsureUpgradeTorchUI()
    {
        if (startMenu == null || startMenu.upgradePanel == null)
            return;
        if (_upgradeTorchRoot != null)
            return;

        var rootGo = new GameObject("UpgradeTorchPanel");
        rootGo.transform.SetParent(startMenu.upgradePanel.transform, false);
        _upgradeTorchRoot = rootGo;

        var rootRect = rootGo.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, -40f);
        rootRect.sizeDelta = new Vector2(420f, 180f);

        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.08f, 0.6f);

        var title = CreateText(rootGo.transform, "TorchTitle", 26, TextAlignmentOptions.TopLeft);
        title.text = "Torches";
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(16f, -12f);
        titleRect.sizeDelta = new Vector2(-32f, 32f);

        _upgradeTorchText = CreateText(rootGo.transform, "TorchCountText", 22, TextAlignmentOptions.Left);
        var countRect = _upgradeTorchText.rectTransform;
        countRect.anchorMin = new Vector2(0f, 1f);
        countRect.anchorMax = new Vector2(1f, 1f);
        countRect.pivot = new Vector2(0f, 1f);
        countRect.anchoredPosition = new Vector2(16f, -52f);
        countRect.sizeDelta = new Vector2(-32f, 28f);

        _buyTorchButton = CreateUpgradeButton(rootGo.transform, "BuyTorchButton", $"Buy +1 ({torchBuyCost} Credit)", new Vector2(16f, 20f));
        _buyTorchButton.onClick.AddListener(BuyTorch);

        _sellTorchButton = CreateUpgradeButton(rootGo.transform, "SellTorchButton", $"Sell -1 (+{torchSellValue} Credit)", new Vector2(216f, 20f));
        _sellTorchButton.onClick.AddListener(SellTorch);
    }

    private Button CreateUpgradeButton(Transform parent, string name, string label, Vector2 anchoredPosition)
    {
        var btnGo = new GameObject(name);
        btnGo.transform.SetParent(parent, false);
        var rect = btnGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(188f, 44f);

        var img = btnGo.AddComponent<Image>();
        img.color = new Color(0.1f, 0.1f, 0.1f, 0.75f);

        var button = btnGo.AddComponent<Button>();
        button.targetGraphic = img;

        var text = CreateText(btnGo.transform, "Label", 18, TextAlignmentOptions.Center);
        text.text = label;
        text.color = Color.white;
        text.enableWordWrapping = true;
        var textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        return button;
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, int fontSize, TextAlignmentOptions alignment)
    {
        var textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = string.Empty;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.font = ResolveFont();
        return text;
    }

    private TMP_FontAsset ResolveFont()
    {
        if (fallbackFont != null)
            return fallbackFont;

        var tmp = Object.FindAnyObjectByType<TextMeshProUGUI>();
        return tmp != null ? tmp.font : null;
    }

    private void UpdateTorchUI(bool force = false)
    {
        _uiTimer -= Time.unscaledDeltaTime;
        if (!force && _uiTimer > 0f)
            return;

        _uiTimer = uiUpdateInterval;

        EnsureTorchHud();
        EnsureUpgradeTorchUI();

        if (_torchText != null)
            _torchText.text = $"Torch: {_torchCount}";

        if (_upgradeTorchText != null)
            _upgradeTorchText.text = $"Torches: {_torchCount}";

        int credits = roundManager != null ? roundManager.TotalCredits : 0;
        if (_buyTorchButton != null)
            _buyTorchButton.interactable = credits >= torchBuyCost;
        if (_sellTorchButton != null)
            _sellTorchButton.interactable = _torchCount > 0;
    }

    private bool TryConsumeTorch()
    {
        if (_torchCount <= 0)
            return false;

        _torchCount -= 1;
        GameProgress.SetTorches(_torchCount);
        UpdateTorchUI(true);
        return true;
    }

    public void NotifyRoundStarted()
    {
        _torchesPlacedThisRound = 0;
        _placedTorchesThisRound.Clear();
    }

    public void RefundTorchesForFailedRound()
    {
        if (_torchesPlacedThisRound <= 0)
            return;

        _torchCount += _torchesPlacedThisRound;
        _torchesPlacedThisRound = 0;
        GameProgress.SetTorches(_torchCount);

        for (int i = 0; i < _placedTorchesThisRound.Count; i++)
        {
            if (_placedTorchesThisRound[i] != null)
                Destroy(_placedTorchesThisRound[i]);
        }
        _placedTorchesThisRound.Clear();
        UpdateTorchUI(true);
    }

    public void ResetTorches()
    {
        _torchCount = startingTorches;
        _torchesPlacedThisRound = 0;
        _placedTorchesThisRound.Clear();
        GameProgress.SetTorches(_torchCount);
        UpdateTorchUI(true);
    }

    private void RegisterPlacedTorch(GameObject torchObject)
    {
        if (torchObject == null)
            return;

        _placedTorchesThisRound.Add(torchObject);
        _torchesPlacedThisRound += 1;
    }

    public void BuyTorch()
    {
        if (roundManager == null)
            return;

        if (!roundManager.TrySpendCredits(torchBuyCost))
            return;

        _torchCount += 1;
        GameProgress.SetTorches(_torchCount);
        UpdateTorchUI(true);
    }

    public void SellTorch()
    {
        if (_torchCount <= 0)
            return;

        _torchCount -= 1;
        GameProgress.SetTorches(_torchCount);
        if (roundManager != null)
            roundManager.AddCredits(torchSellValue);
        UpdateTorchUI(true);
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
