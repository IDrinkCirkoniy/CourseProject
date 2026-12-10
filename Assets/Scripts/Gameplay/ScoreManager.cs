using System;
using UnityEngine;

public class ScoreManager : MonoBehaviour
{
    public static ScoreManager Instance { get; private set; }

    public event Action<ScoreSnapshot> OnScoreUpdated;
    public event Action<int> OnComboMilestone;
    public event Action OnComboBroken;

    private int score;
    private int combo;
    private int maxCombo;
    private int perfectCount;
    private int goodCount;
    private int badCount;
    private int missCount;
    private int emptyCount;
    private int totalNotes;
    private float difficultyMultiplier = 1f;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
        }
    }

    public void ResetSession(int totalNotesCount, float scoreMultiplier = 1f)
    {
        score = 0;
        combo = 0;
        maxCombo = 0;
        perfectCount = 0;
        goodCount = 0;
        badCount = 0;
        missCount = 0;
        emptyCount = 0;
        totalNotes = Mathf.Max(0, totalNotesCount);
        difficultyMultiplier = Mathf.Max(0.1f, scoreMultiplier);

        OnScoreUpdated?.Invoke(GetSnapshot());
    }

    public void RegisterJudgement(HitJudgement judgement)
    {
        int previousCombo = combo;

        switch (judgement)
        {
            case HitJudgement.Perfect:
                perfectCount++;
                combo++;
                AddPoints(300);
                break;

            case HitJudgement.Good:
                goodCount++;
                combo++;
                AddPoints(150);
                break;

            case HitJudgement.Bad:
                badCount++;
                combo = 0;
                AddPoints(50);
                break;

            case HitJudgement.Miss:
                missCount++;
                combo = 0;
                break;

            case HitJudgement.Empty:
                emptyCount++;
                combo = 0;
                break;
        }

        if (combo > maxCombo)
        {
            maxCombo = combo;
        }

        if (previousCombo >= 5 && combo == 0)
        {
            OnComboBroken?.Invoke();
        }
        else if (combo > 0 && (combo == 10 || combo == 25 || (combo > 25 && combo % 25 == 0)))
        {
            OnComboMilestone?.Invoke(combo);
        }

        OnScoreUpdated?.Invoke(GetSnapshot());
    }

    private void AddPoints(int basePoints)
    {
        int multiplier = 1 + (combo / 10);
        score += Mathf.RoundToInt(basePoints * multiplier * difficultyMultiplier);
    }

    public float GetAccuracyPercent()
    {
        int judgedHits = perfectCount + goodCount + badCount + missCount;
        if (judgedHits <= 0)
        {
            return 100f;
        }

        float weighted = (perfectCount * 1.0f) + (goodCount * 0.65f) + (badCount * 0.25f);
        return Mathf.Clamp((weighted / judgedHits) * 100f, 0f, 100f);
    }

    public string GetRank()
    {
        float acc = GetAccuracyPercent();
        if (acc >= 95f && missCount == 0) return "S";
        if (acc >= 90f) return "A";
        if (acc >= 80f) return "B";
        if (acc >= 65f) return "C";
        return "D";
    }

    public ScoreSnapshot GetSnapshot()
    {
        return new ScoreSnapshot
        {
            score = score,
            combo = combo,
            maxCombo = maxCombo,
            perfectCount = perfectCount,
            goodCount = goodCount,
            badCount = badCount,
            missCount = missCount,
            emptyCount = emptyCount,
            totalNotes = totalNotes,
            accuracyPercent = GetAccuracyPercent(),
            rank = GetRank(),
            multiplier = 1 + (combo / 10)
        };
    }

    public GameResultPayload CreateResultSnapshot(string beatmapId, string trackId = "", string difficulty = "Normal")
    {
        return new GameResultPayload
        {
            beatmapId = beatmapId ?? "",
            trackId = trackId ?? "",
            difficulty = string.IsNullOrWhiteSpace(difficulty) ? "Normal" : difficulty,
            score = score,
            accuracy = GetAccuracyPercent(),
            maxCombo = maxCombo,
            perfectCount = perfectCount,
            goodCount = goodCount,
            badCount = badCount,
            missCount = missCount,
            rank = GetRank()
        };
    }
}
