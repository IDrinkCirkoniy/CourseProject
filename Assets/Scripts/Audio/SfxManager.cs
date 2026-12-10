using System.Collections.Generic;
using UnityEngine;

public enum CatReactionType
{
    Happy,
    Miss,
    Victory,
    Defeat
}

public class SfxManager : MonoBehaviour
{
    public static SfxManager Instance { get; private set; }

    [Header("Настройки пула")]
    [SerializeField] private int poolSize = 10;
    [Range(0f, 1f)] [SerializeField] private float sfxVolume = 0.85f;

    [Header("Звуковые клипы (опционально)")]
    [SerializeField] private AudioClip laneSwitchClip;
    [SerializeField] private AudioClip pressImpactClip;
    [SerializeField] private AudioClip pressEmptyClip;
    [SerializeField] private AudioClip plasticCrushClip;
    [SerializeField] private AudioClip cardboardCrushClip;
    [SerializeField] private AudioClip metalCrushClip;
    [SerializeField] private AudioClip missClip;
    [SerializeField] private AudioClip uiClickClip;
    [SerializeField] private AudioClip catHappyClip;
    [SerializeField] private AudioClip catMissClip;
    [SerializeField] private AudioClip catVictoryClip;
    [SerializeField] private AudioClip catDefeatClip;

    private readonly List<AudioSource> sourcePool = new List<AudioSource>();
    private int nextSourceIndex;

    public float SfxVolume => sfxVolume;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else if (Instance != this)
        {
            Destroy(this);
            return;
        }

        sfxVolume = PlayerPrefs.GetFloat("SfxVolume", sfxVolume);
        InitializePool(poolSize);
    }

    public void InitializePool(int count)
    {
        if (sourcePool.Count > 0)
        {
            return;
        }

        int safeCount = Mathf.Clamp(count, 4, 24);
        for (int i = 0; i < safeCount; i++)
        {
            GameObject child = new GameObject($"SfxChannel_{i}");
            child.transform.SetParent(transform);
            AudioSource src = child.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = sfxVolume;
            sourcePool.Add(src);
        }
    }

    public void SetSfxVolume(float volume)
    {
        sfxVolume = Mathf.Clamp01(volume);
        PlayerPrefs.SetFloat("SfxVolume", sfxVolume);

        for (int i = 0; i < sourcePool.Count; i++)
        {
            if (sourcePool[i] != null)
            {
                sourcePool[i].volume = sfxVolume;
            }
        }
    }

    public void PlayLaneSwitch(int laneIndex)
    {
        float pitch = 0.92f + Mathf.Clamp(laneIndex, 0, 2) * 0.08f;
        PlayOneShot(laneSwitchClip, 0.7f, pitch);
    }

    public void PlayPressHit(HitJudgement judgement, TrashType trashType)
    {
        float pitch = judgement == HitJudgement.Perfect ? 1.05f : 0.95f;
        PlayOneShot(pressImpactClip, 0.9f, pitch);

        AudioClip materialClip = trashType switch
        {
            TrashType.Plastic => plasticCrushClip,
            TrashType.Cardboard => cardboardCrushClip,
            TrashType.Metal => metalCrushClip,
            _ => null
        };

        PlayOneShot(materialClip, 0.85f, Random.Range(0.95f, 1.06f));
    }

    public void PlayPressEmpty()
    {
        PlayOneShot(pressEmptyClip, 0.65f, 0.9f);
    }

    public void PlayMiss()
    {
        PlayOneShot(missClip, 0.8f, 1.0f);
    }

    public void PlayCatReaction(CatReactionType reactionType)
    {
        AudioClip clip = reactionType switch
        {
            CatReactionType.Happy => catHappyClip,
            CatReactionType.Miss => catMissClip,
            CatReactionType.Victory => catVictoryClip,
            CatReactionType.Defeat => catDefeatClip,
            _ => null
        };

        PlayOneShot(clip, 0.85f, 1.0f);
    }

    public void PlayUiClick()
    {
        PlayOneShot(uiClickClip, 0.6f, 1.0f);
    }

    private void PlayOneShot(AudioClip clip, float volumeScale, float pitch)
    {
        if (clip == null || sourcePool.Count == 0 || sfxVolume <= 0.001f)
        {
            return;
        }

        AudioSource src = sourcePool[nextSourceIndex];
        nextSourceIndex = (nextSourceIndex + 1) % sourcePool.Count;

        if (src == null)
        {
            return;
        }

        src.pitch = pitch;
        src.volume = sfxVolume;
        src.PlayOneShot(clip, volumeScale);
    }
}
