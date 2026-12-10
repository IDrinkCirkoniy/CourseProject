using System.Collections.Generic;
using UnityEngine;

[System.Serializable]
public struct TrashSpawnData
{
    public TrashType type;
    public float beatToSpawn;
    public int visualVariantIndex;
}

public class TrashSpawner : MonoBehaviour
{
    public GameObject[] trashPrefabs;   // 0 - пластик, 1 - картон, 2 - металл (фолбэк для пула)
    public Transform[] laneSpawnPoints;
    public Transform[] laneHitPoints;

    [SerializeField] private TrashObjectPool objectPool;

    public float beatsToTarget = 4f;
    public bool isSpawningActive = false;

    [Header("Список спавна (Уровень)")]
    public List<TrashSpawnData> levelWave = new List<TrashSpawnData>();

    private int spawnedIndex = 0;
    private BeatmapData activeBeatmap;

    private void Awake()
    {
        EnsurePool();
    }

    private void Start()
    {
        if (levelWave.Count == 0)
        {
            GenerateTestWave();
        }
    }

    private void EnsurePool()
    {
        if (objectPool == null)
        {
            objectPool = FindAnyObjectByType<TrashObjectPool>();
        }

        if (objectPool == null)
        {
            GameObject poolObj = new GameObject("TrashObjectPool");
            poolObj.transform.SetParent(transform.parent);
            objectPool = poolObj.AddComponent<TrashObjectPool>();
        }

        objectPool.EnsureConfiguredFromFallbackPrefabs(trashPrefabs);
    }

    private void Update()
    {
        if (!isSpawningActive || Conductor.Instance == null || !Conductor.Instance.isPlaying || Conductor.Instance.isPaused)
        {
            return;
        }

        float currentBeat = Conductor.Instance.songPositionInBeats;

        while (spawnedIndex < levelWave.Count &&
               currentBeat >= levelWave[spawnedIndex].beatToSpawn - beatsToTarget)
        {
            SpawnTrashFromData(levelWave[spawnedIndex]);
            spawnedIndex++;
        }
    }

    public void LoadBeatmap(BeatmapData beatmapData, DifficultySettings difficulty = null)
    {
        activeBeatmap = beatmapData;
        levelWave.Clear();

        if (beatmapData != null && beatmapData.notes != null)
        {
            levelWave.AddRange(beatmapData.notes);
            levelWave.Sort((a, b) => a.beatToSpawn.CompareTo(b.beatToSpawn));
        }

        if (difficulty != null && !PlayerPrefs.HasKey("BeatsToTarget"))
        {
            beatsToTarget = difficulty.defaultBeatsToTarget;
        }
    }

    public void ResetAndStartWave()
    {
        EnsurePool();
        ClearSpawnedTrash();
        spawnedIndex = 0;

        if (levelWave.Count == 0)
        {
            GenerateTestWave();
        }

        isSpawningActive = true;
    }

    public void StopWave()
    {
        isSpawningActive = false;
        ClearSpawnedTrash();
    }

    public int GetTotalNotesCount()
    {
        return levelWave != null ? levelWave.Count : 0;
    }

    public string GetActiveBeatmapId()
    {
        return activeBeatmap != null ? activeBeatmap.id : "";
    }

    private void ClearSpawnedTrash()
    {
        if (objectPool != null)
        {
            objectPool.ReleaseAllActive();
        }

        TrashController[] activeTrash = FindObjectsByType<TrashController>();
        foreach (TrashController trash in activeTrash)
        {
            if (trash != null && trash.gameObject.activeInHierarchy)
            {
                trash.ReturnToPoolImmediate();
            }
        }
    }

    private void SpawnTrashFromData(TrashSpawnData data)
    {
        int laneIndex = (int)data.type;

        bool invalidSpawns = laneSpawnPoints == null || laneIndex < 0 || laneIndex >= laneSpawnPoints.Length || laneSpawnPoints[laneIndex] == null;
        bool invalidHits = laneHitPoints == null || laneIndex < 0 || laneIndex >= laneHitPoints.Length || laneHitPoints[laneIndex] == null;

        if (invalidSpawns || invalidHits)
        {
            Debug.LogError($"Точка спавна или точка попадания для линии {laneIndex} не назначена!");
            return;
        }

        EnsurePool();

        TrashController controller = objectPool != null
            ? objectPool.Acquire(data.type, data.visualVariantIndex > 0 ? data.visualVariantIndex : -1)
            : null;

        if (controller == null && trashPrefabs != null && laneIndex < trashPrefabs.Length && trashPrefabs[laneIndex] != null)
        {
            GameObject trashObj = Instantiate(
                trashPrefabs[laneIndex],
                laneSpawnPoints[laneIndex].position,
                Quaternion.identity
            );
            controller = trashObj.GetComponent<TrashController>();
        }

        if (controller != null)
        {
            controller.Initialize(
                data.type,
                data.beatToSpawn,
                laneSpawnPoints[laneIndex].position,
                laneHitPoints[laneIndex].position,
                beatsToTarget,
                objectPool
            );
        }
    }

    private void GenerateTestWave()
    {
        float duration = Conductor.Instance != null && Conductor.Instance.musicSource != null && Conductor.Instance.musicSource.clip != null
            ? Conductor.Instance.musicSource.clip.length
            : 45f;
        float bpm = Conductor.Instance != null ? Conductor.Instance.songBpm : 120f;

        DifficultySettings fallbackSettings = DifficultySettings.CreateRuntimeDefault(DifficultyPreset.Normal);
        BeatmapData generated = BeatmapGenerator.GenerateFallbackWave(duration, bpm, fallbackSettings);
        DestroyImmediate(fallbackSettings);

        levelWave.Clear();
        levelWave.AddRange(generated.notes);
    }
}
