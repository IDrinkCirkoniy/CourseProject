-- Скрипт добавления тестовых треков и карты ритма в PostgreSQL (rhythm_sort_db)

INSERT INTO "Tracks" ("Id", "Title", "Artist", "Bpm", "DurationSeconds", "AudioUrl", "FileHash", "UploadedByUserId", "CreatedAt")
VALUES
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', 'Type London', 'Onda Andar', 103.4, 173, '/uploads/tracks/TypeLondon.mp3', 'seed-type-london-1', '22222222-2222-2222-2222-222222222222', NOW()),
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa2', 'Type London (Practice 120 BPM)', 'Onda Andar', 120.0, 173, '/uploads/tracks/TypeLondon.mp3', 'seed-type-london-2', '11111111-1111-1111-1111-111111111111', NOW()),
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa3', 'Factory Shift', 'KOT-95', 95.0, 40, '/uploads/tracks/FactoryShift95.wav', 'seed-factory-shift-95', '22222222-2222-2222-2222-222222222222', NOW()),
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa4', 'Conveyor Rush', 'Press Unit', 128.0, 38, '/uploads/tracks/ConveyorRush128.wav', 'seed-conveyor-rush-128', '22222222-2222-2222-2222-222222222222', NOW()),
    ('aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa5', 'Scrapyard Overdrive', 'Igor & The Presses', 145.0, 36, '/uploads/tracks/ScrapyardOverdrive145.wav', 'seed-scrapyard-overdrive-145', '11111111-1111-1111-1111-111111111111', NOW())
ON CONFLICT ("Id") DO NOTHING;

INSERT INTO "Beatmaps" ("Id", "TrackId", "Difficulty", "SpawnDataJson", "CreatorId", "CreatedAt")
VALUES
    ('bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbb1', 'aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaa1', 'Normal', '[]', '22222222-2222-2222-2222-222222222222', NOW())
ON CONFLICT ("Id") DO NOTHING;

SELECT "Id", "Title", "Artist", "Bpm", "AudioUrl" FROM "Tracks" ORDER BY "CreatedAt" DESC;
