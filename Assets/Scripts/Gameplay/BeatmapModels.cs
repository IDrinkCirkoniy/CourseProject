using System;
using System.Collections.Generic;

public enum HitJudgement
{
    Perfect,
    Good,
    Bad,
    Miss,
    Empty
}

public enum TrashState
{
    Moving,
    Crushed,
    Missed,
    Pooled
}

public enum DifficultyPreset
{
    Easy,
    Normal,
    Hard
}

[Serializable]
public class BeatmapData
{
    public string id = "";
    public string trackId = "";
    public string difficulty = "Normal";
    public float bpm = 120f;
    public float firstBeatOffset = 0f;
    public List<TrashSpawnData> notes = new List<TrashSpawnData>();
}

[Serializable]
public struct ScoreSnapshot
{
    public int score;
    public int combo;
    public int maxCombo;
    public int perfectCount;
    public int goodCount;
    public int badCount;
    public int missCount;
    public int emptyCount;
    public int totalNotes;
    public float accuracyPercent;
    public string rank;
    public int multiplier;
}

[Serializable]
public class GameResultPayload
{
    public string beatmapId;
    public string trackId;
    public string difficulty;
    public int score;
    public float accuracy;
    public int maxCombo;
    public int perfectCount;
    public int goodCount;
    public int badCount;
    public int missCount;
    public string rank;
}
