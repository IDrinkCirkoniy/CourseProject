using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

[Serializable]
public class UserProfileDto
{
    public string id;
    public string username;
    public string role;
}

[Serializable]
public class AuthResponseDto
{
    public string token;
    public UserProfileDto user;
}

[Serializable]
public class AuthCredentialsPayload
{
    public string username;
    public string password;
}

[Serializable]
public class TrackDto
{
    public string id;
    public string title;
    public string artist;
    public float bpm;
    public float durationSeconds;
    public string audioUrl;
    public string fileHash;
    public string uploadedByUserId;
    public string uploaderName;
    public int beatmapCount;
}

[Serializable]
public class TrackListResponse
{
    public TrackDto[] items;
}

[Serializable]
public class UpdateTrackPayload
{
    public string title;
    public string artist;
    public float bpm;
}

[Serializable]
public class BeatmapDto
{
    public string id;
    public string trackId;
    public string difficulty;
    public string spawnDataJson;
    public string creatorId;
}

[Serializable]
public class BeatmapListResponse
{
    public BeatmapDto[] items;
}

[Serializable]
public class CreateBeatmapPayload
{
    public string trackId;
    public string difficulty;
    public string spawnDataJson;
}

[Serializable]
public class LeaderboardEntryDto
{
    public string id;
    public string userId;
    public string username;
    public int score;
    public float accuracy;
    public int maxCombo;
    public string playedAt;
}

[Serializable]
public class LeaderboardResponseDto
{
    public LeaderboardEntryDto[] items;
    public LeaderboardEntryDto personalBest;
}

public class TrackApiClient : MonoBehaviour
{
    private const string PrefAuthTokenKey = "AuthJwtToken";

    [Header("Подключение к API")]
    [SerializeField] private string baseUrl = "http://localhost:5026";

    [Header("Текущий пользователь и роль")]
    [SerializeField] private string currentUserId = "";
    [SerializeField] private string currentUsername = "Гость";
    [SerializeField] private string currentRole = "Guest"; // Guest | Creator | Admin
    [SerializeField] private string authToken = "";

    public string BaseUrl => baseUrl;
    public string CurrentUserId => currentUserId;
    public string CurrentUsername => currentUsername;
    public string CurrentRole => currentRole;
    public string AuthToken => authToken;
    public bool IsAuthenticated => !string.IsNullOrWhiteSpace(authToken) && currentRole != "Guest";

    public bool CanCreateTrack =>
        IsAuthenticated && (currentRole == "Creator" || currentRole == "Admin");

    public bool CanEditTrack(TrackDto track)
    {
        if (track == null || !IsAuthenticated)
        {
            return false;
        }

        if (currentRole == "Admin")
        {
            return true;
        }

        if (currentRole == "Creator")
        {
            return !string.IsNullOrEmpty(currentUserId) &&
                   string.Equals(track.uploadedByUserId, currentUserId, StringComparison.OrdinalIgnoreCase);
        }

        return false;
    }

    public void SetBaseUrl(string newBaseUrl)
    {
        if (!string.IsNullOrWhiteSpace(newBaseUrl))
        {
            baseUrl = newBaseUrl.Trim();
        }
    }

    public void SetSession(string userId, string role)
    {
        currentUserId = userId ?? "";
        currentRole = string.IsNullOrWhiteSpace(role) ? "Guest" : role;
    }

    public void SetAuthSession(string token, UserProfileDto user, bool persistToken = true)
    {
        authToken = token ?? "";
        currentUserId = user != null ? (user.id ?? "") : "";
        currentUsername = user != null && !string.IsNullOrWhiteSpace(user.username) ? user.username : "Игрок";
        currentRole = user != null && !string.IsNullOrWhiteSpace(user.role) ? user.role : "Creator";

        if (persistToken && !string.IsNullOrWhiteSpace(authToken))
        {
            PlayerPrefs.SetString(PrefAuthTokenKey, authToken);
            PlayerPrefs.Save();
        }
    }

    public void ClearSessionToGuest(bool clearSavedToken = false)
    {
        authToken = "";
        currentUserId = "";
        currentUsername = "Гость";
        currentRole = "Guest";

        if (clearSavedToken)
        {
            PlayerPrefs.DeleteKey(PrefAuthTokenKey);
            PlayerPrefs.Save();
        }
    }

    public string GetSavedToken()
    {
        return PlayerPrefs.GetString(PrefAuthTokenKey, "");
    }

    // ---------- AUTH ----------

