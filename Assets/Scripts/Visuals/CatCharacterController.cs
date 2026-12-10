using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class CatCharacterController : MonoBehaviour
{
    [Header("Кастомный Animator (опционально)")]
    [SerializeField] private Animator catAnimator;
    [SerializeField] private float baseIdleClipBpm = 120f;

    [Header("Модульные части Кота (без скелета: Torso, Head, Hands)")]
    [SerializeField] private Transform bodyRoot;
    [SerializeField] private Transform headBone;
    [SerializeField] private Transform pawPressTransform;
    [SerializeField] private Transform deskButtonTransform;
    [SerializeField] private Transform laneSwitchLeverTransform;

    [Header("Углы поворота и параметры анимации")]
    [SerializeField] private float[] laneLookYawAngles = { -18f, 0f, 18f };
    [SerializeField] private float lookTurnSpeed = 12f;
    [SerializeField] private Vector3 pawPressLocalOffset = new Vector3(0f, -0.22f, -0.06f);
    [SerializeField] private Vector3 pawPressTiltEuler = new Vector3(26f, 0f, 0f);
    [SerializeField] private float pressAnimDuration = 0.14f;

    private static readonly int BpmSpeedHash = Animator.StringToHash("BpmSpeed");
    private static readonly int LaneIndexHash = Animator.StringToHash("LaneIndex");
    private static readonly int ComboTierHash = Animator.StringToHash("ComboTier");
    private static readonly int IsMenuModeHash = Animator.StringToHash("IsMenuMode");
    private static readonly int PressTriggerHash = Animator.StringToHash("Press");
    private static readonly int HappyTriggerHash = Animator.StringToHash("Happy");
    private static readonly int MissTriggerHash = Animator.StringToHash("Miss");
    private static readonly int VictoryTriggerHash = Animator.StringToHash("Victory");
    private static readonly int DefeatTriggerHash = Animator.StringToHash("Defeat");

    private readonly HashSet<int> availableAnimatorParams = new HashSet<int>();
    private float targetLookYaw;
    private float currentLookYaw;
    private float headPitchReaction;
    private float bodyJumpOffset;

    private Vector3 bodyRestLocalPos;
    private Quaternion headRestLocalRot;
    private Vector3 pawRestLocalPos;
    private Quaternion pawRestLocalRot;
    private Vector3 buttonRestLocalPos;
    private bool hasRestTransforms;
    private bool isMenuMode = true;

    private Coroutine buttonPressRoutine;
    private Coroutine pawPressRoutine;
    private Coroutine reactionRoutine;

    private void Awake()
    {
        InitializeAnimatorCache();
        CacheRestTransforms();
    }

    public void InitializeAnimatorCache()
    {
        availableAnimatorParams.Clear();
        if (catAnimator == null)
        {
            catAnimator = GetComponentInChildren<Animator>();
        }

        if (catAnimator == null || catAnimator.runtimeAnimatorController == null)
        {
            return;
        }

        AnimatorControllerParameter[] parameters = catAnimator.parameters;
        for (int i = 0; i < parameters.Length; i++)
        {
            availableAnimatorParams.Add(parameters[i].nameHash);
        }
    }

    private void CacheRestTransforms()
    {
        if (hasRestTransforms)
        {
            return;
        }

        if (bodyRoot != null) bodyRestLocalPos = bodyRoot.localPosition;
        if (headBone != null) headRestLocalRot = headBone.localRotation;
        if (pawPressTransform != null)
        {
            pawRestLocalPos = pawPressTransform.localPosition;
            pawRestLocalRot = pawPressTransform.localRotation;
        }
        if (deskButtonTransform != null) buttonRestLocalPos = deskButtonTransform.localPosition;
        hasRestTransforms = true;
    }

    public void BindEvents(
        Conductor conductor,
        SortingInputManager inputManager,
        ScoreManager scoreManager)
    {
        if (conductor != null)
        {
            conductor.OnSongStarted += HandleSongStarted;
        }

        if (inputManager != null)
        {
            inputManager.OnLaneChanged += OnLaneSelected;
            inputManager.OnPressRequested += HandlePressRequested;
        }

        if (scoreManager != null)
        {
            scoreManager.OnComboMilestone += HandleComboMilestone;
            scoreManager.OnComboBroken += HandleComboBroken;
        }
    }

    public void UnbindEvents(
        Conductor conductor,
        SortingInputManager inputManager,
        ScoreManager scoreManager)
    {
        if (conductor != null)
        {
            conductor.OnSongStarted -= HandleSongStarted;
        }

        if (inputManager != null)
        {
            inputManager.OnLaneChanged -= OnLaneSelected;
            inputManager.OnPressRequested -= HandlePressRequested;
        }

        if (scoreManager != null)
        {
            scoreManager.OnComboMilestone -= HandleComboMilestone;
            scoreManager.OnComboBroken -= HandleComboBroken;
        }
    }

    public void SetMenuMode(bool menuMode)
    {
        isMenuMode = menuMode;
        SetBoolSafe(IsMenuModeHash, menuMode);
        if (menuMode)
        {
            targetLookYaw = 0f;
            SetIntSafe(ComboTierHash, 0);
        }
    }

    public void SyncAnimationToBpm(float bpm)
    {
        float safeBpm = bpm > 0f ? bpm : 120f;
        float speedRatio = safeBpm / Mathf.Max(60f, baseIdleClipBpm);
        SetFloatSafe(BpmSpeedHash, Mathf.Clamp(speedRatio, 0.5f, 2.2f));
    }

    public void OnLaneSelected(int laneIndex)
    {
        int clamped = Mathf.Clamp(laneIndex, 0, 2);
        SetIntSafe(LaneIndexHash, clamped);

        if (laneLookYawAngles != null && clamped < laneLookYawAngles.Length)
        {
            targetLookYaw = laneLookYawAngles[clamped];
        }
    }

    public void OnPressTriggered()
    {
        CacheRestTransforms();
        SetTriggerSafe(PressTriggerHash);

        if (pawPressTransform != null)
        {
            if (pawPressRoutine != null) StopCoroutine(pawPressRoutine);
            pawPressRoutine = StartCoroutine(PawPressRoutine());
        }

        if (deskButtonTransform != null)
        {
            if (buttonPressRoutine != null) StopCoroutine(buttonPressRoutine);
            buttonPressRoutine = StartCoroutine(DeskButtonPressRoutine());
        }
    }

    public void OnHitJudged(HitJudgement judgement)
    {
        if (judgement == HitJudgement.Miss)
        {
            SetTriggerSafe(MissTriggerHash);
            TriggerReaction(false);
        }
    }

    public void OnSongFinished(string rank)
    {
        bool isVictory = rank == "S" || rank == "A" || rank == "B";
        SetTriggerSafe(isVictory ? VictoryTriggerHash : DefeatTriggerHash);
        TriggerReaction(isVictory);

        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.PlayCatReaction(isVictory ? CatReactionType.Victory : CatReactionType.Defeat);
        }
    }

    public void ResetCharacterState()
    {
        SetIntSafe(ComboTierHash, 0);
        SetIntSafe(LaneIndexHash, 0);
        targetLookYaw = 0f;
        headPitchReaction = 0f;
        bodyJumpOffset = 0f;
    }

    private void Update()
    {
        CacheRestTransforms();

        currentLookYaw = Mathf.Lerp(currentLookYaw, targetLookYaw, Time.deltaTime * lookTurnSpeed);

        float beatBob = 0f;
        float headNod = 0f;

        if (!isMenuMode && Conductor.Instance != null &&
            Conductor.Instance.isPlaying && !Conductor.Instance.isPaused)
        {
            float beatFrac = Conductor.Instance.GetBeatFraction();
            beatBob = Mathf.Abs(Mathf.Sin(beatFrac * Mathf.PI)) * 0.045f;
            headNod = Mathf.Sin(beatFrac * Mathf.PI * 2f) * 4.5f;
        }
        else
        {
            // Лёгкое дыхание в меню
            beatBob = Mathf.Sin(Time.time * 2.2f) * 0.02f;
            headNod = Mathf.Sin(Time.time * 2.2f) * 2.0f;
        }

        if (headBone != null)
        {
            headBone.localRotation = headRestLocalRot * Quaternion.Euler(headNod + headPitchReaction, currentLookYaw, 0f);
        }

        if (laneSwitchLeverTransform != null)
        {
            laneSwitchLeverTransform.localRotation = Quaternion.Euler(0f, 0f, -currentLookYaw * 1.4f);
        }

        if (bodyRoot != null)
        {
            bodyRoot.localPosition = bodyRestLocalPos + new Vector3(0f, beatBob + bodyJumpOffset, 0f);
        }
    }

    private void HandleSongStarted()
    {
        ResetCharacterState();
        SetMenuMode(false);
        if (Conductor.Instance != null)
        {
            SyncAnimationToBpm(Conductor.Instance.songBpm);
        }
    }

    private void HandlePressRequested(int _)
    {
        OnPressTriggered();
    }

    private void HandleComboMilestone(int combo)
    {
        int tier = combo >= 25 ? 2 : (combo >= 10 ? 1 : 0);
        SetIntSafe(ComboTierHash, tier);
        SetTriggerSafe(HappyTriggerHash);
        TriggerReaction(true);

        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.PlayCatReaction(CatReactionType.Happy);
        }
    }

    private void HandleComboBroken()
    {
        SetIntSafe(ComboTierHash, 0);
        SetTriggerSafe(MissTriggerHash);
        TriggerReaction(false);

        if (SfxManager.Instance != null)
        {
            SfxManager.Instance.PlayCatReaction(CatReactionType.Miss);
        }
    }

    private void TriggerReaction(bool positive)
    {
        if (reactionRoutine != null) StopCoroutine(reactionRoutine);
        reactionRoutine = StartCoroutine(ReactionRoutine(positive));
    }

    private IEnumerator ReactionRoutine(bool positive)
    {
        float duration = 0.28f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float wave = Mathf.Sin(t * Mathf.PI);

            if (positive)
            {
                bodyJumpOffset = wave * 0.14f;
                headPitchReaction = -wave * 10f;
            }
            else
            {
                bodyJumpOffset = -wave * 0.05f;
                headPitchReaction = wave * 16f;
            }

            yield return null;
        }

        bodyJumpOffset = 0f;
        headPitchReaction = 0f;
        reactionRoutine = null;
    }

    private IEnumerator PawPressRoutine()
    {
        float halfDur = Mathf.Max(0.04f, pressAnimDuration * 0.35f);
        float returnDur = Mathf.Max(0.06f, pressAnimDuration * 0.65f);

        Vector3 targetPos = pawRestLocalPos + pawPressLocalOffset;
        Quaternion targetRot = pawRestLocalRot * Quaternion.Euler(pawPressTiltEuler);

        float t = 0f;
        while (t < halfDur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / halfDur);
            pawPressTransform.localPosition = Vector3.Lerp(pawRestLocalPos, targetPos, k * k);
            pawPressTransform.localRotation = Quaternion.Slerp(pawRestLocalRot, targetRot, k);
            yield return null;
        }

        t = 0f;
        while (t < returnDur)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / returnDur);
            pawPressTransform.localPosition = Vector3.Lerp(targetPos, pawRestLocalPos, k);
            pawPressTransform.localRotation = Quaternion.Slerp(targetRot, pawRestLocalRot, k);
            yield return null;
        }

        pawPressTransform.localPosition = pawRestLocalPos;
        pawPressTransform.localRotation = pawRestLocalRot;
        pawPressRoutine = null;
    }

    private IEnumerator DeskButtonPressRoutine()
    {
        Vector3 downPos = buttonRestLocalPos + Vector3.down * 0.08f;
        deskButtonTransform.localPosition = downPos;
        yield return new WaitForSeconds(0.08f);
        deskButtonTransform.localPosition = buttonRestLocalPos;
        buttonPressRoutine = null;
    }

    private void SetFloatSafe(int hash, float val)
    {
        if (catAnimator != null && availableAnimatorParams.Contains(hash))
        {
            catAnimator.SetFloat(hash, val);
        }
    }

    private void SetIntSafe(int hash, int val)
    {
        if (catAnimator != null && availableAnimatorParams.Contains(hash))
        {
            catAnimator.SetInteger(hash, val);
        }
    }

    private void SetBoolSafe(int hash, bool val)
    {
        if (catAnimator != null && availableAnimatorParams.Contains(hash))
        {
            catAnimator.SetBool(hash, val);
        }
    }

    private void SetTriggerSafe(int hash)
    {
        if (catAnimator != null && availableAnimatorParams.Contains(hash))
        {
            catAnimator.SetTrigger(hash);
        }
    }
}
