using System.Collections;
using UnityEngine;

public class PressMachineController : MonoBehaviour
{
    [Header("Аниматор (опционально)")]
    [SerializeField] private Animator pressAnimator;
    [SerializeField] private string crushTriggerName = "Crush";
    [SerializeField] private string pressSpeedParam = "PressSpeed";
    [SerializeField] private string isActiveParam = "IsActive";

    [Header("Процедурный ход поршня (фолбэк)")]
    [SerializeField] private Transform pistonTransform;
    [SerializeField] private float strokeDistance = 0.75f;
    [SerializeField] private float baseCycleDuration = 0.22f;

    [Header("Подсветка линии и хит-зоны")]
    [SerializeField] private Renderer[] laneHighlightRenderers;
    [SerializeField] private Color activeHighlightColor = new Color(0.910f, 0.604f, 0.235f, 1f);
    [SerializeField] private Color inactiveHighlightColor = new Color(0.18f, 0.22f, 0.20f, 1f);

    private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
    private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

    private MaterialPropertyBlock propBlock;
    private Vector3 pistonRestLocalPos;
    private bool hasPistonRest;
    private float currentSpeedScale = 1f;
    private Coroutine pistonRoutine;
    private Coroutine flashRoutine;
    private bool isLaneActive;

    private void Awake()
    {
        propBlock = new MaterialPropertyBlock();
        if (pistonTransform != null)
        {
            pistonRestLocalPos = pistonTransform.localPosition;
            hasPistonRest = true;
        }
    }

    public void Initialize(int laneIndex, Color accentColor)
    {
        activeHighlightColor = accentColor;
        SetActiveHighlight(false);
    }

    public void SyncSpeedToBpm(float bpm)
    {
        float safeBpm = bpm > 0f ? bpm : 120f;
        currentSpeedScale = Mathf.Clamp(safeBpm / 120f, 0.75f, 2.0f);

        if (pressAnimator != null && HasAnimatorParameter(pressAnimator, pressSpeedParam))
        {
            pressAnimator.SetFloat(pressSpeedParam, currentSpeedScale);
        }
    }

    public void SetActiveHighlight(bool isActive)
    {
        isLaneActive = isActive;

        if (pressAnimator != null && HasAnimatorParameter(pressAnimator, isActiveParam))
        {
            pressAnimator.SetBool(isActiveParam, isActive);
        }

        ApplyHighlightColor(isActive ? activeHighlightColor : inactiveHighlightColor, isActive ? 1.4f : 0.1f);
    }

    public void PlayPressCycle()
    {
        if (pressAnimator != null && HasAnimatorParameter(pressAnimator, crushTriggerName))
        {
            pressAnimator.SetTrigger(crushTriggerName);
            return;
        }

        if (pistonTransform == null)
        {
            return;
        }

        if (!hasPistonRest)
        {
            pistonRestLocalPos = pistonTransform.localPosition;
            hasPistonRest = true;
        }

        if (pistonRoutine != null)
        {
            StopCoroutine(pistonRoutine);
        }
        pistonRoutine = StartCoroutine(PistonStrokeRoutine());
    }

    public void PlayImpactFlash(HitJudgement judgement)
    {
        Color flashColor = judgement switch
        {
            HitJudgement.Perfect => UIStyleHelper.AccentGreen,
            HitJudgement.Good => UIStyleHelper.AccentCyan,
            HitJudgement.Bad => UIStyleHelper.AccentAmber,
            HitJudgement.Miss => UIStyleHelper.AccentRed,
            _ => UIStyleHelper.AccentAmber
        };

        if (flashRoutine != null)
        {
            StopCoroutine(flashRoutine);
        }
        flashRoutine = StartCoroutine(FlashRoutine(flashColor));
    }

    private IEnumerator PistonStrokeRoutine()
    {
        float duration = baseCycleDuration / Mathf.Max(0.5f, currentSpeedScale);
        float downTime = duration * 0.25f;
        float upTime = duration * 0.75f;

        Vector3 downPos = pistonRestLocalPos + Vector3.down * strokeDistance;

        float t = 0f;
        while (t < downTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / downTime);
            pistonTransform.localPosition = Vector3.Lerp(pistonRestLocalPos, downPos, k * k);
            yield return null;
        }

        t = 0f;
        while (t < upTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / upTime);
            pistonTransform.localPosition = Vector3.Lerp(downPos, pistonRestLocalPos, k);
            yield return null;
        }

        pistonTransform.localPosition = pistonRestLocalPos;
        pistonRoutine = null;
    }

    private IEnumerator FlashRoutine(Color flashColor)
    {
        ApplyHighlightColor(flashColor, 2.5f);
        yield return new WaitForSeconds(0.12f);
        ApplyHighlightColor(isLaneActive ? activeHighlightColor : inactiveHighlightColor, isLaneActive ? 1.4f : 0.1f);
        flashRoutine = null;
    }

    private void ApplyHighlightColor(Color color, float emissionIntensity)
    {
        if (laneHighlightRenderers == null || propBlock == null)
        {
            return;
        }

        for (int i = 0; i < laneHighlightRenderers.Length; i++)
        {
            Renderer r = laneHighlightRenderers[i];
            if (r == null) continue;

            r.GetPropertyBlock(propBlock);
            propBlock.SetColor(BaseColorId, color);
            propBlock.SetColor(EmissionColorId, color * emissionIntensity);
            r.SetPropertyBlock(propBlock);
        }
    }

    private static bool HasAnimatorParameter(Animator anim, string paramName)
    {
        if (anim == null || string.IsNullOrEmpty(paramName))
        {
            return false;
        }

        AnimatorControllerParameter[] parameters = anim.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == paramName)
            {
                return true;
            }
        }
        return false;
    }
}
