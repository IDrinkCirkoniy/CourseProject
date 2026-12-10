using System;
using UnityEngine;

public class Conductor : MonoBehaviour
{
    public static Conductor Instance;

    public float songBpm = 120f;
    public float secPerBeat = 0.5f;
    public float songPosition;
    public float songPositionInBeats;
    public float dspSongTime;
    public float audioOffsetSeconds;

    public AudioSource musicSource;
    public bool isPlaying { get; private set; }
    public bool isPaused { get; private set; }
    public string currentTrackTitle { get; private set; }

    public event Action OnSongStarted;
    public event Action OnSongPaused;
    public event Action OnSongResumed;
    public event Action OnSongEnded;
    public event Action<int> OnBeat;
    public event Action<int> OnSubBeat;

    private double scheduledStartDspTime;
    private double dspPauseStartTime;
    private double songStartOffsetSeconds;
    private int lastBeatIndex = -1;
    private int lastSubBeatIndex = -1;
    private bool hasStartedAudioPlayback;

    private void Awake()
    {
        if (!enabled)
        {
            return;
        }

        if (musicSource == null)
        {
            musicSource = GetComponent<AudioSource>();
        }

        if (Instance == null || (Instance.musicSource == null && musicSource != null))
        {
            Instance = this;
        }
        else if (Instance != this && musicSource == null)
        {
            Destroy(this);
        }
    }

    public void StartSong(AudioClip clip, float bpm, string trackTitle = "", float startOffsetSeconds = 0f)
    {
        if (musicSource == null)
        {
            musicSource = GetComponent<AudioSource>();
        }

        if (musicSource == null || clip == null)
        {
            Debug.LogWarning("Conductor.StartSong: musicSource или clip не назначен!");
            return;
        }

        if (clip.loadState != AudioDataLoadState.Loaded)
        {
            clip.LoadAudioData();
        }

        musicSource.Stop();

        songBpm = bpm > 0f ? bpm : 120f;
        secPerBeat = 60f / songBpm;
        currentTrackTitle = string.IsNullOrWhiteSpace(trackTitle) ? clip.name : trackTitle;
        songStartOffsetSeconds = Mathf.Max(0f, startOffsetSeconds);

        musicSource.clip = clip;
        musicSource.loop = false;
        if (songStartOffsetSeconds > 0.01)
        {
            musicSource.time = (float)songStartOffsetSeconds;
        }

        const double scheduleLeadSeconds = 0.08;
        scheduledStartDspTime = AudioSettings.dspTime + scheduleLeadSeconds;
        dspSongTime = (float)scheduledStartDspTime;
        dspPauseStartTime = 0;

        songPosition = (float)(-scheduleLeadSeconds - audioOffsetSeconds + songStartOffsetSeconds);
        songPositionInBeats = songPosition / secPerBeat;
        lastBeatIndex = Mathf.FloorToInt(songPositionInBeats);
        lastSubBeatIndex = Mathf.FloorToInt(songPositionInBeats * 2f);

        musicSource.PlayScheduled(scheduledStartDspTime);
        hasStartedAudioPlayback = false;
        isPlaying = true;
        isPaused = false;

        OnSongStarted?.Invoke();
    }

    public void PauseSong()
    {
        if (!isPlaying || isPaused || musicSource == null)
        {
            return;
        }

        dspPauseStartTime = AudioSettings.dspTime;
        musicSource.Pause();
        isPaused = true;
        OnSongPaused?.Invoke();
    }

    public void ResumeSong()
    {
        if (!isPlaying || !isPaused || musicSource == null)
        {
            return;
        }

        double pauseDuration = AudioSettings.dspTime - dspPauseStartTime;
        scheduledStartDspTime += pauseDuration;
        dspSongTime = (float)scheduledStartDspTime;

        musicSource.UnPause();
        isPaused = false;
        OnSongResumed?.Invoke();
    }

    public void StopSong()
    {
        isPlaying = false;
        isPaused = false;
        hasStartedAudioPlayback = false;
        lastBeatIndex = -1;
        lastSubBeatIndex = -1;

        if (musicSource != null)
        {
            musicSource.Stop();
        }
    }

    public void SetAudioOffset(float offsetSeconds)
    {
        audioOffsetSeconds = offsetSeconds;
    }

    public float GetNormalizedSongProgress()
    {
        if (musicSource == null || musicSource.clip == null || musicSource.clip.length <= 0f)
        {
            return 0f;
        }

        return Mathf.Clamp01(songPosition / musicSource.clip.length);
    }

    public float GetBeatFraction()
    {
        if (secPerBeat <= 0f)
        {
            return 0f;
        }

        return Mathf.Repeat(songPositionInBeats, 1f);
    }

    private void Update()
    {
        if (!isPlaying || isPaused || musicSource == null)
        {
            return;
        }

        double currentDsp = AudioSettings.dspTime;
        songPosition = (float)(currentDsp - scheduledStartDspTime + songStartOffsetSeconds - audioOffsetSeconds);
        songPositionInBeats = songPosition / secPerBeat;

        if (musicSource.isPlaying)
        {
            hasStartedAudioPlayback = true;
        }

        // Проверяем завершение: либо AudioSource закончил играть, либо songPosition прошёл длину клипа
        bool clipFinishedByTime = musicSource.clip != null && songPosition >= musicSource.clip.length + 0.05f;
        if ((hasStartedAudioPlayback && !musicSource.isPlaying) || clipFinishedByTime)
        {
            isPlaying = false;
            isPaused = false;
            hasStartedAudioPlayback = false;
            if (musicSource.isPlaying)
            {
                musicSource.Stop();
            }
            OnSongEnded?.Invoke();
            return;
        }

        int currentBeatIndex = Mathf.FloorToInt(songPositionInBeats);
        if (currentBeatIndex > lastBeatIndex && currentBeatIndex >= 0)
        {
            lastBeatIndex = currentBeatIndex;
            OnBeat?.Invoke(currentBeatIndex);
        }

        int currentSubBeatIndex = Mathf.FloorToInt(songPositionInBeats * 2f);
        if (currentSubBeatIndex > lastSubBeatIndex && currentSubBeatIndex >= 0)
        {
            lastSubBeatIndex = currentSubBeatIndex;
            OnSubBeat?.Invoke(currentSubBeatIndex);
        }
    }
}