    public IEnumerator Register(
        string username,
        string password,
        bool persistToken,
        Action<AuthResponseDto> onSuccess,
        Action<string> onError)
    {
        string json = JsonUtility.ToJson(new AuthCredentialsPayload
        {
            username = username,
            password = password
        });

        string url = $"{baseUrl.TrimEnd('/')}/api/auth/register";
        using UnityWebRequest req = CreateJsonRequest(url, UnityWebRequest.kHttpVerbPOST, json, 6);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        AuthResponseDto resp = JsonUtility.FromJson<AuthResponseDto>(req.downloadHandler?.text);
        if (resp != null && !string.IsNullOrWhiteSpace(resp.token))
        {
            SetAuthSession(resp.token, resp.user, persistToken);
        }
        onSuccess?.Invoke(resp);
    }

    public IEnumerator Login(
        string username,
        string password,
        bool persistToken,
        Action<AuthResponseDto> onSuccess,
        Action<string> onError)
    {
        string json = JsonUtility.ToJson(new AuthCredentialsPayload
        {
            username = username,
            password = password
        });

        string url = $"{baseUrl.TrimEnd('/')}/api/auth/login";
        using UnityWebRequest req = CreateJsonRequest(url, UnityWebRequest.kHttpVerbPOST, json, 6);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        AuthResponseDto resp = JsonUtility.FromJson<AuthResponseDto>(req.downloadHandler?.text);
        if (resp != null && !string.IsNullOrWhiteSpace(resp.token))
        {
            SetAuthSession(resp.token, resp.user, persistToken);
        }
        onSuccess?.Invoke(resp);
    }

    public IEnumerator GetCurrentUser(
        string tokenToVerify,
        Action<UserProfileDto> onSuccess,
        Action<string> onError)
    {
        string url = $"{baseUrl.TrimEnd('/')}/api/auth/me";
        using UnityWebRequest req = UnityWebRequest.Get(url);
        req.timeout = 2; // Короткий таймаут, чтобы не задерживать старт при выключенном API
        if (!string.IsNullOrWhiteSpace(tokenToVerify))
        {
            req.SetRequestHeader("Authorization", $"Bearer {tokenToVerify}");
        }

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        UserProfileDto profile = JsonUtility.FromJson<UserProfileDto>(req.downloadHandler?.text);
        if (profile != null)
        {
            SetAuthSession(tokenToVerify, profile, false);
        }
        onSuccess?.Invoke(profile);
    }

    // ---------- TRACKS ----------

    public IEnumerator GetTracks(Action<TrackDto[]> onSuccess, Action<string> onError)
    {
        string url = $"{baseUrl.TrimEnd('/')}/api/tracks";
        using UnityWebRequest req = UnityWebRequest.Get(url);
        req.timeout = 3; // Короткий таймаут для быстрого фолбэка на кэш/демо
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        TrackDto[] tracks = ParseTracksJson(req.downloadHandler?.text);
        OfflineCacheService.SaveTracksCatalogCache(tracks);
        onSuccess?.Invoke(tracks);
    }

    public IEnumerator UploadTrack(
        string localAudioPath,
        string title,
        string artist,
        float bpm,
        Action<TrackDto> onSuccess,
        Action<string> onError)
    {
        return UploadTrack(localAudioPath, title, artist, bpm, 0f, onSuccess, onError);
    }

    public IEnumerator UploadTrack(
        string localAudioPath,
        string title,
        string artist,
        float bpm,
        float durationSeconds,
        Action<TrackDto> onSuccess,
        Action<string> onError)
    {
        if (!CanCreateTrack)
        {
            onError?.Invoke($"Роль '{currentRole}' не может загружать треки. Войдите в аккаунт.");
            yield break;
        }

        if (string.IsNullOrWhiteSpace(localAudioPath) || !File.Exists(localAudioPath))
        {
            onError?.Invoke($"Файл не найден: {localAudioPath}");
            yield break;
        }

        byte[] audioBytes = File.ReadAllBytes(localAudioPath);
        string fileName = Path.GetFileName(localAudioPath);

        var form = new List<IMultipartFormSection>
        {
            new MultipartFormFileSection("File", audioBytes, fileName, "application/octet-stream"),
            new MultipartFormDataSection("Title", title),
            new MultipartFormDataSection("Artist", artist),
            new MultipartFormDataSection("Bpm", bpm.ToString(CultureInfo.InvariantCulture)),
            new MultipartFormDataSection("DurationSeconds", durationSeconds.ToString(CultureInfo.InvariantCulture))
        };

        string url = $"{baseUrl.TrimEnd('/')}/api/tracks";
        using UnityWebRequest req = UnityWebRequest.Post(url, form);
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        TrackDto created = JsonUtility.FromJson<TrackDto>(req.downloadHandler?.text);
        onSuccess?.Invoke(created);
    }

