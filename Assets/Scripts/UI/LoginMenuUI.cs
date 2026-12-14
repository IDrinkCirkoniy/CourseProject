using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class LoginMenuUI : MonoBehaviour
{
    private const string PrefUsernameKey = "SavedUsername";

    [Header("Зависимости")]
    [SerializeField] private TrackApiClient apiClient;
    [SerializeField] private UIManager uiManager;

    [Header("Вкладки Вход / Регистрация")]
    [SerializeField] private Button loginTabButton;
    [SerializeField] private Button registerTabButton;

    [Header("Поля ввода")]
    [SerializeField] private TMP_InputField usernameInput;
    [SerializeField] private TMP_InputField passwordInput;
    [SerializeField] private TMP_InputField confirmPasswordInput;
    [SerializeField] private GameObject confirmPasswordRow;
    [SerializeField] private Toggle rememberMeToggle;

    [Header("Кнопки и статус")]
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private Button submitButton;
    [SerializeField] private TMP_Text submitButtonText;
    [SerializeField] private Button guestButton;
    [SerializeField] private Button settingsButton;
    [SerializeField] private Button exitButton;

    private bool isRegisterMode;
    private bool isBusy;
    private Coroutine autoLoginCoroutine;

    private void Awake()
    {
        if (apiClient == null) apiClient = FindAnyObjectByType<TrackApiClient>(FindObjectsInactive.Include);
        if (uiManager == null) uiManager = FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
    }

    private void Start()
    {
        if (loginTabButton != null)
        {
            loginTabButton.onClick.AddListener(() => SwitchAuthTab(false));
        }

        if (registerTabButton != null)
        {
            registerTabButton.onClick.AddListener(() => SwitchAuthTab(true));
        }

        if (submitButton != null)
        {
            submitButton.onClick.AddListener(OnSubmitClicked);
        }

        if (guestButton != null)
        {
            // Кнопка Гостя всегда активна мгновенно, даже без поднятого API
            guestButton.interactable = true;
            guestButton.onClick.AddListener(OnGuestLoginClicked);
        }

        if (settingsButton != null)
        {
            settingsButton.onClick.AddListener(() =>
            {
                if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();
                uiManager?.ShowSettings();
            });
        }

        if (exitButton != null)
        {
            exitButton.onClick.AddListener(OnExitClicked);
        }

        if (usernameInput != null && PlayerPrefs.HasKey(PrefUsernameKey))
        {
            usernameInput.text = PlayerPrefs.GetString(PrefUsernameKey, "");
        }

        SwitchAuthTab(false);
        TryAutoLoginFromSavedToken();
    }

    private void OnEnable()
    {
        isBusy = false;
        if (submitButton != null) submitButton.interactable = true;
        if (guestButton != null) guestButton.interactable = true;
    }

    public void SwitchAuthTab(bool registerMode)
    {
        isRegisterMode = registerMode;

        if (confirmPasswordRow != null)
        {
            confirmPasswordRow.SetActive(isRegisterMode);
        }
        else if (confirmPasswordInput != null)
        {
            confirmPasswordInput.gameObject.SetActive(isRegisterMode);
        }

        if (submitButtonText != null)
        {
            submitButtonText.text = isRegisterMode ? "Зарегистрироваться" : "Войти в аккаунт";
        }

        SetStatus(
            isRegisterMode
                ? "Создание аккаунта Создателя (при отсутствии API используется локальная БД SQLite)"
                : "Введите логин и пароль (при отсутствии API подключится локальная БД SQLite)",
            UIStyleHelper.TextSecondary
        );
    }

    private void TryAutoLoginFromSavedToken()
    {
        if (apiClient == null)
        {
            return;
        }

        string savedToken = apiClient.GetSavedToken();
        if (string.IsNullOrWhiteSpace(savedToken))
        {
            return;
        }

        if (autoLoginCoroutine != null)
        {
            StopCoroutine(autoLoginCoroutine);
        }

        autoLoginCoroutine = StartCoroutine(AutoLoginRoutine(savedToken));
    }

    private IEnumerator AutoLoginRoutine(string token)
    {
        SetStatus("Проверка сохранённой сессии... (можно сразу войти как Гость)", UIStyleHelper.TextSecondary);

        bool finished = false;
        bool ok = false;

        yield return apiClient.GetCurrentUser(
            token,
            profile =>
            {
                ok = profile != null;
                finished = true;
            },
            _ =>
            {
                ok = false;
                finished = true;
            }
        );

        while (!finished) yield return null;
        autoLoginCoroutine = null;

        if (ok && gameObject.activeInHierarchy)
        {
            StartCoroutine(OfflineCacheService.FlushPendingResults(apiClient));
            uiManager?.ShowTracks();
        }
        else if (gameObject.activeInHierarchy)
        {
            SetStatus("Сервер недоступен или сессия истекла. Войдите заново или играйте как Гость.", UIStyleHelper.TextSecondary);
        }
    }

    private void OnSubmitClicked()
    {
        if (isBusy || apiClient == null)
        {
            return;
        }

        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();

        string username = usernameInput != null ? usernameInput.text.Trim() : "";
        string password = passwordInput != null ? passwordInput.text : "";

        if (username.Length < 3)
        {
            SetStatus("Имя пользователя должно содержать минимум 3 символа.", UIStyleHelper.AccentRed);
            return;
        }

        if (password.Length < 4)
        {
            SetStatus("Пароль должен содержать минимум 4 символа.", UIStyleHelper.AccentRed);
            return;
        }

        if (isRegisterMode)
        {
            string confirm = confirmPasswordInput != null ? confirmPasswordInput.text : "";
            if (password != confirm)
            {
                SetStatus("Пароли не совпадают.", UIStyleHelper.AccentRed);
                return;
            }
        }

        if (autoLoginCoroutine != null)
        {
            StopCoroutine(autoLoginCoroutine);
            autoLoginCoroutine = null;
        }

        bool persist = rememberMeToggle == null || rememberMeToggle.isOn;
        PlayerPrefs.SetString(PrefUsernameKey, username);
        PlayerPrefs.Save();

        isBusy = true;
        if (submitButton != null) submitButton.interactable = false;
        SetStatus(isRegisterMode ? "Регистрация..." : "Авторизация...", UIStyleHelper.AccentCyan);

        if (isRegisterMode)
        {
            StartCoroutine(apiClient.Register(username, password, persist, OnAuthSuccess, OnAuthError));
        }
        else
        {
            StartCoroutine(apiClient.Login(username, password, persist, OnAuthSuccess, OnAuthError));
        }
    }

    private void OnAuthSuccess(AuthResponseDto _)
    {
        isBusy = false;
        if (submitButton != null) submitButton.interactable = true;
        StartCoroutine(OfflineCacheService.FlushPendingResults(apiClient));
        uiManager?.ShowTracks();
    }

    private void OnAuthError(string err)
    {
        isBusy = false;
        if (submitButton != null) submitButton.interactable = true;
        SetStatus($"Ошибка: {err}", UIStyleHelper.AccentRed);
    }

    public void OnGuestLoginClicked()
    {
        if (SfxManager.Instance != null) SfxManager.Instance.PlayUiClick();

        if (autoLoginCoroutine != null)
        {
            StopCoroutine(autoLoginCoroutine);
            autoLoginCoroutine = null;
        }

        isBusy = false;
        if (submitButton != null) submitButton.interactable = true;

        if (apiClient != null)
        {
            apiClient.ClearSessionToGuest(false);
        }

        uiManager?.ShowTracks();
    }

    private void OnExitClicked()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void SetStatus(string message, Color color)
    {
        if (statusText != null)
        {
            statusText.color = color;
            statusText.text = message;
        }
    }
}
