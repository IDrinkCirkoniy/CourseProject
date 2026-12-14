using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;

/// <summary>
/// Прямое подключение к локальной БД SQLite без запущенного API-сервера.
/// Использует системную библиотеку winsqlite3.dll (Windows) или libsqlite3 (macOS/Linux)
/// и поддерживает полную схему таблиц Users, Tracks, Beatmaps и GameResults.
/// </summary>
public static class LocalSqliteDatabaseService
{
    public const string LocalTokenPrefix = "local-sqlite:";

    private const int SQLITE_OK = 0;
    private const int SQLITE_ROW = 100;
    private const int SQLITE_DONE = 101;
    private const int SQLITE_OPEN_READWRITE = 0x00000002;
    private const int SQLITE_OPEN_CREATE = 0x00000004;
    private const int SQLITE_NULL = 5;

    private static readonly IntPtr SQLITE_TRANSIENT = new IntPtr(-1);
    private static readonly object SyncRoot = new object();
    private static bool initialized;

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
    private const string SqliteDll = "winsqlite3";
#else
    private const string SqliteDll = "sqlite3";
#endif

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2(byte[] filename, out IntPtr db, int flags, IntPtr zVfs);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_close_v2(IntPtr db);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_exec(IntPtr db, byte[] sql, IntPtr callback, IntPtr arg, out IntPtr errMsg);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern void sqlite3_free(IntPtr ptr);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_prepare_v2(IntPtr db, byte[] zSql, int nByte, out IntPtr ppStmt, out IntPtr pzTail);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_text(IntPtr stmt, int index, byte[] value, int nBytes, IntPtr destructor);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_int(IntPtr stmt, int index, int value);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_double(IntPtr stmt, int index, double value);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_null(IntPtr stmt, int index);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_step(IntPtr stmt);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_finalize(IntPtr stmt);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_column_type(IntPtr stmt, int iCol);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_column_text(IntPtr stmt, int iCol);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_column_bytes(IntPtr stmt, int iCol);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern int sqlite3_column_int(IntPtr stmt, int iCol);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern double sqlite3_column_double(IntPtr stmt, int iCol);

