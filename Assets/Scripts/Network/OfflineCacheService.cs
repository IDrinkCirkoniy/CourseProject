using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public class PendingResultQueue
{
    public List<GameResultPayload> items = new List<GameResultPayload>();
}

[Serializable]
public class TrackCatalogCacheWrapper
{
    public TrackDto[] items = Array.Empty<TrackDto>();
}

public static class OfflineCacheService
{
    private static string CacheRoot => Path.Combine(Application.persistentDataPath, "RhythmSortCache");
    private static string AudioCacheDir => Path.Combine(CacheRoot, "Audio");
    private static string TracksCacheFile => Path.Combine(CacheRoot, "tracks_catalog.json");
    private static string PendingResultsFile => Path.Combine(CacheRoot, "pending_results.json");

    public static string TryGetCachedAudioPath(string trackId, string fileHash, string audioUrl)
    {
        try
        {
            string ext = Path.GetExtension(audioUrl ?? "");
            if (string.IsNullOrEmpty(ext)) ext = ".mp3";

            string key = !string.IsNullOrWhiteSpace(fileHash) ? fileHash : trackId;
            if (string.IsNullOrWhiteSpace(key)) return null;

            string safeKey = SanitizeFileName(key);
            string path = Path.Combine(AudioCacheDir, $"{safeKey}{ext}");
            return File.Exists(path) ? path : null;
        }
        catch
        {
            return null;
        }
    }

    public static string SaveAudioBytes(string trackId, string fileHash, string audioUrl, byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0)
        {
            return null;
        }

        try
        {
            Directory.CreateDirectory(AudioCacheDir);
            string ext = Path.GetExtension(audioUrl ?? "");
            if (string.IsNullOrEmpty(ext)) ext = ".mp3";

            string key = !string.IsNullOrWhiteSpace(fileHash) ? fileHash : trackId;
            if (string.IsNullOrWhiteSpace(key)) key = Guid.NewGuid().ToString("N");

            string safeKey = SanitizeFileName(key);
            string path = Path.Combine(AudioCacheDir, $"{safeKey}{ext}");
            File.WriteAllBytes(path, bytes);
            return path;
        }
        catch
        {
            return null;
        }
    }

    public static void SaveTracksCatalogCache(TrackDto[] tracks)
    {
        try
        {
            Directory.CreateDirectory(CacheRoot);
            string json = JsonUtility.ToJson(new TrackCatalogCacheWrapper
            {
                items = tracks ?? Array.Empty<TrackDto>()
            });
            File.WriteAllText(TracksCacheFile, json);
        }
        catch
        {
            // Игнорируем ошибки записи кэша
        }
    }

    public static TrackDto[] LoadTracksCatalogCache()
    {
        try
        {
            if (!File.Exists(TracksCacheFile))
            {
                return Array.Empty<TrackDto>();
            }

            string json = File.ReadAllText(TracksCacheFile);
            TrackCatalogCacheWrapper wrapper = JsonUtility.FromJson<TrackCatalogCacheWrapper>(json);
            return wrapper != null && wrapper.items != null ? wrapper.items : Array.Empty<TrackDto>();
        }
        catch
        {
            return Array.Empty<TrackDto>();
        }
    }

    public static void EnqueuePendingResult(GameResultPayload payload)
    {
        if (payload == null)
        {
            return;
        }

        try
        {
            Directory.CreateDirectory(CacheRoot);
            PendingResultQueue queue = LoadPendingQueue();
            queue.items.Add(payload);
            File.WriteAllText(PendingResultsFile, JsonUtility.ToJson(queue));
        }
        catch
        {
            // Игнорируем
        }
    }

    public static IEnumerator FlushPendingResults(TrackApiClient apiClient)
    {
        if (apiClient == null || !apiClient.IsAuthenticated)
        {
            yield break;
        }

        PendingResultQueue queue = LoadPendingQueue();
        if (queue.items.Count == 0)
        {
            yield break;
        }

        List<GameResultPayload> remaining = new List<GameResultPayload>();

        for (int i = 0; i < queue.items.Count; i++)
        {
            bool done = false;
            bool success = false;

            yield return apiClient.SubmitResult(
                queue.items[i],
                () => { success = true; done = true; },
                _ => { success = false; done = true; }
            );

            while (!done) yield return null;

            if (!success)
            {
                remaining.Add(queue.items[i]);
            }
        }

        try
        {
            if (remaining.Count == 0 && File.Exists(PendingResultsFile))
            {
                File.Delete(PendingResultsFile);
            }
            else
            {
                File.WriteAllText(PendingResultsFile, JsonUtility.ToJson(new PendingResultQueue { items = remaining }));
            }
        }
        catch
        {
            // Игнорируем
        }
    }

    private static PendingResultQueue LoadPendingQueue()
    {
        try
        {
            if (!File.Exists(PendingResultsFile))
            {
                return new PendingResultQueue();
            }

            string json = File.ReadAllText(PendingResultsFile);
            PendingResultQueue queue = JsonUtility.FromJson<PendingResultQueue>(json);
            return queue != null && queue.items != null ? queue : new PendingResultQueue();
        }
        catch
        {
            return new PendingResultQueue();
        }
    }

    private static string SanitizeFileName(string raw)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
        {
            raw = raw.Replace(c, '_');
        }
        return raw;
    }
}
