-- Скрипт добавления базовых пользователей в PostgreSQL (rhythm_sort_db)
-- Можно запускать повторно — дубликаты пропускаются.

INSERT INTO "Users" ("Id", "Username", "PasswordHash", "Role", "CreatedAt")
VALUES
    ('11111111-1111-1111-1111-111111111111', 'admin', 'dev-hash', 'Admin', NOW()),
    ('22222222-2222-2222-2222-222222222222', 'creator', 'dev-hash', 'Creator', NOW()),
    ('33333333-3333-3333-3333-333333333333', 'guest', 'dev-hash', 'Guest', NOW())
ON CONFLICT ("Id") DO NOTHING;

SELECT "Id", "Username", "Role" FROM "Users" ORDER BY "Role";
