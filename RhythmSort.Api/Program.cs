using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

var dbProvider = builder.Configuration["Database:Provider"] ?? "Postgres";
foreach (var arg in args)
{
    if (arg.StartsWith("--db=", StringComparison.OrdinalIgnoreCase))
    {
        dbProvider = arg["--db=".Length..].Trim();
    }
}

var isSqlite = string.Equals(dbProvider, "Sqlite", StringComparison.OrdinalIgnoreCase);

var connStr = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? "Host=localhost;Port=5432;Database=rhythm_sort_db;Username=postgres;Password=your_password";
var sqliteConnStr = builder.Configuration.GetConnectionString("SqliteConnection")
    ?? "Data Source=rhythm_sort.db";

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? "RhythmSort_SuperSecret_Development_JwtKey_2026_32BytesMin!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "RhythmSort.Api";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "RhythmSort.Client";
var jwtExpireMinutes = int.TryParse(builder.Configuration["Jwt:ExpireMinutes"], out var mins) ? mins : 10080;

builder.Services.AddDbContext<AppDbContext>(opt =>
{
    if (isSqlite)
    {
        opt.UseSqlite(sqliteConnStr);
    }
    else
    {
        opt.UseNpgsql(connStr);
    }
});
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddAuthorization();

var app = builder.Build();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();

// Создание таблиц при первом запуске и базовых пользователей/треков
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
    db.Database.EnsureCreated();

    // Безопасное добавление столбца FileHash для существующих таблиц PostgreSQL
    if (!isSqlite)
    {
        try
        {
            db.Database.ExecuteSqlRaw("""ALTER TABLE "Tracks" ADD COLUMN IF NOT EXISTS "FileHash" text NOT NULL DEFAULT '';""");
        }
        catch
        {
            // Игнорируем, если БД не поддерживает или колонка уже создана
        }
    }

    var adminId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    var creatorId = Guid.Parse("22222222-2222-2222-2222-222222222222");
    var guestId = Guid.Parse("33333333-3333-3333-3333-333333333333");

    var seedUsers = new (Guid Id, string Username, string DefaultPass, string Role)[]
    {
        (adminId, "admin", "admin123", Roles.Admin),
        (creatorId, "creator", "creator123", Roles.Creator),
        (guestId, "guest", "guest123", Roles.Guest)
    };

    bool usersChanged = false;
    foreach (var seed in seedUsers)
    {
        var existing = db.Users.FirstOrDefault(u => u.Id == seed.Id || u.Username == seed.Username);
        if (existing is null)
        {
            var user = new User
            {
                Id = seed.Id,
                Username = seed.Username,
                Role = seed.Role
            };
            user.PasswordHash = hasher.HashPassword(user, seed.DefaultPass);
            db.Users.Add(user);
            usersChanged = true;
        }
        else if (existing.PasswordHash == "dev-hash" || string.IsNullOrWhiteSpace(existing.PasswordHash))
        {
            existing.PasswordHash = hasher.HashPassword(existing, seed.DefaultPass);
            usersChanged = true;
        }
    }

    if (usersChanged)
    {
        db.SaveChanges();
    }

    var track1Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1");
    var track2Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2");
    var track3Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3");
    var track4Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa4");
    var track5Id = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa5");

    var seedTracks = new[]
    {
        new Track
        {
            Id = track1Id,
            Title = "Type London",
            Artist = "Onda Andar",
            Bpm = 103.4f,
            DurationSeconds = 173f,
            AudioUrl = "/uploads/tracks/TypeLondon.mp3",
            FileHash = "seed-type-london-1",
            UploadedByUserId = creatorId
        },
        new Track
        {
            Id = track2Id,
            Title = "Type London (Practice 120 BPM)",
            Artist = "Onda Andar",
            Bpm = 120f,
            DurationSeconds = 173f,
            AudioUrl = "/uploads/tracks/TypeLondon.mp3",
            FileHash = "seed-type-london-2",
            UploadedByUserId = adminId
        },
        new Track
        {
            Id = track3Id,
            Title = "Factory Shift",
            Artist = "KOT-95",
            Bpm = 95f,
            DurationSeconds = 40f,
            AudioUrl = "/uploads/tracks/FactoryShift95.wav",
            FileHash = "seed-factory-shift-95",
            UploadedByUserId = creatorId
        },
        new Track
        {
            Id = track4Id,
            Title = "Conveyor Rush",
            Artist = "Press Unit",
            Bpm = 128f,
            DurationSeconds = 38f,
            AudioUrl = "/uploads/tracks/ConveyorRush128.wav",
            FileHash = "seed-conveyor-rush-128",
            UploadedByUserId = creatorId
        },
        new Track
        {
            Id = track5Id,
            Title = "Scrapyard Overdrive",
            Artist = "Igor & The Presses",
            Bpm = 145f,
            DurationSeconds = 36f,
            AudioUrl = "/uploads/tracks/ScrapyardOverdrive145.wav",
            FileHash = "seed-scrapyard-overdrive-145",
            UploadedByUserId = adminId
        }
    };

    bool trackAdded = false;
    foreach (var t in seedTracks)
    {
        if (!db.Tracks.Any(x => x.Id == t.Id))
        {
            db.Tracks.Add(t);
            trackAdded = true;
        }
    }

    if (trackAdded)
    {
        db.SaveChanges();
    }

    var beatmapId = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1");
    if (!db.Beatmaps.Any(b => b.Id == beatmapId) && db.Tracks.Any(t => t.Id == track1Id))
    {
        db.Beatmaps.Add(new Beatmap
        {
            Id = beatmapId,
            TrackId = track1Id,
            Difficulty = "Normal",
            SpawnDataJson = "[]",
            CreatorId = creatorId
        });
        db.SaveChanges();
    }
}

