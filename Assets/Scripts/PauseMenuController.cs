using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class PauseMenuController : MonoBehaviour
{
    public GameObject pauseRoot;
    public GameObject settingsPanel;
    public StartMenuController startMenu;
    public GameObject pauseOverlay;
    public GameObject[] hideWhenPaused;
    public Volume pauseBlurVolume;
    public TMP_FontAsset fallbackFont;

    private bool _paused;
    private GameObject _warningQuitPanel;
    private TextMeshProUGUI _warningText;
    private Button _warningCancelButton;
    private Button _warningConfirmButton;
    private Slider _volumeSlider;
    private Slider _sensitivitySlider;
    private bool _settingsUiReady;
    private Image _pauseBackground;

    private void Awake()
    {
        GameSettings.Load();
    }

    void Update()
    {
        if (_paused && IsSummaryVisible())
            SetPaused(false);

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (IsSummaryVisible())
                return;
            TogglePause();
        }
    }

    public void TogglePause()
    {
        if (IsSummaryVisible())
            return;
        SetPaused(!_paused);
    }

    public void OnContinue()
    {
        SetPaused(false);
    }

    public void OnSettings()
    {
        if (IsSummaryVisible())
            return;
        if (settingsPanel != null)
        {
            bool isActive = !settingsPanel.activeSelf;
            settingsPanel.SetActive(isActive);
            if (isActive)
            {
                EnsurePauseSettingsUI();
                SyncPauseSettingsUI();
            }
            SetPauseMenuButtonsVisible(!isActive);
        }
    }

    public void OnUpgrade()
    {
        // Placeholder for future upgrade flow.
    }

    public void OnQuitToMenu()
    {
        ShowQuitWarning();
    }

    private void ShowQuitWarning()
    {
        EnsureWarningPanel();
        if (_warningQuitPanel != null)
            _warningQuitPanel.SetActive(true);
        if (settingsPanel != null)
            settingsPanel.SetActive(false);
        SetPauseMenuButtonsVisible(false);
    }

    private void HideQuitWarning()
    {
        if (_warningQuitPanel != null)
            _warningQuitPanel.SetActive(false);
        SetPauseMenuButtonsVisible(settingsPanel == null || !settingsPanel.activeSelf);
    }

    private void ConfirmQuitToMenu()
    {
        HideQuitWarning();
        SetPaused(false);
        if (startMenu == null)
            startMenu = Object.FindAnyObjectByType<StartMenuController>();
        if (startMenu != null)
            startMenu.OnQuitToMenuUnsafe();
    }

    private void SetPaused(bool paused)
    {
        if (paused && IsSummaryVisible())
            return;
        _paused = paused;
        if (pauseRoot != null)
            pauseRoot.SetActive(paused);
        if (!paused && settingsPanel != null)
            settingsPanel.SetActive(false);
        if (!paused)
            HideQuitWarning();
        if (pauseOverlay != null)
            pauseOverlay.SetActive(paused);
        if (pauseBlurVolume != null)
            pauseBlurVolume.weight = paused ? 1f : 0f;
        if (hideWhenPaused != null)
        {
            for (int i = 0; i < hideWhenPaused.Length; i++)
            {
                if (hideWhenPaused[i] != null)
                    hideWhenPaused[i].SetActive(!paused);
            }
        }

        Time.timeScale = paused ? 0f : 1f;
        Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = paused;

        if (paused)
            SetPauseMenuButtonsVisible(settingsPanel == null || !settingsPanel.activeSelf);
        else
            SetPauseMenuButtonsVisible(true);
    }

    private bool IsSummaryVisible()
    {
        return RoundManager.Instance != null && RoundManager.Instance.SummaryVisible;
    }

    private void SetPauseMenuButtonsVisible(bool visible)
    {
        if (pauseRoot == null)
            return;

        if (_pauseBackground == null)
            _pauseBackground = pauseRoot.GetComponent<Image>();
        if (_pauseBackground != null)
            _pauseBackground.enabled = visible;

        for (int i = 0; i < pauseRoot.transform.childCount; i++)
        {
            var child = pauseRoot.transform.GetChild(i).gameObject;
            if (settingsPanel != null && child == settingsPanel)
                continue;
            if (_warningQuitPanel != null && child == _warningQuitPanel)
                continue;
            child.SetActive(visible);
        }
    }

    private void EnsureWarningPanel()
    {
        if (_warningQuitPanel != null)
            return;
        if (pauseRoot == null)
            return;

        var panelGo = new GameObject("WarningQuitPanel");
        panelGo.transform.SetParent(pauseRoot.transform, false);
        _warningQuitPanel = panelGo;

        var rect = panelGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(520f, 220f);

        var bg = panelGo.AddComponent<Image>();
        bg.color = new Color(0.08f, 0.08f, 0.08f, 0.85f);

        _warningText = CreateMenuText(panelGo.transform, "WarningText",
            "You will NOT be considered as safely returned,\nare you sure you wanna quit?",
            22, TextAlignmentOptions.TopLeft);
        var textRect = _warningText.rectTransform;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0f, 1f);
        textRect.anchoredPosition = new Vector2(20f, -20f);
        textRect.sizeDelta = new Vector2(-40f, 120f);

        _warningCancelButton = CreateActionButton(panelGo.transform, "WarningCancel", "Cancel", new Vector2(20f, 20f), new Vector2(200f, 40f));
        _warningCancelButton.onClick.AddListener(HideQuitWarning);

        _warningConfirmButton = CreateActionButton(panelGo.transform, "WarningConfirm", "Sure", new Vector2(300f, 20f), new Vector2(200f, 40f));
        _warningConfirmButton.onClick.AddListener(ConfirmQuitToMenu);

        panelGo.SetActive(false);
    }

    private void EnsurePauseSettingsUI()
    {
        if (settingsPanel == null)
            return;
        if (_settingsUiReady)
            return;

        var rect = settingsPanel.GetComponent<RectTransform>();
        if (rect != null)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }

        var rootGo = new GameObject("PauseSettingsControls");
        rootGo.transform.SetParent(settingsPanel.transform, false);
        var rootRect = rootGo.AddComponent<RectTransform>();
        rootRect.anchorMin = new Vector2(0.5f, 0.5f);
        rootRect.anchorMax = new Vector2(0.5f, 0.5f);
        rootRect.pivot = new Vector2(0.5f, 0.5f);
        rootRect.anchoredPosition = new Vector2(0f, -40f);
        rootRect.sizeDelta = new Vector2(520f, 260f);

        var volumeLabel = CreateMenuText(rootGo.transform, "VolumeLabel", "Master Volume", 22, TextAlignmentOptions.TopLeft);
        var labelRect = volumeLabel.rectTransform;
        labelRect.anchorMin = new Vector2(0f, 1f);
        labelRect.anchorMax = new Vector2(1f, 1f);
        labelRect.pivot = new Vector2(0f, 1f);
        labelRect.anchoredPosition = new Vector2(20f, -10f);
        labelRect.sizeDelta = new Vector2(-40f, 28f);

        _volumeSlider = CreateMenuSlider(rootGo.transform, "VolumeSlider", new Vector2(20f, -50f), new Vector2(360f, 18f));
        _volumeSlider.onValueChanged.AddListener(GameSettings.SetMasterVolume);

        var sensitivityLabel = CreateMenuText(rootGo.transform, "SensitivityLabel", "View Sensitivity", 22, TextAlignmentOptions.TopLeft);
        var sensitivityLabelRect = sensitivityLabel.rectTransform;
        sensitivityLabelRect.anchorMin = new Vector2(0f, 1f);
        sensitivityLabelRect.anchorMax = new Vector2(1f, 1f);
        sensitivityLabelRect.pivot = new Vector2(0f, 1f);
        sensitivityLabelRect.anchoredPosition = new Vector2(20f, -90f);
        sensitivityLabelRect.sizeDelta = new Vector2(-40f, 28f);

        _sensitivitySlider = CreateMenuSlider(rootGo.transform, "SensitivitySlider", new Vector2(20f, -130f), new Vector2(360f, 18f));
        _sensitivitySlider.minValue = GameSettings.MouseSensitivityMin;
        _sensitivitySlider.maxValue = GameSettings.MouseSensitivityMax;
        _sensitivitySlider.wholeNumbers = false;
        _sensitivitySlider.onValueChanged.AddListener(GameSettings.SetMouseSensitivity);

        _settingsUiReady = true;
    }

    private void SyncPauseSettingsUI()
    {
        if (_volumeSlider != null)
            _volumeSlider.SetValueWithoutNotify(GameSettings.MasterVolume);
        if (_sensitivitySlider != null)
            _sensitivitySlider.SetValueWithoutNotify(GameSettings.MouseSensitivity);
    }

    private TextMeshProUGUI CreateMenuText(Transform parent, string name, string textValue, int fontSize, TextAlignmentOptions alignment)
    {
        var textGo = new GameObject(name);
        textGo.transform.SetParent(parent, false);
        var text = textGo.AddComponent<TextMeshProUGUI>();
        text.text = textValue;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = Color.white;
        text.raycastTarget = false;
        text.enableWordWrapping = true;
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

        var text = CreateMenuText(btnGo.transform, "Label", label, 18, TextAlignmentOptions.Center);
        text.enableWordWrapping = false;
        var textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = Vector2.zero;
        textRect.offsetMax = Vector2.zero;

        return button;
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
}
