using UnityEngine;

public class UIManager : MonoBehaviour
{
    [Header("Основные окна")]
    [SerializeField] private GameObject loginPanel;
    [SerializeField] private GameObject settingsPanel;
    [SerializeField] private GameObject tracksPanel;
    [SerializeField] private GameObject gameplayPanel;
    [SerializeField] private GameObject pausePanel;
    [SerializeField] private GameObject resultsPanel;

    [Header("Игровые объекты сцены")]
    [SerializeField] private GameObject gameWorldRoot; // Конвейер, кот, спавнер

    [Header("Зависимости")]
    [SerializeField] private TrackApiClient apiClient;
    [SerializeField] private TrashSpawner trashSpawner;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private SortingInputManager inputManager;
    [SerializeField] private CatCharacterController catController;
    [SerializeField] private CameraViewController cameraController;
    [SerializeField] private ResultsScreenUI resultsScreenUI;

    private GameObject currentPanel;
    private GameObject panelBeforeSettings;
    private bool isPausedState;

    private void Awake()
    {
        ResolveDependencies();
        ApplySavedSettings();

        if (musicSource != null && musicSource.playOnAwake)
        {
            musicSource.Stop();
        }

        UIStyleHelper.ApplyFontRecursive(gameObject);
    }

    private void OnEnable()
    {
        if (inputManager != null)
        {
            inputManager.OnPauseRequested += HandlePauseRequested;
        }

        EnsureConductorSubscription();
    }

    private void EnsureConductorSubscription()
    {
        if (Conductor.Instance != null)
        {
            Conductor.Instance.OnSongEnded -= HandleSongEnded;
            Conductor.Instance.OnSongEnded += HandleSongEnded;
        }
    }

    private void OnDisable()
    {
        if (inputManager != null)
        {
            inputManager.OnPauseRequested -= HandlePauseRequested;
        }

        if (Conductor.Instance != null)
        {
            Conductor.Instance.OnSongEnded -= HandleSongEnded;
        }
    }

    private void Start()
    {
        EnsureConductorSubscription();
        ShowLogin();
    }

    private void ResolveDependencies()
    {
        if (apiClient == null) apiClient = FindAnyObjectByType<TrackApiClient>(FindObjectsInactive.Include);
        if (trashSpawner == null) trashSpawner = FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        if (inputManager == null) inputManager = FindAnyObjectByType<SortingInputManager>(FindObjectsInactive.Include);
        if (catController == null) catController = FindAnyObjectByType<CatCharacterController>(FindObjectsInactive.Include);
        if (cameraController == null) cameraController = FindAnyObjectByType<CameraViewController>(FindObjectsInactive.Include);
        if (resultsScreenUI == null && resultsPanel != null) resultsScreenUI = resultsPanel.GetComponent<ResultsScreenUI>();
        if (resultsScreenUI == null) resultsScreenUI = FindAnyObjectByType<ResultsScreenUI>(FindObjectsInactive.Include);

        if (musicSource == null)
        {
            if (Conductor.Instance != null && Conductor.Instance.musicSource != null)
            {
                musicSource = Conductor.Instance.musicSource;
            }
            else
            {
                musicSource = FindAnyObjectByType<AudioSource>(FindObjectsInactive.Include);
            }
        }
    }

    public void ApplySavedSettings()
    {
        if (apiClient != null && PlayerPrefs.HasKey("ApiUrl"))
        {
            apiClient.SetBaseUrl(PlayerPrefs.GetString("ApiUrl", apiClient.BaseUrl));
        }

        if (musicSource != null)
        {
            musicSource.volume = PlayerPrefs.GetFloat("MusicVolume", 0.8f);
        }

        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.SetSfxVolume(PlayerPrefs.GetFloat("SfxVolume", 0.85f));
        }

        if (Conductor.Instance != null)
        {
            float offsetMs = PlayerPrefs.GetFloat("AudioOffsetMs", 0f);
            Conductor.Instance.SetAudioOffset(offsetMs / 1000f);
        }

        if (trashSpawner != null && PlayerPrefs.HasKey("BeatsToTarget"))
        {
            float savedBeats = PlayerPrefs.GetFloat("BeatsToTarget", trashSpawner.beatsToTarget);
            if (savedBeats > 0.5f)
            {
                trashSpawner.beatsToTarget = savedBeats;
            }
        }

        if (cameraController != null)
        {
            cameraController.SetCameraShakeEnabled(PlayerPrefs.GetInt("EnableCameraShake", 1) == 1);
        }