    public IEnumerator UpdateTrack(
        string trackId,
        string title,
        string artist,
        float bpm,
        Action onSuccess,
        Action<string> onError)
    {
        string json = JsonUtility.ToJson(new UpdateTrackPayload
        {
            title = title,
            artist = artist,
            bpm = bpm
        });

        string url = $"{baseUrl.TrimEnd('/')}/api/tracks/{trackId}";
        using UnityWebRequest req = CreateJsonRequest(url, UnityWebRequest.kHttpVerbPUT, json, 8);
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        onSuccess?.Invoke();
    }

    public IEnumerator DeleteTrack(
        string trackId,
        Action onSuccess,
        Action<string> onError)
    {
        string url = $"{baseUrl.TrimEnd('/')}/api/tracks/{trackId}";
        using UnityWebRequest req = UnityWebRequest.Delete(url);
        req.timeout = 8;
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        onSuccess?.Invoke();
    }

    public IEnumerator DownloadAudioClip(
        string audioUrl,
        AudioType audioType,
        Action<AudioClip> onSuccess,
        Action<string> onError)
    {
        return DownloadAudioClip(null, audioUrl, audioType, onSuccess, onError);
    }

    public IEnumerator DownloadAudioClip(
        TrackDto track,
        string audioUrl,
        AudioType audioType,
        Action<AudioClip> onSuccess,
        Action<string> onError)
    {
        if (string.IsNullOrWhiteSpace(audioUrl))
        {
            onError?.Invoke("Пустой audioUrl.");
            yield break;
        }

        // Проверяем локальный кэш
        if (track != null)
        {
            string cachedPath = OfflineCacheService.TryGetCachedAudioPath(track.id, track.fileHash, audioUrl);
            if (!string.IsNullOrEmpty(cachedPath))
            {
                string fileUri = new Uri(cachedPath).AbsoluteUri;
                using UnityWebRequest cacheReq = UnityWebRequestMultimedia.GetAudioClip(fileUri, audioType);
                yield return cacheReq.SendWebRequest();

                if (cacheReq.result == UnityWebRequest.Result.Success)
                {
                    AudioClip cachedClip = DownloadHandlerAudioClip.GetContent(cacheReq);
                    if (cachedClip != null)
                    {
                        onSuccess?.Invoke(cachedClip);
                        yield break;
                    }
                }
            }
        }

        string trimmedBase = baseUrl.TrimEnd('/');
        string fullUrl = audioUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? audioUrl
            : $"{trimmedBase}/{audioUrl.TrimStart('/')}";

        // Скачиваем сырые байты чтобы сразу сохранить в кэш, затем грузим как AudioClip
        using UnityWebRequest byteReq = UnityWebRequest.Get(fullUrl);
        byteReq.timeout = 15;
        AttachAuthHeader(byteReq);
        yield return byteReq.SendWebRequest();

        if (byteReq.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(byteReq));
            yield break;
        }

        byte[] rawBytes = byteReq.downloadHandler?.data;
        if (track != null && rawBytes != null && rawBytes.Length > 0)
        {
            string savedPath = OfflineCacheService.SaveAudioBytes(track.id, track.fileHash, audioUrl, rawBytes);
            if (!string.IsNullOrEmpty(savedPath))
            {
                string fileUri = new Uri(savedPath).AbsoluteUri;
                using UnityWebRequest localClipReq = UnityWebRequestMultimedia.GetAudioClip(fileUri, audioType);
                yield return localClipReq.SendWebRequest();
                if (localClipReq.result == UnityWebRequest.Result.Success)
                {
                    onSuccess?.Invoke(DownloadHandlerAudioClip.GetContent(localClipReq));
                    yield break;
                }
            }
        }

        using UnityWebRequest clipReq = UnityWebRequestMultimedia.GetAudioClip(fullUrl, audioType);
        AttachAuthHeader(clipReq);
        yield return clipReq.SendWebRequest();