string GenerateJwtToken(User user)
{
    var claims = new[]
    {
        new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Username),
        new Claim(ClaimTypes.Role, user.Role)
    };

    var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));
    var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var token = new JwtSecurityToken(
        issuer: jwtIssuer,
        audience: jwtAudience,
        claims: claims,
        expires: DateTime.UtcNow.AddMinutes(jwtExpireMinutes),
        signingCredentials: creds
    );

    return new JwtSecurityTokenHandler().WriteToken(token);
}

static async Task<User?> ResolveUser(HttpContext ctx, AppDbContext db, CancellationToken ct)
{
    var idStr = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? ctx.User.FindFirstValue(JwtRegisteredClaimNames.Sub);
    if (!Guid.TryParse(idStr, out var userId))
    {
        return null;
    }

    return await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
}

// ---------- AUTH ----------

app.MapPost("/api/auth/register", async (RegisterDto dto, AppDbContext db, IPasswordHasher<User> hasher, CancellationToken ct) =>
{
    var username = (dto.Username ?? "").Trim();
    var password = dto.Password ?? "";

    if (username.Length < 3 || username.Length > 32)
        return Results.BadRequest("Имя пользователя должно быть от 3 до 32 символов.");

    if (password.Length < 4)
        return Results.BadRequest("Пароль должен содержать минимум 4 символа.");

    var exists = await db.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower(), ct);
    if (exists)
        return Results.Conflict("Пользователь с таким именем уже существует.");

    var user = new User
    {
        Username = username,
        Role = Roles.Creator
    };
    user.PasswordHash = hasher.HashPassword(user, password);

    db.Users.Add(user);
    await db.SaveChangesAsync(ct);

    var token = GenerateJwtToken(user);
    return Results.Created($"/api/users/{user.Id}", new AuthResponseDto(
        token,
        new UserProfileDto(user.Id, user.Username, user.Role)
    ));
});

app.MapPost("/api/auth/login", async (LoginDto dto, AppDbContext db, IPasswordHasher<User> hasher, CancellationToken ct) =>
{
    var username = (dto.Username ?? "").Trim();
    var password = dto.Password ?? "";

    if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
        return Results.BadRequest("Укажите имя пользователя и пароль.");

    var user = await db.Users.FirstOrDefaultAsync(u => u.Username.ToLower() == username.ToLower(), ct);
    if (user is null)
        return Results.Unauthorized();

    var verification = hasher.VerifyHashedPassword(user, user.PasswordHash, password);
    if (verification == PasswordVerificationResult.Failed)
        return Results.Unauthorized();

    if (verification == PasswordVerificationResult.SuccessRehashNeeded)
    {
        user.PasswordHash = hasher.HashPassword(user, password);
        await db.SaveChangesAsync(ct);
    }

    var token = GenerateJwtToken(user);
    return Results.Ok(new AuthResponseDto(
        token,
        new UserProfileDto(user.Id, user.Username, user.Role)
    ));
});

