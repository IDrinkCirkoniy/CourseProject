using System;
using System.Collections;
using UnityEngine;

public enum TrashCrushVisualMode
{
    MeshSwap,
    AnimatorClip,
    ProceduralSquash
}

public class TrashVisualController : MonoBehaviour
{
    [Header("Режим анимации смятия")]
    [SerializeField] private TrashCrushVisualMode crushMode = TrashCrushVisualMode.MeshSwap;

    [Header("Модели для MeshSwap (целая и сплющенная)")]
    [SerializeField] private GameObject intactModelRoot;
    [SerializeField] private GameObject crushedModelRoot;

    [Header("Опциональный Animator")]
    [SerializeField] private Animator trashAnimator;
    [SerializeField] private string crushTriggerName = "Crush";

    [Header("Параметры движения и сброса")]
    [SerializeField] private float appearDuration = 0.14f;
    [SerializeField] private float crushSequenceDuration = 0.28f;
    [SerializeField] private float missFallDuration = 0.35f;
    [SerializeField] private float wobbleAmplitude = 0.03f;
    [SerializeField] private bool enableBeatWobble = true;

    private Quaternion initialLocalRotation;
    private Vector3 initialLocalScale;
    private bool initializedDefaults;
    private Coroutine activeSequence;

    private void Awake()
    {
        CacheDefaults();
    }

    private void CacheDefaults()
    {
        if (initializedDefaults)
        {
            return;
        }

        initialLocalRotation = transform.localRotation;
        initialLocalScale = transform.localScale;
        initializedDefaults = true;
    }

    public void ResetVisual()
    {
        CacheDefaults();

        if (activeSequence != null)
        {
            StopCoroutine(activeSequence);
            activeSequence = null;
        }

        // Не трогаем transform.localPosition — её задаёт TrashController.Initialize
        transform.localRotation = initialLocalRotation;
        transform.localScale = initialLocalScale;

        if (intactModelRoot != null)
        {
            intactModelRoot.SetActive(true);
            intactModelRoot.transform.localPosition = Vector3.zero;
            intactModelRoot.transform.localRotation = Quaternion.identity;
            intactModelRoot.transform.localScale = Vector3.one;
        }

        if (crushedModelRoot != null)
        {
            crushedModelRoot.SetActive(false);
            crushedModelRoot.transform.localPosition = Vector3.zero;
            crushedModelRoot.transform.localRotation = Quaternion.identity;
            crushedModelRoot.transform.localScale = Vector3.one;
        }

        if (trashAnimator != null)
        {
            trashAnimator.Rebind();
            trashAnimator.Update(0f);
        }
    }

    public void PlaySpawnAppear()
    {
        CacheDefaults();
        if (activeSequence != null)
        {
            StopCoroutine(activeSequence);
        }
        activeSequence = StartCoroutine(AppearRoutine());
    }

    public void PlayConveyorWobble(float beatFraction)
    {
        if (!enableBeatWobble || activeSequence != null || intactModelRoot == null)
        {
            return;
        }

        // Покачиваем только дочернюю 3D-модель, не сбивая позицию корня на конвейере
        float offset = Mathf.Sin(beatFraction * Mathf.PI * 2f) * wobbleAmplitude;
        intactModelRoot.transform.localPosition = new Vector3(0f, Mathf.Abs(offset), 0f);
    }

    public void PlayCrushSequence(HitJudgement judgement, Action onCompleted)
    {
        CacheDefaults();
        if (activeSequence != null)
        {
            StopCoroutine(activeSequence);
        }

        activeSequence = StartCoroutine(CrushRoutine(judgement, onCompleted));
    }

    public void PlayMissFallSequence(Action onCompleted)
    {
        CacheDefaults();
        if (activeSequence != null)
        {
            StopCoroutine(activeSequence);
        }

        activeSequence = StartCoroutine(MissFallRoutine(onCompleted));
    }

    private IEnumerator AppearRoutine()
    {
        float elapsed = 0f;
        transform.localScale = initialLocalScale * 0.1f;

        while (elapsed < appearDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / appearDuration);
            float ease = 1f - Mathf.Pow(1f - t, 3f);
            transform.localScale = Vector3.Lerp(initialLocalScale * 0.1f, initialLocalScale, ease);
            yield return null;
        }

        transform.localScale = initialLocalScale;
        activeSequence = null;
    }

    private IEnumerator CrushRoutine(HitJudgement judgement, Action onCompleted)
    {
        bool hasSwapModels = intactModelRoot != null && crushedModelRoot != null;

        if (crushMode == TrashCrushVisualMode.MeshSwap && hasSwapModels)
        {
            intactModelRoot.SetActive(false);
            crushedModelRoot.SetActive(true);
        }
        else if (crushMode == TrashCrushVisualMode.AnimatorClip && trashAnimator != null)
        {
            trashAnimator.SetTrigger(crushTriggerName);
        }
        else
        {
            transform.localScale = new Vector3(
                initialLocalScale.x * 1.35f,
                initialLocalScale.y * 0.22f,
                initialLocalScale.z * 1.35f
            );
        }

        float elapsed = 0f;
        Vector3 startPos = transform.localPosition;
        // Сбрасываем сплющенный брикет влево (-X) в лоток утилизатора и чуть вниз (-Y)
        Vector3 targetPos = startPos + new Vector3(-2.1f, -0.45f, 0f);

        while (elapsed < crushSequenceDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / crushSequenceDuration);

            float arc = Mathf.Sin(t * Mathf.PI) * 0.28f;
            transform.localPosition = Vector3.Lerp(startPos, targetPos, t) + Vector3.up * arc;
            transform.localRotation = initialLocalRotation * Quaternion.Euler(0f, 0f, t * 75f);
            yield return null;
        }

        activeSequence = null;
        onCompleted?.Invoke();
    }

    private IEnumerator MissFallRoutine(Action onCompleted)
    {
        float elapsed = 0f;
        Vector3 startPos = transform.localPosition;
        Vector3 endPos = startPos + new Vector3(-1.4f, -1.5f, 0f);

        while (elapsed < missFallDuration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / missFallDuration);
            float gravityT = t * t;
            transform.localPosition = Vector3.Lerp(startPos, endPos, gravityT);
            transform.localRotation = initialLocalRotation * Quaternion.Euler(0f, t * 45f, t * 140f);
            yield return null;
        }

        activeSequence = null;
        onCompleted?.Invoke();
    }
}
