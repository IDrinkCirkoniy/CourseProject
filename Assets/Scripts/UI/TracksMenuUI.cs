using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;

public class TracksMenuUI : MonoBehaviour
{
    [Header("Зависимости")]
    [SerializeField] private TrackApiClient apiClient;
    [SerializeField] private TrashSpawner trashSpawner;
    [SerializeField] private UIManager uiManager;
    [SerializeField] private BpmDetector bpmDetector;

    [Header("Список треков и фильтры")]
    [SerializeField] private Transform tracksListContainer;
    [SerializeField] private TrackItemUI trackItemPrefab;
    [SerializeField] private TMP_InputField searchInput;
    [SerializeField] private TMP_Dropdown difficultyDropdown; // 0: Easy, 1: Normal, 2: Hard
    [SerializeField] private Button refreshButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button logoutButton;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private TMP_Text roleBadgeText;
    [SerializeField] private TMP_Text leaderboardText;

    [Header("Демо-трек без сервера")]
    [SerializeField] private Button demoPlayButton;
    [SerializeField] private AudioClip demoClip;
    [SerializeField] private float demoBpm = 103.4f;
    [SerializeField] private string demoTitle = "Type London (Демо)";

    [Header("Блок добавления трека (Creator / Admin)")]
    [SerializeField] private GameObject uploadSectionRoot;
    [SerializeField] private TMP_InputField titleInput;
    [SerializeField] private TMP_InputField artistInput;
    [SerializeField] private TMP_InputField bpmInput;
    [SerializeField] private TMP_InputField filePathInput;
    [SerializeField] private Button autoBpmButton;
    [SerializeField] private Button uploadButton;

    private readonly List<TrackDto> allTracks = new List<TrackDto>();
    private readonly List<TrackItemUI> spawnedItems = new List<TrackItemUI>();

    private TrackDto selectedTrack;
    private bool isBusy;

    // Параметры последней запущенной сессии для кнопки "Повторить / Перезапустить"
    private AudioClip lastClip;
    private float lastBpm = 120f;
    private string lastTitle = "";
    private string lastTrackId = "";
    private BeatmapData lastBeatmap;
    private DifficultySettings lastDifficulty;

    private void Awake()
    {
        if (apiClient == null) apiClient = FindAnyObjectByType<TrackApiClient>(FindObjectsInactive.Include);
        if (trashSpawner == null) trashSpawner = FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (bpmDetector == null) bpmDetector = FindAnyObjectByType<BpmDetector>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        if (refreshButton != null) refreshButton.onClick.AddListener(LoadTracks);
        if (settingsButton != null) settingsButton.onClick.AddListener(() => uiManager?.ShowSettings());
        if (logoutButton != null) logoutButton.onClick.AddListener(OnLogoutClicked);
        if (uploadButton != null) uploadButton.onClick.AddListener(OnUploadClicked);
        if (autoBpmButton != null) autoBpmButton.onClick.AddListener(OnAutoDetectBpmClicked);

        if (searchInput != null)
        {
            searchInput.onValueChanged.AddListener(_ => RebuildFilteredList());
        }

        if (difficultyDropdown != null)
        {
            EnsureDifficultyOptions();
            difficultyDropdown.onValueChanged.AddListener(_ =>
            {
                if (selectedTrack != null) LoadLeaderboardForTrack(selectedTrack);
            });
        }

        if (demoPlayButton != null)
        {
            demoPlayButton.onClick.AddListener(PlayDemoTrack);
            demoPlayButton.gameObject.SetActive(demoClip != null);
        }
    }

    private void OnEnable()
    {
        isBusy = false;
        UpdateRoleUI();
        LoadTracks();
    }

    private void EnsureDifficultyOptions()
    {
        if (difficultyDropdown == null) return;
        if (difficultyDropdown.options == null || difficultyDropdown.options.Count < 3)
        {
            difficultyDropdown.ClearOptions();
            difficultyDropdown.AddOptions(new List<string> { "Easy", "Normal", "Hard" });
            difficultyDropdown.SetValueWithoutNotify(1);
        }
    }

