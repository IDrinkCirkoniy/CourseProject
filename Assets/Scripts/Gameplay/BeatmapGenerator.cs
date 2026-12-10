using System;
using System.Collections.Generic;
using UnityEngine;

public static class BeatmapGenerator
{
    [Serializable]
    private class SpawnDataListWrapper
    {
        public List<TrashSpawnData> items = new List<TrashSpawnData>();
    }

    public static BeatmapData GenerateFromAudio(
        AudioClip clip,
        float bpm,
        DifficultySettings settings,
        BpmDetector detector = null,
        string trackId = "")
    {
        if (settings == null)
        {
            settings = DifficultySettings.CreateRuntimeDefault(DifficultyPreset.Normal);
        }

        float safeBpm = bpm > 0f ? bpm : 120f;
        float secPerBeat = 60f / safeBpm;
        float duration = clip != null ? clip.length : 60f;

        List<float> onsets = null;
        float firstBeatOffset = 0f;

        if (clip != null)
        {
            BpmDetector activeDetector = detector;
            GameObject tempDetectorObj = null;

            if (activeDetector == null)
            {
                tempDetectorObj = new GameObject("__TempBpmDetector");
                tempDetectorObj.hideFlags = HideFlags.HideAndDontSave;
                activeDetector = tempDetectorObj.AddComponent<BpmDetector>();
            }

            onsets = activeDetector.DetectOnsetTimes(clip, 1.32f);
            firstBeatOffset = activeDetector.EstimateFirstBeatOffset(clip, safeBpm);

            if (tempDetectorObj != null)
            {
                UnityEngine.Object.DestroyImmediate(tempDetectorObj);
            }
        }

        if (onsets == null || onsets.Count < 8)
        {
            return GenerateFallbackWave(duration, safeBpm, settings, firstBeatOffset, trackId);
        }

        BeatmapData beatmap = new BeatmapData
        {
            trackId = trackId ?? "",
            difficulty = settings.difficultyName,
            bpm = safeBpm,
            firstBeatOffset = firstBeatOffset,
            notes = new List<TrashSpawnData>()
        };

        float quantStep = Mathf.Max(0.25f, settings.quantizeStep);
        float minInterval = Mathf.Max(0.25f, settings.minBeatInterval);
        float lastNoteBeat = -999f;
        int currentLane = UnityEngine.Random.Range(0, 3);
        int sameLaneStreak = 0;

        float maxValidBeat = Mathf.Max(4f, (duration - 2.0f) / secPerBeat);

        for (int i = 0; i < onsets.Count; i++)
        {
            float rawBeat = (onsets[i] - firstBeatOffset) / secPerBeat;
            float quantizedBeat = Mathf.Round(rawBeat / quantStep) * quantStep;

            if (quantizedBeat < 2.5f || quantizedBeat > maxValidBeat)
            {
                continue;
            }

            if (quantizedBeat - lastNoteBeat < minInterval - 0.01f)
            {
                continue;
            }

            currentLane = PickNextLane(currentLane, ref sameLaneStreak, settings.laneSwitchChance);

            beatmap.notes.Add(new TrashSpawnData
            {
                type = (TrashType)currentLane,
                beatToSpawn = quantizedBeat
            });

            lastNoteBeat = quantizedBeat;
        }

        if (beatmap.notes.Count < 8)
        {
            return GenerateFallbackWave(duration, safeBpm, settings, firstBeatOffset, trackId);
        }

        SortAndValidate(beatmap, duration);
        return beatmap;
    }

