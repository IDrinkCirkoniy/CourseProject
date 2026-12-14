using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ResultsScreenUI : MonoBehaviour
{
    [Header("Зависимости")]
    [SerializeField] private TrackApiClient apiClient;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private TracksMenuUI tracksMenuUI;

    [Header("Элементы UI")]
    [SerializeField] private TMP_Text trackTitleText;
    [SerializeField] private TMP_Text rankText;
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text accuracyText;
    [SerializeField] private TMP_Text maxComboText;
    [SerializeField] private TMP_Text breakdownText;
    [SerializeField] private TMP_Text submitStatusText;
    [SerializeField] private Button retryButton;
    [SerializeField] private Button backToTracksButton;

    private void Awake()
    {
        if (apiClient == null) apiClient = FindAnyObjectByType<TrackApiClient>(FindObjectsInactive.Include);
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (tracksMenuUI == null) tracksMenuUI = FindAnyObjectByType<TracksMenuUI>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        if (retryButton != null)
        {
            retryButton.onClick.AddListener(OnRetryClicked);
        }

        if (backToTracksButton != null)
        {
            backToTracksButton.onClick.AddListener(OnBackToTracksClicked);
        }
    }

    public void DisplayResults(ScoreSnapshot snapshot, string trackTitle, string difficulty)
    {
        if (trackTitleText != null)
        {
            trackTitleText.text = $"{trackTitle}  [{difficulty}]";
        }

        if (rankText != null)
        {
            rankText.text = snapshot.rank;
            rankText.color = snapshot.rank switch
            {
                "S" => UIStyleHelper.AccentAmber,
                "A" => UIStyleHelper.AccentGreen,
                "B" => UIStyleHelper.AccentCyan,
                _ => UIStyleHelper.TextPrimary
            };
        }

        if (scoreText != null)
        {
            scoreText.text = $"SCORE: {snapshot.score:000000}";
        }

        if (accuracyText != null)
        {
            accuracyText.text = $"ACCURACY: {snapshot.accuracyPercent:F1}%";
        }

        if (maxComboText != null)
        {
            maxComboText.text = $"MAX COMBO: x{snapshot.maxCombo}";
        }

        if (breakdownText != null)
        {
            breakdownText.text =
                $"PERFECT: {snapshot.perfectCount}   |   GOOD: {snapshot.goodCount}\n" +
                $"BAD: {snapshot.badCount}   |   MISS: {snapshot.missCount}   |   EMPTY: {snapshot.emptyCount}";
        }

        SubmitResultIfAuthenticated();
    }

    private void SubmitResultIfAuthenticated()
    {
        if (submitStatusText == null)
        {
            return;
        }

        if (apiClient == null || !apiClient.IsAuthenticated)
        {
            submitStatusText.color = UIStyleHelper.TextSecondary;
            submitStatusText.text = "Гостевой режим: результат сохранён локально. Войдите в аккаунт для таблицы лидеров.";
            return;
        }

        if (ScoreManager.Instance == null || GameSessionController.Instance == null)
        {
            return;
        }

        string trackId = GameSessionController.Instance.CurrentTrackId;
        string beatmapId = GameSessionController.Instance.CurrentBeatmapId;
        string difficulty = GameSessionController.Instance.CurrentDifficulty;

        if (string.IsNullOrWhiteSpace(trackId) && string.IsNullOrWhiteSpace(beatmapId))
        {
            submitStatusText.color = UIStyleHelper.TextSecondary;
            submitStatusText.text = "Демо-трек: результат показан локально.";
            return;
        }

        GameResultPayload payload = ScoreManager.Instance.CreateResultSnapshot(beatmapId, trackId, difficulty);
        submitStatusText.color = UIStyleHelper.AccentCyan;
        submitStatusText.text = "Сохранение результата на сервер...";

        StartCoroutine(apiClient.SubmitResult(
            payload,
            () =>
            {
                submitStatusText.color = UIStyleHelper.AccentGreen;
                submitStatusText.text = apiClient.IsUsingLocalSqlite
                    ? "Результат сохранён в локальную БД SQLite (таблица лидеров обновлена)!"
                    : "Результат успешно сохранён в таблицу лидеров!";
            },
            err =>
            {
                OfflineCacheService.EnqueuePendingResult(payload);
                submitStatusText.color = UIStyleHelper.AccentAmber;
                submitStatusText.text = $"Сервер недоступен ({err}). Результат поставлен в очередь отправки.";
            }
        ));
    }

    private void OnRetryClicked()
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

    private void OnBackToTracksClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
        if (uiManager != null)
        {
            uiManager.ShowTracks();
        }
    }
}