    private DifficultyPreset GetSelectedDifficultyPreset()
    {
        if (difficultyDropdown == null) return DifficultyPreset.Normal;
        return difficultyDropdown.value switch
        {
            0 => DifficultyPreset.Easy,
            2 => DifficultyPreset.Hard,
            _ => DifficultyPreset.Normal
        };
    }

    private void UpdateRoleUI()
    {
        if (apiClient == null) return;

        if (uploadSectionRoot != null)
        {
            uploadSectionRoot.SetActive(apiClient.CanCreateTrack);
        }

        if (roleBadgeText != null)
        {
            string modeSuffix = apiClient.IsUsingLocalSqlite ? " [SQLite]" : "";
            string roleLabel = apiClient.CurrentRole switch
            {
                "Admin" => $"Администратор: {apiClient.CurrentUsername}{modeSuffix}",
                "Creator" => $"Создатель: {apiClient.CurrentUsername}{modeSuffix}",
                _ => apiClient.IsUsingLocalSqlite ? "Гость [SQLite]" : "Гость (оффлайн / игра)"
            };
            roleBadgeText.text = roleLabel;
        }
    }

    public void LoadTracks()
    {
        if (apiClient == null || isBusy) return;

        SetStatus("Загрузка списка треков...", UIStyleHelper.TextSecondary);
        isBusy = true;
        SetInteractable(false);

        StartCoroutine(apiClient.GetTracks(
            tracks =>
            {
                isBusy = false;
                SetInteractable(true);
                UpdateRoleUI();

                allTracks.Clear();
                if (tracks != null) allTracks.AddRange(tracks);

                string sourcePrefix = apiClient.IsUsingLocalSqlite ? "Локальная БД SQLite — " : "";
                SetStatus(
                    allTracks.Count == 0
                        ? $"{sourcePrefix}треков пока нет. Загрузите трек или запустите Демо."
                        : $"{sourcePrefix}доступно треков: {allTracks.Count}",
                    apiClient.IsUsingLocalSqlite ? UIStyleHelper.AccentCyan : UIStyleHelper.TextPrimary
                );

                RebuildFilteredList();
            },
            err =>
            {
                isBusy = false;
                SetInteractable(true);

                TrackDto[] cached = OfflineCacheService.LoadTracksCatalogCache();
                allTracks.Clear();
                if (cached != null) allTracks.AddRange(cached);

                SetStatus(
                    allTracks.Count > 0
                        ? $"Сервер недоступен ({err}). Показан локальный кэш ({allTracks.Count}) и Демо."
                        : $"Сервер недоступен ({err}). Можно запустить локальный демо-трек.",
                    UIStyleHelper.AccentAmber
                );

                RebuildFilteredList();
            }
        ));
    }

    private void RebuildFilteredList()
    {
        if (tracksListContainer != null)
        {
            foreach (Transform child in tracksListContainer)
            {
                Destroy(child.gameObject);
            }
        }
        spawnedItems.Clear();

        if (tracksListContainer == null || trackItemPrefab == null) return;

        string query = searchInput != null ? searchInput.text.Trim().ToLowerInvariant() : "";

        foreach (TrackDto t in allTracks)
        {
            if (!string.IsNullOrEmpty(query))
            {
                bool matchTitle = !string.IsNullOrEmpty(t.title) && t.title.ToLowerInvariant().Contains(query);
                bool matchArtist = !string.IsNullOrEmpty(t.artist) && t.artist.ToLowerInvariant().Contains(query);
                if (!matchTitle && !matchArtist) continue;
            }

            TrackItemUI item = Instantiate(trackItemPrefab, tracksListContainer);
            bool canEdit = apiClient != null && apiClient.CanEditTrack(t);
            item.Bind(t, canEdit, SelectTrack, PlaySelectedTrack, DeleteTrack);
            spawnedItems.Add(item);
        }

        if (allTracks.Count > 0 && selectedTrack == null)
        {
            SelectTrack(allTracks[0]);
        }
    }

    private void SelectTrack(TrackDto track)
    {
        selectedTrack = track;
        for (int i = 0; i < spawnedItems.Count; i++)
        {
            if (spawnedItems[i] != null)
            {
                spawnedItems[i].SetSelectedVisual(spawnedItems[i].BoundTrack == track);
            }
        }

        LoadLeaderboardForTrack(track);
    }

