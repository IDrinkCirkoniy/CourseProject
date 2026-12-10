using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GameplayHudUI : MonoBehaviour
{
    [Header("Зависимости")]
    [SerializeField] private SortingInputManager inputManager;
    [SerializeField] private TrashSpawner trashSpawner;
    [SerializeField] private UIManager uiManager;

    [Header("Индикаторы полос (0 - пластик, 1 - картон, 2 - металл)")]
    [SerializeField] private Image[] laneIndicators;
    [SerializeField] private Button[] laneButtons;
    [SerializeField] private Color activeLaneColor = new Color(0.910f, 0.604f, 0.235f, 0.95f);
    [SerializeField] private Color inactiveLaneColor = new Color(0.133f, 0.161f, 0.145f, 0.92f);

    [Header("Счёт, комбо, прогресс и статус")]
    [SerializeField] private TMP_Text scoreText;
    [SerializeField] private TMP_Text comboText;
    [SerializeField] private TMP_Text trackTitleText;
    [SerializeField] private TMP_Text feedbackText;
    [SerializeField] private Slider songProgressBar;
    [SerializeField] private TMP_Text songTimeText;
    [SerializeField] private Button pressButton;
    [SerializeField] private Button switchCameraButton;
    [SerializeField] private Button pauseButton;
    [SerializeField] private Button exitToMenuButton;

    private void Awake()
    {
        if (inputManager == null) inputManager = FindAnyObjectByType<SortingInputManager>(FindObjectsInactive.Include);
        if (trashSpawner == null) trashSpawner = FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        if (exitToMenuButton != null)
        {
            exitToMenuButton.onClick.AddListener(ExitToTracks);
        }

        if (pauseButton != null)
        {
            pauseButton.onClick.AddListener(() => uiManager?.TogglePause());
        }

        if (switchCameraButton != null)
        {
            switchCameraButton.onClick.AddListener(OnSwitchCameraClicked);
        }

        if (pressButton != null)
        {
            pressButton.onClick.AddListener(TriggerActiveLanePress);
        }

        if (laneButtons != null)
        {
            for (int i = 0; i < laneButtons.Length; i++)
            {
                if (laneButtons[i] != null)
                {
                    int laneIdx = i;
                    laneButtons[i].onClick.AddListener(() => inputManager?.SetActiveLane(laneIdx, true));
                }
            }
        }

        if (inputManager != null)
        {
            inputManager.OnLaneChanged += HighlightLane;

            if (inputManager.lanes != null)
            {
                foreach (LaneHitZone lane in inputManager.lanes)
                {
                    if (lane != null)
                    {
                        lane.OnHitEvaluated += HandleHitEvaluated;
                    }
                }
            }
        }

        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreUpdated += UpdateScoreDisplay;
        }
    }

    private void OnEnable()
    {
        if (ScoreManager.Instance != null)
        {
            UpdateScoreDisplay(ScoreManager.Instance.GetSnapshot());
        }

        if (feedbackText != null)
        {
            feedbackText.color = UIStyleHelper.TextSecondary;
            feedbackText.text = "[1/2/3] ЛИНИЯ  •  [SPACE] ПРЕСС  •  [C] ВИД  •  [ESC] ПАУЗА";
        }

        if (trackTitleText != null)
        {
            if (Conductor.Instance != null && !string.IsNullOrWhiteSpace(Conductor.Instance.currentTrackTitle))
            {
                string diff = GameSessionController.Instance != null ? $" [{GameSessionController.Instance.CurrentDifficulty}]" : "";
                trackTitleText.text = $"PLAYING: {Conductor.Instance.currentTrackTitle}{diff} ({Conductor.Instance.songBpm:0.#} BPM)";
            }
            else
            {
                trackTitleText.text = "MODE: SHIFT_SORTING";
            }
        }

        if (inputManager != null)
        {
            HighlightLane(inputManager.ActiveLaneIndex);
        }
    }

    private void Update()
    {
        if (Conductor.Instance == null || !Conductor.Instance.isPlaying)
        {
            return;
        }

        if (songProgressBar != null)
        {
            songProgressBar.SetValueWithoutNotify(Conductor.Instance.GetNormalizedSongProgress());
        }

        if (songTimeText != null && Conductor.Instance.musicSource != null && Conductor.Instance.musicSource.clip != null)
        {
            int cur = Mathf.Max(0, Mathf.FloorToInt(Conductor.Instance.songPosition));
            int total = Mathf.Max(0, Mathf.FloorToInt(Conductor.Instance.musicSource.clip.length));
            songTimeText.text = $"{cur / 60:00}:{cur % 60:00} / {total / 60:00}:{total % 60:00}";
        }
    }

    private void OnDestroy()
    {
        if (ScoreManager.Instance != null)
        {
            ScoreManager.Instance.OnScoreUpdated -= UpdateScoreDisplay;
        }

        if (inputManager != null)
        {
            inputManager.OnLaneChanged -= HighlightLane;

            if (inputManager.lanes != null)
            {
                foreach (LaneHitZone lane in inputManager.lanes)
                {
                    if (lane != null)
                    {
                        lane.OnHitEvaluated -= HandleHitEvaluated;
                    }
                }
            }
        }
    }

    private void TriggerActiveLanePress()
    {
        if (inputManager != null)
        {
            inputManager.TriggerPressOnActiveLane();
        }
    }

    private void OnSwitchCameraClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
        if (CameraViewController.Instance != null)
        {
            CameraViewController.Instance.CycleGameplayPreset();
        }
    }

    private void HighlightLane(int activeIndex)
    {
        if (laneIndicators == null) return;

        for (int i = 0; i < laneIndicators.Length; i++)
        {
            if (laneIndicators[i] != null)
            {
                laneIndicators[i].color = (i == activeIndex) ? activeLaneColor : inactiveLaneColor;
            }
        }
    }

    private void HandleHitEvaluated(int laneIndex, HitJudgement judgement, TrashType trashType, float timingError, Vector3 hitPos)
    {
        switch (judgement)
        {
            case HitJudgement.Perfect:
                SetFeedback("ИДЕАЛЬНО", UIStyleHelper.AccentGreen);
                break;
            case HitJudgement.Good:
                SetFeedback("ХОРОШ", UIStyleHelper.AccentCyan);
                break;
            case HitJudgement.Bad:
                SetFeedback("ПЛОХ", UIStyleHelper.AccentAmber);
                break;
            case HitJudgement.Miss:
                SetFeedback("ПРОМАЗАЛ", UIStyleHelper.AccentRed);
                break;
            default:
                SetFeedback("ПУСТО", UIStyleHelper.AccentAmber);
                break;
        }
    }

    private void SetFeedback(string text, Color color)
    {
        if (feedbackText != null)
        {
            feedbackText.color = color;
            feedbackText.text = text;
        }
    }

    private void UpdateScoreDisplay(ScoreSnapshot snapshot)
    {
        if (scoreText != null)
        {
            int hits = snapshot.perfectCount + snapshot.goodCount + snapshot.badCount;
            scoreText.text = $"SCORE: {snapshot.score:000000}   |   ACC: {snapshot.accuracyPercent:F1}%   |   HIT: {hits}   |   MISS: {snapshot.missCount}";
        }

        if (comboText != null)
        {
            comboText.text = $"COMBO: x{snapshot.combo} (x{snapshot.multiplier})";
        }
    }

    private void ExitToTracks()
    {
        if (GameSessionController.Instance != null)
        {
            GameSessionController.Instance.StopGameplaySession();
        }
        else if (trashSpawner != null)
        {
            trashSpawner.StopWave();
        }

        if (uiManager != null)
        {
            uiManager.ShowTracks();
        }
    }
}
