using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class VfxManager : MonoBehaviour
{
    public static VfxManager Instance { get; private set; }

    [Header("Префабы частиц (опционально)")]
    [SerializeField] private ParticleSystem plasticHitVfxPrefab;
    [SerializeField] private ParticleSystem cardboardHitVfxPrefab;
    [SerializeField] private ParticleSystem metalHitVfxPrefab;
    [SerializeField] private ParticleSystem missVfxPrefab;

    [Header("Освещение цеха (опционально)")]
    [SerializeField] private Light[] beatPulseLights;
    [SerializeField] private float baseLightIntensity = 1.2f;
    [SerializeField] private float pulseLightBoost = 0.6f;

    [Header("Настройки всплывающего текста")]
    [SerializeField] private int textPoolSize = 8;
    [SerializeField] private TMP_FontAsset impactFontOverride;

    private readonly Dictionary<ParticleSystem, Queue<ParticleSystem>> particlePools =
        new Dictionary<ParticleSystem, Queue<ParticleSystem>>();
    private readonly Queue<TextMeshPro> floatingTextPool = new Queue<TextMeshPro>();
    private readonly Dictionary<HitJudgement, Material> judgementMaterials = new Dictionary<HitJudgement, Material>();
    private TMP_FontAsset cachedImpactFont;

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

        WarmupPools();
    }

    public void WarmupPools()
    {
        WarmupParticlePrefab(plasticHitVfxPrefab, 4);
        WarmupParticlePrefab(cardboardHitVfxPrefab, 4);
        WarmupParticlePrefab(metalHitVfxPrefab, 4);
        WarmupParticlePrefab(missVfxPrefab, 4);

        if (floatingTextPool.Count == 0)
        {
            TMP_FontAsset font = GetImpactFont();
            BuildJudgementMaterials(font);

            for (int i = 0; i < textPoolSize; i++)
            {
                GameObject go = new GameObject($"FloatingJudgement_{i}");
                go.transform.SetParent(transform);
                TextMeshPro tmp = go.AddComponent<TextMeshPro>();
                if (font != null)
                {
                    tmp.font = font;
                }
                if (judgementMaterials.TryGetValue(HitJudgement.Perfect, out Material defaultMat))
                {
                    tmp.fontSharedMaterial = defaultMat;
                }
                tmp.color = Color.white;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.fontSize = 4.2f;
                tmp.fontStyle = FontStyles.Normal;
                tmp.sortingOrder = 50;
                go.SetActive(false);
                floatingTextPool.Enqueue(tmp);
            }
        }
    }

    private void BuildJudgementMaterials(TMP_FontAsset font)
    {
        if (font == null || font.material == null || judgementMaterials.Count > 0)
        {
            return;
        }

        Shader overlayShader = Shader.Find("TextMeshPro/Mobile/Distance Field - Overlay")
                               ?? Shader.Find("TextMeshPro/Distance Field Overlay");

        CreateJudgementMaterial(HitJudgement.Perfect, font.material, overlayShader, new Color(0.15f, 0.95f, 0.40f, 1f));
        CreateJudgementMaterial(HitJudgement.Good, font.material, overlayShader, new Color(0.20f, 0.80f, 1.00f, 1f));
        CreateJudgementMaterial(HitJudgement.Bad, font.material, overlayShader, new Color(1.00f, 0.65f, 0.10f, 1f));
        CreateJudgementMaterial(HitJudgement.Miss, font.material, overlayShader, new Color(0.95f, 0.18f, 0.18f, 1f));
        CreateJudgementMaterial(HitJudgement.Empty, font.material, overlayShader, new Color(0.55f, 0.55f, 0.55f, 1f));
    }

    private void CreateJudgementMaterial(HitJudgement judgement, Material baseMat, Shader overlayShader, Color outlineColor)
    {
        Material mat = new Material(baseMat);
        if (overlayShader != null)
        {
            mat.shader = overlayShader;
        }
        mat.renderQueue = 4000;

        mat.name = $"FloatingJudgement_{judgement}";
        mat.EnableKeyword("OUTLINE_ON");
        if (mat.HasProperty(ShaderUtilities.ID_FaceColor)) mat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
        if (mat.HasProperty(ShaderUtilities.ID_OutlineColor)) mat.SetColor(ShaderUtilities.ID_OutlineColor, outlineColor);
        if (mat.HasProperty(ShaderUtilities.ID_OutlineWidth)) mat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);

        judgementMaterials[judgement] = mat;
    }

    private TMP_FontAsset GetImpactFont()
    {
        if (impactFontOverride != null) return impactFontOverride;
        if (cachedImpactFont != null) return cachedImpactFont;

        cachedImpactFont = TMP_FontAsset.CreateFontAsset("Impact", "Regular", 64);
        if (cachedImpactFont == null)
        {
            Font osImpact = Font.CreateDynamicFontFromOSFont("Impact", 48);
            if (osImpact != null)
            {
                cachedImpactFont = TMP_FontAsset.CreateFontAsset(osImpact);
            }
        }

        if (cachedImpactFont != null)
        {
            cachedImpactFont.name = "Impact_Runtime_SDF";
        }
        else
        {
            cachedImpactFont = UIStyleHelper.GetCyrillicFontAsset();
        }

        return cachedImpactFont;
    }

    public void SpawnHitEffect(Vector3 worldPosition, HitJudgement judgement, TrashType trashType)
    {
        ParticleSystem prefab = trashType switch
        {
            TrashType.Plastic => plasticHitVfxPrefab,
            TrashType.Cardboard => cardboardHitVfxPrefab,
            TrashType.Metal => metalHitVfxPrefab,
            _ => null
        };

        if (prefab != null)
        {
            SpawnPooledParticle(prefab, worldPosition);
        }

        SpawnFloatingJudgement(worldPosition + new Vector3(0.70f, 1.95f, -0.90f), judgement);
    }

    public void SpawnMissEffect(Vector3 worldPosition)
    {
        if (missVfxPrefab != null)
        {
            SpawnPooledParticle(missVfxPrefab, worldPosition);
        }

        SpawnFloatingJudgement(worldPosition + new Vector3(0.70f, 1.95f, -0.90f), HitJudgement.Miss);
    }

    public void SpawnFloatingJudgement(Vector3 worldPosition, HitJudgement judgement)
    {
        if (floatingTextPool.Count == 0)
        {
            return;
        }

        TextMeshPro tmp = floatingTextPool.Dequeue();
        if (tmp == null)
        {
            return;
        }

        tmp.text = judgement switch
        {
            HitJudgement.Perfect => "ИДЕАЛЬНО",
            HitJudgement.Good => "ХОРОШ",
            HitJudgement.Bad => "ПЛОХ",
            HitJudgement.Miss => "ПРОМАЗАЛ",
            _ => "ПУСТО"
        };

        if (judgementMaterials.TryGetValue(judgement, out Material mat))
        {
            tmp.fontSharedMaterial = mat;
        }
        tmp.color = Color.white;

        tmp.transform.position = worldPosition;
        if (Camera.main != null)
        {
            tmp.transform.rotation = Camera.main.transform.rotation;
        }

        tmp.gameObject.SetActive(true);
        StartCoroutine(AnimateFloatingText(tmp));
    }

    public void PulseAmbientLights(float beatFraction, int comboTier)
    {
        if (beatPulseLights == null || beatPulseLights.Length == 0)
        {
            return;
        }

        float pulse = Mathf.Pow(1f - beatFraction, 3f);
        float tierMultiplier = 1f + Mathf.Clamp(comboTier, 0, 2) * 0.35f;
        float targetIntensity = baseLightIntensity + pulse * pulseLightBoost * tierMultiplier;

        for (int i = 0; i < beatPulseLights.Length; i++)
        {
            if (beatPulseLights[i] != null)
            {
                beatPulseLights[i].intensity = targetIntensity;
            }
        }
    }

    private void WarmupParticlePrefab(ParticleSystem prefab, int count)
    {
        if (prefab == null || particlePools.ContainsKey(prefab))
        {
            return;
        }

        Queue<ParticleSystem> queue = new Queue<ParticleSystem>(count);
        for (int i = 0; i < count; i++)
        {
            ParticleSystem ps = Instantiate(prefab, transform);
            ps.gameObject.SetActive(false);
            queue.Enqueue(ps);
        }
        particlePools[prefab] = queue;
    }

    private void SpawnPooledParticle(ParticleSystem prefab, Vector3 pos)
    {
        if (!particlePools.TryGetValue(prefab, out Queue<ParticleSystem> queue))
        {
            WarmupParticlePrefab(prefab, 3);
            queue = particlePools[prefab];
        }

        ParticleSystem ps = queue.Count > 0 ? queue.Dequeue() : Instantiate(prefab, transform);
        ps.transform.position = pos;
        ps.gameObject.SetActive(true);
        ps.Play();
        StartCoroutine(ReturnParticleAfterPlay(prefab, ps));
    }

    private IEnumerator ReturnParticleAfterPlay(ParticleSystem prefab, ParticleSystem ps)
    {
        yield return new WaitForSeconds(1.2f);
        if (ps != null)
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ps.gameObject.SetActive(false);
            if (particlePools.TryGetValue(prefab, out Queue<ParticleSystem> queue))
            {
                queue.Enqueue(ps);
            }
        }
    }

    private IEnumerator AnimateFloatingText(TextMeshPro tmp)
    {
        float duration = 0.45f;
        float elapsed = 0f;
        Vector3 startPos = tmp.transform.position;
        Color baseColor = tmp.color;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            tmp.transform.position = startPos + Vector3.up * (t * 0.55f);
            tmp.color = new Color(baseColor.r, baseColor.g, baseColor.b, 1f - t);
            yield return null;
        }

        tmp.gameObject.SetActive(false);
        floatingTextPool.Enqueue(tmp);
    }
}
