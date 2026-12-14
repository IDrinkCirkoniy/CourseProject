using System.Globalization;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class SettingsMenuUI : MonoBehaviour
{
    [Header("Зависимости")]
    [SerializeField] private TrackApiClient apiClient;
    [SerializeField] private TrashSpawner trashSpawner;
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private UIManager uiManager;

    [Header("Элементы UI")]
    [SerializeField] private TMP_InputField apiUrlInput;
    [SerializeField] private Slider volumeSlider;
    [SerializeField] private TMP_Text volumeValueText;
    [SerializeField] private Slider sfxVolumeSlider;
    [SerializeField] private TMP_Text sfxVolumeValueText;
    [SerializeField] private Slider pixelationSlider;
    [SerializeField] private TMP_Text pixelationValueText;
    [SerializeField] private Slider ditheringSlider;
    [SerializeField] private TMP_Text ditheringValueText;
    [SerializeField] private TMP_InputField audioOffsetInput;
    [SerializeField] private TMP_InputField beatsLeadInput;
    [SerializeField] private Toggle cameraShakeToggle;
    [SerializeField] private TMP_Text infoText;
    [SerializeField] private Button saveButton;
    [SerializeField] private Button backButton;

    private void Awake()
    {
        if (apiClient == null) apiClient = FindAnyObjectByType<TrackApiClient>(FindObjectsInactive.Include);
        if (trashSpawner == null) trashSpawner = FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (musicSource == null) musicSource = FindAnyObjectByType<AudioSource>(FindObjectsInactive.Include);
    }

    private void OnEnable()
    {
        if (apiUrlInput != null && apiClient != null)
        {
            apiUrlInput.text = PlayerPrefs.GetString("ApiUrl", apiClient.BaseUrl);
        }

        if (volumeSlider != null)
        {
            float vol = PlayerPrefs.GetFloat("MusicVolume", 0.8f);
            volumeSlider.SetValueWithoutNotify(vol);
            UpdateVolumeLabel(volumeValueText, vol);
            if (musicSource != null) musicSource.volume = vol;
        }

        if (sfxVolumeSlider != null)
        {
            float sfxVol = PlayerPrefs.GetFloat("SfxVolume", 0.85f);
            sfxVolumeSlider.SetValueWithoutNotify(sfxVol);
            UpdateVolumeLabel(sfxVolumeValueText, sfxVol);
        }

        float pixStrength = PlayerPrefs.GetFloat("PsxPixelationStrength", 0.58f);
        if (pixelationSlider != null)
        {
            pixelationSlider.SetValueWithoutNotify(pixStrength);
            UpdateVolumeLabel(pixelationValueText, pixStrength);
        }

        float ditherStrength = PlayerPrefs.GetFloat("PsxDitheringStrength", 0.44f);
        if (ditheringSlider != null)
        {
            ditheringSlider.SetValueWithoutNotify(ditherStrength);
            UpdateVolumeLabel(ditheringValueText, ditherStrength);
        }

        ApplyPsxEffects(pixStrength, ditherStrength);

        if (audioOffsetInput != null)
        {
            float offsetMs = PlayerPrefs.GetFloat("AudioOffsetMs", 0f);
            audioOffsetInput.text = offsetMs.ToString("0", CultureInfo.InvariantCulture);
        }

        if (beatsLeadInput != null && trashSpawner != null)
        {
            float beats = PlayerPrefs.GetFloat("BeatsToTarget", trashSpawner.beatsToTarget);
            beatsLeadInput.text = beats.ToString(CultureInfo.InvariantCulture);
        }

        if (cameraShakeToggle != null)
        {
            cameraShakeToggle.SetIsOnWithoutNotify(PlayerPrefs.GetInt("EnableCameraShake", 1) == 1);
        }

        if (infoText != null)
        {
            infoText.color = UIStyleHelper.TextSecondary;
            if (apiClient != null && (apiClient.ForceLocalSqliteMode || apiClient.IsUsingLocalSqlite))
            {
                infoText.text = $"Активна локальная БД SQLite: {LocalSqliteDatabaseService.DatabasePath}";
            }
            else
            {
                infoText.text = $"Автопереход на SQLite включён (введите «sqlite» в поле API для прямого режима). БД: {LocalSqliteDatabaseService.DatabasePath}";
            }
        }
    }

    private void Start()
    {
        if (volumeSlider != null)
        {
            volumeSlider.onValueChanged.AddListener(v =>
            {
                UpdateVolumeLabel(volumeValueText, v);
                if (musicSource != null) musicSource.volume = v;
            });
        }

        if (sfxVolumeSlider != null)
        {
            sfxVolumeSlider.onValueChanged.AddListener(v =>
            {
                UpdateVolumeLabel(sfxVolumeValueText, v);
                if (SfxManager.Instance != null) SfxManager.Instance.SetSfxVolume(v);
            });
        }

        if (pixelationSlider != null)
        {
            pixelationSlider.onValueChanged.AddListener(v =>
            {
                UpdateVolumeLabel(pixelationValueText, v);
                float ditherVal = ditheringSlider != null ? ditheringSlider.value : PlayerPrefs.GetFloat("PsxDitheringStrength", 0.44f);
                ApplyPsxEffects(v, ditherVal);
            });
        }

        if (ditheringSlider != null)
        {
            ditheringSlider.onValueChanged.AddListener(v =>
            {
                UpdateVolumeLabel(ditheringValueText, v);
                float pixVal = pixelationSlider != null ? pixelationSlider.value : PlayerPrefs.GetFloat("PsxPixelationStrength", 0.58f);
                ApplyPsxEffects(pixVal, v);
            });
        }

        if (saveButton != null)
        {
            saveButton.onClick.AddListener(SaveSettings);
        }

        if (backButton != null)
        {
            backButton.onClick.AddListener(() =>
            {
                if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
                uiManager?.ReturnFromSettings();
            });
        }
    }

    private static void UpdateVolumeLabel(TMP_Text label, float volume)
    {
        if (label != null)
        {
            label.text = $"{Mathf.RoundToInt(volume * 100f)}%";
        }
    }

    private void SaveSettings()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();

        if (apiUrlInput != null && apiClient != null)
        {
            apiClient.SetBaseUrl(apiUrlInput.text);
            PlayerPrefs.SetString("ApiUrl", apiClient.BaseUrl);
        }

        if (volumeSlider != null)
        {
            PlayerPrefs.SetFloat("MusicVolume", volumeSlider.value);
            if (musicSource != null) musicSource.volume = volumeSlider.value;
        }

        if (sfxVolumeSlider != null)
        {
            PlayerPrefs.SetFloat("SfxVolume", sfxVolumeSlider.value);
            if (SfxManager.Instance != null) SfxManager.Instance.SetSfxVolume(sfxVolumeSlider.value);
        }

        if (audioOffsetInput != null)
        {
            string rawOffset = audioOffsetInput.text.Trim().Replace(',', '.');
            if (float.TryParse(rawOffset, NumberStyles.Float, CultureInfo.InvariantCulture, out float offsetMs))
            {
                offsetMs = Mathf.Clamp(offsetMs, -500f, 500f);
                PlayerPrefs.SetFloat("AudioOffsetMs", offsetMs);
                if (Conductor.Instance != null) Conductor.Instance.SetAudioOffset(offsetMs / 1000f);
            }
        }

        if (beatsLeadInput != null && trashSpawner != null)
        {
            string rawBeats = beatsLeadInput.text.Trim().Replace(',', '.');
            if (float.TryParse(rawBeats, NumberStyles.Float, CultureInfo.InvariantCulture, out float beats) &&
                beats > 0.5f)
            {
                trashSpawner.beatsToTarget = beats;
                PlayerPrefs.SetFloat("BeatsToTarget", beats);
            }
            else
            {
                if (infoText != null)
                {
                    infoText.color = UIStyleHelper.AccentRed;
                    infoText.text = "Упреждение (биты) должно быть числом больше 0.5";
                }
                return;
            }
        }

        if (cameraShakeToggle != null)
        {
            PlayerPrefs.SetInt("EnableCameraShake", cameraShakeToggle.isOn ? 1 : 0);
            if (CameraViewController.Instance != null)
            {
                CameraViewController.Instance.SetCameraShakeEnabled(cameraShakeToggle.isOn);
            }
        }

        if (pixelationSlider != null)
        {
            PlayerPrefs.SetFloat("PsxPixelationStrength", pixelationSlider.value);
        }

        if (ditheringSlider != null)
        {
            PlayerPrefs.SetFloat("PsxDitheringStrength", ditheringSlider.value);
        }

        ApplySavedPsxSettings();

        PlayerPrefs.Save();

        if (infoText != null)
        {
            infoText.color = UIStyleHelper.AccentGreen;
            infoText.text = apiClient != null && apiClient.ForceLocalSqliteMode
                ? $"Включён прямой режим локальной БД SQLite! ({LocalSqliteDatabaseService.DatabasePath})"
                : "Настройки сохранены!";
        }
    }

    public static void ApplySavedPsxSettings()
    {
        float pixStrength = PlayerPrefs.GetFloat("PsxPixelationStrength", 0.58f);
        float ditherStrength = PlayerPrefs.GetFloat("PsxDitheringStrength", 0.44f);
        ApplyPsxEffects(pixStrength, ditherStrength);
    }

    public static void ApplyPsxEffects(float pixelationStrength, float ditheringStrength)
    {
        Volume[] volumes = FindObjectsByType<Volume>(FindObjectsInactive.Include);
        if (volumes == null || volumes.Length == 0)
        {
            return;
        }

        float p = Mathf.Clamp01(pixelationStrength);
        float d = Mathf.Clamp01(ditheringStrength);

        float targetW = p <= 0.01f ? 1920f : Mathf.Round(Mathf.Lerp(960f, 160f, p));
        float targetH = p <= 0.01f ? 1080f : Mathf.Round(Mathf.Lerp(540f, 90f, p));
        float targetDither = d <= 0.01f ? 0f : Mathf.Lerp(0f, 0.85f, d);

        PSX.PixelationRenderFeature.HasRuntimeOverride = true;
        PSX.PixelationRenderFeature.RuntimeEnabled = p > 0.01f;
        PSX.PixelationRenderFeature.RuntimeWidth = targetW;
        PSX.PixelationRenderFeature.RuntimeHeight = targetH;

        PSX.DitheringRenderFeature.HasRuntimeOverride = true;
        PSX.DitheringRenderFeature.RuntimeEnabled = d > 0.01f;
        PSX.DitheringRenderFeature.RuntimeStrength = targetDither;

        for (int i = 0; i < volumes.Length; i++)
        {
            Volume vol = volumes[i];
            if (vol == null) continue;

            ApplyToProfile(vol.sharedProfile, targetW, targetH, targetDither);
            if (Application.isPlaying && vol.HasInstantiatedProfile())
            {
                ApplyToProfile(vol.profile, targetW, targetH, targetDither);
            }
        }

        if (VolumeManager.instance != null && VolumeManager.instance.stack != null)
        {
            PSX.Pixelation stackPix = VolumeManager.instance.stack.GetComponent<PSX.Pixelation>();
            if (stackPix != null)
            {
                stackPix.active = true;
                stackPix.widthPixelation.overrideState = true;
                stackPix.heightPixelation.overrideState = true;
                stackPix.widthPixelation.value = targetW;
                stackPix.heightPixelation.value = targetH;
            }

            PSX.Dithering stackDither = VolumeManager.instance.stack.GetComponent<PSX.Dithering>();
            if (stackDither != null)
            {
                stackDither.active = true;
                stackDither.ditherStrength.overrideState = true;
                stackDither.ditherStrength.value = targetDither;
            }
        }
    }

    private static void ApplyToProfile(VolumeProfile profile, float targetW, float targetH, float targetDither)
    {
        if (profile == null)
        {
            return;
        }

        if (profile.TryGet(out PSX.Pixelation pix))
        {
            pix.active = true;
            pix.widthPixelation.overrideState = true;
            pix.heightPixelation.overrideState = true;
            pix.widthPixelation.value = targetW;
            pix.heightPixelation.value = targetH;
        }

        if (profile.TryGet(out PSX.Dithering dither))
        {
            dither.active = true;
            dither.ditherStrength.overrideState = true;
            dither.ditherStrength.value = targetDither;
        }
    }
}
