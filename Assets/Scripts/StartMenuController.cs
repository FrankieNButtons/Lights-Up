using UnityEngine;
using UnityEngine.Rendering;

public class StartMenuController : MonoBehaviour
{
    [Header("UI")]
    public GameObject menuRoot;
    public GameObject playingUI;
    public GameObject settingsPanel;
    public GameObject upgradePanel;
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

    void Start()
    {
        ShowMenu(true);
    }

    public void OnPlay()
    {
        ShowMenu(false);
        if (entranceSpawner != null)
            entranceSpawner.SpawnAtEntrance();
    }

    public void OnSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(!settingsPanel.activeSelf);
        UpdatePanelState();
    }

    public void OnQuitToMenu()
    {
        ShowMenu(true);
    }

    public void OnQuitGame()
    {
#if UNITY_EDITOR
        Debug.Log("Quit requested from main menu.");
#else
        Application.Quit();
#endif
    }

    public void OnUpgrade()
    {
        if (upgradePanel != null)
            upgradePanel.SetActive(!upgradePanel.activeSelf);
        UpdatePanelState();
    }

    public void OnTutorial()
    {
        // Placeholder for future tutorial flow.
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
        UpdatePanelState();

        Cursor.lockState = show ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = show;
    }

    void UpdatePanelState()
    {
        bool anyPanelOpen = (settingsPanel != null && settingsPanel.activeSelf) ||
                            (upgradePanel != null && upgradePanel.activeSelf);

        if (menuOverlay != null)
            menuOverlay.SetActive(anyPanelOpen);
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
    }

    private void ResetMenuPlayerAnimator()
    {
        if (menuPlayerAnimator == null) return;
        menuPlayerAnimator.Rebind();
        menuPlayerAnimator.Update(0f);
    }
}