    [DllImport(SqliteDll, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_errmsg(IntPtr db);

    public static string DatabaseDirectory => Path.Combine(Application.persistentDataPath, "RhythmSortLocalDb");
    public static string DatabasePath => Path.Combine(DatabaseDirectory, "rhythm_sort_local.db");
    public static string TracksDirectory => Path.Combine(DatabaseDirectory, "Tracks");

    public static bool IsLocalToken(string token)
    {
        return !string.IsNullOrWhiteSpace(token) &&
               token.StartsWith(LocalTokenPrefix, StringComparison.OrdinalIgnoreCase);
    }

    public static bool EnsureInitialized(out string error)
    {
        error = null;
        lock (SyncRoot)
        {
            if (initialized && File.Exists(DatabasePath))
            {
                return true;
            }

            try
            {
                Directory.CreateDirectory(DatabaseDirectory);
                Directory.CreateDirectory(TracksDirectory);

                IntPtr db = OpenConnection(out error);
                if (db == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    const string schemaSql = @"
PRAGMA foreign_keys = ON;

CREATE TABLE IF NOT EXISTS Users (
    Id TEXT PRIMARY KEY,
    Username TEXT NOT NULL UNIQUE,
    PasswordHash TEXT NOT NULL,
    Role TEXT NOT NULL,
    CreatedAt TEXT NOT NULL
);

CREATE TABLE IF NOT EXISTS Tracks (
    Id TEXT PRIMARY KEY,
    Title TEXT NOT NULL,
    Artist TEXT NOT NULL,
    Bpm REAL NOT NULL,
    DurationSeconds REAL NOT NULL,
    AudioUrl TEXT NOT NULL,
    FileHash TEXT NOT NULL DEFAULT '',
    UploadedByUserId TEXT NULL,
    CreatedAt TEXT NOT NULL,
    FOREIGN KEY (UploadedByUserId) REFERENCES Users(Id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS Beatmaps (
    Id TEXT PRIMARY KEY,
    TrackId TEXT NOT NULL,
    Difficulty TEXT NOT NULL,
    SpawnDataJson TEXT NOT NULL,
    CreatorId TEXT NULL,
    CreatedAt TEXT NOT NULL,
    FOREIGN KEY (TrackId) REFERENCES Tracks(Id) ON DELETE CASCADE,
    FOREIGN KEY (CreatorId) REFERENCES Users(Id) ON DELETE SET NULL
);

CREATE TABLE IF NOT EXISTS GameResults (
    Id TEXT PRIMARY KEY,
    UserId TEXT NOT NULL,
    BeatmapId TEXT NOT NULL,
    Score INTEGER NOT NULL,
    Accuracy REAL NOT NULL,
    MaxCombo INTEGER NOT NULL,
    PlayedAt TEXT NOT NULL,
    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE,
    FOREIGN KEY (BeatmapId) REFERENCES Beatmaps(Id) ON DELETE CASCADE
);
";
                    if (!ExecNonQuery(db, schemaSql, out error))
                    {
                        return false;
                    }

                    SeedDefaultData(db);
                    initialized = true;
                    Debug.Log($"LocalSqliteDatabaseService: локальная БД SQLite готова -> {DatabasePath}");
                    return true;
                }
                finally
                {
                    sqlite3_close_v2(db);
                }
            }
            catch (Exception ex)
            {
                error = $"Ошибка инициализации SQLite: {ex.Message}";
                Debug.LogError(error);
                return false;
            }
        }
    }

    // ---------- AUTH ----------

    public static bool Register(string username, string password, out AuthResponseDto response, out string error)
    {
        response = null;
        error = null;

        string trimmedUser = (username ?? "").Trim();
        if (trimmedUser.Length < 3 || (password ?? "").Length < 4)
        {
            error = "Логин от 3 символов, пароль от 4 символов.";
            return false;
        }

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                if (UserExistsByUsername(db, trimmedUser))
                {
                    error = "Пользователь с таким именем уже существует в локальной БД.";
                    return false;
                }

                string userId = Guid.NewGuid().ToString();
                string hash = HashPassword(password);
                string createdAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

                const string sql =
                    "INSERT INTO Users (Id, Username, PasswordHash, Role, CreatedAt) VALUES (?1, ?2, ?3, ?4, ?5);";
                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, userId);
                    BindText(stmt, 2, trimmedUser);
                    BindText(stmt, 3, hash);
                    BindText(stmt, 4, "Creator");
                    BindText(stmt, 5, createdAt);

                    int rc = sqlite3_step(stmt);
                    if (rc != SQLITE_DONE)
                    {
                        error = GetLastError(db);
                        return false;
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                response = new AuthResponseDto
                {
                    token = LocalTokenPrefix + userId,
                    user = new UserProfileDto
                    {
                        id = userId,
                        username = trimmedUser,
                        role = "Creator"
                    }
                };
                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool Login(string username, string password, out AuthResponseDto response, out string error)
    {
        response = null;
        error = null;

        string trimmedUser = (username ?? "").Trim();
        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                const string sql =
                    "SELECT Id, Username, PasswordHash, Role FROM Users WHERE LOWER(Username) = LOWER(?1) LIMIT 1;";
                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, trimmedUser);
                    if (sqlite3_step(stmt) != SQLITE_ROW)
                    {
                        error = "Неверный логин или пароль (локальная БД SQLite).";
                        return false;
                    }

                    string id = ReadText(stmt, 0);
                    string dbUsername = ReadText(stmt, 1);
                    string storedHash = ReadText(stmt, 2);
                    string role = ReadText(stmt, 3);

                    if (!VerifyPassword(password ?? "", storedHash))
                    {
                        error = "Неверный логин или пароль (локальная БД SQLite).";
                        return false;
                    }

                    response = new AuthResponseDto
                    {
                        token = LocalTokenPrefix + id,
                        user = new UserProfileDto
                        {
                            id = id,
                            username = dbUsername,
                            role = role
                        }
                    };
                    return true;
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool GetCurrentUser(string token, out UserProfileDto profile, out string error)
    {
        profile = null;
        error = null;

        if (!IsLocalToken(token))
        {
            error = "Токен не относится к локальной БД SQLite.";
            return false;
        }

        string userId = token.Substring(LocalTokenPrefix.Length).Trim();
        if (string.IsNullOrEmpty(userId) || !EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                const string sql = "SELECT Id, Username, Role FROM Users WHERE Id = ?1 LIMIT 1;";
                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, userId);
                    if (sqlite3_step(stmt) != SQLITE_ROW)
                    {
                        error = "Пользователь не найден в локальной БД SQLite.";
                        return false;
                    }

                    profile = new UserProfileDto
                    {
                        id = ReadText(stmt, 0),
                        username = ReadText(stmt, 1),
                        role = ReadText(stmt, 2)
                    };
                    return true;
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    // ---------- TRACKS ----------

    public static bool GetTracks(out TrackDto[] tracks, out string error)
    {
        tracks = Array.Empty<TrackDto>();
        error = null;

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                const string sql = @"
SELECT t.Id, t.Title, t.Artist, t.Bpm, t.DurationSeconds, t.AudioUrl, t.FileHash,
       COALESCE(t.UploadedByUserId, ''),
       COALESCE(u.Username, 'system'),
       (SELECT COUNT(*) FROM Beatmaps b WHERE b.TrackId = t.Id)
FROM Tracks t
LEFT JOIN Users u ON u.Id = t.UploadedByUserId
ORDER BY t.CreatedAt DESC;";

                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                List<TrackDto> list = new List<TrackDto>();
                try
                {
                    while (sqlite3_step(stmt) == SQLITE_ROW)
                    {
                        list.Add(new TrackDto
                        {
                            id = ReadText(stmt, 0),
                            title = ReadText(stmt, 1),
                            artist = ReadText(stmt, 2),
                            bpm = (float)sqlite3_column_double(stmt, 3),
                            durationSeconds = (float)sqlite3_column_double(stmt, 4),
                            audioUrl = ReadText(stmt, 5),
                            fileHash = ReadText(stmt, 6),
                            uploadedByUserId = ReadText(stmt, 7),
                            uploaderName = ReadText(stmt, 8),
                            beatmapCount = sqlite3_column_int(stmt, 9)
                        });
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                tracks = list.ToArray();
                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool UploadTrack(
        string localAudioPath,
        string title,
        string artist,
        float bpm,
        float durationSeconds,
        string uploaderUserId,
        string uploaderUsername,
        string uploaderRole,
        out TrackDto created,
        out string error)
    {
        created = null;
        error = null;

        if (uploaderRole != "Creator" && uploaderRole != "Admin")
        {
            error = $"Роль '{uploaderRole}' не имеет прав на загрузку треков.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(localAudioPath) || !File.Exists(localAudioPath))
        {
            error = $"Файл не найден: {localAudioPath}";
            return false;
        }

        string ext = Path.GetExtension(localAudioPath).ToLowerInvariant();
        if (ext != ".mp3" && ext != ".wav" && ext != ".ogg")
        {
            error = "Поддерживаются только аудиофайлы .mp3, .ogg и .wav.";
            return false;
        }

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        byte[] audioBytes = File.ReadAllBytes(localAudioPath);
        string fileHash = ComputeSha256Hex(audioBytes);

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                if (TrackExistsByHash(db, fileHash))
                {
                    error = "Этот аудиофайл уже загружен в локальную БД (дубликат по SHA-256).";
                    return false;
                }

                string trackId = Guid.NewGuid().ToString();
                Directory.CreateDirectory(TracksDirectory);
                string savedAudioPath = Path.Combine(TracksDirectory, $"{trackId}{ext}");
                File.WriteAllBytes(savedAudioPath, audioBytes);

                string safeTitle = string.IsNullOrWhiteSpace(title)
                    ? Path.GetFileNameWithoutExtension(localAudioPath)
                    : title.Trim();
                string safeArtist = string.IsNullOrWhiteSpace(artist) ? "Unknown" : artist.Trim();
                float safeBpm = bpm > 0f ? bpm : 120f;
                string createdAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

                const string sql = @"
INSERT INTO Tracks (Id, Title, Artist, Bpm, DurationSeconds, AudioUrl, FileHash, UploadedByUserId, CreatedAt)
VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9);";

                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, trackId);
                    BindText(stmt, 2, safeTitle);
                    BindText(stmt, 3, safeArtist);
                    sqlite3_bind_double(stmt, 4, safeBpm);
                    sqlite3_bind_double(stmt, 5, Math.Max(0f, durationSeconds));
                    BindText(stmt, 6, savedAudioPath);
                    BindText(stmt, 7, fileHash);
                    if (string.IsNullOrWhiteSpace(uploaderUserId))
                    {
                        sqlite3_bind_null(stmt, 8);
                    }
                    else
                    {
                        BindText(stmt, 8, uploaderUserId);
                    }
                    BindText(stmt, 9, createdAt);

                    if (sqlite3_step(stmt) != SQLITE_DONE)
                    {
                        error = GetLastError(db);
                        return false;
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                created = new TrackDto
                {
                    id = trackId,
                    title = safeTitle,
                    artist = safeArtist,
                    bpm = safeBpm,
                    durationSeconds = Math.Max(0f, durationSeconds),
                    audioUrl = savedAudioPath,
                    fileHash = fileHash,
                    uploadedByUserId = uploaderUserId ?? "",
                    uploaderName = string.IsNullOrWhiteSpace(uploaderUsername) ? "local" : uploaderUsername,
                    beatmapCount = 0
                };
                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool UpdateTrack(
        string trackId,
        string title,
        string artist,
        float bpm,
        string currentUserId,
        string currentRole,
        out string error)
    {
        error = null;
        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                if (!CanModifyTrackInDb(db, trackId, currentUserId, currentRole, out error))
                {
                    return false;
                }

                const string sql = "UPDATE Tracks SET Title = ?1, Artist = ?2, Bpm = ?3 WHERE Id = ?4;";
                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, (title ?? "").Trim());
                    BindText(stmt, 2, (artist ?? "").Trim());
                    sqlite3_bind_double(stmt, 3, bpm > 0f ? bpm : 120f);
                    BindText(stmt, 4, trackId);

                    if (sqlite3_step(stmt) != SQLITE_DONE)
                    {
                        error = GetLastError(db);
                        return false;
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool DeleteTrack(
        string trackId,
        string currentUserId,
        string currentRole,
        out string error)
    {
        error = null;
        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                if (!CanModifyTrackInDb(db, trackId, currentUserId, currentRole, out error))
                {
                    return false;
                }

                const string sql = "DELETE FROM Tracks WHERE Id = ?1;";
                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, trackId);
                    if (sqlite3_step(stmt) != SQLITE_DONE)
                    {
                        error = GetLastError(db);
                        return false;
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    // ---------- BEATMAPS ----------

    public static bool GetBeatmaps(string trackId, out BeatmapDto[] beatmaps, out string error)
    {
        beatmaps = Array.Empty<BeatmapDto>();
        error = null;

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                const string sql = @"
SELECT Id, TrackId, Difficulty, SpawnDataJson, COALESCE(CreatorId, '')
FROM Beatmaps
WHERE TrackId = ?1
ORDER BY CreatedAt DESC;";

                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                List<BeatmapDto> list = new List<BeatmapDto>();
                try
                {
                    BindText(stmt, 1, trackId ?? "");
                    while (sqlite3_step(stmt) == SQLITE_ROW)
                    {
                        list.Add(new BeatmapDto
                        {
                            id = ReadText(stmt, 0),
                            trackId = ReadText(stmt, 1),
                            difficulty = ReadText(stmt, 2),
                            spawnDataJson = ReadText(stmt, 3),
                            creatorId = ReadText(stmt, 4)
                        });
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                beatmaps = list.ToArray();
                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool CreateBeatmap(
        string trackId,
        string difficulty,
        string spawnDataJson,
        string creatorId,
        string currentRole,
        out BeatmapDto created,
        out string error)
    {
        created = null;
        error = null;

        if (currentRole != "Creator" && currentRole != "Admin")
        {
            error = "Требуется роль Creator или Admin.";
            return false;
        }

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                string safeDiff = string.IsNullOrWhiteSpace(difficulty) ? "Normal" : difficulty.Trim();
                string safeJson = string.IsNullOrWhiteSpace(spawnDataJson) ? "[]" : spawnDataJson;
                string id = Guid.NewGuid().ToString();
                string createdAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

                const string sql = @"
INSERT INTO Beatmaps (Id, TrackId, Difficulty, SpawnDataJson, CreatorId, CreatedAt)
VALUES (?1, ?2, ?3, ?4, ?5, ?6);";

                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, id);
                    BindText(stmt, 2, trackId);
                    BindText(stmt, 3, safeDiff);
                    BindText(stmt, 4, safeJson);
                    if (string.IsNullOrWhiteSpace(creatorId))
                    {
                        sqlite3_bind_null(stmt, 5);
                    }
                    else
                    {
                        BindText(stmt, 5, creatorId);
                    }
                    BindText(stmt, 6, createdAt);

                    if (sqlite3_step(stmt) != SQLITE_DONE)
                    {
                        error = GetLastError(db);
                        return false;
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                created = new BeatmapDto
                {
                    id = id,
                    trackId = trackId,
                    difficulty = safeDiff,
                    spawnDataJson = safeJson,
                    creatorId = creatorId ?? ""
                };
                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    // ---------- RESULTS & LEADERBOARD ----------

    public static bool SubmitResult(GameResultPayload payload, string userId, out string error)
    {
        error = null;
        if (payload == null)
        {
            error = "Пустой результат игры.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(userId))
        {
            error = "Войдите в аккаунт для сохранения результата в БД.";
            return false;
        }

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                string beatmapId = ResolveOrCreateBeatmapId(db, payload.beatmapId, payload.trackId, payload.difficulty, userId, out error);
                if (string.IsNullOrEmpty(beatmapId))
                {
                    return false;
                }

                string resultId = Guid.NewGuid().ToString();
                string playedAt = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

                const string sql = @"
INSERT INTO GameResults (Id, UserId, BeatmapId, Score, Accuracy, MaxCombo, PlayedAt)
VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7);";

                IntPtr stmt = Prepare(db, sql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                try
                {
                    BindText(stmt, 1, resultId);
                    BindText(stmt, 2, userId);
                    BindText(stmt, 3, beatmapId);
                    sqlite3_bind_int(stmt, 4, payload.score);
                    sqlite3_bind_double(stmt, 5, payload.accuracy);
                    sqlite3_bind_int(stmt, 6, payload.maxCombo);
                    BindText(stmt, 7, playedAt);

                    if (sqlite3_step(stmt) != SQLITE_DONE)
                    {
                        error = GetLastError(db);
                        return false;
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    public static bool GetLeaderboard(
        string trackId,
        string difficulty,
        int limit,
        string currentUserId,
        out LeaderboardResponseDto response,
        out string error)
    {
        response = new LeaderboardResponseDto { items = Array.Empty<LeaderboardEntryDto>(), personalBest = null };
        error = null;

        if (!EnsureInitialized(out error))
        {
            return false;
        }

        int safeLimit = Mathf.Clamp(limit, 1, 50);

        lock (SyncRoot)
        {
            IntPtr db = OpenConnection(out error);
            if (db == IntPtr.Zero)
            {
                return false;
            }

            try
            {
                string safeDiff = (difficulty ?? "").Trim();
                const string topSql = @"
SELECT r.Id, r.UserId, COALESCE(u.Username, 'Player'), r.Score, r.Accuracy, r.MaxCombo, r.PlayedAt
FROM GameResults r
INNER JOIN Beatmaps b ON b.Id = r.BeatmapId
LEFT JOIN Users u ON u.Id = r.UserId
WHERE b.TrackId = ?1
  AND (?2 = '' OR LOWER(b.Difficulty) = LOWER(?2))
ORDER BY r.Score DESC, r.Accuracy DESC
LIMIT ?3;";

                IntPtr stmt = Prepare(db, topSql, out error);
                if (stmt == IntPtr.Zero)
                {
                    return false;
                }

                List<LeaderboardEntryDto> items = new List<LeaderboardEntryDto>();
                try
                {
                    BindText(stmt, 1, trackId ?? "");
                    BindText(stmt, 2, safeDiff);
                    sqlite3_bind_int(stmt, 3, safeLimit);

                    while (sqlite3_step(stmt) == SQLITE_ROW)
                    {
                        items.Add(new LeaderboardEntryDto
                        {
                            id = ReadText(stmt, 0),
                            userId = ReadText(stmt, 1),
                            username = ReadText(stmt, 2),
                            score = sqlite3_column_int(stmt, 3),
                            accuracy = (float)sqlite3_column_double(stmt, 4),
                            maxCombo = sqlite3_column_int(stmt, 5),
                            playedAt = ReadText(stmt, 6)
                        });
                    }
                }
                finally
                {
                    sqlite3_finalize(stmt);
                }

                LeaderboardEntryDto personalBest = null;
                if (!string.IsNullOrWhiteSpace(currentUserId))
                {
                    const string bestSql = @"
SELECT r.Id, r.UserId, COALESCE(u.Username, 'Player'), r.Score, r.Accuracy, r.MaxCombo, r.PlayedAt
FROM GameResults r
INNER JOIN Beatmaps b ON b.Id = r.BeatmapId
LEFT JOIN Users u ON u.Id = r.UserId
WHERE b.TrackId = ?1
  AND (?2 = '' OR LOWER(b.Difficulty) = LOWER(?2))
  AND r.UserId = ?3
ORDER BY r.Score DESC, r.Accuracy DESC
LIMIT 1;";

                    IntPtr bestStmt = Prepare(db, bestSql, out _);
                    if (bestStmt != IntPtr.Zero)
                    {
                        try
                        {
                            BindText(bestStmt, 1, trackId ?? "");
                            BindText(bestStmt, 2, safeDiff);
                            BindText(bestStmt, 3, currentUserId);

                            if (sqlite3_step(bestStmt) == SQLITE_ROW)
                            {
                                personalBest = new LeaderboardEntryDto
                                {
                                    id = ReadText(bestStmt, 0),
                                    userId = ReadText(bestStmt, 1),
                                    username = ReadText(bestStmt, 2),
                                    score = sqlite3_column_int(bestStmt, 3),
                                    accuracy = (float)sqlite3_column_double(bestStmt, 4),
                                    maxCombo = sqlite3_column_int(bestStmt, 5),
                                    playedAt = ReadText(bestStmt, 6)
                                };
                            }
                        }
                        finally
                        {
                            sqlite3_finalize(bestStmt);
                        }
                    }
                }

                response = new LeaderboardResponseDto
                {
                    items = items.ToArray(),
                    personalBest = personalBest
                };
                return true;
            }
            finally
            {
                sqlite3_close_v2(db);
            }
        }
    }

    // ---------- HELPERS & SEEDING ----------

    private static void SeedDefaultData(IntPtr db)
    {
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        string adminId = "11111111-1111-1111-1111-111111111111";
        string creatorId = "22222222-2222-2222-2222-222222222222";
        string guestId = "33333333-3333-3333-3333-333333333333";

        SeedUser(db, adminId, "admin", "admin123", "Admin", now);
        SeedUser(db, creatorId, "creator", "creator123", "Creator", now);
        SeedUser(db, guestId, "guest", "guest123", "Guest", now);

        SeedTrack(db, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1", "Type London", "Onda Andar",
            103.4f, 173f, "/uploads/tracks/TypeLondon.mp3", "seed-type-london-1", creatorId, now);
        SeedTrack(db, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2", "Type London (Practice 120 BPM)", "Onda Andar",
            120f, 173f, "/uploads/tracks/TypeLondon.mp3", "seed-type-london-2", adminId, now);
        SeedTrack(db, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3", "Factory Shift", "KOT-95",
            95f, 40f, "/uploads/tracks/FactoryShift95.wav", "seed-factory-shift-95", creatorId, now);
        SeedTrack(db, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa4", "Conveyor Rush", "Press Unit",
            128f, 38f, "/uploads/tracks/ConveyorRush128.wav", "seed-conveyor-rush-128", creatorId, now);
        SeedTrack(db, "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa5", "Scrapyard Overdrive", "Igor & The Presses",
            145f, 36f, "/uploads/tracks/ScrapyardOverdrive145.wav", "seed-scrapyard-overdrive-145", adminId, now);

        SeedBeatmap(db, "bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1",
            "aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1", "Normal", "[]", creatorId, now);
    }

    private static void SeedUser(IntPtr db, string id, string username, string password, string role, string createdAt)
    {
        if (UserExistsByUsername(db, username))
        {
            return;
        }

        const string sql =
            "INSERT OR IGNORE INTO Users (Id, Username, PasswordHash, Role, CreatedAt) VALUES (?1, ?2, ?3, ?4, ?5);";
        IntPtr stmt = Prepare(db, sql, out _);
        if (stmt == IntPtr.Zero)
        {
            return;
        }

        try
        {
            BindText(stmt, 1, id);
            BindText(stmt, 2, username);
            BindText(stmt, 3, HashPassword(password));
            BindText(stmt, 4, role);
            BindText(stmt, 5, createdAt);
            sqlite3_step(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static void SeedTrack(
        IntPtr db,
        string id,
        string title,
        string artist,
        float bpm,
        float durationSeconds,
        string audioUrl,
        string fileHash,
        string uploaderId,
        string createdAt)
    {
        const string sql = @"
INSERT OR IGNORE INTO Tracks (Id, Title, Artist, Bpm, DurationSeconds, AudioUrl, FileHash, UploadedByUserId, CreatedAt)
VALUES (?1, ?2, ?3, ?4, ?5, ?6, ?7, ?8, ?9);";

        IntPtr stmt = Prepare(db, sql, out _);
        if (stmt == IntPtr.Zero)
        {
            return;
        }

        try
        {
            BindText(stmt, 1, id);
            BindText(stmt, 2, title);
            BindText(stmt, 3, artist);
            sqlite3_bind_double(stmt, 4, bpm);
            sqlite3_bind_double(stmt, 5, durationSeconds);
            BindText(stmt, 6, audioUrl);
            BindText(stmt, 7, fileHash);
            BindText(stmt, 8, uploaderId);
            BindText(stmt, 9, createdAt);
            sqlite3_step(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static void SeedBeatmap(
        IntPtr db,
        string id,
        string trackId,
        string difficulty,
        string spawnDataJson,
        string creatorId,
        string createdAt)
    {
        const string sql = @"
INSERT OR IGNORE INTO Beatmaps (Id, TrackId, Difficulty, SpawnDataJson, CreatorId, CreatedAt)
VALUES (?1, ?2, ?3, ?4, ?5, ?6);";

        IntPtr stmt = Prepare(db, sql, out _);
        if (stmt == IntPtr.Zero)
        {
            return;
        }

        try
        {
            BindText(stmt, 1, id);
            BindText(stmt, 2, trackId);
            BindText(stmt, 3, difficulty);
            BindText(stmt, 4, spawnDataJson);
            BindText(stmt, 5, creatorId);
            BindText(stmt, 6, createdAt);
            sqlite3_step(stmt);
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static string ResolveOrCreateBeatmapId(
        IntPtr db,
        string beatmapId,
        string trackId,
        string difficulty,
        string userId,
        out string error)
    {
        error = null;

        if (!string.IsNullOrWhiteSpace(beatmapId) && BeatmapExists(db, beatmapId))
        {
            return beatmapId;
        }

        if (string.IsNullOrWhiteSpace(trackId))
        {
            error = "Не указан трек или карта ритма для сохранения результата.";
            return null;
        }

        string safeDiff = string.IsNullOrWhiteSpace(difficulty) ? "Normal" : difficulty.Trim();

        const string findSql =
            "SELECT Id FROM Beatmaps WHERE TrackId = ?1 AND LOWER(Difficulty) = LOWER(?2) LIMIT 1;";
        IntPtr findStmt = Prepare(db, findSql, out error);
        if (findStmt == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            BindText(findStmt, 1, trackId);
            BindText(findStmt, 2, safeDiff);
            if (sqlite3_step(findStmt) == SQLITE_ROW)
            {
                return ReadText(findStmt, 0);
            }
        }
        finally
        {
            sqlite3_finalize(findStmt);
        }

        string newBeatmapId = Guid.NewGuid().ToString();
        string now = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture);

        const string insertSql = @"
INSERT INTO Beatmaps (Id, TrackId, Difficulty, SpawnDataJson, CreatorId, CreatedAt)
VALUES (?1, ?2, ?3, '[]', ?4, ?5);";
        IntPtr insStmt = Prepare(db, insertSql, out error);
        if (insStmt == IntPtr.Zero)
        {
            return null;
        }

        try
        {
            BindText(insStmt, 1, newBeatmapId);
            BindText(insStmt, 2, trackId);
            BindText(insStmt, 3, safeDiff);
            BindText(insStmt, 4, userId);
            BindText(insStmt, 5, now);

            if (sqlite3_step(insStmt) != SQLITE_DONE)
            {
                error = GetLastError(db);
                return null;
            }
        }
        finally
        {
            sqlite3_finalize(insStmt);
        }

        return newBeatmapId;
    }

    private static bool UserExistsByUsername(IntPtr db, string username)
    {
        const string sql = "SELECT 1 FROM Users WHERE LOWER(Username) = LOWER(?1) LIMIT 1;";
        IntPtr stmt = Prepare(db, sql, out _);
        if (stmt == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            BindText(stmt, 1, username);
            return sqlite3_step(stmt) == SQLITE_ROW;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static bool TrackExistsByHash(IntPtr db, string fileHash)
    {
        const string sql = "SELECT 1 FROM Tracks WHERE FileHash = ?1 LIMIT 1;";
        IntPtr stmt = Prepare(db, sql, out _);
        if (stmt == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            BindText(stmt, 1, fileHash);
            return sqlite3_step(stmt) == SQLITE_ROW;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static bool BeatmapExists(IntPtr db, string beatmapId)
    {
        const string sql = "SELECT 1 FROM Beatmaps WHERE Id = ?1 LIMIT 1;";
        IntPtr stmt = Prepare(db, sql, out _);
        if (stmt == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            BindText(stmt, 1, beatmapId);
            return sqlite3_step(stmt) == SQLITE_ROW;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static bool CanModifyTrackInDb(
        IntPtr db,
        string trackId,
        string currentUserId,
        string currentRole,
        out string error)
    {
        error = null;
        if (currentRole == "Admin")
        {
            return true;
        }

        if (currentRole != "Creator" || string.IsNullOrWhiteSpace(currentUserId))
        {
            error = "Недостаточно прав для изменения или удаления трека.";
            return false;
        }

        const string sql = "SELECT COALESCE(UploadedByUserId, '') FROM Tracks WHERE Id = ?1 LIMIT 1;";
        IntPtr stmt = Prepare(db, sql, out error);
        if (stmt == IntPtr.Zero)
        {
            return false;
        }

        try
        {
            BindText(stmt, 1, trackId ?? "");
            if (sqlite3_step(stmt) != SQLITE_ROW)
            {
                error = "Трек не найден в локальной БД.";
                return false;
            }

            string ownerId = ReadText(stmt, 0);
            if (!string.Equals(ownerId, currentUserId, StringComparison.OrdinalIgnoreCase))
            {
                error = "Можно изменять или удалять только собственные треки.";
                return false;
            }

            return true;
        }
        finally
        {
            sqlite3_finalize(stmt);
        }
    }

    private static IntPtr OpenConnection(out string error)
    {
        error = null;
        int rc = sqlite3_open_v2(
            ToUtf8NullTerminated(DatabasePath),
            out IntPtr db,
            SQLITE_OPEN_READWRITE | SQLITE_OPEN_CREATE,
            IntPtr.Zero);

        if (rc != SQLITE_OK || db == IntPtr.Zero)
        {
            error = db != IntPtr.Zero ? GetLastError(db) : $"Не удалось открыть SQLite (код {rc}).";
            if (db != IntPtr.Zero)
            {
                sqlite3_close_v2(db);
            }
            return IntPtr.Zero;
        }

        ExecNonQuery(db, "PRAGMA foreign_keys = ON; PRAGMA busy_timeout = 3000;", out _);
        return db;
    }

    private static bool ExecNonQuery(IntPtr db, string sql, out string error)
    {
        error = null;
        int rc = sqlite3_exec(db, ToUtf8NullTerminated(sql), IntPtr.Zero, IntPtr.Zero, out IntPtr errPtr);
        if (rc != SQLITE_OK)
        {
            error = errPtr != IntPtr.Zero ? ReadNullTerminatedUtf8(errPtr) : GetLastError(db);
            if (errPtr != IntPtr.Zero)
            {
                sqlite3_free(errPtr);
            }
            return false;
        }

        if (errPtr != IntPtr.Zero)
        {
            sqlite3_free(errPtr);
        }
        return true;
    }

    private static IntPtr Prepare(IntPtr db, string sql, out string error)
    {
        error = null;
        byte[] sqlBytes = ToUtf8NullTerminated(sql);
        int rc = sqlite3_prepare_v2(db, sqlBytes, sqlBytes.Length - 1, out IntPtr stmt, out _);
        if (rc != SQLITE_OK || stmt == IntPtr.Zero)
        {
            error = GetLastError(db);
            return IntPtr.Zero;
        }
        return stmt;
    }

    private static void BindText(IntPtr stmt, int index, string value)
    {
        if (value == null)
        {
            sqlite3_bind_null(stmt, index);
            return;
        }

        byte[] bytes = Encoding.UTF8.GetBytes(value);
        sqlite3_bind_text(stmt, index, bytes, bytes.Length, SQLITE_TRANSIENT);
    }

    private static string ReadText(IntPtr stmt, int column)
    {
        if (sqlite3_column_type(stmt, column) == SQLITE_NULL)
        {
            return "";
        }

        IntPtr ptr = sqlite3_column_text(stmt, column);
        int byteCount = sqlite3_column_bytes(stmt, column);
        if (ptr == IntPtr.Zero || byteCount <= 0)
        {
            return "";
        }

        byte[] buffer = new byte[byteCount];
        Marshal.Copy(ptr, buffer, 0, byteCount);
        return Encoding.UTF8.GetString(buffer);
    }

    private static string GetLastError(IntPtr db)
    {
        IntPtr ptr = sqlite3_errmsg(db);
        return ptr != IntPtr.Zero ? ReadNullTerminatedUtf8(ptr) : "Неизвестная ошибка SQLite.";
    }

    private static byte[] ToUtf8NullTerminated(string text)
    {
        int len = Encoding.UTF8.GetByteCount(text ?? "");
        byte[] buffer = new byte[len + 1];
        if (!string.IsNullOrEmpty(text))
        {
            Encoding.UTF8.GetBytes(text, 0, text.Length, buffer, 0);
        }
        buffer[len] = 0;
        return buffer;
    }

    private static string ReadNullTerminatedUtf8(IntPtr ptr)
    {
        if (ptr == IntPtr.Zero)
        {
            return "";
        }

        int len = 0;
        while (Marshal.ReadByte(ptr, len) != 0)
        {
            len++;
        }

        if (len == 0)
        {
            return "";
        }

        byte[] buffer = new byte[len];
        Marshal.Copy(ptr, buffer, 0, len);
        return Encoding.UTF8.GetString(buffer);
    }

    private static string HashPassword(string password)
    {
        byte[] salt = new byte[16];
        using (RandomNumberGenerator rng = RandomNumberGenerator.Create())
        {
            rng.GetBytes(salt);
        }

        string saltHex = BytesToHex(salt);
        string digest = ComputeSha256Hex(Encoding.UTF8.GetBytes($"{saltHex}:{password}"));
        return $"sha256:{saltHex}:{digest}";
    }

    private static bool VerifyPassword(string password, string storedHash)
    {
        if (string.IsNullOrWhiteSpace(storedHash))
        {
            return false;
        }

        if (storedHash.StartsWith("sha256:", StringComparison.Ordinal))
        {
            string[] parts = storedHash.Split(':');
            if (parts.Length != 3)
            {
                return false;
            }

            string expected = ComputeSha256Hex(Encoding.UTF8.GetBytes($"{parts[1]}:{password}"));
            return string.Equals(expected, parts[2], StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(storedHash, password, StringComparison.Ordinal);
    }

    private static string ComputeSha256Hex(byte[] data)
    {
        using SHA256 sha = SHA256.Create();
        return BytesToHex(sha.ComputeHash(data));
    }

    private static string BytesToHex(byte[] bytes)
    {
        StringBuilder sb = new StringBuilder(bytes.Length * 2);
        for (int i = 0; i < bytes.Length; i++)
        {
            sb.Append(bytes[i].ToString("x2"));
        }
        return sb.ToString();
    }
}