app.MapGet("/api/auth/me", async (HttpContext ctx, AppDbContext db, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();

    return Results.Ok(new UserProfileDto(user.Id, user.Username, user.Role));
}).RequireAuthorization();

// ---------- TRACKS ----------

app.MapGet("/api/tracks", async (AppDbContext db, CancellationToken ct) =>
{
    var tracks = await db.Tracks
        .AsNoTracking()
        .OrderByDescending(t => t.CreatedAt)
        .ToListAsync(ct);

    var userNames = await db.Users
        .AsNoTracking()
        .ToDictionaryAsync(u => u.Id, u => u.Username, ct);

    var beatmapCounts = await db.Beatmaps
        .AsNoTracking()
        .GroupBy(b => b.TrackId)
        .Select(g => new { TrackId = g.Key, Count = g.Count() })
        .ToDictionaryAsync(x => x.TrackId, x => x.Count, ct);

    var items = tracks.Select(t => new
    {
        t.Id,
        t.Title,
        t.Artist,
        t.Bpm,
        t.DurationSeconds,
        t.AudioUrl,
        t.FileHash,
        t.UploadedByUserId,
        UploaderName = t.UploadedByUserId.HasValue && userNames.TryGetValue(t.UploadedByUserId.Value, out var name)
            ? name
            : "System",
        BeatmapCount = beatmapCounts.TryGetValue(t.Id, out var cnt) ? cnt : 0,
        t.CreatedAt
    });

    return Results.Ok(new { items });
});

app.MapPost("/api/tracks", async (HttpContext ctx, AppDbContext db, IWebHostEnvironment env, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();
    if (user.Role is not (Roles.Creator or Roles.Admin)) return Results.Forbid();

    var form = await ctx.Request.ReadFormAsync(ct);
    var file = form.Files.GetFile("File");
    if (file is null || file.Length == 0)
        return Results.BadRequest("Аудиофайл не передан.");

    var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
    if (ext is not (".mp3" or ".ogg" or ".wav"))
        return Results.BadRequest("Поддерживаются только .mp3, .ogg и .wav.");

    // Вычисляем SHA-256 хэш файла для защиты от дублей
    string fileHash;
    await using (var shaStream = file.OpenReadStream())
    {
        var hashBytes = await SHA256.HashDataAsync(shaStream, ct);
        fileHash = Convert.ToHexString(hashBytes).ToLowerInvariant();
    }

    var duplicate = await db.Tracks.AsNoTracking().FirstOrDefaultAsync(t => t.FileHash == fileHash, ct);
    if (duplicate is not null)
    {
        return Results.Conflict($"Такой аудиофайл уже загружен в трек «{duplicate.Title}».");
    }

    var uploadDir = Path.Combine(env.WebRootPath ?? "wwwroot", "uploads", "tracks");
    Directory.CreateDirectory(uploadDir);

    var fileName = $"{Guid.NewGuid()}{ext}";
    await using (var fs = File.Create(Path.Combine(uploadDir, fileName)))
    {
        await file.CopyToAsync(fs, ct);
    }

    var track = new Track
    {
        Title = form["Title"].ToString().Trim(),
        Artist = form["Artist"].ToString().Trim(),
        Bpm = float.TryParse(form["Bpm"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var bpm) ? bpm : 120f,
        DurationSeconds = float.TryParse(form["DurationSeconds"], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dur) ? dur : 0f,
        AudioUrl = $"/uploads/tracks/{fileName}",
        FileHash = fileHash,
        UploadedByUserId = user.Id
    };

    db.Tracks.Add(track);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/api/tracks/{track.Id}", track);
}).RequireAuthorization();

app.MapPut("/api/tracks/{id:guid}", async (Guid id, UpdateTrackDto dto, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();

    var track = await db.Tracks.FirstOrDefaultAsync(t => t.Id == id, ct);
    if (track is null) return Results.NotFound();

    bool canEdit = user.Role == Roles.Admin || (user.Role == Roles.Creator && track.UploadedByUserId == user.Id);
    if (!canEdit) return Results.Forbid();

    track.Title = dto.Title.Trim();
    track.Artist = dto.Artist.Trim();
    track.Bpm = dto.Bpm;

    await db.SaveChangesAsync(ct);
    return Results.NoContent();
}).RequireAuthorization();

app.MapDelete("/api/tracks/{id:guid}", async (Guid id, HttpContext ctx, AppDbContext db, IWebHostEnvironment env, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();

    var track = await db.Tracks.FirstOrDefaultAsync(t => t.Id == id, ct);
    if (track is null) return Results.NotFound();

    bool canDelete = user.Role == Roles.Admin || (user.Role == Roles.Creator && track.UploadedByUserId == user.Id);
    if (!canDelete) return Results.Forbid();

    var relatedBeatmaps = await db.Beatmaps.Where(b => b.TrackId == id).ToListAsync(ct);
    var beatmapIds = relatedBeatmaps.Select(b => b.Id).ToList();
    if (beatmapIds.Count > 0)
    {
        var relatedResults = await db.GameResults.Where(r => beatmapIds.Contains(r.BeatmapId)).ToListAsync(ct);
        db.GameResults.RemoveRange(relatedResults);
        db.Beatmaps.RemoveRange(relatedBeatmaps);
    }

    db.Tracks.Remove(track);
    await db.SaveChangesAsync(ct);

    // Удаляем файл с диска, если на него больше нет ссылок
    if (!string.IsNullOrWhiteSpace(track.AudioUrl) && !await db.Tracks.AnyAsync(t => t.AudioUrl == track.AudioUrl, ct))
    {
        var relative = track.AudioUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullPath = Path.Combine(env.WebRootPath ?? "wwwroot", relative);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }
    }

    return Results.NoContent();
}).RequireAuthorization();