    private void LoadLeaderboardForTrack(TrackDto track)
    {
        if (leaderboardText == null || apiClient == null || track == null) return;

        DifficultyPreset preset = GetSelectedDifficultyPreset();
        leaderboardText.text = $"Лидерборд [{preset}]: загрузка...";

        StartCoroutine(apiClient.GetLeaderboard(
            track.id,
            preset.ToString(),
            5,
            resp =>
            {
                if (resp == null || resp.items == null || resp.items.Length == 0)
                {
                    leaderboardText.text = $"Лидерборд [{preset}]: рекордов пока нет";
                    return;
                }

                StringBuilder sb = new StringBuilder();
                sb.AppendLine($"ТОП [{preset}] — {track.title}:");
                for (int i = 0; i < resp.items.Length; i++)
                {
                    LeaderboardEntryDto e = resp.items[i];
                    sb.AppendLine($"{i + 1}. {e.username}  {e.score}  ({e.accuracy:F1}%, x{e.maxCombo})");
                }

                if (resp.personalBest != null)
                {
                    sb.Append($"Ваш рекорд: {resp.personalBest.score} ({resp.personalBest.accuracy:F1}%)");
                }

                leaderboardText.text = sb.ToString();
            },
            _ =>
            {
                leaderboardText.text = "Лидерборд недоступен в оффлайне";
            }
        ));
    }

    private void PlaySelectedTrack(TrackDto track)
    {
        if (apiClient == null || track == null || isBusy) return;

        SelectTrack(track);
        isBusy = true;
        SetInteractable(false);
        SetStatus($"Подготовка «{track.title}»...", UIStyleHelper.AccentCyan);

        AudioType audioType = DetectAudioType(track.audioUrl);

        StartCoroutine(apiClient.DownloadAudioClip(
            track,
            track.audioUrl,
            audioType,
            clip => StartCoroutine(LoadBeatmapAndLaunch(track, clip)),
            err =>
            {
                if (demoClip != null &&
                    !string.IsNullOrEmpty(track.audioUrl) &&
                    track.audioUrl.IndexOf("TypeLondon", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    StartCoroutine(LoadBeatmapAndLaunch(track, demoClip));
                    return;
                }

                isBusy = false;
                SetInteractable(true);
                SetStatus($"Не удалось загрузить аудио: {err}", UIStyleHelper.AccentRed);
            }
        ));
    }

    private IEnumerator LoadBeatmapAndLaunch(TrackDto track, AudioClip clip)
    {
        DifficultyPreset preset = GetSelectedDifficultyPreset();
        DifficultySettings diffSettings = DifficultySettings.CreateRuntimeDefault(preset);
        BeatmapData chosenBeatmap = null;

        bool beatmapsDone = false;
        yield return apiClient.GetBeatmaps(
            track.id,
            maps =>
            {
                if (maps != null)
                {
                    foreach (BeatmapDto dto in maps)
                    {
                        if (string.Equals(dto.difficulty, preset.ToString(), StringComparison.OrdinalIgnoreCase))
                        {
                            List<TrashSpawnData> notes = BeatmapGenerator.DeserializeFromJson(dto.spawnDataJson);
                            if (notes.Count > 0)
                            {
                                chosenBeatmap = new BeatmapData
                                {
                                    id = dto.id,
                                    trackId = dto.trackId,
                                    difficulty = dto.difficulty,
                                    bpm = track.bpm,
                                    notes = notes
                                };
                            }
                            break;
                        }
                    }
                }
                beatmapsDone = true;
            },
            _ => { beatmapsDone = true; }
        );

        while (!beatmapsDone) yield return null;

        if (chosenBeatmap == null)
        {
            chosenBeatmap = BeatmapGenerator.GenerateFromAudio(clip, track.bpm, diffSettings, bpmDetector, track.id);
        }

        isBusy = false;
        SetInteractable(true);
        LaunchGameplay(clip, track.bpm, track.title, track.id, chosenBeatmap, diffSettings);
    }

    private void PlayDemoTrack()
    {
        if (demoClip == null)
        {
            SetStatus("Демо-трек не назначен в инспекторе.", UIStyleHelper.AccentRed);
            return;
        }

        DifficultyPreset preset = GetSelectedDifficultyPreset();
        DifficultySettings diffSettings = DifficultySettings.CreateRuntimeDefault(preset);
        BeatmapData demoBeatmap = BeatmapGenerator.GenerateFromAudio(demoClip, demoBpm, diffSettings, bpmDetector, "");

        LaunchGameplay(demoClip, demoBpm, demoTitle, "", demoBeatmap, diffSettings);
    }

    public void RestartLastSession()
    {
        if (lastClip == null)
        {
            uiManager?.ShowTracks();
            return;
        }

        LaunchGameplay(lastClip, lastBpm, lastTitle, lastTrackId, lastBeatmap, lastDifficulty);
    }

    private void LaunchGameplay(
        AudioClip clip,
        float bpm,
        string trackTitle,
        string trackId,
        BeatmapData beatmap,
        DifficultySettings diffSettings)
    {
        lastClip = clip;
        lastBpm = bpm;
        lastTitle = trackTitle;
        lastTrackId = trackId;
        lastBeatmap = beatmap;
        lastDifficulty = diffSettings;

        if (uiManager != null)
        {
            uiManager.ShowGameplay();
        }

        if (GameSessionController.Instance != null)
        {
            GameSessionController.Instance.StartGameplaySession(clip, bpm, trackTitle, trackId, beatmap, diffSettings);
        }
        else
        {
            if (Conductor.Instance != null) Conductor.Instance.StartSong(clip, bpm, trackTitle);
            if (trashSpawner != null) trashSpawner.ResetAndStartWave();
        }
    }

    private void OnAutoDetectBpmClicked()
    {
        string path = filePathInput != null ? filePathInput.text.Trim().Trim('"') : "";
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            SetStatus("Укажите корректный путь к локальному аудиофайлу для анализа BPM.", UIStyleHelper.AccentRed);
            return;
        }

        StartCoroutine(DetectLocalFileBpmRoutine(path));
    }

