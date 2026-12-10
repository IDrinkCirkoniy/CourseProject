using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class SortingInputManager : MonoBehaviour
{
    public LaneHitZone[] lanes;

    public event Action<int> OnLaneChanged;
    public event Action<int> OnPressRequested;
    public event Action OnCameraSwitchRequested;
    public event Action OnPauseRequested;

    private int activeLaneIndex = 0;
    private bool gameplayInputEnabled = true;

    public int ActiveLaneIndex => activeLaneIndex;
    public bool GameplayInputEnabled => gameplayInputEnabled;

    private void Start()
    {
        SetActiveLane(0, false);
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null)
        {
            return;
        }

        if (kb.escapeKey.wasPressedThisFrame)
        {
            OnPauseRequested?.Invoke();
        }

        if (!gameplayInputEnabled)
        {
            return;
        }

        if (kb.digit1Key.wasPressedThisFrame || kb.qKey.wasPressedThisFrame)
        {
            SetActiveLane(0, true);
        }
        else if (kb.digit2Key.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
        {
            SetActiveLane(1, true);
        }
        else if (kb.digit3Key.wasPressedThisFrame || kb.eKey.wasPressedThisFrame)
        {
            SetActiveLane(2, true);
        }

        if (kb.spaceKey.wasPressedThisFrame)
        {
            TriggerPressOnActiveLane();
        }

        if (kb.cKey.wasPressedThisFrame || kb.vKey.wasPressedThisFrame)
        {
            OnCameraSwitchRequested?.Invoke();
        }
    }

    public void SetGameplayInputEnabled(bool enabled)
    {
        gameplayInputEnabled = enabled;
    }

    public void SetActiveLane(int index, bool notify = true)
    {
        if (index < 0 || (lanes != null && lanes.Length > 0 && index >= lanes.Length))
        {
            return;
        }

        activeLaneIndex = index;

        if (notify)
        {
            OnLaneChanged?.Invoke(activeLaneIndex);
        }
    }

    public void TriggerPressOnActiveLane()
    {
        if (!gameplayInputEnabled)
        {
            return;
        }

        OnPressRequested?.Invoke(activeLaneIndex);

        if (lanes != null && activeLaneIndex >= 0 && activeLaneIndex < lanes.Length && lanes[activeLaneIndex] != null)
        {
            lanes[activeLaneIndex].TryPress();
        }
    }
}
