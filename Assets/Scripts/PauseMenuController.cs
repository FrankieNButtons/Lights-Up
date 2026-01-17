using UnityEngine;
using UnityEngine.Rendering;

public class PauseMenuController : MonoBehaviour
{
    public GameObject pauseRoot;
    public GameObject settingsPanel;
    public StartMenuController startMenu;
    public GameObject pauseOverlay;
    public GameObject[] hideWhenPaused;
    public Volume pauseBlurVolume;

    private bool _paused;

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape))
            TogglePause();
    }

    public void TogglePause()
    {
        SetPaused(!_paused);
    }

    public void OnContinue()
    {
        SetPaused(false);
    }

    public void OnSettings()
    {
        if (settingsPanel != null)
            settingsPanel.SetActive(!settingsPanel.activeSelf);
    }

    public void OnUpgrade()
    {
        // Placeholder for future upgrade flow.
    }

    public void OnQuitToMenu()
    {
        SetPaused(false);
        if (startMenu != null)
            startMenu.OnQuitToMenu();
    }

    private void SetPaused(bool paused)
    {
        _paused = paused;
        if (pauseRoot != null)
            pauseRoot.SetActive(paused);
        if (!paused && settingsPanel != null)
            settingsPanel.SetActive(false);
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
    }
}