        if (clipReq.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(clipReq));
            yield break;
        }

        onSuccess?.Invoke(DownloadHandlerAudioClip.GetContent(clipReq));
    }

    // ---------- BEATMAPS ----------

    public IEnumerator GetBeatmaps(
        string trackId,
        Action<BeatmapDto[]> onSuccess,
        Action<string> onError)
    {
        string url = $"{baseUrl.TrimEnd('/')}/api/beatmaps?trackId={trackId}";
        using UnityWebRequest req = UnityWebRequest.Get(url);
        req.timeout = 4;
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        string raw = req.downloadHandler?.text ?? "";
        BeatmapListResponse resp = JsonUtility.FromJson<BeatmapListResponse>(raw);
        onSuccess?.Invoke(resp != null && resp.items != null ? resp.items : Array.Empty<BeatmapDto>());
    }

    public IEnumerator CreateBeatmap(
        string trackId,
        string difficulty,
        string spawnDataJson,
        Action<BeatmapDto> onSuccess,
        Action<string> onError)
    {
        if (!CanCreateTrack)
        {
            onError?.Invoke("Требуется роль Creator или Admin.");
            yield break;
        }

        string json = JsonUtility.ToJson(new CreateBeatmapPayload
        {
            trackId = trackId,
            difficulty = difficulty,
            spawnDataJson = spawnDataJson
        });

        string url = $"{baseUrl.TrimEnd('/')}/api/beatmaps";
        using UnityWebRequest req = CreateJsonRequest(url, UnityWebRequest.kHttpVerbPOST, json, 8);
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        onSuccess?.Invoke(JsonUtility.FromJson<BeatmapDto>(req.downloadHandler?.text));
    }

    // ---------- RESULTS & LEADERBOARD ----------

    public IEnumerator SubmitResult(
        GameResultPayload payload,
        Action onSuccess,
        Action<string> onError)
    {
        if (!IsAuthenticated)
        {
            onError?.Invoke("Гостевые результаты не отправляются на сервер.");
            yield break;
        }

        string json = JsonUtility.ToJson(payload);
        string url = $"{baseUrl.TrimEnd('/')}/api/results";
        using UnityWebRequest req = CreateJsonRequest(url, UnityWebRequest.kHttpVerbPOST, json, 5);
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        onSuccess?.Invoke();
    }

    public IEnumerator GetLeaderboard(
        string trackId,
        string difficulty,
        int limit,
        Action<LeaderboardResponseDto> onSuccess,
        Action<string> onError)
    {
        string url = $"{baseUrl.TrimEnd('/')}/api/results/leaderboard?trackId={trackId}&difficulty={UnityWebRequest.EscapeURL(difficulty ?? "")}&limit={limit}";
        using UnityWebRequest req = UnityWebRequest.Get(url);
        req.timeout = 4;
        AttachAuthHeader(req);
        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            onError?.Invoke(FormatError(req));
            yield break;
        }

        LeaderboardResponseDto resp = JsonUtility.FromJson<LeaderboardResponseDto>(req.downloadHandler?.text);
        onSuccess?.Invoke(resp ?? new LeaderboardResponseDto { items = Array.Empty<LeaderboardEntryDto>() });
    }

    private void AttachAuthHeader(UnityWebRequest req)
    {
        if (!string.IsNullOrWhiteSpace(authToken))
        {
            req.SetRequestHeader("Authorization", $"Bearer {authToken.Trim()}");
        }
    }

    private static UnityWebRequest CreateJsonRequest(string url, string method, string json, int timeoutSec)
    {
        byte[] rawBody = Encoding.UTF8.GetBytes(json);
        UnityWebRequest req = new UnityWebRequest(url, method);
        req.uploadHandler = new UploadHandlerRaw(rawBody);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Content-Type", "application/json");
        req.timeout = timeoutSec;
        return req;
    }

    private static string FormatError(UnityWebRequest req)
    {
        string body = req.downloadHandler?.text;
        return string.IsNullOrWhiteSpace(body)
            ? $"{req.responseCode} {req.error}"
            : $"{req.responseCode}: {body.Trim('"')}";
    }

    private static TrackDto[] ParseTracksJson(string rawJson)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            return Array.Empty<TrackDto>();
        }

        string trimmed = rawJson.TrimStart();
        if (trimmed.StartsWith("["))
        {
            string wrapped = $"{{\"items\":{trimmed}}}";
            TrackListResponse arrayResponse = JsonUtility.FromJson<TrackListResponse>(wrapped);
            return arrayResponse != null && arrayResponse.items != null
                ? arrayResponse.items
                : Array.Empty<TrackDto>();
        }

        TrackListResponse response = JsonUtility.FromJson<TrackListResponse>(trimmed);
        return response != null && response.items != null
            ? response.items
            : Array.Empty<TrackDto>();
    }
}
