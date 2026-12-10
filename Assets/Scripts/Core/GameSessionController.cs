using UnityEngine;

public class GameSessionController : MonoBehaviour
{
    public static GameSessionController Instance { get; private set; }

    [Header("Основные ссылки (резолвятся автоматически)")]
    [SerializeField] private Conductor conductor;
    [SerializeField] private SortingInputManager inputManager;
    [SerializeField] private TrashSpawner trashSpawner;
    [SerializeField] private ScoreManager scoreManager;
    [SerializeField] private CatCharacterController catController;
    [SerializeField] private CameraViewController cameraController;
    [SerializeField] private ConveyorBeltVisualController[] conveyors;

    private string currentTrackId = "";
    private string currentBeatmapId = "";
    private string currentDifficulty = "Normal";
    private int currentComboTier = 0;

    public string CurrentTrackId => currentTrackId;
    public string CurrentBeatmapId => currentBeatmapId;
    public string CurrentDifficulty => currentDifficulty;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        ResolveReferences();
    }

    private void ResolveReferences()
    {
        if (conductor == null) conductor = FindAnyObjectByType<Conductor>(FindObjectsInactive.Include);
        if (inputManager == null) inputManager = FindAnyObjectByType<SortingInputManager>(FindObjectsInactive.Include);
        if (trashSpawner == null) trashSpawner = FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);

        if (scoreManager == null)
        {
            scoreManager = FindAnyObjectByType<ScoreManager>(FindObjectsInactive.Include);
            if (scoreManager == null)
            {
                scoreManager = gameObject.AddComponent<ScoreManager>();
            }
        }

        if (catController == null) catController = FindAnyObjectByType<CatCharacterController>(FindObjectsInactive.Include);
        if (cameraController == null) cameraController = FindAnyObjectByType<CameraViewController>(FindObjectsInactive.Include);

        if (conveyors == null || conveyors.Length == 0)
        {
            conveyors = FindObjectsByType<ConveyorBeltVisualController>(FindObjectsInactive.Include);
        }
    }

    private void OnEnable()
    {
        ResolveReferences();

        if (catController != null)
        {
            catController.BindEvents(conductor, inputManager, scoreManager);
        }

        if (inputManager != null)
        {
            inputManager.OnLaneChanged += HandleLaneChanged;
            inputManager.OnCameraSwitchRequested += HandleCameraSwitchRequested;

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

        if (scoreManager != null)
        {
            scoreManager.OnScoreUpdated += HandleScoreUpdated;
        }

        if (conductor != null)
        {
            conductor.OnSongEnded += HandleSongEnded;
        }

        TrashController.OnTrashMissed += HandleTrashMissed;
    }

    private void OnDisable()
    {
        if (catController != null)
        {
            catController.UnbindEvents(conductor, inputManager, scoreManager);
        }

        if (inputManager != null)
        {
            inputManager.OnLaneChanged -= HandleLaneChanged;
            inputManager.OnCameraSwitchRequested -= HandleCameraSwitchRequested;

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

        if (scoreManager != null)
        {
            scoreManager.OnScoreUpdated -= HandleScoreUpdated;
        }

        if (conductor != null)
        {
            conductor.OnSongEnded -= HandleSongEnded;
        }

        TrashController.OnTrashMissed -= HandleTrashMissed;
    }

    public void StartGameplaySession(
        AudioClip clip,
        float bpm,
        string trackTitle,
        string trackId,
        BeatmapData beatmap,
        DifficultySettings difficulty)
    {
        ResolveReferences();

        currentTrackId = trackId ?? "";
        currentBeatmapId = beatmap != null ? beatmap.id : "";
        currentDifficulty = difficulty != null ? difficulty.difficultyName : "Normal";
        currentComboTier = 0;

        if (inputManager != null && inputManager.lanes != null)
        {
            foreach (LaneHitZone lane in inputManager.lanes)
            {
                if (lane != null)
                {
                    lane.ClearZone();
                    lane.SetDifficultySettings(difficulty);
                }
            }
        }

        if (trashSpawner != null)
        {
            if (beatmap != null && beatmap.notes != null && beatmap.notes.Count > 0)
            {
                trashSpawner.LoadBeatmap(beatmap, difficulty);
            }
            else
            {
                BeatmapData autoBeatmap = BeatmapGenerator.GenerateFromAudio(clip, bpm, difficulty, null, trackId);
                trashSpawner.LoadBeatmap(autoBeatmap, difficulty);
            }
        }

        if (conveyors != null && trashSpawner != null)
        {
            for (int i = 0; i < conveyors.Length; i++)
            {
                if (conveyors[i] != null)
                {
                    conveyors[i].SetBeatsToTarget(trashSpawner.beatsToTarget);
                    conveyors[i].SetRunning(true);
                }
            }
        }

        if (scoreManager != null)
        {
            int totalNotes = trashSpawner != null ? trashSpawner.GetTotalNotesCount() : 0;
            float scoreMult = difficulty != null ? difficulty.scoreMultiplier : 1f;
            scoreManager.ResetSession(totalNotes, scoreMult);
        }

        if (conductor != null)
        {
            float firstBeatOffset = beatmap != null ? beatmap.firstBeatOffset : 0f;
            conductor.StartSong(clip, bpm, trackTitle, firstBeatOffset);
        }

        if (trashSpawner != null)
        {
            trashSpawner.ResetAndStartWave();
        }

        if (inputManager != null)
        {
            inputManager.SetGameplayInputEnabled(true);
            HandleLaneChanged(inputManager.ActiveLaneIndex);
        }
    }

    public void StopGameplaySession()
    {
        if (conductor != null)
        {
            conductor.StopSong();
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

    private void Update()
    {
        if (conductor == null || !conductor.isPlaying || conductor.isPaused)
        {
            return;
        }

        float beatFraction = conductor.GetBeatFraction();

        if (VfxManager.Instance != null)
        {
            VfxManager.Instance.PulseAmbientLights(beatFraction, currentComboTier);
        }

        if (cameraController != null)
        {
            cameraController.ApplyBeatFovPulse(beatFraction, currentComboTier);
        }

        if (conveyors != null)
        {
            for (int i = 0; i < conveyors.Length; i++)
            {
                if (conveyors[i] != null)
                {
                    conveyors[i].PulseBeatMarkers(beatFraction);
                }
            }
        }
    }

    private void HandleLaneChanged(int laneIndex)
    {
        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.PlayLaneSwitch(laneIndex);
        }

        if (inputManager != null && inputManager.lanes != null)
        {
            for (int i = 0; i < inputManager.lanes.Length; i++)
            {
                if (inputManager.lanes[i] != null)
                {
                    inputManager.lanes[i].SetActiveVisual(i == laneIndex);
                }
            }
        }

        if (conveyors != null)
        {
            for (int i = 0; i < conveyors.Length; i++)
            {
                if (conveyors[i] != null)
                {
                    conveyors[i].HighlightActiveLane(i == laneIndex);
                }
            }
        }
    }

    private void HandleCameraSwitchRequested()
    {
        if (cameraController != null)
        {
            cameraController.CycleGameplayPreset();
        }
    }

    private void HandleHitEvaluated(int laneIndex, HitJudgement judgement, TrashType trashType, float timingError, Vector3 hitPos)
    {
        if (scoreManager != null)
        {
            scoreManager.RegisterJudgement(judgement);
        }

        if (catController != null)
        {
            catController.OnHitJudged(judgement);
        }
    }

    private void HandleTrashMissed(TrashController trash)
    {
        if (scoreManager != null)
        {
            scoreManager.RegisterJudgement(HitJudgement.Miss);
        }

        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.PlayMiss();
        }

        if (VfxManager.Instance != null && trash != null)
        {
            VfxManager.Instance.SpawnMissEffect(trash.transform.position);
        }

        if (catController != null)
        {
            catController.OnHitJudged(HitJudgement.Miss);
        }
    }

    private void HandleScoreUpdated(ScoreSnapshot snapshot)
    {
        currentComboTier = snapshot.combo >= 25 ? 2 : (snapshot.combo >= 10 ? 1 : 0);
    }

    private void HandleSongEnded()
    {
        if (trashSpawner != null)
        {
            trashSpawner.StopWave();
        }

        if (inputManager != null)
        {
            inputManager.SetGameplayInputEnabled(false);
        }

        if (scoreManager != null && catController != null)
        {
            catController.OnSongFinished(scoreManager.GetRank());
        }
    }
}