// ---------- BEATMAPS ----------

app.MapGet("/api/beatmaps", async (Guid? trackId, AppDbContext db, CancellationToken ct) =>
{
    var query = db.Beatmaps.AsNoTracking().AsQueryable();
    if (trackId.HasValue) query = query.Where(b => b.TrackId == trackId.Value);

    var items = await query.OrderByDescending(b => b.CreatedAt).ToListAsync(ct);
    return Results.Ok(new { items });
});

app.MapPost("/api/beatmaps", async (CreateBeatmapDto dto, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();
    if (user.Role is not (Roles.Creator or Roles.Admin)) return Results.Forbid();

    var beatmap = new Beatmap
    {
        TrackId = dto.TrackId,
        Difficulty = string.IsNullOrWhiteSpace(dto.Difficulty) ? "Normal" : dto.Difficulty.Trim(),
        SpawnDataJson = string.IsNullOrWhiteSpace(dto.SpawnDataJson) ? "[]" : dto.SpawnDataJson,
        CreatorId = user.Id
    };

    db.Beatmaps.Add(beatmap);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/api/beatmaps/{beatmap.Id}", beatmap);
}).RequireAuthorization();

app.MapPut("/api/beatmaps/{id:guid}", async (Guid id, UpdateBeatmapDto dto, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();

    var beatmap = await db.Beatmaps.FirstOrDefaultAsync(b => b.Id == id, ct);
    if (beatmap is null) return Results.NotFound();

    bool canEdit = user.Role == Roles.Admin || (user.Role == Roles.Creator && beatmap.CreatorId == user.Id);
    if (!canEdit) return Results.Forbid();

    beatmap.Difficulty = dto.Difficulty;
    beatmap.SpawnDataJson = dto.SpawnDataJson;

    await db.SaveChangesAsync(ct);
    return Results.NoContent();
}).RequireAuthorization();

// ---------- RESULTS & LEADERBOARD ----------