    public static BeatmapData GenerateFallbackWave(
        float durationSeconds,
        float bpm,
        DifficultySettings settings,
        float firstBeatOffset = 0f,
        string trackId = "")
    {
        if (settings == null)
        {
            settings = DifficultySettings.CreateRuntimeDefault(DifficultyPreset.Normal);
        }

        float safeBpm = bpm > 0f ? bpm : 120f;
        float secPerBeat = 60f / safeBpm;
        float safeDuration = Mathf.Max(15f, durationSeconds);
        float maxBeat = Mathf.Max(6f, (safeDuration - 2.0f) / secPerBeat);

        BeatmapData beatmap = new BeatmapData
        {
            trackId = trackId ?? "",
            difficulty = settings.difficultyName,
            bpm = safeBpm,
            firstBeatOffset = firstBeatOffset,
            notes = new List<TrashSpawnData>()
        };

        float step = Mathf.Max(0.5f, settings.minBeatInterval);
        int currentLane = 0;
        int sameLaneStreak = 0;
        int phraseCounter = 0;

        for (float beat = 4f; beat <= maxBeat; beat += step)
        {
            // Короткая передышка каждые 16 нот для естественного ритма
            phraseCounter++;
            if (phraseCounter % 16 == 0)
            {
                continue;
            }

            currentLane = PickNextLane(currentLane, ref sameLaneStreak, settings.laneSwitchChance);
            beatmap.notes.Add(new TrashSpawnData
            {
                type = (TrashType)currentLane,
                beatToSpawn = beat
            });
        }

        SortAndValidate(beatmap, safeDuration);
        return beatmap;
    }

    public static List<BeatmapData> BuildAllDifficultiesForTrack(
        AudioClip clip,
        float bpm,
        string trackId = "",
        BpmDetector detector = null)
    {
        DifficultyPreset[] presets =
        {
            DifficultyPreset.Easy,
            DifficultyPreset.Normal,
            DifficultyPreset.Hard
        };

        List<BeatmapData> result = new List<BeatmapData>(presets.Length);
        foreach (DifficultyPreset preset in presets)
        {
            DifficultySettings runtimeSettings = DifficultySettings.CreateRuntimeDefault(preset);
            BeatmapData data = GenerateFromAudio(clip, bpm, runtimeSettings, detector, trackId);
            UnityEngine.Object.DestroyImmediate(runtimeSettings);
            result.Add(data);
        }

        return result;
    }

    public static void SortAndValidate(BeatmapData beatmap, float durationSeconds = 0f)
    {
        if (beatmap == null || beatmap.notes == null)
        {
            return;
        }

        beatmap.notes.Sort((a, b) => a.beatToSpawn.CompareTo(b.beatToSpawn));

        float secPerBeat = beatmap.bpm > 0f ? 60f / beatmap.bpm : 0.5f;
        float maxBeat = durationSeconds > 0f ? (durationSeconds - 1.5f) / secPerBeat : float.MaxValue;

        List<TrashSpawnData> cleaned = new List<TrashSpawnData>(beatmap.notes.Count);
        float prevBeat = -999f;

        for (int i = 0; i < beatmap.notes.Count; i++)
        {
            TrashSpawnData n = beatmap.notes[i];
            if (n.beatToSpawn < 2.0f || n.beatToSpawn > maxBeat)
            {
                continue;
            }

            if (Mathf.Abs(n.beatToSpawn - prevBeat) < 0.1f)
            {
                continue;
            }

            cleaned.Add(n);
            prevBeat = n.beatToSpawn;
        }

        beatmap.notes = cleaned;
    }

    public static string SerializeToJson(BeatmapData beatmap)
    {
        if (beatmap == null || beatmap.notes == null)
        {
            return "[]";
        }

        SpawnDataListWrapper wrapper = new SpawnDataListWrapper
        {
            items = beatmap.notes
        };
        return JsonUtility.ToJson(wrapper);
    }

    public static List<TrashSpawnData> DeserializeFromJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<TrashSpawnData>();
        }

        string trimmed = json.Trim();
        if (trimmed == "[]")
        {
            return new List<TrashSpawnData>();
        }

        if (trimmed.StartsWith("["))
        {
            trimmed = $"{{\"items\":{trimmed}}}";
        }

        try
        {
            SpawnDataListWrapper wrapper = JsonUtility.FromJson<SpawnDataListWrapper>(trimmed);
            return wrapper != null && wrapper.items != null
                ? wrapper.items
                : new List<TrashSpawnData>();
        }
        catch
        {
            return new List<TrashSpawnData>();
        }
    }

    private static int PickNextLane(int currentLane, ref int sameLaneStreak, float switchChance)
    {
        bool mustSwitch = sameLaneStreak >= 3;
        bool wantSwitch = mustSwitch || UnityEngine.Random.value < switchChance;

        if (!wantSwitch)
        {
            sameLaneStreak++;
            return currentLane;
        }

        int next = (currentLane + UnityEngine.Random.Range(1, 3)) % 3;
        sameLaneStreak = 1;
        return next;
    }
}
