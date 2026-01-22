using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class StartMenuController : MonoBehaviour
{
    [Header("UI")]
    public GameObject menuRoot;
    public GameObject playingUI;
    public GameObject settingsPanel;
    public GameObject upgradePanel;
    public GameObject tutorialPanel;
    public GameObject menuOverlay;
    public GameObject[] hideWhenPanelOpen;
    public Volume menuBlurVolume;
    public GameObject menuCamera;
    public GameObject menuPlayerCamera;
    public GameObject playerRoot;
    public bool showPlayerInMenu = true;
    public bool repositionPlayerForMenu = true;
    public Transform menuPlayerAnchor;
    public bool faceCameraInMenu = true;
    public float menuPlayerScale = 0.5f;
    public float menuYawOffset = 45f;
    public CaveEntranceSpawner entranceSpawner;
    public bool usePuppetInMenu = true;
    public Vector3 menuPuppetOffset = new Vector3(0.6f, -0.2f, 2.2f);
    public Vector3 menuPuppetEuler = new Vector3(0f, 225f, 0f);
    public float menuPuppetScale = 0.3f;
    public bool useMenuCameraForPuppet = true;
    public Animator menuPlayerAnimator;
    public bool resetAnimatorOnMenu = true;
    public TMP_FontAsset settingsFallbackFont;

    [Header("Gameplay")]
    public MonoBehaviour[] gameplayBehaviours;
    public RoundManager roundManager;

    private GameObject _settingsControlsRoot;
    private Slider _settingsVolumeSlider;
    private Slider _settingsSensitivitySlider;
    private Toggle _settingsBodyToggle;
    private Toggle _settingsFlickerToggle;
    private Button _settingsResetButton;
    private bool _settingsUiReady;

    void Start()
    {
        EnsureTutorialPanel();
        EnsureSettingsControls();
        SyncSettingsUI();
        ShowMenu(true);
        FixBackButtonTextInPanel(settingsPanel, "SettingsBack");
        FixBackButtonTextInPanel(upgradePanel, "UpgradeClose");
        FixBackButtonTextInPanel(tutorialPanel, "TutorialBack");
        FixBackButtonText(FindSceneObjectByName("PauseSettingsBack"));
    }

    public void OnPlay()
    {
        ShowMenu(false);
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();
        if (roundManager != null)
            roundManager.BeginRound();
        if (entranceSpawner != null)
            entranceSpawner.SpawnAtEntrance();
    }

    public void OnSettings()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);
        if (settingsPanel != null)
        {
            bool isActive = !settingsPanel.activeSelf;
            settingsPanel.SetActive(isActive);
            
            // FIX: Bring panel to front to ensure texts render over the menuOverlay
            if (isActive) 
            {
                settingsPanel.transform.SetAsLastSibling();
                EnsureSettingsControls();
                SyncSettingsUI();
            }
        }
        UpdatePanelState();
    }

    public void OnQuitToMenu()
    {
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();
        if (roundManager != null)
            roundManager.EndRound(RoundManager.RoundEndReason.QuitToMenu);
        if (roundManager != null && roundManager.SummaryVisible)
            return;
        ShowMenu(true);
        if (roundManager != null)
            roundManager.DismissSummaryPanel();
    }

    public void OnQuitToMenuUnsafe()
    {
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();
        if (roundManager != null)
            roundManager.EndRound(RoundManager.RoundEndReason.QuitToMenu, false);
        if (roundManager != null && roundManager.SummaryVisible)
            return;
        ShowMenu(true);
    }

    public void OnQuitGame()
    {
#if UNITY_EDITOR
        Debug.Log("Quit requested from main menu.");
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    public void OnUpgrade()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);
        if (upgradePanel != null)
        {
            bool isActive = !upgradePanel.activeSelf;
            upgradePanel.SetActive(isActive);

            // FIX: Bring panel to front to ensure texts render over the menuOverlay
            if (isActive) 
                upgradePanel.transform.SetAsLastSibling();
        }
        UpdatePanelState();
    }

    public void OnTutorial()
    {
        if (tutorialPanel == null)
            EnsureTutorialPanel();
        if (tutorialPanel != null)
        {
            if (settingsPanel != null)
                settingsPanel.SetActive(false);
            if (upgradePanel != null)
                upgradePanel.SetActive(false);
            tutorialPanel.SetActive(true);
            tutorialPanel.transform.SetAsLastSibling();
        }
        UpdatePanelState();
    }

    public void OnTutorialBack()
    {
        CloseTutorialPanel();
    }

    void ShowMenu(bool show)
    {
        if (menuRoot != null)
            menuRoot.SetActive(show);
        if (playingUI != null)
            playingUI.SetActive(!show);
        if (menuCamera != null)
            menuCamera.SetActive(show);
        if (menuPlayerCamera != null)
            menuPlayerCamera.SetActive(show && !useMenuCameraForPuppet);
        if (playerRoot != null)
            playerRoot.SetActive(!show || showPlayerInMenu);

        if (repositionPlayerForMenu && playerRoot != null && menuPlayerAnchor != null && !usePuppetInMenu)
        {
            if (show)
            {
                if (!_hasSavedPlayerTransform)
                {
                    _savedPlayerPosition = playerRoot.transform.position;
                    _savedPlayerRotation = playerRoot.transform.rotation;
                    _savedPlayerScale = playerRoot.transform.localScale;
                    _hasSavedPlayerTransform = true;
                }
                playerRoot.transform.SetPositionAndRotation(
                    menuPlayerAnchor.position,
                    menuPlayerAnchor.rotation
                );
                if (menuPlayerScale > 0f)
                    playerRoot.transform.localScale = _savedPlayerScale * menuPlayerScale;
                if (faceCameraInMenu && menuPlayerCamera != null)
                {
                    Vector3 toCam = menuPlayerCamera.transform.position - playerRoot.transform.position;
                    toCam.y = 0f;
                    if (toCam.sqrMagnitude > 0.001f)
                    {
                        var facing = Quaternion.LookRotation(toCam.normalized, Vector3.up);
                        playerRoot.transform.rotation = facing * Quaternion.Euler(0f, menuYawOffset, 0f);
                    }
                }
            }
            else if (_hasSavedPlayerTransform)
            {
                playerRoot.transform.SetPositionAndRotation(
                    _savedPlayerPosition,
                    _savedPlayerRotation
                );
                playerRoot.transform.localScale = _savedPlayerScale;
            }
        }

        if (usePuppetInMenu && playerRoot != null)
        {
            Transform puppetParent = useMenuCameraForPuppet && menuCamera != null
                ? menuCamera.transform
                : (menuPlayerCamera != null ? menuPlayerCamera.transform : null);

            if (show)
            {
                if (!_hasSavedPlayerTransform)
                {
                    _savedPlayerPosition = playerRoot.transform.position;
                    _savedPlayerRotation = playerRoot.transform.rotation;
                    _savedPlayerScale = playerRoot.transform.localScale;
                    _savedPlayerParent = playerRoot.transform.parent;
                    _savedControllerEnabled = _cc != null ? _cc.enabled : false;
                    _hasSavedPlayerTransform = true;
                }

                if (_cc != null)
                    _cc.enabled = false;

                if (puppetParent != null)
                    playerRoot.transform.SetParent(puppetParent, false);
                playerRoot.transform.localPosition = menuPuppetOffset;
                playerRoot.transform.localRotation = Quaternion.Euler(menuPuppetEuler);
                playerRoot.transform.localScale = Vector3.one * menuPuppetScale;
            }
            else if (_hasSavedPlayerTransform)
            {
                playerRoot.transform.SetParent(_savedPlayerParent, true);
                playerRoot.transform.SetPositionAndRotation(
                    _savedPlayerPosition,
                    _savedPlayerRotation
                );
                playerRoot.transform.localScale = _savedPlayerScale;
                if (_cc != null)
                    _cc.enabled = _savedControllerEnabled;
            }
        }

        if (show && resetAnimatorOnMenu)
            ResetMenuPlayerAnimator();

        if (gameplayBehaviours != null)
        {
            foreach (var behaviour in gameplayBehaviours)
            {
                if (behaviour != null)
                    behaviour.enabled = !show;
            }
        }

        if (show && settingsPanel != null)
            settingsPanel.SetActive(false);
        if (show && upgradePanel != null)
            upgradePanel.SetActive(false);
        if (show && tutorialPanel != null)
            tutorialPanel.SetActive(false);
        UpdatePanelState();

        Cursor.lockState = show ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = show;
    }

    void UpdatePanelState()
    {
        bool anyPanelOpen = (settingsPanel != null && settingsPanel.activeSelf) ||
                            (upgradePanel != null && upgradePanel.activeSelf) ||
                            (tutorialPanel != null && tutorialPanel.activeSelf);

        if (menuOverlay != null)
        {
            menuOverlay.SetActive(anyPanelOpen);
            
            // Optional Safety: Ensure overlay pushes to the back relative to panels
            // But usually SetAsLastSibling on the panels (in OnUpgrade/OnSettings) is safer.
            // If you still have issues, uncomment the line below:
            // if (anyPanelOpen) menuOverlay.transform.SetAsFirstSibling(); 
        }

        if (menuBlurVolume != null)
            menuBlurVolume.weight = anyPanelOpen ? 1f : 0f;

        if (hideWhenPanelOpen != null)
        {
            for (int i = 0; i < hideWhenPanelOpen.Length; i++)
            {
                if (hideWhenPanelOpen[i] != null)
                    hideWhenPanelOpen[i].SetActive(!anyPanelOpen);
            }
        }

        if (menuRoot != null && menuRoot.activeSelf && playerRoot != null && showPlayerInMenu)
            playerRoot.SetActive(!anyPanelOpen);
    }

    private Vector3 _savedPlayerPosition;
    private Quaternion _savedPlayerRotation;
    private Vector3 _savedPlayerScale;
    private Transform _savedPlayerParent;
    private bool _hasSavedPlayerTransform;
    private CharacterController _cc;
    private bool _savedControllerEnabled;

    void Awake()
    {
        if (playerRoot != null)
            _cc = playerRoot.GetComponent<CharacterController>();
        if (menuPlayerAnimator == null && playerRoot != null)
            menuPlayerAnimator = playerRoot.GetComponentInChildren<Animator>(true);
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();

        GameSettings.Load();
        GameProgress.Load();
        ApplyBodyVisibility(GameSettings.BodyVisible);
        TorchFlicker.SetGlobalFlickerEnabled(GameSettings.TorchFlickerEnabled);
    }

    private void EnsureTutorialPanel()
    {
        if (tutorialPanel != null)
            return;

        GameObject template = settingsPanel != null ? settingsPanel : upgradePanel;
        if (template == null)
            return;

        tutorialPanel = Instantiate(template, template.transform.parent);
        tutorialPanel.name = "TutorialPanel";
        tutorialPanel.SetActive(false);

        Transform titleTransform = tutorialPanel.transform.Find("SettingsTitle");
        if (titleTransform == null)
            titleTransform = tutorialPanel.transform.Find("UpgradePanelText");
        TMP_FontAsset menuFont = null;
        if (titleTransform != null)
        {
            titleTransform.name = "TutorialTitle";
            var titleText = titleTransform.GetComponent<TextMeshProUGUI>();
            if (titleText != null)
            {
                titleText.text = "Tutorial";
                menuFont = titleText.font;
            }
        }

        Transform backTransform = tutorialPanel.transform.Find("SettingsBack");
        if (backTransform == null)
            backTransform = tutorialPanel.transform.Find("UpgradeClose");
        if (backTransform != null)
        {
            backTransform.name = "TutorialBack";
            var button = backTransform.GetComponent<Button>();
            if (button != null)
            {
                button.onClick.RemoveAllListeners();
                button.onClick.AddListener(OnTutorialBack);
            }
        }

        BuildTutorialBodyText(tutorialPanel.transform, menuFont);
        FixBackButtonText(backTransform != null ? backTransform.gameObject : null);
    }

    private void BuildTutorialBodyText(Transform panelRoot, TMP_FontAsset menuFont)
    {
        if (panelRoot == null)
            return;

        var existing = panelRoot.Find("TutorialScroll");
        if (existing != null)
            return;

        var scrollGo = new GameObject("TutorialScroll");
        scrollGo.transform.SetParent(panelRoot, false);
        var scrollRectTransform = scrollGo.AddComponent<RectTransform>();
        scrollRectTransform.anchorMin = new Vector2(0f, 0f);
        scrollRectTransform.anchorMax = new Vector2(1f, 1f);
        scrollRectTransform.offsetMin = new Vector2(40f, 30f);
        scrollRectTransform.offsetMax = new Vector2(-40f, -120f);

        var viewportGo = new GameObject("Viewport");
        viewportGo.transform.SetParent(scrollGo.transform, false);
        var viewportRect = viewportGo.AddComponent<RectTransform>();
        viewportRect.anchorMin = Vector2.zero;
        viewportRect.anchorMax = Vector2.one;
        viewportRect.offsetMin = Vector2.zero;
        viewportRect.offsetMax = Vector2.zero;

        var viewportImage = viewportGo.AddComponent<Image>();
        // FIX: Mask requires a non-transparent base image to function. 
        viewportImage.color = Color.white; 
        
        var mask = viewportGo.AddComponent<Mask>();
        mask.showMaskGraphic = false;

        var contentGo = new GameObject("Content");
        contentGo.transform.SetParent(viewportGo.transform, false);
        var contentRect = contentGo.AddComponent<RectTransform>();
        contentRect.anchorMin = new Vector2(0f, 1f);
        contentRect.anchorMax = new Vector2(1f, 1f);
        contentRect.pivot = new Vector2(0.5f, 1f);
        contentRect.offsetMin = Vector2.zero;
        contentRect.offsetMax = Vector2.zero;

        var layout = contentGo.AddComponent<VerticalLayoutGroup>();
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        layout.spacing = 12f;
        layout.padding = new RectOffset(0, 0, 0, 12);

        var fitter = contentGo.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var scrollRect = scrollGo.AddComponent<ScrollRect>();
        scrollRect.viewport = viewportRect;
        scrollRect.content = contentRect;
        scrollRect.horizontal = false;
        scrollRect.vertical = true;
        scrollRect.movementType = ScrollRect.MovementType.Clamped;
        scrollRect.scrollSensitivity = 22f;

        CreateTutorialSection(contentGo.transform, "Controls",
            "Keyboard and mouse:\n" +
            "- Move: WASD\n" +
            "- Jump: Space\n" +
            "- Dash: hold Shift + W or double-tap W\n" +
            "- Mine: Left Mouse\n" +
            "- Place Torch: Right Mouse\n" +
            "- Pause: Esc",
            menuFont);

        CreateTutorialSection(contentGo.transform, "GamePlay",
            "Goal: light up the cave, mine ore, and return to the surface.\n" +
            "- Each attempt is a round.\n" +
            "- Endurance reaching 0 ends the round.\n" +
            "- Quitting from the pause menu ends the round.\n" +
            "- Safe return (exposed to sky) keeps full credits.\n" +
            "- Unsafe return gives half credits and refunds torches placed in that round.\n" +
            "- Torches and credits persist between rounds.",
            menuFont);

        CreateTutorialSection(contentGo.transform, "Mechanism",
            "Light Up Rate: ratio of lit cave surfaces (ambient light counts).\n" +
            // "Endurance: base 200 and refills each round.\n" +
            "Endurance: base 500 and refills each round.\n" +
            "Drain per second: Stand 1, Walk 2, Jump 3, Dig 4.\n" +
            "Unlit areas double the drain (darkness penalty).\n" +
            "Energy drink: +50 endurance for the next round (stackable).\n" +
            "Cave detection: a raycast upward checks if the sky is blocked; clear sky means safe return.\n" +
            "Pickaxes: buy tiers, then switch between owned picks with Prev/Next.\n" +
            "Super Miner Intuition: the wireframe color tells you if ore is within the pick's reach, even if you cannot mine it now.",
            menuFont);

        CreateTutorialSection(contentGo.transform, "Credits",
            "Ore bonus per block:\n" +
            "- Coal 1\n" +
            "- Bronze 2\n" +
            "- Iron 4\n" +
            "- Gold 8\n" +
            "- Diamond 15\n" +
            "Ore spawn defaults (weight / max height / vein size):\n" +
            "- Coal 40 / 120 / 4-12\n" +
            "- Bronze 25 / 90 / 3-8\n" +
            "- Iron 20 / 80 / 3-8\n" +
            "- Gold 10 / 40 / 2-5\n" +
            "- Diamond 5 / 15 / 1-4\n" +
            "Spawn rules: avoid sky-exposed blocks, prefer solid neighbors.\n" +
            "Credit Earned = OreBonus * (LightUpRate + EnduranceConsumeRate) / 2.\n" +
            "Return Safe: x1.0, Return Unsafe: x0.5.\n" +
            "Daily profit: credits gain 2 percent on the next real day.\n" +
            "Daily reset: torches reset to 100 and pickaxe resets to wood.\n" +
            // "Upgrades: Energy drink 25, Stone 100, Iron 300, Gold 500, Diamond 2000, Torch buy/sell 1.",
            "Upgrades: Energy drink 25, Stone 99, Iron 199, Gold 499, Diamond 999, Torch buy/sell 1.",
            menuFont);
    }

    private void CreateTutorialSection(Transform parent, string title, string body, TMP_FontAsset font)
    {
        if (parent == null)
            return;

        string key = title.Replace(" ", string.Empty);
        var header = CreateTutorialText(parent, $"{key}Header", title, 24, TextAlignmentOptions.Left, font, false);
        header.fontStyle = FontStyles.Bold;

        var bodyText = CreateTutorialText(parent, $"{key}Body", body, 20, TextAlignmentOptions.TopLeft, font, true);
        bodyText.lineSpacing = 4f;
    }

    private TextMeshProUGUI CreateTutorialText(Transform parent, string name, string textValue, int fontSize, TextAlignmentOptions alignment, TMP_FontAsset font, bool wrap)
    {
        var textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = textValue;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.enableWordWrapping = wrap;
        text.raycastTarget = false;
        text.color = Color.white;
        if (font != null)
            text.font = font;

        var rect = text.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.sizeDelta = Vector2.zero;

        return text;
    }

    private void EnsureSettingsControls()
    {
        if (settingsPanel == null)
            return;
        if (_settingsUiReady)
            return;

        var existing = settingsPanel.transform.Find("SettingsControls");
        if (existing != null)
            _settingsControlsRoot = existing.gameObject;

        if (_settingsControlsRoot == null)
        {
            _settingsControlsRoot = new GameObject("SettingsControls");
            _settingsControlsRoot.transform.SetParent(settingsPanel.transform, false);
        }

        var rootRect = _settingsControlsRoot.GetComponent<RectTransform>();
        if (rootRect == null)
            rootRect = _settingsControlsRoot.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, -40f);
        rootRect.sizeDelta = new Vector2(520f, 300f);

        TMP_FontAsset menuFont = ResolveMenuFont();

        var volumeLabel = CreateMenuText(_settingsControlsRoot.transform, "VolumeLabel", "Master Volume", 22, TextAlignmentOptions.TopLeft, menuFont);
        var volumeLabelRect = volumeLabel.rectTransform;
        volumeLabelRect.anchorMin = new Vector2(0f, 1f);
        volumeLabelRect.anchorMax = new Vector2(1f, 1f);
        volumeLabelRect.pivot = new Vector2(0f, 1f);
        volumeLabelRect.anchoredPosition = new Vector2(20f, -10f);
        volumeLabelRect.sizeDelta = new Vector2(-40f, 28f);

        _settingsVolumeSlider = CreateMenuSlider(_settingsControlsRoot.transform, "VolumeSlider", new Vector2(20f, -50f), new Vector2(360f, 18f));
        _settingsVolumeSlider.onValueChanged.AddListener(OnMasterVolumeChanged);

        var sensitivityLabel = CreateMenuText(_settingsControlsRoot.transform, "SensitivityLabel", "View Sensitivity", 22, TextAlignmentOptions.TopLeft, menuFont);
        var sensitivityLabelRect = sensitivityLabel.rectTransform;
        sensitivityLabelRect.anchorMin = new Vector2(0f, 1f);
        sensitivityLabelRect.anchorMax = new Vector2(1f, 1f);
        sensitivityLabelRect.pivot = new Vector2(0f, 1f);
        sensitivityLabelRect.anchoredPosition = new Vector2(20f, -90f);
        sensitivityLabelRect.sizeDelta = new Vector2(-40f, 28f);

        _settingsSensitivitySlider = CreateMenuSlider(_settingsControlsRoot.transform, "SensitivitySlider", new Vector2(20f, -130f), new Vector2(360f, 18f));
        _settingsSensitivitySlider.minValue = GameSettings.MouseSensitivityMin;
        _settingsSensitivitySlider.maxValue = GameSettings.MouseSensitivityMax;
        _settingsSensitivitySlider.wholeNumbers = false;
        _settingsSensitivitySlider.onValueChanged.AddListener(OnSensitivityChanged);

        var bodyToggle = CreateMenuToggle(_settingsControlsRoot.transform, "BodyToggle", "Body Visible", new Vector2(20f, -170f), menuFont);
        _settingsBodyToggle = bodyToggle;
        _settingsBodyToggle.onValueChanged.AddListener(OnBodyVisibilityChanged);

        var flickerToggle = CreateMenuToggle(_settingsControlsRoot.transform, "FlickerToggle", "Torch Flicker", new Vector2(20f, -210f), menuFont);
        _settingsFlickerToggle = flickerToggle;
        _settingsFlickerToggle.onValueChanged.AddListener(OnFlickerChanged);

        // _settingsResetButton = CreateMenuButton(_settingsControlsRoot.transform, "ResetGameButton", "Reset Game", new Vector2(20f, -190f), new Vector2(220f, 36f), menuFont);
        // _settingsResetButton.onClick.AddListener(OnResetGame);

        _settingsUiReady = true;
    }

    private void SyncSettingsUI()
    {
        if (!_settingsUiReady)
            return;

        if (_settingsVolumeSlider != null)
            _settingsVolumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (_settingsSensitivitySlider != null)
            _settingsSensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
        if (_settingsBodyToggle != null)
            _settingsBodyToggle.SetIsOnWithoutNotify(GameSettings.BodyVisible);
        if (_settingsFlickerToggle != null)
            _settingsFlickerToggle.SetIsOnWithoutNotify(GameSettings.TorchFlickerEnabled);
    }

    private void OnMasterVolumeChanged(float value)
    {
        GameSettings.SetMasterVolume(value);
    }

    private void OnBodyVisibilityChanged(bool visible)
    {
        GameSettings.SetBodyVisible(visible);
        ApplyBodyVisibility(visible);
    }

    private void OnSensitivityChanged(float value)
    {
        GameSettings.SetMouseSensitivity(value);
    }

    private void OnFlickerChanged(bool enabled)
    {
        GameSettings.SetTorchFlickerEnabled(enabled);
    }

    private void OnResetGame()
    {
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();
        if (roundManager != null)
            roundManager.ResetProgress();

        SyncSettingsUI();
    }

    private void ApplyBodyVisibility(bool visible)
    {
        if (playerRoot == null)
            return;

        var renderers = playerRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
            renderers[i].enabled = visible;
    }

    private TMP_FontAsset ResolveMenuFont()
    {
        if (settingsFallbackFont != null)
            return settingsFallbackFont;

        if (settingsPanel != null)
        {
            var tmp = settingsPanel.GetComponentInChildren<TextMeshProUGUI>(true);
            if (tmp != null)
                return tmp.font;
        }

        return null;
    }

    private TextMeshProUGUI CreateMenuText(Transform parent, string name, string textValue, int fontSize, TextAlignmentOptions alignment, TMP_FontAsset font)
    {
        var textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = textValue;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.enableWordWrapping = false;
        if (font != null)
            text.font = font;
        return text;
    }

    private Button CreateMenuButton(Transform parent, string name, string label, Vector2 anchoredPosition, Vector2 sizeDelta, TMP_FontAsset font)
    {
        var buttonGo = new GameObject(name);
        buttonGo.transform.SetParent(parent, false);
        var rect = buttonGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        var image = buttonGo.AddComponent<Image>();
        image.color = new Color(0.12f, 0.12f, 0.12f, 0.8f);

        var button = buttonGo.AddComponent<Button>();
        button.targetGraphic = image;

        var text = CreateMenuText(buttonGo.transform, "Label", label, 18, TextAlignmentOptions.Center, font);
        var textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        return button;
    }

    private Slider CreateMenuSlider(Transform parent, string name, Vector2 anchoredPosition, Vector2 sizeDelta)
    {
        var sliderGo = new GameObject(name);
        sliderGo.transform.SetParent(parent, false);
        var rect = sliderGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = sizeDelta;

        var bgGo = new GameObject("Background");
        bgGo.transform.SetParent(sliderGo.transform, false);
        var bgRect = bgGo.AddComponent<RectTransform>();
        bgRect.anchorMin = Vector2.zero;
        bgRect.anchorMax = Vector2.one;
        bgRect.offsetMin = Vector2.zero;
        bgRect.offsetMax = Vector2.zero;
        var bgImage = bgGo.AddComponent<Image>();
        bgImage.sprite = GetWhiteSprite();
        bgImage.color = new Color(0.2f, 0.2f, 0.2f, 0.9f);

        var fillArea = new GameObject("FillArea");
        fillArea.transform.SetParent(sliderGo.transform, false);
        var fillAreaRect = fillArea.AddComponent<RectTransform>();
        fillAreaRect.anchorMin = new Vector2(0f, 0f);
        fillAreaRect.anchorMax = new Vector2(1f, 1f);
        fillAreaRect.offsetMin = new Vector2(4f, 4f);
        fillAreaRect.offsetMax = new Vector2(-4f, -4f);

        var fill = new GameObject("Fill");
        fill.transform.SetParent(fillArea.transform, false);
        var fillRect = fill.AddComponent<RectTransform>();
        fillRect.anchorMin = new Vector2(0f, 0f);
        fillRect.anchorMax = new Vector2(1f, 1f);
        fillRect.offsetMin = Vector2.zero;
        fillRect.offsetMax = Vector2.zero;
        var fillImage = fill.AddComponent<Image>();
        fillImage.sprite = GetWhiteSprite();
        fillImage.color = new Color(0.7f, 0.7f, 0.7f, 1f);

        var handle = new GameObject("Handle");
        handle.transform.SetParent(sliderGo.transform, false);
        var handleRect = handle.AddComponent<RectTransform>();
        handleRect.sizeDelta = new Vector2(12f, 24f);
        var handleImage = handle.AddComponent<Image>();
        handleImage.sprite = GetWhiteSprite();
        handleImage.color = Color.white;

        var slider = sliderGo.AddComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;
        slider.fillRect = fillRect;
        slider.handleRect = handleRect;
        slider.targetGraphic = handleImage;
        slider.direction = Slider.Direction.LeftToRight;

        return slider;
    }

    private Toggle CreateMenuToggle(Transform parent, string name, string label, Vector2 anchoredPosition, TMP_FontAsset font)
    {
        var toggleGo = new GameObject(name);
        toggleGo.transform.SetParent(parent, false);
        var rect = toggleGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = new Vector2(320f, 28f);

        var background = new GameObject("Background");
        background.transform.SetParent(toggleGo.transform, false);
        var bgRect = background.AddComponent<RectTransform>();
        bgRect.anchorMin = new Vector2(0f, 0.5f);
        bgRect.anchorMax = new Vector2(0f, 0.5f);
        bgRect.pivot = new Vector2(0f, 0.5f);
        bgRect.anchoredPosition = new Vector2(0f, 0f);
        bgRect.sizeDelta = new Vector2(22f, 22f);
        var bgImage = background.AddComponent<Image>();
        bgImage.sprite = GetWhiteSprite();
        bgImage.color = new Color(0.15f, 0.15f, 0.15f, 1f);

        var checkmark = new GameObject("Checkmark");
        checkmark.transform.SetParent(background.transform, false);
        var checkRect = checkmark.AddComponent<RectTransform>();
        checkRect.anchorMin = Vector2.zero;
        checkRect.anchorMax = Vector2.one;
        checkRect.offsetMin = new Vector2(3f, 3f);
        checkRect.offsetMax = new Vector2(-3f, -3f);
        var checkImage = checkmark.AddComponent<Image>();
        checkImage.sprite = GetWhiteSprite();
        checkImage.color = Color.white;

        var labelText = CreateMenuText(toggleGo.transform, "Label", label, 20, TextAlignmentOptions.Left, font);
        var labelRect = labelText.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 0.5f);
        labelRect.anchorMax = new Vector2(0f, 0.5f);
        labelRect.pivot = new Vector2(0f, 0.5f);
        labelRect.anchoredPosition = new Vector2(32f, 0f);
        labelRect.sizeDelta = new Vector2(260f, 24f);

        var toggle = toggleGo.AddComponent<Toggle>();
        toggle.targetGraphic = bgImage;
        toggle.graphic = checkImage;
        toggle.isOn = true;

        return toggle;
    }

    private Sprite _whiteSprite;

    private Sprite GetWhiteSprite()
    {
        if (_whiteSprite != null)
            return _whiteSprite;

        Texture2D texture = new Texture2D(2, 2);
        Color[] cols = new Color[4];
        for (int i = 0; i < cols.Length; ++i) cols[i] = Color.white;
        texture.SetPixels(cols);
        texture.Apply();
        _whiteSprite = Sprite.Create(texture, new Rect(0, 0, 2, 2), Vector2.zero);
        return _whiteSprite;
    }

    private void FixBackButtonTextInPanel(GameObject panel, string objectName)
    {
        if (panel == null || string.IsNullOrEmpty(objectName))
            return;

        var buttonTransform = panel.transform.Find(objectName);
        var buttonGo = buttonTransform != null ? buttonTransform.gameObject : null;
        FixBackButtonText(buttonGo);
    }

    private void FixBackButtonText(GameObject buttonGo)
    {
        if (buttonGo == null)
            return;

        // FIX: The button container itself might be zero-sized or hugely stretched 
        // with invisible raycast target. Force it to a sane standard button size/position.
        var btnRect = buttonGo.GetComponent<RectTransform>();
        if (btnRect != null)
        {
            // If the size is suspicious (0 width/height) or huge, or anchors are stretched 
            // causing the "whole region" click issue, force it to Top-Left corner button.
            if (btnRect.rect.width < 10 || btnRect.rect.width > 500 || 
                (btnRect.anchorMin.x != btnRect.anchorMax.x)) 
            {
                btnRect.anchorMin = new Vector2(0f, 1f);
                btnRect.anchorMax = new Vector2(0f, 1f);
                btnRect.pivot = new Vector2(0f, 1f);
                btnRect.anchoredPosition = new Vector2(20f, -20f);
                btnRect.sizeDelta = new Vector2(160f, 50f);
            }
        }

        var text = buttonGo.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text == null)
            return;

        text.text = "Back";
        text.richText = false;
        text.enableWordWrapping = false;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.alpha = 1f;
        text.enabled = true;
        text.fontSize = 24; // Ensure font is not massive or tiny
        
        // FIX: Allow text to overflow if the rect is weirdly small
        text.overflowMode = TextOverflowModes.Overflow; 
        
        // FIX: Disable text raycast so the BUTTON captures the click, 
        // not the text box (which might be huge)
        text.raycastTarget = false; 

        var rect = text.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        
        text.ForceMeshUpdate();
    }

    private void CloseTutorialPanel()
    {
        if (tutorialPanel != null)
            tutorialPanel.SetActive(false);
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
        if (upgradePanel != null)
            upgradePanel.SetActive(false);
        ShowMenu(true);
        UpdatePanelState();
    }

    private GameObject FindSceneObjectByName(string objectName)
    {
        if (string.IsNullOrEmpty(objectName))
            return null;

        var objects = Resources.FindObjectsOfTypeAll<GameObject>();
        for (int i = 0; i < objects.Length; i++)
        {
            var obj = objects[i];
            if (obj == null || !obj.scene.IsValid())
                continue;
            if (obj.name == objectName)
                return obj;
        }

        return null;
    }

    private void ResetMenuPlayerAnimator()
    {
        if (menuPlayerAnimator == null) return;
        menuPlayerAnimator.Rebind();
        menuPlayerAnimator.Update(0f);
    }
}
