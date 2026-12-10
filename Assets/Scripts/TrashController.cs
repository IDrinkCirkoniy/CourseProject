using System;
using UnityEngine;

public class TrashController : MonoBehaviour
{
    public static event Action<TrashController> OnTrashMissed;
    public event Action<TrashState> OnStateChanged;

    public TrashType trashType;
    public float targetBeat;
    public Vector3 spawnPos;
    public Vector3 hitPos;
    public float beatsToTarget = 4f;
    public float missProgressThreshold = 1.22f;

    public TrashState CurrentState { get; private set; } = TrashState.Moving;

    private TrashObjectPool ownerPool;
    private TrashVisualController visualController;
    private Collider cachedCollider;

    private void Awake()
    {
        cachedCollider = GetComponent<Collider>();
        visualController = GetComponentInChildren<TrashVisualController>();
        if (visualController == null)
        {
            visualController = gameObject.AddComponent<TrashVisualController>();
        }
    }

    public void Initialize(
        TrashType type,
        float targetBeatValue,
        Vector3 spawnPosition,
        Vector3 hitPosition,
        float beatsLead,
        TrashObjectPool pool)
    {
        trashType = type;
        targetBeat = targetBeatValue;
        spawnPos = spawnPosition;
        hitPos = hitPosition;
        beatsToTarget = Mathf.Max(0.5f, beatsLead);
        ownerPool = pool;

        transform.position = spawnPos;

        if (cachedCollider != null)
        {
            cachedCollider.enabled = true;
        }

        SetState(TrashState.Moving);

        if (visualController != null)
        {
            visualController.ResetVisual();
            visualController.PlaySpawnAppear();
        }
    }

    private void Update()
    {
        if (CurrentState != TrashState.Moving)
        {
            return;
        }

        if (Conductor.Instance == null || !Conductor.Instance.isPlaying || Conductor.Instance.isPaused)
        {
            return;
        }

        float currentBeat = Conductor.Instance.songPositionInBeats;
        float progress = 1f - ((targetBeat - currentBeat) / beatsToTarget);

        transform.position = Vector3.LerpUnclamped(spawnPos, hitPos, progress);

        if (visualController != null)
        {
            visualController.PlayConveyorWobble(Conductor.Instance.GetBeatFraction());
        }

        if (progress > missProgressThreshold)
        {
            HandleMiss();
        }
    }

    public void HandleHit(HitJudgement judgement)
    {
        if (CurrentState != TrashState.Moving)
        {
            return;
        }

        SetState(TrashState.Crushed);

        if (cachedCollider != null)
        {
            cachedCollider.enabled = false;
        }

        if (visualController != null)
        {
            visualController.PlayCrushSequence(judgement, FinishAndReturnToPool);
        }
        else
        {
            FinishAndReturnToPool();
        }
    }

    public void HandleMiss()
    {
        if (CurrentState != TrashState.Moving)
        {
            return;
        }

        SetState(TrashState.Missed);

        if (cachedCollider != null)
        {
            cachedCollider.enabled = false;
        }

        OnTrashMissed?.Invoke(this);

        if (visualController != null)
        {
            visualController.PlayMissFallSequence(FinishAndReturnToPool);
        }
        else
        {
            FinishAndReturnToPool();
        }
    }

    public void ReturnToPoolImmediate()
    {
        if (visualController != null)
        {
            visualController.ResetVisual();
        }

        if (cachedCollider != null)
        {
            cachedCollider.enabled = true;
        }

        SetState(TrashState.Pooled);

        if (ownerPool != null)
        {
            ownerPool.Release(this);
        }
        else
        {
            Destroy(gameObject);
        }
    }

    private void FinishAndReturnToPool()
    {
        ReturnToPoolImmediate();
    }

    private void SetState(TrashState newState)
    {
        CurrentState = newState;
        OnStateChanged?.Invoke(newState);
    }
}