        SettingsMenuUI.ApplySavedPsxSettings();
    }

    public void ShowLogin()
    {
        isPausedState = false;
        StopGameplaySystems();

        if (catController != null)
        {
            catController.SetMenuMode(true);
        }

        if (cameraController != null)
        {
            cameraController.SetPreset(CameraViewPresetId.MainMenu, false);
        }

        // Показываем 3D-сцену на фоне меню как в WireFrame.png
        SetOnlyActive(loginPanel, true);
    }

    public void ShowSettings()
    {
        if (currentPanel != null && currentPanel != settingsPanel)
        {
            panelBeforeSettings = currentPanel;
        }
        else if (panelBeforeSettings == null)
        {
            panelBeforeSettings = loginPanel;
        }

        // Всегда показываем 3D-сцену за окном настроек, чтобы сразу видеть эффект пикселизации и дизеринга
        SetOnlyActive(settingsPanel, true);
    }

    public void ReturnFromSettings()
    {
        if (panelBeforeSettings == tracksPanel)
        {
            ShowTracks();
        }
        else if (panelBeforeSettings == pausePanel)
        {
            SetOnlyActive(pausePanel, true);
        }
        else
        {
            ShowLogin();
        }
    }

    public void ShowTracks()
    {
        isPausedState = false;
        StopGameplaySystems();
        SetOnlyActive(tracksPanel, false);
    }

    public void ShowGameplay()
    {
        isPausedState = false;
        EnsureConductorSubscription();

        if (catController != null)
        {
            catController.SetMenuMode(false);
        }

        if (cameraController != null)
        {
            cameraController.ApplySavedGameplayPreset(false);
        }

        if (inputManager != null)
        {
            inputManager.SetGameplayInputEnabled(true);
        }

        SetOnlyActive(gameplayPanel, true);
    }

    public void TogglePause()
    {
        if (currentPanel != gameplayPanel && currentPanel != pausePanel && currentPanel != settingsPanel)
        {
            return;
        }

        if (currentPanel == settingsPanel && panelBeforeSettings == pausePanel)
        {
            SetOnlyActive(pausePanel, true);
            return;
        }

        isPausedState = !isPausedState;

        if (isPausedState)
        {
            if (Conductor.Instance != null) Conductor.Instance.PauseSong();
            if (inputManager != null) inputManager.SetGameplayInputEnabled(false);
            SetOnlyActive(pausePanel, true);
        }
        else
        {
            if (Conductor.Instance != null) Conductor.Instance.ResumeSong();
            if (inputManager != null) inputManager.SetGameplayInputEnabled(true);
            SetOnlyActive(gameplayPanel, true);
        }
    }

    public void ShowResults(ScoreSnapshot snapshot, string trackTitle, string difficulty)
    {
        isPausedState = false;
        if (inputManager != null)
        {
            inputManager.SetGameplayInputEnabled(false);
        }

        SetOnlyActive(resultsPanel, true);

        if (resultsScreenUI != null)
        {
            resultsScreenUI.DisplayResults(snapshot, trackTitle, difficulty);
        }
    }

    private void HandlePauseRequested()
    {
        if (currentPanel == gameplayPanel || currentPanel == pausePanel)
        {
            TogglePause();
        }
    }

    private void HandleSongEnded()
    {
        if (currentPanel != gameplayPanel)
        {
            return;
        }

        ScoreSnapshot snapshot = ScoreManager.Instance != null
            ? ScoreManager.Instance.GetSnapshot()
            : default;

        string title = Conductor.Instance != null ? Conductor.Instance.currentTrackTitle : "Track";
        string diff = GameSessionController.Instance != null ? GameSessionController.Instance.CurrentDifficulty : "Normal";

        ShowResults(snapshot, title, diff);
    }

    private void StopGameplaySystems()
    {
        if (Conductor.Instance != null)
        {
            Conductor.Instance.StopSong();
        }

        if (trashSpawner != null)
        {
            trashSpawner.StopWave();
        }

        if (inputManager != null)
        {
            inputManager.SetGameplayInputEnabled(false);
        }
    }

    private void SetOnlyActive(GameObject targetPanel, bool enableWorld)
    {
        currentPanel = targetPanel;
        if (loginPanel != null) loginPanel.SetActive(loginPanel == targetPanel);
        if (settingsPanel != null) settingsPanel.SetActive(settingsPanel == targetPanel);
        if (tracksPanel != null) tracksPanel.SetActive(tracksPanel == targetPanel);
        if (gameplayPanel != null) gameplayPanel.SetActive(gameplayPanel == targetPanel);
        if (pausePanel != null) pausePanel.SetActive(pausePanel == targetPanel);
        if (resultsPanel != null) resultsPanel.SetActive(resultsPanel == targetPanel);
        if (gameWorldRoot != null) gameWorldRoot.SetActive(enableWorld);
    }
}