app.MapPost("/api/results", async (CreateResultDto dto, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
{
    var user = await ResolveUser(ctx, db, ct);
    if (user is null) return Results.Unauthorized();

    var beatmapId = dto.BeatmapId;
    if (beatmapId == Guid.Empty && dto.TrackId.HasValue)
    {
        var diff = string.IsNullOrWhiteSpace(dto.Difficulty) ? "Normal" : dto.Difficulty;
        var found = await db.Beatmaps.FirstOrDefaultAsync(b => b.TrackId == dto.TrackId.Value && b.Difficulty == diff, ct)
                    ?? await db.Beatmaps.FirstOrDefaultAsync(b => b.TrackId == dto.TrackId.Value, ct);
        if (found is not null)
        {
            beatmapId = found.Id;
        }
        else
        {
            var autoMap = new Beatmap
            {
                TrackId = dto.TrackId.Value,
                Difficulty = diff,
                SpawnDataJson = "[]",
                CreatorId = user.Id
            };
            db.Beatmaps.Add(autoMap);
            await db.SaveChangesAsync(ct);
            beatmapId = autoMap.Id;
        }
    }

    if (beatmapId == Guid.Empty)
        return Results.BadRequest("Не указан BeatmapId или TrackId.");

    var result = new GameResult
    {
        UserId = user.Id,
        BeatmapId = beatmapId,
        Score = dto.Score,
        Accuracy = dto.Accuracy,
        MaxCombo = dto.MaxCombo
    };

    db.GameResults.Add(result);
    await db.SaveChangesAsync(ct);
    return Results.Created($"/api/results/{result.Id}", result);
}).RequireAuthorization();

app.MapGet("/api/results/leaderboard", async (Guid trackId, string? difficulty, int? limit, HttpContext ctx, AppDbContext db, CancellationToken ct) =>
{
    int takeCount = Math.Clamp(limit ?? 10, 1, 50);

    var beatmapQuery = db.Beatmaps.AsNoTracking().Where(b => b.TrackId == trackId);
    if (!string.IsNullOrWhiteSpace(difficulty))
    {
        beatmapQuery = beatmapQuery.Where(b => b.Difficulty == difficulty);
    }

    var beatmapIds = await beatmapQuery.Select(b => b.Id).ToListAsync(ct);
    if (beatmapIds.Count == 0)
    {
        return Results.Ok(new { items = Array.Empty<object>(), personalBest = (object?)null });
    }

    var topResults = await db.GameResults
        .AsNoTracking()
        .Where(r => beatmapIds.Contains(r.BeatmapId))
        .OrderByDescending(r => r.Score)
        .ThenByDescending(r => r.Accuracy)
        .Take(takeCount)
        .Select(r => new
        {
            r.Id,
            r.UserId,
            Username = r.User != null ? r.User.Username : "Player",
            r.Score,
            r.Accuracy,
            r.MaxCombo,
            r.PlayedAt
        })
        .ToListAsync(ct);

    object? personalBest = null;
    var currentUser = await ResolveUser(ctx, db, ct);
    if (currentUser is not null)
    {
        personalBest = await db.GameResults
            .AsNoTracking()
            .Where(r => beatmapIds.Contains(r.BeatmapId) && r.UserId == currentUser.Id)
            .OrderByDescending(r => r.Score)
            .Select(r => new
            {
                r.Id,
                r.UserId,
                Username = currentUser.Username,
                r.Score,
                r.Accuracy,
                r.MaxCombo,
                r.PlayedAt
            })
            .FirstOrDefaultAsync(ct);
    }

    return Results.Ok(new { items = topResults, personalBest });
});

app.Run();

// ---------- МОДЕЛИ И КОНТЕКСТ ----------
static class Roles
{
    public const string Guest = "Guest";
    public const string Creator = "Creator";
    public const string Admin = "Admin";
}

public class User
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Username { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string Role { get; set; } = Roles.Guest;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Track
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string Artist { get; set; } = "";
    public float Bpm { get; set; } = 120f;
    public float DurationSeconds { get; set; }
    public string AudioUrl { get; set; } = "";
    public string FileHash { get; set; } = "";
    public Guid? UploadedByUserId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class Beatmap
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TrackId { get; set; }
    public Track? Track { get; set; }
    public string Difficulty { get; set; } = "Normal";
    public string SpawnDataJson { get; set; } = "[]";
    public Guid? CreatorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class GameResult
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public Guid BeatmapId { get; set; }
    public Beatmap? Beatmap { get; set; }
    public int Score { get; set; }
    public float Accuracy { get; set; }
    public int MaxCombo { get; set; }
    public DateTimeOffset PlayedAt { get; set; } = DateTimeOffset.UtcNow;
}

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Track> Tracks => Set<Track>();
    public DbSet<Beatmap> Beatmaps => Set<Beatmap>();
    public DbSet<GameResult> GameResults => Set<GameResult>();
}

public record RegisterDto(string Username, string Password);
public record LoginDto(string Username, string Password);
public record UserProfileDto(Guid Id, string Username, string Role);
public record AuthResponseDto(string Token, UserProfileDto User);
public record UpdateTrackDto(string Title, string Artist, float Bpm);
public record CreateBeatmapDto(Guid TrackId, string Difficulty, string SpawnDataJson);
public record UpdateBeatmapDto(string Difficulty, string SpawnDataJson);
public record CreateResultDto(Guid BeatmapId, Guid? TrackId, string? Difficulty, int Score, float Accuracy, int MaxCombo);
