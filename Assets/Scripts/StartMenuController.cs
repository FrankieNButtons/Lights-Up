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

    [Header("Gameplay")]
    public MonoBehaviour[] gameplayBehaviours;
    public RoundManager roundManager;

    void Start()
    {
        EnsureTutorialPanel();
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
                settingsPanel.transform.SetAsLastSibling();
        }
        UpdatePanelState();
    }

    public void OnQuitToMenu()
    {
        if (roundManager == null)
            roundManager = Object.FindAnyObjectByType<RoundManager>();
        if (roundManager != null)
            roundManager.EndRound(RoundManager.RoundEndReason.QuitToMenu);
        ShowMenu(true);
        if (roundManager != null)
            roundManager.DismissSummaryPanel();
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
        var bodyGo = new GameObject("TutorialBody");
        bodyGo.transform.SetParent(panelRoot, false);

        var rect = bodyGo.AddComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(40f, -120f);
        rect.sizeDelta = new Vector2(-80f, 360f);

        var text = bodyGo.AddComponent<TextMeshProUGUI>();
        text.text =
            "Welcome to Lights Up.\n\n" +
            "Goal: Light up the cave and mine ore, then return to the surface to keep full credits.\n\n" +
            "Controls:\n" +
            "- Move: WASD\n" +
            "- Jump: Space\n" +
            "- Dash: Shift + W\n" +
            "- Mine: Left Mouse\n" +
            "- Place Torch: Right Mouse\n\n" +
            "Scoring:\n" +
            "- Ore Bonus adds base value.\n" +
            "- Light Up Rate is the main multiplier.\n" +
            "- Endurance Consume Rate also boosts score.\n" +
            "- Return Save: True = full credit, False = half credit.\n\n" +
            "Endurance Drain per Second:\n" +
            "- Stand: 1\n" +
            "- Walk: 2\n" +
            "- Jump: 3\n" +
            "- Dig: 4\n\n" +
            "Tip: Place torches to raise light coverage and open safe routes.";
        text.fontSize = 22;
        text.alignment = TextAlignmentOptions.TopLeft;
        text.enableWordWrapping = true;
        text.raycastTarget = false;
        text.color = Color.white;
        if (menuFont != null)
            text.font = menuFont;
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

        var text = buttonGo.GetComponentInChildren<TextMeshProUGUI>(true);
        if (text == null)
            return;

        // text.text = "< Back";
        text.text = "Back";
        text.richText = false;
        text.enableWordWrapping = false;
        text.alignment = TextAlignmentOptions.Center;
        text.color = Color.white;
        text.alpha = 1f;
        text.enabled = true;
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
