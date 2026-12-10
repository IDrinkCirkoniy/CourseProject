using System;
using System.Collections;
using UnityEngine;

public enum CameraViewPresetId
{
    MainMenu = 0,
    GameplayIsometric = 1,
    GameplayTopDown = 2,
    GameplayAction = 3
}

[Serializable]
public struct CameraPresetData
{
    public CameraViewPresetId id;
    public Vector3 position;
    public Vector3 eulerAngles;
    public float fieldOfView;
}

public class CameraViewController : MonoBehaviour
{
    public static CameraViewController Instance { get; private set; }

    private const string PrefCameraPresetKey = "SavedGameplayCameraPreset";
    private const string PrefCameraShakeKey = "EnableCameraShake";

    [Header("Целевая камера")]
    [SerializeField] private Camera targetCamera;
    [SerializeField] private float transitionSpeed = 6.5f;

    [Header("Пресеты камеры")]
    [SerializeField] private CameraPresetData mainMenuPreset = new CameraPresetData
    {
        id = CameraViewPresetId.MainMenu,
        position = new Vector3(1.8f, 3.2f, -4.8f),
        eulerAngles = new Vector3(14f, -18f, 0f),
        fieldOfView = 48f
    };

    [SerializeField] private CameraPresetData[] gameplayPresets =
    {
        new CameraPresetData
        {
            id = CameraViewPresetId.GameplayIsometric,
            position = new Vector3(0f, 8.5f, -9.2f),
            eulerAngles = new Vector3(40f, 0f, 0f),
            fieldOfView = 52f
        },
        new CameraPresetData
        {
            id = CameraViewPresetId.GameplayTopDown,
            position = new Vector3(0f, 12.0f, -3.5f),
            eulerAngles = new Vector3(72f, 0f, 0f),
            fieldOfView = 50f
        },
        new CameraPresetData
        {
            id = CameraViewPresetId.GameplayAction,
            position = new Vector3(0f, 5.2f, -10.5f),
            eulerAngles = new Vector3(24f, 0f, 0f),
            fieldOfView = 58f
        }
    };

    private Vector3 targetPosition;
    private Quaternion targetRotation;
    private float targetFov = 52f;
    private Vector3 shakeOffset;
    private int currentGameplayIndex = 0;
    private bool allowCameraShake = true;
    private Coroutine shakeRoutine;

    public CameraViewPresetId CurrentGameplayPreset =>
        gameplayPresets != null && gameplayPresets.Length > 0
            ? gameplayPresets[currentGameplayIndex].id
            : CameraViewPresetId.GameplayIsometric;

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

        if (targetCamera == null)
        {
            targetCamera = Camera.main;
        }

        if (targetCamera != null && gameplayPresets != null && gameplayPresets.Length > 0)
        {
            // Сохраняем текущий ракурс сцены как базовый изометрический, если пресет не менялся
            gameplayPresets[0].position = targetCamera.transform.position;
            gameplayPresets[0].eulerAngles = targetCamera.transform.eulerAngles;
            gameplayPresets[0].fieldOfView = targetCamera.fieldOfView;
        }

        currentGameplayIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefCameraPresetKey, 0), 0, Mathf.Max(0, gameplayPresets.Length - 1));
        allowCameraShake = PlayerPrefs.GetInt(PrefCameraShakeKey, 1) == 1;

        SetPreset(CameraViewPresetId.MainMenu, true);
    }

    public void SetCameraShakeEnabled(bool enabled)
    {
        allowCameraShake = enabled;
        PlayerPrefs.SetInt(PrefCameraShakeKey, enabled ? 1 : 0);
    }

    public void SetPreset(CameraViewPresetId presetId, bool instant = false)
    {
        CameraPresetData chosen = mainMenuPreset;

        if (presetId != CameraViewPresetId.MainMenu && gameplayPresets != null)
        {
            for (int i = 0; i < gameplayPresets.Length; i++)
            {
                if (gameplayPresets[i].id == presetId)
                {
                    chosen = gameplayPresets[i];
                    currentGameplayIndex = i;
                    break;
                }
            }
        }

        targetPosition = chosen.position;
        targetRotation = Quaternion.Euler(chosen.eulerAngles);
        targetFov = chosen.fieldOfView > 10f ? chosen.fieldOfView : 52f;

        if (instant && targetCamera != null)
        {
            targetCamera.transform.position = targetPosition;
            targetCamera.transform.rotation = targetRotation;
            targetCamera.fieldOfView = targetFov;
        }
    }

    public void ApplySavedGameplayPreset(bool instant = false)
    {
        if (gameplayPresets != null && gameplayPresets.Length > 0)
        {
            SetPreset(gameplayPresets[currentGameplayIndex].id, instant);
        }
    }

    public CameraViewPresetId CycleGameplayPreset()
    {
        if (gameplayPresets == null || gameplayPresets.Length == 0)
        {
            return CameraViewPresetId.GameplayIsometric;
        }

        currentGameplayIndex = (currentGameplayIndex + 1) % gameplayPresets.Length;
        PlayerPrefs.SetInt(PrefCameraPresetKey, currentGameplayIndex);
        PlayerPrefs.Save();

        SetPreset(gameplayPresets[currentGameplayIndex].id, false);
        return gameplayPresets[currentGameplayIndex].id;
    }

    public void TriggerImpactShake(float intensity = 0.08f, float duration = 0.1f)
    {
        if (!allowCameraShake || targetCamera == null)
        {
            return;
        }

        if (shakeRoutine != null)
        {
            StopCoroutine(shakeRoutine);
        }
        shakeRoutine = StartCoroutine(ShakeRoutine(intensity, duration));
    }

    public void ApplyBeatFovPulse(float beatFraction, int comboTier)
    {
        if (!allowCameraShake || targetCamera == null || comboTier <= 0)
        {
            return;
        }

        float pulse = Mathf.Pow(1f - beatFraction, 4f) * comboTier * 0.6f;
        targetCamera.fieldOfView = Mathf.Lerp(targetCamera.fieldOfView, targetFov - pulse, Time.deltaTime * 12f);
    }

    private void LateUpdate()
    {
        if (targetCamera == null)
        {
            return;
        }

        targetCamera.transform.position = Vector3.Lerp(
            targetCamera.transform.position,
            targetPosition + shakeOffset,
            Time.deltaTime * transitionSpeed
        );

        targetCamera.transform.rotation = Quaternion.Slerp(
            targetCamera.transform.rotation,
            targetRotation,
            Time.deltaTime * transitionSpeed
        );

        targetCamera.fieldOfView = Mathf.Lerp(
            targetCamera.fieldOfView,
            targetFov,
            Time.deltaTime * transitionSpeed
        );
    }

    private IEnumerator ShakeRoutine(float intensity, float duration)
    {
        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float fade = 1f - Mathf.Clamp01(elapsed / duration);
            shakeOffset = UnityEngine.Random.insideUnitSphere * (intensity * fade);
            yield return null;
        }

        shakeOffset = Vector3.zero;
        shakeRoutine = null;
    }
}
