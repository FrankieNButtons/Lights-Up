using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class RoundManager : MonoBehaviour
{
    public enum RoundEndReason
    {
        EnduranceDepleted,
        QuitToMenu,
        ReturnedSafely // New Reason
    }

    public static RoundManager Instance { get; private set; }

    [Header("Endurance")]
    public float maxEndurance = 500f;
    public float standingDrainPerSecond = 1f;
    public float walkingDrainPerSecond = 2f;
    public float jumpingDrainPerSecond = 3f;
    public float diggingDrainPerSecond = 4f;

    [Header("Lighting Drain")]
    public float unlitDrainMultiplier = 2f;
    public float litCheckInterval = 0.5f;
    public float litCheckOffset = 0.6f;
    public LayerMask lightOcclusionMask = ~0;

    [Header("Detection")]
    [Tooltip("Select layers that block the sky (e.g. Ground, Rocks). If the raycast hits nothing, player is 'Safe'.")]
    public LayerMask skyLayerMask;
    public float skyCheckDistance = 500f;
    public float skyCheckOffset = 0.8f;

    // [Header("Torches")]
    // public int startingTorches = 100;
    // public int torchBuyCost = 1;
    // public int torchSellValue = 1;

    [Header("Round Flow")]
    public bool disableGameplayOnRoundEnd = true;
    public bool showSummaryOnRoundEnd = true;

    [Header("Upgrades - Energy Drink")]
    public int energyDrinkCost = 25;
    public float energyDrinkEnduranceBonus = 50f;

    [Header("Upgrades - Pickaxe")]
    public int stonePickCost = 99;
    public int ironPickCost = 199;
    public int goldPickCost = 499;
    public int diamondPickCost = 999;

    [Header("UI - General")]
    public Canvas playingCanvas;
    public TMP_FontAsset fallbackFont;
    public Sprite panelSprite;
    public Color panelColor = new Color(0.05f, 0.05f, 0.05f, 0.85f);
    public Sprite enduranceIcon;
    public Sprite lightIcon;

    [Header("UI - External")]
    // Assign the Text component located inside your Start Menu -> Upgrade Panel here
    public TextMeshProUGUI upgradeCreditText;

    [Header("UI - Leaderboard")]
    public Vector2 leaderboardPanelSize = new Vector2(340f, 240f);
    public Vector2 leaderboardPanelOffset = new Vector2(60f, 0f);
    public int leaderboardFontSize = 26;

    [Header("UI - Summary")]
    public Vector2 summaryPanelSize = new Vector2(520f, 400f);
    public int summaryTitleFontSize = 34;
    public int summaryBodyFontSize = 24;
    public int summaryCreditFontSize = 30;
    public float creditCountDuration = 1.25f;
    public float uiUpdateInterval = 0.25f;

    public float Endurance => _endurance;
    public bool RoundActive => _roundActive;
    public int TotalCredits => _totalCredits;
    public int LastRoundCredits => _lastRoundCredits;
    // public int TorchCount => _torchCount;
    public float EnduranceConsumeRate => _roundMaxEndurance <= 0f
        ? 0f
        : Mathf.Clamp01((_roundMaxEndurance - _endurance) / _roundMaxEndurance);
    public bool SummaryVisible => _summaryCanvas != null && _summaryCanvas.gameObject.activeSelf;

    private PlayerMovement _player;
    private GenerateOres _ores;
    private CaveLightCoverage _coverage;
    private StartMenuController _startMenu;

    private float _endurance;
    private bool _roundActive;
    private bool _roundEnded;
    private float _uiTimer;
    private float _upgradeUiTimer;
    private float _statusUiTimer;
    private float _nextLitCheckTime;
    private bool _playerIsLit = true;
    private float _roundMaxEndurance;
    private int _pendingEnergyDrinks;

    private int _roundStartBonus;
    private readonly Dictionary<GenerateOres.OreType, int> _roundStartCounts = new();

    private int _totalCredits;
    private int _lastRoundCredits;
    // private int _torchCount;
    // private bool _torchInitialized;

    private DestroyCube _destroyCube;
    private PlaceTorch _torchPlacer;
    private bool _pickaxeOwnershipInitialized;
    private DestroyCube.PickaxeTier _currentPickaxe = DestroyCube.PickaxeTier.Wood;
    private bool _pickaxeStoneOwned;
    private bool _pickaxeIronOwned;
    private bool _pickaxeGoldOwned;
    private bool _pickaxeDiamondOwned;

    private RectTransform _leaderboardRoot;
    private TextMeshProUGUI _leaderboardText;

    // Summary UI Elements
    private Canvas _summaryCanvas;
    private TextMeshProUGUI _summaryText;
    private TextMeshProUGUI _creditEarnedText;
    private Button _finishButton;
    private Coroutine _creditRoutine;
    private RectTransform _statusRoot;
    private Image _enduranceFill;
    private TextMeshProUGUI _enduranceText;
    private Image _lightFill;
    private TextMeshProUGUI _lightText;
    private Image _aimPointImage;
    // private TextMeshProUGUI _torchText;
    // private GameObject _upgradeTorchRoot;
    // private TextMeshProUGUI _upgradeTorchText;
    // private Button _buyTorchButton;
    // private Button _sellTorchButton;
    private GameObject _energyDrinkRoot;
    private TextMeshProUGUI _energyDrinkText;
    private Button _energyDrinkButton;
    private GameObject _pickaxeRoot;
    private TextMeshProUGUI _pickaxeCurrentText;
    private Button _pickaxePrevButton;
    private Button _pickaxeNextButton;
    private readonly Dictionary<DestroyCube.PickaxeTier, Button> _pickaxeBuyButtons = new();
    private readonly Dictionary<DestroyCube.PickaxeTier, TextMeshProUGUI> _pickaxeBuyLabels = new();
    private Button _resetButton;

    // Internal helper for UI generation
    private Sprite _proceduralSprite;

    private readonly StringBuilder _sb = new StringBuilder(256);

    private static readonly GenerateOres.OreType[] LeaderboardOrder =
    {
        GenerateOres.OreType.Coal,
        GenerateOres.OreType.Bronze,
        GenerateOres.OreType.Iron,
        GenerateOres.OreType.Gold,
        GenerateOres.OreType.Diamond
    };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Object.FindAnyObjectByType<RoundManager>() != null)
            return;

        var go = new GameObject("RoundManager");
        go.AddComponent<RoundManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        GameProgress.Load();

        Instance = this;
        DontDestroyOnLoad(gameObject);
        _endurance = maxEndurance;
        _roundMaxEndurance = maxEndurance;

        // if (!_torchInitialized)
        // {
        //     _torchCount = startingTorches;
        //     _torchInitialized = true;
        // }

        LoadProgressFromStorage();
        UpdateUpgradePanelText();
    }

    private void Start()
    {
        ResolveReferences();
        EnsureLeaderboardUI();
        EnsureSummaryUI();
    }

    private void Update()
    {
        ResolveReferences();
        UpdateLeaderboard();
        UpdateUpgradePanelText();
        EnsureStatusUI();
        UpdateStatusUI();

        if (!_roundActive || _roundEnded)
            return;

        UpdateLitStatus();
        UpdateEndurance();
    }

    public void BeginRound()
    {
        ResolveReferences();
        EnsureLeaderboardUI();
        EnsureSummaryUI();
        EnsureStatusUI();

        _roundActive = true;
        _roundEnded = false;
        _roundMaxEndurance = maxEndurance + (energyDrinkEnduranceBonus * Mathf.Max(0, _pendingEnergyDrinks));
        _endurance = _roundMaxEndurance;
        _pendingEnergyDrinks = 0;
        GameProgress.SetPendingEnergyDrinks(_pendingEnergyDrinks);
        UpdateUpgradePanelText();
        CaptureRoundBaseline();
        HideSummaryPanel();
        SetGameplayEnabled(true);

        if (_torchPlacer == null)
            _torchPlacer = Object.FindAnyObjectByType<PlaceTorch>();
        if (_torchPlacer != null)
            _torchPlacer.NotifyRoundStarted();

        EnsurePickaxeState();
        ApplyPickaxeToPlayer();
    }

    public bool IsPlayerUnderSky()
    {
        if (_player == null) return false;

        Vector3 origin = _player.transform.position + Vector3.up * skyCheckOffset;
        int mask = skyLayerMask.value == 0 ? Physics.DefaultRaycastLayers : skyLayerMask.value;
        var hits = Physics.RaycastAll(origin, Vector3.up, skyCheckDistance, mask, QueryTriggerInteraction.Ignore);

        for (int i = 0; i < hits.Length; i++)
        {
            var hit = hits[i];
            if (hit.collider == null)
                continue;
            if (_player != null && hit.collider.transform.IsChildOf(_player.transform))
                continue;
            return false;
        }

        return true;
    }

    public void EndRound(RoundEndReason reason, bool? returnSafeOverride = null)
    {
        if (!_roundActive || _roundEnded)
            return;

        _roundEnded = true;
        _roundActive = false;

        // 1. Calculate Base Credits
        int oreBonus = GetRoundOreBonus();
        float lightUpRate = _coverage != null ? _coverage.LitRatio : 0f;
        float enduranceRate = EnduranceConsumeRate;
        bool returnSave = returnSafeOverride ?? IsPlayerUnderSky();

        if (!returnSave)
        {
            if (_torchPlacer == null)
                _torchPlacer = Object.FindAnyObjectByType<PlaceTorch>();
            if (_torchPlacer != null)
                _torchPlacer.RefundTorchesForFailedRound();
        }

        // 2. Apply "Return Save" Logic
        float safetyMultiplier = returnSave ? 1.0f : 0.5f;

        float creditRaw = oreBonus * (lightUpRate + enduranceRate) * 0.5f;

        // Apply penalty
        creditRaw *= safetyMultiplier;

        int finalCredit = Mathf.Max(0, Mathf.RoundToInt(creditRaw));

        _lastRoundCredits = finalCredit;
        _totalCredits += finalCredit;
        GameProgress.SetCredits(_totalCredits);

        // Update external UI immediately
        UpdateUpgradePanelText();

        if (showSummaryOnRoundEnd)
            ShowSummaryPanel(oreBonus, lightUpRate, enduranceRate, finalCredit, _totalCredits, reason, safetyMultiplier, returnSave);

        if (disableGameplayOnRoundEnd)
            SetGameplayEnabled(false);
    }

    private void UpdateEndurance()
    {
        if (_player == null || !_player.enabled)
            return;

        float drainPerSecond = standingDrainPerSecond;
        if (_player.IsMining)
            drainPerSecond = diggingDrainPerSecond;
        else if (_player.IsAirborne)
            drainPerSecond = jumpingDrainPerSecond;
        else if (_player.IsMoving)
            drainPerSecond = walkingDrainPerSecond;

        if (!_playerIsLit)
            drainPerSecond *= Mathf.Max(1f, unlitDrainMultiplier);

        _endurance = Mathf.Max(0f, _endurance - drainPerSecond * Time.deltaTime);

        if (_endurance <= 0f)
            EndRound(RoundEndReason.EnduranceDepleted);
    }

    private void UpdateLitStatus()
    {
        if (Time.time < _nextLitCheckTime)
            return;

        _nextLitCheckTime = Time.time + Mathf.Max(0.05f, litCheckInterval);
        _playerIsLit = IsPlayerLit();
    }

    private bool IsPlayerLit()
    {
        if (_player == null)
            return true;

        Vector3 origin = _player.transform.position + Vector3.up * litCheckOffset;
        var lights = Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
        if (lights == null || lights.Length == 0)
            return false;

        for (int i = 0; i < lights.Length; i++)
        {
            var light = lights[i];
            if (light == null || !light.enabled || light.intensity <= 0f)
                continue;

            if (light.type == LightType.Directional)
            {
                if (IsPlayerUnderSky())
                    return true;
                continue;
            }

            Vector3 toLight = light.transform.position - origin;
            float dist = toLight.magnitude;
            if (dist <= 0.001f || dist > light.range)
                continue;

            if (light.type == LightType.Spot)
            {
                Vector3 dirFromLight = -toLight / dist;
                float angle = Vector3.Angle(light.transform.forward, dirFromLight);
                if (angle > light.spotAngle * 0.5f)
                    continue;
            }

            Vector3 dir = toLight / dist;
            bool blocked = Physics.Raycast(origin, dir, out RaycastHit hit, dist, lightOcclusionMask, QueryTriggerInteraction.Ignore);
            if (blocked && hit.collider != null && _player != null && hit.collider.transform.IsChildOf(_player.transform))
                blocked = false;

            if (!blocked)
                return true;
        }

        return false;
    }

    private void UpdateUpgradePanelText()
    {
        _upgradeUiTimer -= Time.unscaledDeltaTime;
        if (_upgradeUiTimer > 0f)
            return;

        _upgradeUiTimer = uiUpdateInterval;

        if (upgradeCreditText == null)
            upgradeCreditText = FindUpgradeCreditText();
        // EnsureUpgradeTorchUI();
        EnsureEnergyDrinkUI();
        EnsurePickaxeUI();
        EnsureResetButton();

        if (upgradeCreditText != null)
            upgradeCreditText.text = $"Total Credits: {_totalCredits}";
        // if (_upgradeTorchText != null)
        //     _upgradeTorchText.text = $"Torches: {_torchCount}";
        // if (_buyTorchButton != null)
        //     _buyTorchButton.interactable = _totalCredits >= torchBuyCost;
        // if (_sellTorchButton != null)
        //     _sellTorchButton.interactable = _torchCount > 0;

        UpdateEnergyDrinkUI();
        UpdatePickaxeUI();
    }

    private TextMeshProUGUI FindUpgradeCreditText()
    {
        var textGo = GameObject.Find("UpgradeCreditsText");
        if (textGo == null && _startMenu != null && _startMenu.upgradePanel != null)
        {
            textGo = new GameObject("UpgradeCreditsText");
            textGo.transform.SetParent(_startMenu.upgradePanel.transform, false);

            var rect = textGo.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 1f);
            rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -90f);
            rect.sizeDelta = new Vector2(400f, 40f);

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            tmp.font = ResolveFont();
            tmp.fontSize = 28;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            tmp.raycastTarget = false;
            tmp.enableWordWrapping = false;
        }

        return textGo != null ? textGo.GetComponent<TextMeshProUGUI>() : null;
    }

    private void EnsureEnergyDrinkUI()
    {
        if (_startMenu == null || _startMenu.upgradePanel == null)
            return;
        if (_energyDrinkRoot != null)
            return;

        var rootGo = new GameObject("EnergyDrinkPanel");
        rootGo.transform.SetParent(_startMenu.upgradePanel.transform, false);
        _energyDrinkRoot = rootGo;

        var rootRect = rootGo.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, 160f);
        rootRect.sizeDelta = new Vector2(420f, 140f);

        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.08f, 0.6f);

        var title = CreateText(rootGo.transform, "EnergyDrinkTitle", 24, TextAlignmentOptions.TopLeft);
        title.text = "Energy Drink";
        title.color = Color.white;
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(16f, -12f);
        titleRect.sizeDelta = new Vector2(-32f, 28f);

        _energyDrinkText = CreateText(rootGo.transform, "EnergyDrinkText", 20, TextAlignmentOptions.TopLeft);
        _energyDrinkText.color = Color.white;
        var textRect = _energyDrinkText.rectTransform;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0f, 1f);
        textRect.anchoredPosition = new Vector2(16f, -48f);
        textRect.sizeDelta = new Vector2(-32f, 52f);

        _energyDrinkButton = CreateActionButton(rootGo.transform, "BuyEnergyDrink", $"Buy +1 ({energyDrinkCost} Credit)", new Vector2(16f, 12f), new Vector2(240f, 36f));
        _energyDrinkButton.onClick.AddListener(BuyEnergyDrink);
    }

    private void UpdateEnergyDrinkUI()
    {
        if (_energyDrinkText != null)
        {
            float bonus = Mathf.Max(0f, _pendingEnergyDrinks * energyDrinkEnduranceBonus);
            _energyDrinkText.text = $"Energy Drinks: {_pendingEnergyDrinks}\nNext Round Endurance: +{bonus:0}";
        }

        if (_energyDrinkButton != null)
            _energyDrinkButton.interactable = _totalCredits >= energyDrinkCost;
    }

    public void BuyEnergyDrink()
    {
        if (!TrySpendCredits(energyDrinkCost))
            return;

        _pendingEnergyDrinks += 1;
        GameProgress.SetPendingEnergyDrinks(_pendingEnergyDrinks);
        UpdateUpgradePanelText();
    }

    private void EnsurePickaxeUI()
    {
        if (_startMenu == null || _startMenu.upgradePanel == null)
            return;
        if (_pickaxeRoot != null)
            return;

        EnsurePickaxeState();

        var rootGo = new GameObject("PickaxePanel");
        rootGo.transform.SetParent(_startMenu.upgradePanel.transform, false);
        _pickaxeRoot = rootGo;

        var rootRect = rootGo.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, -310f);
        rootRect.sizeDelta = new Vector2(560f, 340f);

        var bg = rootGo.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.08f, 0.6f);

        var title = CreateText(rootGo.transform, "PickaxeTitle", 24, TextAlignmentOptions.TopLeft);
        title.text = "Pickaxe";
        title.color = Color.white;
        var titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(16f, -12f);
        titleRect.sizeDelta = new Vector2(-32f, 28f);

        _pickaxeCurrentText = CreateText(rootGo.transform, "PickaxeCurrent", 20, TextAlignmentOptions.Left);
        _pickaxeCurrentText.color = Color.white;
        var currentRect = _pickaxeCurrentText.rectTransform;
        currentRect.anchorMin = new Vector2(0f, 1f);
        currentRect.anchorMax = new Vector2(1f, 1f);
        currentRect.pivot = new Vector2(0f, 1f);
        currentRect.anchoredPosition = new Vector2(100f, -48f);
        currentRect.sizeDelta = new Vector2(-200f, 26f);

        _pickaxePrevButton = CreateActionButton(rootGo.transform, "PickaxePrev", "Prev", new Vector2(16f, -48f), new Vector2(70f, 32f));
        var prevRect = _pickaxePrevButton.GetComponent<RectTransform>();
        prevRect.anchorMin = new Vector2(0f, 1f);
        prevRect.anchorMax = new Vector2(0f, 1f);
        prevRect.pivot = new Vector2(0f, 1f);
        _pickaxePrevButton.onClick.AddListener(() => CyclePickaxe(-1));

        _pickaxeNextButton = CreateActionButton(rootGo.transform, "PickaxeNext", "Next", new Vector2(-16f, -48f), new Vector2(70f, 32f));
        var nextRect = _pickaxeNextButton.GetComponent<RectTransform>();
        nextRect.anchorMin = new Vector2(1f, 1f);
        nextRect.anchorMax = new Vector2(1f, 1f);
        nextRect.pivot = new Vector2(1f, 1f);
        _pickaxeNextButton.onClick.AddListener(() => CyclePickaxe(1));

        CreatePickaxeRow(rootGo.transform, DestroyCube.PickaxeTier.Stone, stonePickCost, new Vector2(16f, -90f));
        CreatePickaxeRow(rootGo.transform, DestroyCube.PickaxeTier.Iron, ironPickCost, new Vector2(16f, -126f));
        CreatePickaxeRow(rootGo.transform, DestroyCube.PickaxeTier.Gold, goldPickCost, new Vector2(16f, -162f));
        CreatePickaxeRow(rootGo.transform, DestroyCube.PickaxeTier.Diamond, diamondPickCost, new Vector2(16f, -198f));
    }

    private void EnsureResetButton()
    {
        if (_startMenu == null || _startMenu.upgradePanel == null)
            return;
        if (_resetButton != null)
            return;

        _resetButton = CreateActionButton(_startMenu.upgradePanel.transform, "ResetProgressButton", "Reset Game", Vector2.zero, new Vector2(240f, 38f));
        var rect = _resetButton.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 16f);

        _resetButton.onClick.AddListener(ResetProgress);
    }

    private void CreatePickaxeRow(Transform parent, DestroyCube.PickaxeTier tier, int cost, Vector2 anchoredPosition)
    {
        var rowGo = new GameObject($"{tier}Row");
        rowGo.transform.SetParent(parent, false);
        var rowRect = rowGo.AddComponent<RectTransform>();
        rowRect.anchorMin = new Vector2(0f, 1f);
        rowRect.anchorMax = new Vector2(1f, 1f);
        rowRect.pivot = new Vector2(0f, 1f);
        rowRect.anchoredPosition = anchoredPosition;
        rowRect.sizeDelta = new Vector2(-32f, 30f);

        var label = CreateText(rowGo.transform, $"{tier}Label", 18, TextAlignmentOptions.Left);
        label.text = $"{GetPickaxeName(tier)}";
        label.color = Color.white;
        var labelRect = label.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0.5f);
        labelRect.anchorMax = new Vector2(0f, 0.5f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.anchoredPosition = new Vector2(0f, 0f);
        labelRect.sizeDelta = new Vector2(220f, 26f);

        var button = CreateActionButton(rowGo.transform, $"{tier}BuyButton", $"Buy ({cost} Credit)", new Vector2(0f, 0f), new Vector2(200f, 28f));
        var buttonRect = button.GetComponent<RectTransform>();
        buttonRect.anchorMin = new Vector2(1f, 0.5f);
        buttonRect.anchorMax = new Vector2(1f, 0.5f);
        buttonRect.pivot = new Vector2(1f, 0.5f);
        buttonRect.anchoredPosition = new Vector2(-10f, 0f);
        button.onClick.AddListener(() => BuyPickaxe(tier));
        _pickaxeBuyButtons[tier] = button;
        _pickaxeBuyLabels[tier] = button.GetComponentInChildren<TextMeshProUGUI>(true);
    }

    private void UpdatePickaxeUI()
    {
        EnsurePickaxeState();

        if (_pickaxeCurrentText != null)
            _pickaxeCurrentText.text = $"Current: {GetPickaxeName(_currentPickaxe)}";

        int ownedCount = GetOwnedPickaxeCount();
        bool canSwitch = ownedCount > 1;
        if (_pickaxePrevButton != null)
            _pickaxePrevButton.interactable = canSwitch;
        if (_pickaxeNextButton != null)
            _pickaxeNextButton.interactable = canSwitch;

        UpdatePickaxeRow(DestroyCube.PickaxeTier.Stone, stonePickCost, _pickaxeStoneOwned);
        UpdatePickaxeRow(DestroyCube.PickaxeTier.Iron, ironPickCost, _pickaxeIronOwned);
        UpdatePickaxeRow(DestroyCube.PickaxeTier.Gold, goldPickCost, _pickaxeGoldOwned);
        UpdatePickaxeRow(DestroyCube.PickaxeTier.Diamond, diamondPickCost, _pickaxeDiamondOwned);
    }

    private void UpdatePickaxeRow(DestroyCube.PickaxeTier tier, int cost, bool owned)
    {
        if (_pickaxeBuyButtons.TryGetValue(tier, out Button button))
            button.interactable = !owned && _totalCredits >= cost;

        if (_pickaxeBuyLabels.TryGetValue(tier, out TextMeshProUGUI label))
            label.text = owned ? "Owned" : $"Buy ({cost} Credit)";
    }

    private void BuyPickaxe(DestroyCube.PickaxeTier tier)
    {
        if (IsPickaxeOwned(tier))
            return;

        int cost = GetPickaxeCost(tier);
        if (!TrySpendCredits(cost))
            return;

        SetPickaxeOwned(tier, true);
        SetCurrentPickaxe(tier);
        UpdateUpgradePanelText();
    }

    private void CyclePickaxe(int direction)
    {
        DestroyCube.PickaxeTier next = GetNextOwnedPickaxe(_currentPickaxe, direction);
        SetCurrentPickaxe(next);
    }

    private void SetCurrentPickaxe(DestroyCube.PickaxeTier tier)
    {
        _currentPickaxe = tier;
        ApplyPickaxeToPlayer();
        GameProgress.SetCurrentPickaxe((int)_currentPickaxe);
        UpdatePickaxeUI();
    }

    private void ApplyPickaxeToPlayer()
    {
        if (_destroyCube == null)
            _destroyCube = Object.FindAnyObjectByType<DestroyCube>();
        if (_destroyCube != null)
            _destroyCube.SetPickaxeTier(_currentPickaxe);
    }

    private int GetPickaxeCost(DestroyCube.PickaxeTier tier)
    {
        return tier switch
        {
            DestroyCube.PickaxeTier.Stone => stonePickCost,
            DestroyCube.PickaxeTier.Iron => ironPickCost,
            DestroyCube.PickaxeTier.Gold => goldPickCost,
            DestroyCube.PickaxeTier.Diamond => diamondPickCost,
            _ => 0
        };
    }

    private string GetPickaxeName(DestroyCube.PickaxeTier tier)
    {
        return tier switch
        {
            DestroyCube.PickaxeTier.Wood => "Wood Pick",
            DestroyCube.PickaxeTier.Stone => "Stone Pick",
            DestroyCube.PickaxeTier.Iron => "Iron Pick",
            DestroyCube.PickaxeTier.Gold => "Gold Pick",
            DestroyCube.PickaxeTier.Diamond => "Diamond Pick",
            _ => "Pickaxe"
        };
    }

    private bool IsPickaxeOwned(DestroyCube.PickaxeTier tier)
    {
        return tier switch
        {
            DestroyCube.PickaxeTier.Wood => true,
            DestroyCube.PickaxeTier.Stone => _pickaxeStoneOwned,
            DestroyCube.PickaxeTier.Iron => _pickaxeIronOwned,
            DestroyCube.PickaxeTier.Gold => _pickaxeGoldOwned,
            DestroyCube.PickaxeTier.Diamond => _pickaxeDiamondOwned,
            _ => false
        };
    }

    private void SetPickaxeOwned(DestroyCube.PickaxeTier tier, bool owned)
    {
        switch (tier)
        {
            case DestroyCube.PickaxeTier.Stone:
                _pickaxeStoneOwned = owned;
                break;
            case DestroyCube.PickaxeTier.Iron:
                _pickaxeIronOwned = owned;
                break;
            case DestroyCube.PickaxeTier.Gold:
                _pickaxeGoldOwned = owned;
                break;
            case DestroyCube.PickaxeTier.Diamond:
                _pickaxeDiamondOwned = owned;
                break;
        }

        int mask = 1;
        if (_pickaxeStoneOwned) mask |= 1 << (int)DestroyCube.PickaxeTier.Stone;
        if (_pickaxeIronOwned) mask |= 1 << (int)DestroyCube.PickaxeTier.Iron;
        if (_pickaxeGoldOwned) mask |= 1 << (int)DestroyCube.PickaxeTier.Gold;
        if (_pickaxeDiamondOwned) mask |= 1 << (int)DestroyCube.PickaxeTier.Diamond;
        GameProgress.SetPickaxeOwnedMask(mask);
    }

    private int GetOwnedPickaxeCount()
    {
        int count = 1; // Wood is always owned.
        if (_pickaxeStoneOwned) count++;
        if (_pickaxeIronOwned) count++;
        if (_pickaxeGoldOwned) count++;
        if (_pickaxeDiamondOwned) count++;
        return count;
    }

    private DestroyCube.PickaxeTier GetNextOwnedPickaxe(DestroyCube.PickaxeTier current, int direction)
    {
        DestroyCube.PickaxeTier[] order =
        {
            DestroyCube.PickaxeTier.Wood,
            DestroyCube.PickaxeTier.Stone,
            DestroyCube.PickaxeTier.Iron,
            DestroyCube.PickaxeTier.Gold,
            DestroyCube.PickaxeTier.Diamond
        };

        int idx = 0;
        for (int i = 0; i < order.Length; i++)
        {
            if (order[i] == current)
            {
                idx = i;
                break;
            }
        }

        for (int step = 0; step < order.Length; step++)
        {
            idx = (idx + direction + order.Length) % order.Length;
            if (IsPickaxeOwned(order[idx]))
                return order[idx];
        }

        return current;
    }

    private void EnsurePickaxeState()
    {
        if (_pickaxeOwnershipInitialized)
            return;

        GameProgress.Load();

        int mask = GameProgress.PickaxeOwnedMask;
        _pickaxeStoneOwned = (mask & (1 << (int)DestroyCube.PickaxeTier.Stone)) != 0;
        _pickaxeIronOwned = (mask & (1 << (int)DestroyCube.PickaxeTier.Iron)) != 0;
        _pickaxeGoldOwned = (mask & (1 << (int)DestroyCube.PickaxeTier.Gold)) != 0;
        _pickaxeDiamondOwned = (mask & (1 << (int)DestroyCube.PickaxeTier.Diamond)) != 0;

        _currentPickaxe = (DestroyCube.PickaxeTier)Mathf.Clamp(GameProgress.CurrentPickaxe, 0, 4);
        if (!IsPickaxeOwned(_currentPickaxe))
            _currentPickaxe = DestroyCube.PickaxeTier.Wood;

        _pickaxeOwnershipInitialized = true;
    }

    private Button CreateActionButton(Transform parent, string name, string label, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        var btnGo = new GameObject(name);
        btnGo.transform.SetParent(parent, false);
        var rect = btnGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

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

    #if false // Torch inventory moved to PlaceTorch.
    private void EnsureUpgradeTorchUI()
    {
        if (_startMenu == null || _startMenu.upgradePanel == null)
            return;
        if (_upgradeTorchRoot != null)
            return;

        var rootGo = new GameObject("UpgradeTorchPanel");
        rootGo.transform.SetParent(_startMenu.upgradePanel.transform, false);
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
    #endif

    private void ResolveReferences()
    {
        if (_player == null)
            _player = Object.FindAnyObjectByType<PlayerMovement>();
        if (_ores == null)
            _ores = Object.FindAnyObjectByType<GenerateOres>();
        if (_coverage == null)
            _coverage = Object.FindAnyObjectByType<CaveLightCoverage>();
        if (_startMenu == null)
            _startMenu = Object.FindAnyObjectByType<StartMenuController>();
        if (_destroyCube == null)
            _destroyCube = Object.FindAnyObjectByType<DestroyCube>();
        if (_torchPlacer == null)
            _torchPlacer = Object.FindAnyObjectByType<PlaceTorch>();

        if (playingCanvas == null)
        {
            var playingUi = GameObject.Find("PlayingUI");
            if (playingUi != null)
                playingCanvas = playingUi.GetComponent<Canvas>();
        }
    }

    private void LoadProgressFromStorage()
    {
        _totalCredits = GameProgress.Credits;
        _pendingEnergyDrinks = GameProgress.PendingEnergyDrinks;
        _pickaxeOwnershipInitialized = false;
        EnsurePickaxeState();
        ApplyPickaxeToPlayer();
    }

    private void CaptureRoundBaseline()
    {
        _roundStartBonus = _ores != null ? _ores.getTotalBonus() : 0;
        _roundStartCounts.Clear();

        if (_ores == null)
            return;

        foreach (var type in LeaderboardOrder)
            _roundStartCounts[type] = _ores.GetCollectedCount(type);
    }

    private int GetRoundOreBonus()
    {
        int total = _ores != null ? _ores.getTotalBonus() : 0;
        return Mathf.Max(0, total - _roundStartBonus);
    }

    private int GetRoundCollectedCount(GenerateOres.OreType type)
    {
        if (_ores == null)
            return 0;

        int current = _ores.GetCollectedCount(type);
        int start = _roundStartCounts.TryGetValue(type, out int value) ? value : 0;
        return Mathf.Max(0, current - start);
    }

    private void UpdateLeaderboard()
    {
        if (_leaderboardText == null)
            return;

        _uiTimer -= Time.unscaledDeltaTime;
        if (_uiTimer > 0f)
            return;

        _uiTimer = uiUpdateInterval;

        _sb.Clear();
        _sb.Append("Ore Bonus: ").Append(GetRoundOreBonus());

        for (int i = 0; i < LeaderboardOrder.Length; i++)
        {
            var type = LeaderboardOrder[i];
            _sb.Append('\n').Append(type).Append(": ").Append(GetRoundCollectedCount(type));
        }

        _leaderboardText.text = _sb.ToString();
    }

    private void EnsureStatusUI()
    {
        if (_statusRoot != null || playingCanvas == null)
            return;

        var rootGo = new GameObject("StatusHUD");
        rootGo.transform.SetParent(playingCanvas.transform, false);
        _statusRoot = rootGo.AddComponent<RectTransform>();
        _statusRoot.anchorMin = new Vector2(0f, 0f);
        _statusRoot.anchorMax = new Vector2(0f, 0f);
        _statusRoot.pivot = new Vector2(0f, 0f);
        _statusRoot.anchoredPosition = new Vector2(20f, 20f);
        _statusRoot.sizeDelta = new Vector2(340f, 80f);

        Sprite enduranceSprite = ResolveStatusSprite(enduranceIcon, "Endurance");
        Sprite lightSprite = ResolveStatusSprite(lightIcon, "Light");

        // Create bars using the corrected method
        CreateStatusBar(_statusRoot, "EnduranceBar", new Vector2(0f, 0f), enduranceSprite, new Color(0.12f, 0.5f, 0.95f, 0.9f), out _enduranceFill, out _enduranceText);
        CreateStatusBar(_statusRoot, "LightBar", new Vector2(0f, 32f), lightSprite, new Color(0.95f, 0.75f, 0.12f, 0.9f), out _lightFill, out _lightText);
        EnsureAimPointUI();

        // #if false // Torch counter moved to PlaceTorch.
        // var torchGo = new GameObject("TorchCounter");
        // torchGo.transform.SetParent(playingCanvas.transform, false);
        // var torchRect = torchGo.AddComponent<RectTransform>();
        // torchRect.anchorMin = new Vector2(1f, 0f);
        // torchRect.anchorMax = new Vector2(1f, 0f);
        // torchRect.pivot = new Vector2(1f, 0f);
        // torchRect.anchoredPosition = new Vector2(-20f, 20f);
        // torchRect.sizeDelta = new Vector2(220f, 36f);
        //
        // _torchText = torchGo.AddComponent<TextMeshProUGUI>();
        // _torchText.font = ResolveFont();
        // _torchText.fontSize = 24;
        // _torchText.alignment = TextAlignmentOptions.Right;
        // _torchText.color = Color.white;
        // _torchText.raycastTarget = false;
        // _torchText.text = $"Torch: {_torchCount}";
        // #endif
    }

    /// <summary>
    /// Generates a simple 2x2 white sprite for UI fills/backgrounds.
    /// This is necessary for Image.Type.Filled to work correctly when no sprite asset is assigned.
    /// </summary>
    private Sprite GetWhiteSprite()
    {
        if (_proceduralSprite != null) return _proceduralSprite;

        Texture2D texture = new Texture2D(2, 2);
        Color[] cols = new Color[4];
        for (int i = 0; i < cols.Length; ++i) cols[i] = Color.white;
        texture.SetPixels(cols);
        texture.Apply();

        _proceduralSprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
        return _proceduralSprite;
    }

    private void CreateStatusBar(RectTransform parent, string name, Vector2 anchoredPosition, Sprite icon, Color fillColor, out Image fillImage, out TextMeshProUGUI valueText)
    {
        var barGo = new GameObject(name);
        barGo.transform.SetParent(parent, false);
        var barRect = barGo.AddComponent<RectTransform>();
        barRect.anchorMin = new Vector2(0f, 0f);
        barRect.anchorMax = new Vector2(0f, 0f);
        barRect.pivot = new Vector2(0f, 0f);
        barRect.anchoredPosition = anchoredPosition;
        barRect.sizeDelta = new Vector2(320f, 28f);

        // 1. Icon
        var iconGo = new GameObject("Icon");
        iconGo.transform.SetParent(barGo.transform, false);
        var iconRect = iconGo.AddComponent<RectTransform>();
        iconRect.anchorMin = new Vector2(0f, 0.5f);
        iconRect.anchorMax = new Vector2(0f, 0.5f);
        iconRect.pivot = new Vector2(0f, 0.5f);
        iconRect.anchoredPosition = Vector2.zero;
        iconRect.sizeDelta = new Vector2(24f, 24f);

        var iconImage = iconGo.AddComponent<Image>();
        iconImage.sprite = icon;
        iconImage.color = Color.white;
        iconImage.preserveAspect = true;

        // 2. Background (The Grey Bar)
        var bgGo = new GameObject("BarBg");
        bgGo.transform.SetParent(barGo.transform, false);
        var bgRect = bgGo.AddComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.5f);
        bgRect.anchorMax = new Vector2(0f, 0.5f);
        bgRect.pivot = new Vector2(0f, 0.5f);
        bgRect.anchoredPosition = new Vector2(32f, 0f);
        bgRect.sizeDelta = new Vector2(260f, 20f);

        var bgImage = bgGo.AddComponent<Image>();
        bgImage.sprite = GetWhiteSprite(); // Fix: Use white sprite for solid color
        bgImage.color = new Color(0.2f, 0.2f, 0.2f, 1f); // Dark Grey

        // 3. Fill (The Shrinking Bar)
        var fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(bgGo.transform, false);
        var fillRect = fillGo.AddComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;

        fillImage = fillGo.AddComponent<Image>();
        fillImage.sprite = GetWhiteSprite(); // Fix: Sprite required for Filled type
        fillImage.color = fillColor;
        fillImage.type = Image.Type.Filled;
        fillImage.fillMethod = Image.FillMethod.Horizontal;
        fillImage.fillOrigin = 0; // Left
        fillImage.fillAmount = 1f;

        // 4. Text Value
        var textGo = new GameObject("Value");
        textGo.transform.SetParent(bgGo.transform, false);
        var textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = new Vector2(0f, 0f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.offsetMin = new Vector2(8f, 0f);
        textRect.offsetMax = new Vector2(-8f, 0f);

        valueText = textGo.AddComponent<TextMeshProUGUI>();
        valueText.font = ResolveFont();
        valueText.fontSize = 18;
        valueText.alignment = TextAlignmentOptions.Left;
        valueText.color = Color.white;
        valueText.raycastTarget = false;
        valueText.enableWordWrapping = false;

        // Add Shadow to text for readability against the colored bar
        var shadow = valueText.gameObject.AddComponent<UnityEngine.UI.Shadow>();
        shadow.effectDistance = new Vector2(1, -1);
        shadow.effectColor = new Color(0, 0, 0, 0.5f);
    }

    private Sprite ResolveStatusSprite(Sprite assigned, string resourceName)
    {
        if (assigned != null)
            return assigned;

        return Resources.Load<Sprite>(resourceName);
    }

    private void EnsureAimPointUI()
    {
        if (_aimPointImage != null || playingCanvas == null)
            return;

        var existing = playingCanvas.transform.Find("AimPoint");
        if (existing != null)
        {
            _aimPointImage = existing.GetComponent<Image>();
            if (_aimPointImage == null)
                _aimPointImage = existing.gameObject.AddComponent<Image>();
        }
        else
        {
            var aimGo = new GameObject("AimPoint");
            aimGo.transform.SetParent(playingCanvas.transform, false);
            var rect = aimGo.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(8f, 8f);

            _aimPointImage = aimGo.AddComponent<Image>();
        }

        _aimPointImage.sprite = GetWhiteSprite();
        _aimPointImage.color = new Color(1f, 1f, 1f, 0.85f);
        _aimPointImage.raycastTarget = false;
    }

    private void UpdateStatusUI()
    {
        if (_enduranceFill == null || _lightFill == null)
            return;

        _statusUiTimer -= Time.unscaledDeltaTime;
        if (_statusUiTimer > 0f)
            return;

        _statusUiTimer = uiUpdateInterval;

        float enduranceMax = _roundMaxEndurance > 0f ? _roundMaxEndurance : maxEndurance;
        float enduranceRatio = enduranceMax <= 0f ? 0f : Mathf.Clamp01(_endurance / enduranceMax);
        _enduranceFill.fillAmount = enduranceRatio;
        if (_enduranceText != null)
            _enduranceText.text = $"{Mathf.CeilToInt(_endurance)}/{Mathf.CeilToInt(enduranceMax)}";

        float lightRatio = _coverage != null ? Mathf.Clamp01(_coverage.LitRatio) : 0f;
        _lightFill.fillAmount = lightRatio;
        if (_lightText != null)
            _lightText.text = $"Light: {lightRatio * 100f:0}%";

        // if (_torchText != null)
        //     _torchText.text = $"Torch: {_torchCount}";
    }

    // ---------------- UI CREATION ----------------

    private void EnsureLeaderboardUI()
    {
        if (_leaderboardText != null) return;
        if (playingCanvas == null) return;

        var panelGo = new GameObject("LeaderboardPanel");
        panelGo.transform.SetParent(playingCanvas.transform, false);
        _leaderboardRoot = panelGo.AddComponent<RectTransform>();
        _leaderboardRoot.anchorMin = new Vector2(0f, 0.5f);
        _leaderboardRoot.anchorMax = new Vector2(0f, 0.5f);
        _leaderboardRoot.pivot = new Vector2(0f, 0.5f);
        _leaderboardRoot.anchoredPosition = leaderboardPanelOffset;
        _leaderboardRoot.sizeDelta = leaderboardPanelSize;

        var image = panelGo.AddComponent<Image>();
        image.color = panelColor;
        if (panelSprite != null)
        {
            image.sprite = panelSprite;
            image.type = Image.Type.Sliced;
        }

        var textGo = new GameObject("LeaderboardText");
        textGo.transform.SetParent(panelGo.transform, false);
        var textRect = textGo.AddComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(16f, 16f);
        textRect.offsetMax = new Vector2(-16f, -16f);

        _leaderboardText = textGo.AddComponent<TextMeshProUGUI>();
        _leaderboardText.text = string.Empty;
        _leaderboardText.fontSize = leaderboardFontSize;
        _leaderboardText.alignment = TextAlignmentOptions.TopLeft;
        _leaderboardText.raycastTarget = false;
        _leaderboardText.enableWordWrapping = false;
        _leaderboardText.font = ResolveFont();
    }

    private void EnsureSummaryUI()
    {
        if (_summaryCanvas != null) return;

        // 1. Canvas
        var canvasGo = new GameObject("RoundSummaryCanvas");
        _summaryCanvas = canvasGo.AddComponent<Canvas>();
        _summaryCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        _summaryCanvas.sortingOrder = 120; // High sorting order to appear above everything

        var scaler = canvasGo.AddComponent<CanvasScaler>();
        CopyCanvasScaler(scaler, playingCanvas != null ? playingCanvas.GetComponent<CanvasScaler>() : null);
        if (playingCanvas == null || playingCanvas.GetComponent<CanvasScaler>() == null)
        {
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(800f, 600f);
        }
        canvasGo.AddComponent<GraphicRaycaster>();

        // 2. Background Panel
        var panelGo = new GameObject("ResultSummaryPanel");
        panelGo.transform.SetParent(canvasGo.transform, false);
        var panelRect = panelGo.AddComponent<RectTransform>();
        panelRect.anchorMin = new Vector2(0.5f, 0.5f);
        panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.pivot = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = summaryPanelSize;

        var panelImage = panelGo.AddComponent<Image>();
        panelImage.color = panelColor;
        if (panelSprite != null)
        {
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
        }

        // 3. Title Text
        var titleText = CreateText(panelGo.transform, "SummaryTitle", summaryTitleFontSize, TextAlignmentOptions.TopLeft);
        titleText.text = "Mission Report";
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0f, 1f);
        titleRect.anchoredPosition = new Vector2(20f, -20f);
        titleRect.sizeDelta = new Vector2(-40f, 40f);

        // 4. Body Text
        _summaryText = CreateText(panelGo.transform, "SummaryBody", summaryBodyFontSize, TextAlignmentOptions.TopLeft);
        var summaryRect = _summaryText.rectTransform;
        summaryRect.anchorMin = new Vector2(0f, 1f);
        summaryRect.anchorMax = new Vector2(1f, 1f);
        summaryRect.pivot = new Vector2(0f, 1f);
        summaryRect.anchoredPosition = new Vector2(20f, -70f);
        summaryRect.sizeDelta = new Vector2(-40f, 200f);

        // 5. Credit Earned Text
        _creditEarnedText = CreateText(panelGo.transform, "CreditEarned", summaryCreditFontSize, TextAlignmentOptions.BottomLeft);
        var creditRect = _creditEarnedText.rectTransform;
        creditRect.anchorMin = new Vector2(0f, 0f);
        creditRect.anchorMax = new Vector2(0.7f, 0f); // Occupy left side
        creditRect.pivot = new Vector2(0f, 0f);
        creditRect.anchoredPosition = new Vector2(20f, 80f);
        creditRect.sizeDelta = new Vector2(0f, 40f);

        // 6. Finish Work Button
        var btnGo = new GameObject("FinishButton");
        btnGo.transform.SetParent(panelGo.transform, false);
        var btnRect = btnGo.AddComponent<RectTransform>();
        btnRect.anchorMin = new Vector2(0.6f, 0f); // Occupy right side
        btnRect.anchorMax = new Vector2(1f, 0f);
        btnRect.pivot = new Vector2(1f, 0f);
        btnRect.anchoredPosition = new Vector2(-20f, 20f);
        btnRect.sizeDelta = new Vector2(260f, 50f);

        var btnImg = btnGo.AddComponent<Image>();
        btnImg.color = new Color(0.1f, 0.1f, 0.1f, 0.75f);

        _finishButton = btnGo.AddComponent<Button>();
        _finishButton.targetGraphic = btnImg;
        _finishButton.onClick.AddListener(OnFinishWorkClicked);

        var btnText = CreateText(btnGo.transform, "BtnText", 22, TextAlignmentOptions.Center);
        btnText.text = "Finish Today's Work";
        btnText.color = Color.white;
        btnText.enableWordWrapping = true;

        var btnTextRect = btnText.rectTransform;
        btnTextRect.anchorMin = Vector2.zero;
        btnTextRect.anchorMax = Vector2.one;
        btnTextRect.sizeDelta = Vector2.zero;

        canvasGo.SetActive(false);
    }

    private TextMeshProUGUI CreateText(Transform parent, string name, int fontSize, TextAlignmentOptions alignment)
    {
        var textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = string.Empty;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        text.font = ResolveFont();
        return text;
    }

    private TMP_FontAsset ResolveFont()
    {
        if (fallbackFont != null) return fallbackFont;
        var tmp = Object.FindAnyObjectByType<TextMeshProUGUI>();
        return tmp != null ? tmp.font : null;
    }

    private void CopyCanvasScaler(CanvasScaler target, CanvasScaler source)
    {
        if (target == null || source == null) return;
        target.uiScaleMode = source.uiScaleMode;
        target.referenceResolution = source.referenceResolution;
        target.screenMatchMode = source.screenMatchMode;
        target.matchWidthOrHeight = source.matchWidthOrHeight;
        target.referencePixelsPerUnit = source.referencePixelsPerUnit;
        target.scaleFactor = source.scaleFactor;
    }

    private void ShowSummaryPanel(int oreBonus, float lightUpRate, float enduranceRate, int finalCredit, int totalCredits, RoundEndReason reason, float safetyMultiplier, bool returnSave)
    {
        EnsureSummaryUI();
        if (_summaryCanvas == null) return;

        SetLeaderboardVisible(false);
        ForcePlayerIdleAnimation();

        _summaryCanvas.gameObject.SetActive(true);
        Cursor.visible = true;
        Cursor.lockState = CursorLockMode.None;

        string returnSaveText = returnSave ? "True" : "False (Half Credit)";

        if (_summaryText != null)
        {
            _summaryText.text =
                $"Return Save: {returnSaveText}\n" +
                $"Round End: {reason}\n\n" +
                $"Ore Bonus: {oreBonus}\n" +
                $"Light Coverage: {lightUpRate * 100f:0.0}%\n" +
                $"Endurance Consume Rate: {enduranceRate * 100f:0.0}%\n" +
                $"Safety Multiplier: x{safetyMultiplier:0.0}\n\n";
        }

        if (_creditRoutine != null) StopCoroutine(_creditRoutine);
        _creditRoutine = StartCoroutine(AnimateCreditEarned(finalCredit));
    }

    private void HideSummaryPanel()
    {
        if (_summaryCanvas == null) return;
        if (_creditRoutine != null)
        {
            StopCoroutine(_creditRoutine);
            _creditRoutine = null;
        }
        _summaryCanvas.gameObject.SetActive(false);
        SetLeaderboardVisible(true);
    }

    public void DismissSummaryPanel()
    {
        HideSummaryPanel();
    }

    public void OnFinishWorkClicked()
    {
        HideSummaryPanel();

        if (_startMenu == null)
            _startMenu = Object.FindAnyObjectByType<StartMenuController>();

        if (_startMenu != null)
        {
            _startMenu.OnQuitToMenu();
        }
        else
        {
            Debug.LogError("StartMenuController not found!");
        }
    }

    private IEnumerator AnimateCreditEarned(int finalCredit)
    {
        float elapsed = 0f;
        int lastValue = 0;

        while (elapsed < creditCountDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(elapsed / Mathf.Max(0.01f, creditCountDuration));
            int value = Mathf.RoundToInt(Mathf.Lerp(0f, finalCredit, t));

            if (_creditEarnedText != null && value != lastValue)
                _creditEarnedText.text = $"Credit Earned: {value}";

            lastValue = value;
            yield return null;
        }

        if (_creditEarnedText != null)
            _creditEarnedText.text = $"Credit Earned: {finalCredit}";
    }

    private void SetLeaderboardVisible(bool visible)
    {
        if (_leaderboardRoot != null)
            _leaderboardRoot.gameObject.SetActive(visible);
    }

    private void ForcePlayerIdleAnimation()
    {
        if (_player == null || _player.animator == null)
            return;

        _player.animator.SetBool("Move", false);
        _player.animator.SetBool("Mine", false);
        _player.animator.speed = 1f;
    }

    public bool TrySpendCredits(int amount)
    {
        if (amount <= 0)
            return true;
        if (_totalCredits < amount)
            return false;

        _totalCredits -= amount;
        GameProgress.SetCredits(_totalCredits);
        UpdateUpgradePanelText();
        return true;
    }

    public void AddCredits(int amount)
    {
        if (amount == 0)
            return;

        _totalCredits = Mathf.Max(0, _totalCredits + amount);
        GameProgress.SetCredits(_totalCredits);
        UpdateUpgradePanelText();
    }

    public void ResetProgress()
    {
        GameProgress.ResetAll();
        LoadProgressFromStorage();
        _pendingEnergyDrinks = 0;
        _roundMaxEndurance = maxEndurance;
        _endurance = _roundMaxEndurance;
        UpdateUpgradePanelText();
        UpdateStatusUI();

        if (_torchPlacer == null)
            _torchPlacer = Object.FindAnyObjectByType<PlaceTorch>();
        if (_torchPlacer != null)
            _torchPlacer.ResetTorches();
    }

    #if false // Torch inventory moved to PlaceTorch.
    public bool TryConsumeTorch()
    {
        if (_torchCount <= 0)
            return false;

        _torchCount -= 1;
        return true;
    }

    public void BuyTorch()
    {
        if (_totalCredits < torchBuyCost)
            return;

        _totalCredits -= torchBuyCost;
        _torchCount += 1;
        UpdateUpgradePanelText();
    }

    public void SellTorch()
    {
        if (_torchCount <= 0)
            return;

        _torchCount -= 1;
        _totalCredits += torchSellValue;
        UpdateUpgradePanelText();
    }
    #endif

    private void SetGameplayEnabled(bool enabled)
    {
        if (_startMenu != null && _startMenu.gameplayBehaviours != null)
        {
            foreach (var behaviour in _startMenu.gameplayBehaviours)
            {
                if (behaviour != null)
                    behaviour.enabled = enabled;
            }
            return;
        }
        if (_player != null)
            _player.enabled = enabled;
    }
}
