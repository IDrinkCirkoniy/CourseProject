using UnityEngine;
using UnityEngine.UI;

public class PauseMenuUI : MonoBehaviour
{
    [Header("Зависимости")]
    [SerializeField] private UIManager uiManager;
    [SerializeField] private TracksMenuUI tracksMenuUI;

    [Header("Кнопки")]
    [SerializeField] private Button resumeButton;
    [SerializeField] private Button restartButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitToTracksButton;

    private void Awake()
    {
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (tracksMenuUI == null) tracksMenuUI = FindAnyObjectByType<TracksMenuUI>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        if (resumeButton != null)
        {
            resumeButton.onClick.AddListener(OnResumeClicked);
        }

        if (restartButton != null)
        {
            restartButton.onClick.AddListener(OnRestartClicked);
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.AddListener(OnSettingsClicked);
        }

        if (exitToTracksButton != null)
        {
            exitToTracksButton.onClick.AddListener(OnExitToTracksClicked);
        }
    }

    private void OnResumeClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
        if (uiManager != null)
        {
            uiManager.TogglePause();
        }
    }

    private void OnRestartClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
        if (tracksMenuUI != null)
        {
            tracksMenuUI.RestartLastSession();
        }
        else if (uiManager != null)
        {
            uiManager.ShowTracks();
        }
    }

    private void OnSettingsClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
        if (uiManager != null)
        {
            uiManager.ShowSettings();
        }
    }

    private void OnExitToTracksClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
        if (GameSessionController.Instance != null)
        {
            GameSessionController.Instance.StopGameplaySession();
        }
        if (uiManager != null)
        {
            uiManager.ShowTracks();
        }
    }
}
