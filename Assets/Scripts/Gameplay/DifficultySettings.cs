using UnityEngine;

[CreateAssetMenu(fileName = "DifficultySettings", menuName = "RhythmSort/Difficulty Settings")]
public class DifficultySettings : ScriptableObject
{
    [Header("Идентификация")]
    public DifficultyPreset preset = DifficultyPreset.Normal;
    public string difficultyName = "Normal";

    [Header("Параметры генерации")]
    [Tooltip("Минимальный интервал между нотами в долях бита")]
    public float minBeatInterval = 1.0f;
    [Tooltip("Шаг квантования сетки (1 = целый бит, 0.5 = 1/2, 0.25 = 1/4)")]
    public float quantizeStep = 0.5f;
    [Tooltip("Вероятность смены линии на соседней ноте")]
    [Range(0f, 1f)] public float laneSwitchChance = 0.6f;

    [Header("Окна тайминга (в долях бита)")]
    public float perfectWindow = 0.22f;
    public float goodWindow = 0.45f;
    public float badWindow = 0.75f;

    [Header("Движение и очки")]
    public float defaultBeatsToTarget = 4f;
    public float scoreMultiplier = 1f;

    public static DifficultySettings CreateRuntimeDefault(DifficultyPreset preset)
    {
        DifficultySettings settings = CreateInstance<DifficultySettings>();
        settings.preset = preset;

        switch (preset)
        {
            case DifficultyPreset.Easy:
                settings.difficultyName = "Easy";
                settings.minBeatInterval = 2.0f;
                settings.quantizeStep = 1.0f;
                settings.laneSwitchChance = 0.40f;
                settings.perfectWindow = 0.30f;
                settings.goodWindow = 0.55f;
                settings.badWindow = 0.85f;
                settings.defaultBeatsToTarget = 5f;
                settings.scoreMultiplier = 0.8f;
                break;

            case DifficultyPreset.Hard:
                settings.difficultyName = "Hard";
                settings.minBeatInterval = 0.5f;
                settings.quantizeStep = 0.25f;
                settings.laneSwitchChance = 0.78f;
                settings.perfectWindow = 0.16f;
                settings.goodWindow = 0.34f;
                settings.badWindow = 0.60f;
                settings.defaultBeatsToTarget = 3.25f;
                settings.scoreMultiplier = 1.25f;
                break;

            default:
                settings.difficultyName = "Normal";
                settings.minBeatInterval = 1.0f;
                settings.quantizeStep = 0.5f;
                settings.laneSwitchChance = 0.60f;
                settings.perfectWindow = 0.22f;
                settings.goodWindow = 0.45f;
                settings.badWindow = 0.75f;
                settings.defaultBeatsToTarget = 4f;
                settings.scoreMultiplier = 1.0f;
                break;
        }

        return settings;
    }
}
