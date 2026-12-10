using System;
using System.Collections.Generic;
using UnityEngine;

public class LaneHitZone : MonoBehaviour
{
    public TrashType laneType;
    public Animator pressAnimator;
    public string pressTriggerName = "Press";

    [SerializeField] private PressMachineController pressMachine;
    [SerializeField] private DifficultySettings difficultySettings;

    public event Action<string> OnHitResult;
    public event Action<int, HitJudgement, TrashType, float, Vector3> OnHitEvaluated;

    private readonly List<TrashController> trashInZone = new List<TrashController>();

    public int LaneIndex => (int)laneType;

    private void Awake()
    {
        if (pressMachine == null)
        {
            pressMachine = GetComponent<PressMachineController>() ?? GetComponentInChildren<PressMachineController>();
        }
    }

    public void SetDifficultySettings(DifficultySettings settings)
    {
        difficultySettings = settings;
    }

    public void SetActiveVisual(bool isActive)
    {
        if (pressMachine != null)
        {
            pressMachine.SetActiveHighlight(isActive);
        }
    }

    public void ClearZone()
    {
        trashInZone.Clear();
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.TryGetComponent<TrashController>(out TrashController trash))
        {
            if (trash.trashType == laneType && trash.CurrentState == TrashState.Moving && !trashInZone.Contains(trash))
            {
                trashInZone.Add(trash);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.TryGetComponent<TrashController>(out TrashController trash))
        {
            trashInZone.Remove(trash);
        }
    }

    public void TryPress()
    {
        if (pressMachine != null)
        {
            pressMachine.PlayPressCycle();
        }
        else if (pressAnimator != null && !string.IsNullOrEmpty(pressTriggerName))
        {
            pressAnimator.SetTrigger(pressTriggerName);
        }

        // Очищаем уже обработанные или уничтоженные объекты
        for (int i = trashInZone.Count - 1; i >= 0; i--)
        {
            if (trashInZone[i] == null || trashInZone[i].CurrentState != TrashState.Moving)
            {
                trashInZone.RemoveAt(i);
            }
        }

        if (trashInZone.Count == 0)
        {
            if (SfxManager.Instance != null) SfxManager.Instance.PlayPressEmpty();
            if (pressMachine != null) pressMachine.PlayImpactFlash(HitJudgement.Empty);

            OnHitResult?.Invoke("Пусто");
            OnHitEvaluated?.Invoke(LaneIndex, HitJudgement.Empty, laneType, 0f, transform.position);
            return;
        }

        float currentBeat = Conductor.Instance != null ? Conductor.Instance.songPositionInBeats : trashInZone[0].targetBeat;

        // Выбираем ближайший к текущему такту объект
        TrashController targetTrash = trashInZone[0];
        float bestError = Mathf.Abs(targetTrash.targetBeat - currentBeat);

        for (int i = 1; i < trashInZone.Count; i++)
        {
            float err = Mathf.Abs(trashInZone[i].targetBeat - currentBeat);
            if (err < bestError)
            {
                bestError = err;
                targetTrash = trashInZone[i];
            }
        }

        trashInZone.Remove(targetTrash);

        HitJudgement judgement = EvaluateTiming(bestError);
        Vector3 hitPos = targetTrash.transform.position;

        targetTrash.HandleHit(judgement);

        if (pressMachine != null)
        {
            pressMachine.PlayImpactFlash(judgement);
        }

        if (judgement == HitJudgement.Miss)
        {
            if (SfxManager.Instance != null) SfxManager.Instance.PlayMiss();
            if (VfxManager.Instance != null) VfxManager.Instance.SpawnMissEffect(hitPos);
            if (CameraViewController.Instance != null) CameraViewController.Instance.TriggerImpactShake(0.05f, 0.08f);
            OnHitResult?.Invoke("Мимо");
        }
        else
        {
            if (SfxManager.Instance != null) SfxManager.Instance.PlayPressHit(judgement, targetTrash.trashType);
            if (VfxManager.Instance != null) VfxManager.Instance.SpawnHitEffect(hitPos, judgement, targetTrash.trashType);
            if (CameraViewController.Instance != null && judgement == HitJudgement.Perfect)
            {
                CameraViewController.Instance.TriggerImpactShake(0.07f, 0.08f);
            }
            OnHitResult?.Invoke("Идеально");
        }

        OnHitEvaluated?.Invoke(LaneIndex, judgement, targetTrash.trashType, bestError, hitPos);
    }

    public HitJudgement EvaluateTiming(float timingErrorBeats)
    {
        float perfectWin = difficultySettings != null ? difficultySettings.perfectWindow : 0.22f;
        float goodWin = difficultySettings != null ? difficultySettings.goodWindow : 0.45f;
        float badWin = difficultySettings != null ? difficultySettings.badWindow : 0.75f;

        if (timingErrorBeats <= perfectWin) return HitJudgement.Perfect;
        if (timingErrorBeats <= goodWin) return HitJudgement.Good;
        if (timingErrorBeats <= badWin) return HitJudgement.Bad;
        return HitJudgement.Miss;
    }
}