    private IEnumerator DetectLocalFileBpmRoutine(string path)
    {
        SetStatus("Анализ BPM аудиофайла...", UIStyleHelper.AccentCyan);
        string uri = new Uri(path).AbsoluteUri;
        using UnityWebRequest req = UnityWebRequestMultimedia.GetAudioClip(uri, DetectAudioType(path));
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            SetStatus($"Не удалось прочитать аудио: {req.error}", UIStyleHelper.AccentRed);
            yield break;
        }

        AudioClip clip = DownloadHandlerAudioClip.GetContent(req);
        if (clip == null)
        {
            SetStatus("Не удалось декодировать аудиоклип.", UIStyleHelper.AccentRed);
            yield break;
        }

        float detectedBpm = bpmDetector != null ? bpmDetector.CalculateBPM(clip) : 120f;
        if (bpmInput != null)
        {
            bpmInput.text = detectedBpm.ToString("0.#", CultureInfo.InvariantCulture);
        }

        SetStatus($"Определён темп: {detectedBpm:0.#} BPM (длительность {clip.length:0} сек)", UIStyleHelper.AccentGreen);
        Destroy(clip);
    }

    private void OnUploadClicked()
    {
        if (apiClient == null || isBusy) return;

        string title = titleInput != null ? titleInput.text.Trim() : "";
        string artist = artistInput != null ? artistInput.text.Trim() : "";
        string path = filePathInput != null ? filePathInput.text.Trim().Trim('"') : "";
        string rawBpm = bpmInput != null ? bpmInput.text.Trim().Replace(',', '.') : "120";

        if (!float.TryParse(rawBpm, NumberStyles.Float, CultureInfo.InvariantCulture, out float bpm) || bpm <= 0f)
        {
            bpm = 120f;
        }

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(path))
        {
            SetStatus("Заполните название трека и путь к аудиофайлу.", UIStyleHelper.AccentRed);
            return;
        }

        StartCoroutine(UploadAndGenerateBeatmapsRoutine(path, title, string.IsNullOrWhiteSpace(artist) ? "Unknown" : artist, bpm));
    }

    private IEnumerator UploadAndGenerateBeatmapsRoutine(string path, string title, string artist, float bpm)
    {
        isBusy = true;
        SetInteractable(false);
        SetStatus("Анализ и отправка трека на сервер...", UIStyleHelper.AccentCyan);

        AudioClip localClip = null;
        if (File.Exists(path))
        {
            using UnityWebRequest localReq = UnityWebRequestMultimedia.GetAudioClip(new Uri(path).AbsoluteUri, DetectAudioType(path));
            yield return localReq.SendWebRequest();
            if (localReq.result == UnityWebRequest.Result.Success)
            {
                localClip = DownloadHandlerAudioClip.GetContent(localReq);
            }
        }

        float durationSec = localClip != null ? localClip.length : 0f;
        TrackDto createdTrack = null;
        string uploadError = null;
        bool uploadDone = false;

        yield return apiClient.UploadTrack(
            path,
            title,
            artist,
            bpm,
            durationSec,
            created => { createdTrack = created; uploadDone = true; },
            err => { uploadError = err; uploadDone = true; }
        );

        while (!uploadDone) yield return null;

        if (!string.IsNullOrEmpty(uploadError) || createdTrack == null)
        {
            if (localClip != null) Destroy(localClip);
            isBusy = false;
            SetInteractable(true);
            SetStatus($"Ошибка загрузки трека: {uploadError}", UIStyleHelper.AccentRed);
            yield break;
        }

        if (localClip != null)
        {
            SetStatus("Автогенерация карт ритма (Easy/Normal/Hard)...", UIStyleHelper.AccentCyan);
            List<BeatmapData> generatedMaps = BeatmapGenerator.BuildAllDifficultiesForTrack(localClip, bpm, createdTrack.id, bpmDetector);
            foreach (BeatmapData map in generatedMaps)
            {
                string json = BeatmapGenerator.SerializeToJson(map);
                yield return apiClient.CreateBeatmap(createdTrack.id, map.difficulty, json, null, null);
            }
            Destroy(localClip);
        }

        isBusy = false;
        SetInteractable(true);
        SetStatus($"Трек «{createdTrack.title}» и карты ритма загружены!", UIStyleHelper.AccentGreen);

        if (titleInput != null) titleInput.text = "";
        if (artistInput != null) artistInput.text = "";
        if (filePathInput != null) filePathInput.text = "";

        LoadTracks();
    }

    private void DeleteTrack(TrackDto track)
    {
        if (apiClient == null || track == null || isBusy) return;

        isBusy = true;
        SetInteractable(false);
        SetStatus($"Удаление «{track.title}»...", UIStyleHelper.AccentAmber);

        StartCoroutine(apiClient.DeleteTrack(
            track.id,
            () =>
            {
                isBusy = false;
                SetInteractable(true);
                if (selectedTrack == track) selectedTrack = null;
                LoadTracks();
            },
            err =>
            {
                isBusy = false;
                SetInteractable(true);
                SetStatus($"Не удалось удалить трек: {err}", UIStyleHelper.AccentRed);
            }
        ));
    }

    private void OnLogoutClicked()
    {
        if (apiClient != null)
        {
            apiClient.ClearSessionToGuest(true);
        }
        uiManager?.ShowLogin();
    }

    private void SetInteractable(bool state)
    {
        if (refreshButton != null) refreshButton.interactable = state;
        if (uploadButton != null) uploadButton.interactable = state;
        if (autoBpmButton != null) autoBpmButton.interactable = state;
        if (demoPlayButton != null) demoPlayButton.interactable = state;
    }

    private void SetStatus(string text, Color color)
    {
        if (statusText != null)
        {
            statusText.color = color;
            statusText.text = text;
        }
    }

    private static AudioType DetectAudioType(string audioUrl)
    {
        if (string.IsNullOrWhiteSpace(audioUrl)) return AudioType.MPEG;
        string lower = audioUrl.ToLowerInvariant();
        if (lower.EndsWith(".wav")) return AudioType.WAV;
        if (lower.EndsWith(".ogg")) return AudioType.OGGVORBIS;
        return AudioType.MPEG;
    }
}
