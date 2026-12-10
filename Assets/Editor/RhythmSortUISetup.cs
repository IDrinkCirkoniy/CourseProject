using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[InitializeOnLoad]
public static class RhythmSortUISetup
{
    private const string FontAssetPath = "Assets/Resources/Fonts/UIRuntimeFont SDF.asset";
    private const string TrackItemPrefabPath = "Assets/Prefabs/UI/TrackItemCard.prefab";
    private const string DemoAudioPath = "Assets/TypeLondon.mp3";
    private const string BuiltTagName = "__RhythmSortRetroBuiltV13";

    private static TMP_FontAsset uiFont;

    static RhythmSortUISetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            return;
        }

        UIManager existingManager = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (existingManager != null)
        {
            Transform canvasTr = existingManager.transform;
            Transform login = canvasTr.Find("LoginPanel");
            if (login != null && login.Find(BuiltTagName) != null)
            {
                return;
            }
        }

        Canvas canvas = Object.FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
        if (canvas != null && canvas.transform.Find("LoginPanel") != null)
        {
            BuildAllUI(saveScene: true);
        }
    }

    [MenuItem("Tools/RhythmSort/Rebuild UI")]
    public static void RebuildUIFromMenu()
    {
        BuildAllUI(saveScene: true);
    }

    public static void BuildAllUI(bool saveScene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            Debug.LogWarning("RhythmSortUISetup: остановите Play Mode перед пересборкой UI.");
            return;
        }

        EnsureTmpFontAsset();

        Canvas canvas = EnsureCanvas();
        FixSceneConflicts();
        EnsureRuntimeManagers();

        GameObject loginPanel = EnsureFullscreenPanel(canvas.transform, "LoginPanel", 0);
        GameObject tracksPanel = EnsureFullscreenPanel(canvas.transform, "TracksPanel", 1);
        GameObject settingsPanel = EnsureFullscreenPanel(canvas.transform, "SettingsPanel", 2);
        GameObject gameplayPanel = EnsureFullscreenPanel(canvas.transform, "GameplayPanel", 3);
        GameObject pausePanel = EnsureFullscreenPanel(canvas.transform, "PausePanel", 4);
        GameObject resultsPanel = EnsureFullscreenPanel(canvas.transform, "ResultsPanel", 5);

        ClearPanelChildren(loginPanel.transform);
        ClearPanelChildren(tracksPanel.transform);
        ClearPanelChildren(settingsPanel.transform);
        ClearPanelChildren(gameplayPanel.transform);
        ClearPanelChildren(pausePanel.transform);
        ClearPanelChildren(resultsPanel.transform);

        TrackApiClient apiClient = FindPrimaryApiClient();
        TrashSpawner trashSpawner = Object.FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        SortingInputManager inputManager = Object.FindAnyObjectByType<SortingInputManager>(FindObjectsInactive.Include);
        AudioSource musicSource = FindPrimaryMusicSource();

        UIManager uiManager = GetOrAdd<UIManager>(canvas.gameObject);
        TrackItemUI trackItemPrefab = CreateOrUpdateTrackItemPrefab();

        BuildLoginPanel(loginPanel, apiClient, uiManager);
        BuildTracksPanel(tracksPanel, apiClient, trashSpawner, uiManager, trackItemPrefab);
        BuildSettingsPanel(settingsPanel, apiClient, trashSpawner, musicSource, uiManager);
        BuildGameplayPanel(gameplayPanel, inputManager, trashSpawner, uiManager);
        BuildPausePanel(pausePanel, uiManager, tracksPanel.GetComponent<TracksMenuUI>());
        BuildResultsPanel(resultsPanel, apiClient, uiManager, tracksPanel.GetComponent<TracksMenuUI>());

        WireUIManager(uiManager, loginPanel, settingsPanel, tracksPanel, gameplayPanel, pausePanel, resultsPanel, apiClient, trashSpawner, musicSource);

        TMP_Text osHeaderLabel = loginPanel.transform.Find("OsStatusBar/OsHeaderLabel")?.GetComponent<TMP_Text>();
        TMP_Text vhsClockLabel = gameplayPanel.transform.Find("VhsBottomLeft/VhsClockText")?.GetComponent<TMP_Text>();
        EnsureCrtOverlayLayer(canvas, osHeaderLabel, vhsClockLabel);

        loginPanel.SetActive(true);
        tracksPanel.SetActive(false);
        settingsPanel.SetActive(false);
        gameplayPanel.SetActive(false);
        pausePanel.SetActive(false);
        resultsPanel.SetActive(false);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (saveScene && !string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("RhythmSortUISetup: ретро-UI в стиле Easy Delivery Co. успешно собран!");
    }

    private static void EnsureTmpFontAsset()
    {
        if (Resources.Load<TMP_Settings>("TMP Settings") == null && Directory.Exists("Library/PackageCache"))
        {
            string[] packages = Directory.GetFiles("Library/PackageCache", "TMP Essential Resources.unitypackage", SearchOption.AllDirectories);
            if (packages.Length > 0)
            {
#pragma warning disable CS0618
                AssetDatabase.ImportPackage(packages[0], false);
#pragma warning restore CS0618
            }
        }

        EnsureFolder("Assets/Resources");
        EnsureFolder("Assets/Resources/Fonts");

        uiFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (uiFont != null && uiFont.faceInfo.familyName != "Consolas" && uiFont.faceInfo.familyName != "Lucida Console")
        {
            AssetDatabase.DeleteAsset(FontAssetPath);
            uiFont = null;
        }

        if (uiFont == null)
        {
            string[] monoFamilies = { "Consolas", "Lucida Console", "Courier New", "Segoe UI", "Arial" };
            foreach (string family in monoFamilies)
            {
                uiFont = TMP_FontAsset.CreateFontAsset(family, "Regular", 64);
                if (uiFont != null)
                {
                    break;
                }
            }

            if (uiFont == null)
            {
                Font osFont = Font.CreateDynamicFontFromOSFont(monoFamilies, 32)
                              ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                uiFont = TMP_FontAsset.CreateFontAsset(osFont);
            }

            if (uiFont != null)
            {
                uiFont.name = "UIRuntimeFont SDF";
                AssetDatabase.CreateAsset(uiFont, FontAssetPath);

                if (uiFont.material != null)
                {
                    uiFont.material.name = "UIRuntimeFont SDF Material";
                    AssetDatabase.AddObjectToAsset(uiFont.material, uiFont);
                }

                if (uiFont.atlasTextures != null)
                {
                    for (int i = 0; i < uiFont.atlasTextures.Length; i++)
                    {
                        if (uiFont.atlasTextures[i] != null)
                        {
                            uiFont.atlasTextures[i].name = $"UIRuntimeFont SDF Atlas {i}";
                            AssetDatabase.AddObjectToAsset(uiFont.atlasTextures[i], uiFont);
                        }
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
            }
        }
    }

    private static Canvas EnsureCanvas()
    {
        Canvas canvas = Object.FindAnyObjectByType<Canvas>(FindObjectsInactive.Include);
        if (canvas == null)
        {
            GameObject go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvas = go.GetComponent<Canvas>();
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = GetOrAdd<CanvasScaler>(canvas.gameObject);
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        GetOrAdd<GraphicRaycaster>(canvas.gameObject);
        return canvas;
    }

    private static void FixSceneConflicts()
    {
        GameObject[] allObjs = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include);
        for (int i = 0; i < allObjs.Length; i++)
        {
            if (allObjs[i] != null && GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(allObjs[i]) > 0)
            {
                GameObjectUtility.RemoveMonoBehavioursWithMissingScript(allObjs[i]);
            }
        }

        // Гарантируем, что EventSystem и InputSystemUIInputModule не заблокированы и используют чистые UI-действия
        var uiModule = Object.FindAnyObjectByType<UnityEngine.InputSystem.UI.InputSystemUIInputModule>(FindObjectsInactive.Include);
        if (uiModule != null)
        {
            uiModule.enabled = true;
            uiModule.AssignDefaultActions();
            EditorUtility.SetDirty(uiModule);
        }

        AudioSource[] sources = Object.FindObjectsByType<AudioSource>(FindObjectsInactive.Include);
        foreach (AudioSource src in sources)
        {
            src.playOnAwake = false;
            EditorUtility.SetDirty(src);
        }

        TrackApiTester[] testers = Object.FindObjectsByType<TrackApiTester>(FindObjectsInactive.Include);
        foreach (TrackApiTester tester in testers)
        {
            SerializedObject so = new SerializedObject(tester);
            SerializedProperty prop = so.FindProperty("runOnStart");
            if (prop != null)
            {
                prop.boolValue = false;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            EditorUtility.SetDirty(tester);
        }

        GameObject dupObj = GameObject.Find("GameManagers");
        if (dupObj != null)
        {
            Conductor dupConductor = dupObj.GetComponent<Conductor>();
            if (dupConductor != null && dupConductor.musicSource == null)
            {
                Object.DestroyImmediate(dupConductor);
            }

            TrackApiClient dupApi = dupObj.GetComponent<TrackApiClient>();
            if (dupApi != null)
            {
                Object.DestroyImmediate(dupApi);
            }
        }
    }

    private static void EnsureRuntimeManagers()
    {
        GameObject managerRoot = GameObject.Find("GameManager");
        if (managerRoot == null)
        {
            managerRoot = new GameObject("GameManager");
        }
        else if (managerRoot.transform.parent != null)
        {
            // Выносим GameManager из GameWorldRoot в корень сцены, чтобы Conductor и менеджеры не выключались в меню
            managerRoot.transform.SetParent(null, true);
        }

        GetOrAdd<ScoreManager>(managerRoot);
        GetOrAdd<GameSessionController>(managerRoot);
        GetOrAdd<SfxManager>(managerRoot);
        GetOrAdd<VfxManager>(managerRoot);
        GetOrAdd<BpmDetector>(managerRoot);

        if (Camera.main != null)
        {
            GetOrAdd<CameraViewController>(Camera.main.gameObject);
        }
    }

    private static TrackApiClient FindPrimaryApiClient()
    {
        GameObject apiMgr = GameObject.Find("ApiManager");
        if (apiMgr != null && apiMgr.TryGetComponent(out TrackApiClient client))
        {
            return client;
        }
        return Object.FindAnyObjectByType<TrackApiClient>(FindObjectsInactive.Include);
    }

    private static AudioSource FindPrimaryMusicSource()
    {
        Conductor[] conductors = Object.FindObjectsByType<Conductor>(FindObjectsInactive.Include);
        foreach (Conductor c in conductors)
        {
            if (c.enabled && c.musicSource != null)
            {
                return c.musicSource;
            }
        }
        return Object.FindAnyObjectByType<AudioSource>(FindObjectsInactive.Include);
    }

    private static GameObject EnsureFullscreenPanel(Transform parent, string name, int siblingIndex)
    {
        Transform existing = parent.Find(name);
        GameObject panel = existing != null ? existing.gameObject : new GameObject(name, typeof(RectTransform));
        if (panel.transform.parent != parent)
        {
            panel.transform.SetParent(parent, false);
        }

        RectTransform rt = GetOrAdd<RectTransform>(panel);
        StretchFull(rt);
        rt.SetSiblingIndex(siblingIndex);
        GetOrAdd<CanvasGroup>(panel);
        return panel;
    }

    private static void ClearPanelChildren(Transform panel)
    {
        for (int i = panel.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(panel.GetChild(i).gameObject);
        }
    }

    private static void AddBuiltMarker(Transform panel)
    {
        GameObject marker = new GameObject(BuiltTagName, typeof(RectTransform));
        marker.transform.SetParent(panel, false);
    }

    private static void BuildLoginPanel(GameObject panel, TrackApiClient apiClient, UIManager uiManager)
    {
        AddBuiltMarker(panel.transform);

        Image bg = GetOrAdd<Image>(panel);
        bg.color = new Color(0.067f, 0.082f, 0.075f, 0.72f); // Полупрозрачный фон, чтобы было видно 3D-кота на фоне
        bg.sprite = null;

        // Верхняя строка состояния ретро-ОС
        RectTransform osBar = CreateRetroBox(panel.transform, "OsStatusBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -38f), Vector2.zero, UIStyleHelper.TitleBarBg, false);
        CreateTextWithPadding(osBar, "OsHeaderLabel", "  UTILCAT_OS v2.0   //   ТЕРМИНАЛ СМЕНЫ   //   STATUS: READY", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left);

        // Окно входа (смещено чуть левее центра как в WireFrame.png, чтобы справа оставался 3D-Кот)
        RectTransform window = CreateRetroWindow(panel.transform, "LoginWindow", new Vector2(600f, 690f), @"C:\UtilCat\login.exe", out Transform body);
        window.anchoredPosition = new Vector2(-180f, 0f);

        VerticalLayoutGroup vlg = GetOrAdd<VerticalLayoutGroup>(body.gameObject);
        vlg.padding = new RectOffset(32, 32, 18, 20);
        vlg.spacing = 10f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CreateText(body, "TitleText", "УТИЛЬКОТ", 48f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Center, 54f);
        CreateText(body, "SubtitleText", "[ СОРТИРОВОЧНЫЙ КОНВЕЙЕР • АВТОРИЗАЦИЯ ]", 16f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center, 24f);
        CreateDivider(body, UIStyleHelper.BorderColor);

        RectTransform tabRow = CreateRow(body, "AuthTabs", 44f, 10f);
        Button loginTabButton = CreateButton(tabRow, "LoginTabButton", "ВХОД", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 44f, 17f);
        Button registerTabButton = CreateButton(tabRow, "RegisterTabButton", "РЕГИСТРАЦИЯ", UIStyleHelper.CardDark, UIStyleHelper.TextPrimary, 44f, 17f);

        TMP_InputField usernameInput = CreateInputField(body, "UsernameInput", "Логин (например: creator)", 48f);
        TMP_InputField passwordInput = CreateInputField(body, "PasswordInput", "Пароль...", 48f);
        passwordInput.contentType = TMP_InputField.ContentType.Password;

        TMP_InputField confirmPasswordInput = CreateInputField(body, "ConfirmPasswordInput", "Повторите пароль...", 48f);
        confirmPasswordInput.contentType = TMP_InputField.ContentType.Password;

        Toggle rememberMeToggle = CreateToggle(body, "RememberMeToggle", "Запомнить сессию", true, 32f);

        TMP_Text statusText = CreateText(body, "StatusText", "Введите логин и пароль или войдите как Гость", 15f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 36f);
        statusText.textWrappingMode = TextWrappingModes.Normal;

        Button submitButton = CreateButton(body, "SubmitButton", "Войти в аккаунт", UIStyleHelper.AccentAmber, UIStyleHelper.TextDark, 52f, 20f);
        TMP_Text submitButtonText = submitButton.GetComponentInChildren<TMP_Text>();

        Button guestButton = CreateButton(body, "GuestButton", "[ ВОЙТИ КАК ГОСТЬ (БЕЗ API) ]", UIStyleHelper.AccentGreen, UIStyleHelper.TextDark, 50f, 18f);

        RectTransform bottomRow = CreateRow(body, "BottomButtons", 44f, 12f);
        Button settingsButton = CreateButton(bottomRow, "SettingsButton", "settings.exe", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 44f, 17f);
        Button exitButton = CreateButton(bottomRow, "ExitButton", "ВЫХОД", new Color(0.24f, 0.14f, 0.14f, 1f), UIStyleHelper.TextPrimary, 44f, 17f);

        RectTransform footer = CreateRetroBox(panel.transform, "OsFooter", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 32f), UIStyleHelper.TitleBarBg, false);
        CreateTextWithPadding(footer, "FooterText", "  УПРАВЛЕНИЕ: [1/2/3] или [Q/W/E] — ПОЛОСА  |  [SPACE] — ПРЕСС  |  [C] — ВИД  |  [ESC] — ПАУЗА", 14f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center);

        LoginMenuUI menu = GetOrAdd<LoginMenuUI>(panel);
        SerializedObject so = new SerializedObject(menu);
        so.FindProperty("apiClient").objectReferenceValue = apiClient;
        so.FindProperty("uiManager").objectReferenceValue = uiManager;
        so.FindProperty("loginTabButton").objectReferenceValue = loginTabButton;
        so.FindProperty("registerTabButton").objectReferenceValue = registerTabButton;
        so.FindProperty("usernameInput").objectReferenceValue = usernameInput;
        so.FindProperty("passwordInput").objectReferenceValue = passwordInput;
        so.FindProperty("confirmPasswordInput").objectReferenceValue = confirmPasswordInput;
        so.FindProperty("confirmPasswordRow").objectReferenceValue = confirmPasswordInput.gameObject;
        so.FindProperty("rememberMeToggle").objectReferenceValue = rememberMeToggle;
        so.FindProperty("statusText").objectReferenceValue = statusText;
        so.FindProperty("submitButton").objectReferenceValue = submitButton;
        so.FindProperty("submitButtonText").objectReferenceValue = submitButtonText;
        so.FindProperty("guestButton").objectReferenceValue = guestButton;
        so.FindProperty("settingsButton").objectReferenceValue = settingsButton;
        so.FindProperty("exitButton").objectReferenceValue = exitButton;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildTracksPanel(GameObject panel, TrackApiClient apiClient, TrashSpawner trashSpawner, UIManager uiManager, TrackItemUI trackItemPrefab)
    {
        AddBuiltMarker(panel.transform);

        Image bg = GetOrAdd<Image>(panel);
        bg.color = UIStyleHelper.BgDark;
        bg.sprite = null;

        // Верхняя панель инструментов ретро-ОС
        RectTransform header = CreateRetroBox(panel.transform, "HeaderBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(28f, -96f), new Vector2(-28f, -20f), UIStyleHelper.PanelDark, true);
        HorizontalLayoutGroup hlg = GetOrAdd<HorizontalLayoutGroup>(header.gameObject);
        hlg.padding = new RectOffset(20, 20, 12, 12);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        TMP_Text title = CreateText(header, "TitleText", @"C:\Music\List", 28f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Left, 50f);
        GetOrAdd<LayoutElement>(title.gameObject).preferredWidth = 260f;

        TMP_Text roleBadge = CreateText(header, "RoleBadgeText", "Роль: Гость", 17f, FontStyles.Bold, UIStyleHelper.AccentGreen, TextAlignmentOptions.Left, 50f);
        GetOrAdd<LayoutElement>(roleBadge.gameObject).flexibleWidth = 1f;

        Button demoButton = CreateFixedButton(header, "DemoPlayButton", "ДЕМО: Type London", UIStyleHelper.AccentGreen, UIStyleHelper.TextDark, 230f, 48f, 17f);
        Button refreshButton = CreateFixedButton(header, "RefreshButton", "ОБНОВИТЬ", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 150f, 48f, 17f);
        Button settingsButton = CreateFixedButton(header, "SettingsButton", "НАСТРОЙКИ", UIStyleHelper.CardDark, UIStyleHelper.TextPrimary, 160f, 48f, 17f);
        Button logoutButton = CreateFixedButton(header, "LogoutButton", "СМЕНИТЬ РОЛЬ", new Color(0.25f, 0.15f, 0.15f, 1f), UIStyleHelper.TextPrimary, 185f, 48f, 17f);

        // Основная рабочая зона
        RectTransform body = CreatePanelRect(panel.transform, "BodyArea", Vector2.zero, Vector2.one, new Vector2(28f, 24f), new Vector2(-28f, -112f), Color.clear);
        HorizontalLayoutGroup bodyLayout = GetOrAdd<HorizontalLayoutGroup>(body.gameObject);
        bodyLayout.spacing = 20f;
        bodyLayout.childControlWidth = true;
        bodyLayout.childControlHeight = true;
        bodyLayout.childForceExpandWidth = false;
        bodyLayout.childForceExpandHeight = true;

        // Левое окно: таблица треков
        GameObject listWindow = new GameObject("TracksWindow", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        listWindow.transform.SetParent(body, false);
        ApplyRetroSurface(listWindow, UIStyleHelper.PanelDark, true);
        GetOrAdd<LayoutElement>(listWindow).flexibleWidth = 1f;

        VerticalLayoutGroup lwVlg = listWindow.GetComponent<VerticalLayoutGroup>();
        lwVlg.spacing = 0f;
        lwVlg.childControlWidth = true;
        lwVlg.childControlHeight = true;
        lwVlg.childForceExpandWidth = true;
        lwVlg.childForceExpandHeight = false;

        CreateTitleBar(listWindow.transform, @"C:\Music\List\tracks.db");

        // Внутренний отступ окна списка
        GameObject listInner = new GameObject("ListInner", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        listInner.transform.SetParent(listWindow.transform, false);
        GetOrAdd<LayoutElement>(listInner).flexibleHeight = 1f;
        VerticalLayoutGroup liVlg = listInner.GetComponent<VerticalLayoutGroup>();
        liVlg.padding = new RectOffset(16, 16, 12, 14);
        liVlg.spacing = 8f;
        liVlg.childControlWidth = true;
        liVlg.childControlHeight = true;
        liVlg.childForceExpandWidth = true;
        liVlg.childForceExpandHeight = false;

        TMP_Text statusText = CreateText(listInner.transform, "StatusText", "Загрузка списка треков...", 16f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 24f);
        GetOrAdd<LayoutElement>(statusText.gameObject).flexibleHeight = 0f;

        // Поиск и выбор сложности
        RectTransform filterRow = CreateRow(listInner.transform, "FilterRow", 42f, 10f);
        LayoutElement filterLe = GetOrAdd<LayoutElement>(filterRow.gameObject);
        filterLe.minHeight = 42f;
        filterLe.preferredHeight = 42f;
        filterLe.flexibleHeight = 0f;
        TMP_InputField searchInput = CreateInputField(filterRow, "SearchInput", "Поиск по названию или артисту...", 42f);
        GetOrAdd<LayoutElement>(searchInput.gameObject).flexibleWidth = 1f;
        TMP_Dropdown difficultyDropdown = CreateDropdown(filterRow, "DifficultyDropdown", 42f);
        LayoutElement diffLe = GetOrAdd<LayoutElement>(difficultyDropdown.gameObject);
        diffLe.preferredWidth = 170f;
        diffLe.flexibleWidth = 0f;
        difficultyDropdown.ClearOptions();
        difficultyDropdown.AddOptions(new List<string> { "Easy", "Normal", "Hard" });
        difficultyDropdown.SetValueWithoutNotify(1);

        // Заголовок таблицы как в WireFrame
        RectTransform tableHdr = CreateRetroBox(listInner.transform, "TableHeader", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIStyleHelper.TitleBarBg, true);
        LayoutElement thLe = GetOrAdd<LayoutElement>(tableHdr.gameObject);
        thLe.minHeight = 34f;
        thLe.preferredHeight = 34f;
        thLe.flexibleHeight = 0f;
        HorizontalLayoutGroup thHlg = GetOrAdd<HorizontalLayoutGroup>(tableHdr.gameObject);
        thHlg.padding = new RectOffset(16, 16, 4, 4);
        thHlg.spacing = 12f;
        thHlg.childControlWidth = true;
        thHlg.childControlHeight = true;
        thHlg.childForceExpandWidth = false;
        thHlg.childForceExpandHeight = true;

        TMP_Text colName = CreateText(tableHdr, "ColName", "ТРЕК / ИСПОЛНИТЕЛЬ", 14f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 26f);
        colName.textWrappingMode = TextWrappingModes.NoWrap;
        LayoutElement colNameLe = GetOrAdd<LayoutElement>(colName.gameObject);
        colNameLe.minWidth = 180f;
        colNameLe.flexibleWidth = 1f;
        TMP_Text colDur = CreateText(tableHdr, "ColDur", "ДЛИТ.", 14f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Right, 26f);
        colDur.textWrappingMode = TextWrappingModes.NoWrap;
        LayoutElement colDurLe = GetOrAdd<LayoutElement>(colDur.gameObject);
        colDurLe.preferredWidth = 76f;
        colDurLe.minWidth = 76f;
        colDurLe.flexibleWidth = 0f;
        TMP_Text colAct = CreateText(tableHdr, "ColAct", "ЗАПУСК", 14f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center, 26f);
        colAct.textWrappingMode = TextWrappingModes.NoWrap;
        LayoutElement colActLe = GetOrAdd<LayoutElement>(colAct.gameObject);
        colActLe.preferredWidth = 176f;
        colActLe.minWidth = 176f;
        colActLe.flexibleWidth = 0f;

        (ScrollRect scroll, Transform content) = CreateScrollList(listInner.transform, "TracksScrollView");
        LayoutElement scrollLe = GetOrAdd<LayoutElement>(scroll.gameObject);
        scrollLe.minHeight = 300f;
        scrollLe.preferredHeight = 440f;
        scrollLe.flexibleHeight = 1f;

        // Нижний блок таблицы лидеров выбранного трека
        RectTransform lbBox = CreateRetroBox(listInner.transform, "LeaderboardBox", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIStyleHelper.InputBg, true);
        LayoutElement lbLe = GetOrAdd<LayoutElement>(lbBox.gameObject);
        lbLe.minHeight = 88f;
        lbLe.preferredHeight = 96f;
        lbLe.flexibleHeight = 0f;
        TMP_Text leaderboardText = CreateTextWithPadding(lbBox, "LeaderboardText", "Выберите трек для просмотра таблицы лидеров", 14f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.TopLeft);

        // Правое окно: загрузка трека (Creator / Admin)
        GameObject uploadObj = new GameObject("UploadSection", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        uploadObj.transform.SetParent(body, false);
        ApplyRetroSurface(uploadObj, UIStyleHelper.PanelDark, true);
        LayoutElement uploadLe = uploadObj.GetComponent<LayoutElement>();
        uploadLe.preferredWidth = 420f;
        uploadLe.minWidth = 380f;
        uploadLe.flexibleWidth = 0f;

        VerticalLayoutGroup uploadVlg = uploadObj.GetComponent<VerticalLayoutGroup>();
        uploadVlg.spacing = 0f;
        uploadVlg.childControlWidth = true;
        uploadVlg.childControlHeight = true;
        uploadVlg.childForceExpandWidth = true;
        uploadVlg.childForceExpandHeight = false;

        CreateTitleBar(uploadObj.transform, @"C:\UtilCat\upload_track.exe");

        GameObject uploadBody = new GameObject("UploadBody", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        uploadBody.transform.SetParent(uploadObj.transform, false);
        GetOrAdd<LayoutElement>(uploadBody).flexibleHeight = 1f;
        VerticalLayoutGroup ubVlg = uploadBody.GetComponent<VerticalLayoutGroup>();
        ubVlg.padding = new RectOffset(24, 24, 20, 24);
        ubVlg.spacing = 12f;
        ubVlg.childControlWidth = true;
        ubVlg.childControlHeight = true;
        ubVlg.childForceExpandWidth = true;
        ubVlg.childForceExpandHeight = false;

        CreateText(uploadBody.transform, "UploadHeader", "НОВЫЙ ТРЕК", 24f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Left, 32f);
        CreateText(uploadBody.transform, "UploadHint", "Доступно для ролей Creator / Admin", 15f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 22f);
        TMP_InputField titleInput = CreateInputField(uploadBody.transform, "TitleInput", "Название трека", 48f);
        TMP_InputField artistInput = CreateInputField(uploadBody.transform, "ArtistInput", "Исполнитель", 48f);

        RectTransform bpmRow = CreateRow(uploadBody.transform, "BpmRow", 48f, 10f);
        TMP_InputField bpmInput = CreateInputField(bpmRow, "BpmInput", "BPM (по умолчанию 120)", 48f);
        GetOrAdd<LayoutElement>(bpmInput.gameObject).flexibleWidth = 1f;
        bpmInput.text = "120";
        Button autoBpmButton = CreateFixedButton(bpmRow, "AutoBpmButton", "АВТО BPM", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 140f, 48f, 15f);

        TMP_InputField filePathInput = CreateInputField(uploadBody.transform, "FilePathInput", @"Путь к .mp3 / .wav / .ogg", 48f);
        CreateSpacer(uploadBody.transform, 8f);
        Button uploadButton = CreateButton(uploadBody.transform, "UploadButton", "[ ЗАГРУЗИТЬ + БИТМАПЫ ]", UIStyleHelper.AccentAmber, UIStyleHelper.TextDark, 52f, 18f);

        GameObject bottomFlex = new GameObject("BottomFlexSpacer", typeof(RectTransform), typeof(LayoutElement));
        bottomFlex.transform.SetParent(uploadBody.transform, false);
        bottomFlex.GetComponent<LayoutElement>().flexibleHeight = 1f;

        AudioClip demoClip = AssetDatabase.LoadAssetAtPath<AudioClip>(DemoAudioPath);
        BpmDetector bpmDetector = Object.FindAnyObjectByType<BpmDetector>(FindObjectsInactive.Include);

        TracksMenuUI tracksMenu = GetOrAdd<TracksMenuUI>(panel);
        SerializedObject so = new SerializedObject(tracksMenu);
        so.FindProperty("apiClient").objectReferenceValue = apiClient;
        so.FindProperty("trashSpawner").objectReferenceValue = trashSpawner;
        so.FindProperty("uiManager").objectReferenceValue = uiManager;
        so.FindProperty("bpmDetector").objectReferenceValue = bpmDetector;
        so.FindProperty("tracksListContainer").objectReferenceValue = content;
        so.FindProperty("trackItemPrefab").objectReferenceValue = trackItemPrefab;
        so.FindProperty("searchInput").objectReferenceValue = searchInput;
        so.FindProperty("difficultyDropdown").objectReferenceValue = difficultyDropdown;
        so.FindProperty("refreshButton").objectReferenceValue = refreshButton;
        so.FindProperty("settingsButton").objectReferenceValue = settingsButton;
        so.FindProperty("logoutButton").objectReferenceValue = logoutButton;
        so.FindProperty("statusText").objectReferenceValue = statusText;
        so.FindProperty("roleBadgeText").objectReferenceValue = roleBadge;
        so.FindProperty("leaderboardText").objectReferenceValue = leaderboardText;
        so.FindProperty("demoPlayButton").objectReferenceValue = demoButton;
        so.FindProperty("demoClip").objectReferenceValue = demoClip;
        so.FindProperty("uploadSectionRoot").objectReferenceValue = uploadObj;
        so.FindProperty("titleInput").objectReferenceValue = titleInput;
        so.FindProperty("artistInput").objectReferenceValue = artistInput;
        so.FindProperty("bpmInput").objectReferenceValue = bpmInput;
        so.FindProperty("filePathInput").objectReferenceValue = filePathInput;
        so.FindProperty("autoBpmButton").objectReferenceValue = autoBpmButton;
        so.FindProperty("uploadButton").objectReferenceValue = uploadButton;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildSettingsPanel(GameObject panel, TrackApiClient apiClient, TrashSpawner trashSpawner, AudioSource musicSource, UIManager uiManager)
    {
        AddBuiltMarker(panel.transform);

        Image bg = GetOrAdd<Image>(panel);
        bg.color = new Color(0.02f, 0.04f, 0.03f, 0.40f);
        bg.sprite = null;

        CreateRetroWindow(panel.transform, "SettingsWindow", new Vector2(760f, 820f), @"C:\UtilCat\settings.exe", out Transform body);
        VerticalLayoutGroup vlg = GetOrAdd<VerticalLayoutGroup>(body.gameObject);
        vlg.padding = new RectOffset(36, 36, 18, 22);
        vlg.spacing = 8f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CreateText(body, "TitleText", "НАСТРОЙКИ СИСТЕМЫ", 28f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Left, 34f);
        CreateDivider(body, UIStyleHelper.BorderColor);

        CreateText(body, "ApiLabel", "> URL API СЕРВЕРА:", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 20f);
        TMP_InputField apiUrlInput = CreateInputField(body, "ApiUrlInput", "http://localhost:5026", 44f);

        RectTransform volHeader = CreateRow(body, "VolumeHeader", 22f, 10f);
        TMP_Text volLabel = CreateText(volHeader, "VolLabel", "> ГРОМКОСТЬ МУЗЫКИ:", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 22f);
        GetOrAdd<LayoutElement>(volLabel.gameObject).flexibleWidth = 1f;
        TMP_Text volumeValueText = CreateText(volHeader, "VolumeValueText", "80%", 17f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Right, 22f);
        GetOrAdd<LayoutElement>(volumeValueText.gameObject).preferredWidth = 80f;
        Slider volumeSlider = CreateSlider(body, "VolumeSlider", 30f);

        RectTransform sfxHeader = CreateRow(body, "SfxVolumeHeader", 22f, 10f);
        TMP_Text sfxLabel = CreateText(sfxHeader, "SfxLabel", "> ГРОМКОСТЬ ЭФФЕКТОВ (SFX):", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 22f);
        GetOrAdd<LayoutElement>(sfxLabel.gameObject).flexibleWidth = 1f;
        TMP_Text sfxVolumeValueText = CreateText(sfxHeader, "SfxVolumeValueText", "85%", 17f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Right, 22f);
        GetOrAdd<LayoutElement>(sfxVolumeValueText.gameObject).preferredWidth = 80f;
        Slider sfxVolumeSlider = CreateSlider(body, "SfxVolumeSlider", 30f);

        RectTransform pixHeader = CreateRow(body, "PixelationHeader", 22f, 10f);
        TMP_Text pixLabel = CreateText(pixHeader, "PixLabel", "> СИЛА ПИКСЕЛИЗАЦИИ (PSX):", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 22f);
        GetOrAdd<LayoutElement>(pixLabel.gameObject).flexibleWidth = 1f;
        TMP_Text pixelationValueText = CreateText(pixHeader, "PixelationValueText", "58%", 17f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Right, 22f);
        GetOrAdd<LayoutElement>(pixelationValueText.gameObject).preferredWidth = 80f;
        Slider pixelationSlider = CreateSlider(body, "PixelationSlider", 28f);

        RectTransform ditherHeader = CreateRow(body, "DitheringHeader", 22f, 10f);
        TMP_Text ditherLabel = CreateText(ditherHeader, "DitherLabel", "> СИЛА ДИЗЕРИНГА (PSX):", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 22f);
        GetOrAdd<LayoutElement>(ditherLabel.gameObject).flexibleWidth = 1f;
        TMP_Text ditheringValueText = CreateText(ditherHeader, "DitheringValueText", "44%", 17f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Right, 22f);
        GetOrAdd<LayoutElement>(ditheringValueText.gameObject).preferredWidth = 80f;
        Slider ditheringSlider = CreateSlider(body, "DitheringSlider", 28f);

        RectTransform offsetRow = CreateRow(body, "OffsetAndBeatsRow", 66f, 14f);
        GameObject offsetCol = new GameObject("OffsetCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        offsetCol.transform.SetParent(offsetRow, false);
        GetOrAdd<LayoutElement>(offsetCol).flexibleWidth = 1f;
        VerticalLayoutGroup offVlg = offsetCol.GetComponent<VerticalLayoutGroup>();
        offVlg.spacing = 4f;
        offVlg.childControlWidth = true;
        offVlg.childControlHeight = true;
        CreateText(offsetCol.transform, "OffsetLabel", "> КАЛИБРОВКА ЗВУКА (МС):", 14f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 20f);
        TMP_InputField audioOffsetInput = CreateInputField(offsetCol.transform, "AudioOffsetInput", "0", 42f);

        GameObject beatsCol = new GameObject("BeatsCol", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        beatsCol.transform.SetParent(offsetRow, false);
        GetOrAdd<LayoutElement>(beatsCol).flexibleWidth = 1f;
        VerticalLayoutGroup btVlg = beatsCol.GetComponent<VerticalLayoutGroup>();
        btVlg.spacing = 4f;
        btVlg.childControlWidth = true;
        btVlg.childControlHeight = true;
        CreateText(beatsCol.transform, "BeatsLabel", "> УПРЕЖДЕНИЕ СПАВНА (БИТЫ):", 14f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 20f);
        TMP_InputField beatsLeadInput = CreateInputField(beatsCol.transform, "BeatsLeadInput", "4", 42f);

        Toggle cameraShakeToggle = CreateToggle(body, "CameraShakeToggle", "Эффекты камеры (микротряска / пульс на комбо)", true, 32f);

        TMP_Text infoText = CreateText(body, "InfoText", "", 16f, FontStyles.Normal, UIStyleHelper.AccentGreen, TextAlignmentOptions.Center, 24f);

        RectTransform btnRow = CreateRow(body, "ActionButtons", 48f, 14f);
        Button saveButton = CreateButton(btnRow, "SaveButton", "[ СОХРАНИТЬ ]", UIStyleHelper.AccentGreen, UIStyleHelper.TextDark, 48f, 18f);
        Button backButton = CreateButton(btnRow, "BackButton", "НАЗАД", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 48f, 18f);

        SettingsMenuUI settings = GetOrAdd<SettingsMenuUI>(panel);
        SerializedObject so = new SerializedObject(settings);
        so.FindProperty("apiClient").objectReferenceValue = apiClient;
        so.FindProperty("trashSpawner").objectReferenceValue = trashSpawner;
        so.FindProperty("musicSource").objectReferenceValue = musicSource;
        so.FindProperty("uiManager").objectReferenceValue = uiManager;
        so.FindProperty("apiUrlInput").objectReferenceValue = apiUrlInput;
        so.FindProperty("volumeSlider").objectReferenceValue = volumeSlider;
        so.FindProperty("volumeValueText").objectReferenceValue = volumeValueText;
        so.FindProperty("sfxVolumeSlider").objectReferenceValue = sfxVolumeSlider;
        so.FindProperty("sfxVolumeValueText").objectReferenceValue = sfxVolumeValueText;
        so.FindProperty("pixelationSlider").objectReferenceValue = pixelationSlider;
        so.FindProperty("pixelationValueText").objectReferenceValue = pixelationValueText;
        so.FindProperty("ditheringSlider").objectReferenceValue = ditheringSlider;
        so.FindProperty("ditheringValueText").objectReferenceValue = ditheringValueText;
        so.FindProperty("audioOffsetInput").objectReferenceValue = audioOffsetInput;
        so.FindProperty("beatsLeadInput").objectReferenceValue = beatsLeadInput;
        so.FindProperty("cameraShakeToggle").objectReferenceValue = cameraShakeToggle;
        so.FindProperty("infoText").objectReferenceValue = infoText;
        so.FindProperty("saveButton").objectReferenceValue = saveButton;
        so.FindProperty("backButton").objectReferenceValue = backButton;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildGameplayPanel(GameObject panel, SortingInputManager inputManager, TrashSpawner trashSpawner, UIManager uiManager)
    {
        AddBuiltMarker(panel.transform);

        Image rootImg = panel.GetComponent<Image>();
        if (rootImg != null)
        {
            Object.DestroyImmediate(rootImg);
        }

        // VHS OSD: Верхний левый угол (CAMERA1 / PLAY ► / 00:00:00) как на 1-м референсе
        RectTransform vhsTopLeft = CreatePanelRect(panel.transform, "VhsTopLeft", new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(36f, -175f), new Vector2(420f, -24f), Color.clear);
        VerticalLayoutGroup tlVlg = GetOrAdd<VerticalLayoutGroup>(vhsTopLeft.gameObject);
        tlVlg.spacing = 2f;
        tlVlg.childControlWidth = true;
        tlVlg.childControlHeight = true;
        tlVlg.childForceExpandWidth = true;
        tlVlg.childForceExpandHeight = false;

        TMP_Text camLabel = CreateVhsText(vhsTopLeft, "CameraLabel", "CAMERA1", 28f, FontStyles.Bold, UIStyleHelper.VhsWhite, TextAlignmentOptions.Left, 34f);
        TMP_Text playLabel = CreateVhsText(vhsTopLeft, "PlayLabel", "PLAY ►", 26f, FontStyles.Bold, UIStyleHelper.VhsWhite, TextAlignmentOptions.Left, 32f);
        TMP_Text songTimeText = CreateVhsText(vhsTopLeft, "SongTimeText", "00:00 / 00:00", 26f, FontStyles.Bold, UIStyleHelper.VhsWhite, TextAlignmentOptions.Left, 32f);

        Slider songProgressBar = CreateSlider(vhsTopLeft, "SongProgressSlider", 12f);
        songProgressBar.interactable = false;
        songProgressBar.value = 0f;

        // VHS OSD: Верхний правый угол (VCR TAPE / SCORE / COMBO / кнопки PAUSE, MENU)
        RectTransform vhsTopRight = CreatePanelRect(panel.transform, "VhsTopRight", new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-560f, -195f), new Vector2(-36f, -24f), Color.clear);
        VerticalLayoutGroup trVlg = GetOrAdd<VerticalLayoutGroup>(vhsTopRight.gameObject);
        trVlg.spacing = 4f;
        trVlg.childControlWidth = true;
        trVlg.childControlHeight = true;
        trVlg.childForceExpandWidth = true;
        trVlg.childForceExpandHeight = false;

        TMP_Text trackTitleText = CreateVhsText(vhsTopRight, "TrackTitleText", "VCR TAPE // SHIFT_SORT", 22f, FontStyles.Bold, UIStyleHelper.VhsWhite, TextAlignmentOptions.Right, 28f);
        TMP_Text scoreText = CreateVhsText(vhsTopRight, "ScoreText", "SCORE: 000000  |  100.0%", 24f, FontStyles.Bold, UIStyleHelper.VhsWhite, TextAlignmentOptions.Right, 30f);
        TMP_Text comboText = CreateVhsText(vhsTopRight, "ComboText", "COMBO: x0 (x1)", 24f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Right, 30f);

        RectTransform topBtns = CreateRow(vhsTopRight, "VhsTopButtons", 34f, 8f);
        CreateSpacer(topBtns, 10f);
        GetOrAdd<LayoutElement>(topBtns.GetChild(0).gameObject).flexibleWidth = 1f;
        Button pauseBtn = CreateFixedButton(topBtns, "PauseButton", "[||] PAUSE", UIStyleHelper.PanelDark, UIStyleHelper.TextPrimary, 128f, 32f, 14f);
        Button exitBtn = CreateFixedButton(topBtns, "ExitToMenuButton", "[≡] MENU", UIStyleHelper.PanelDark, UIStyleHelper.TextPrimary, 118f, 32f, 14f);

        // Плашка фидбека по центру сверху (чистый текст с тенью, без коробки)
        RectTransform feedbackRect = CreatePanelRect(panel.transform, "FeedbackBanner", new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-320f, -110f), new Vector2(320f, -52f), Color.clear);
        TMP_Text feedbackText = CreateVhsText(feedbackRect, "FeedbackText", "[1/2/3] LINE  •  [SPACE] PRESS", 20f, FontStyles.Bold, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center, 44f);
        StretchFull(feedbackText.rectTransform);

        // VHS OSD: Нижний левый угол (время и дата 1997 SAT)
        RectTransform vhsBottomLeft = CreatePanelRect(panel.transform, "VhsBottomLeft", Vector2.zero, Vector2.zero, new Vector2(36f, 24f), new Vector2(420f, 100f), Color.clear);
        TMP_Text vhsClockText = CreateVhsText(vhsBottomLeft, "VhsClockText", "11:20\n09.12.1997 SAT", 24f, FontStyles.Bold, UIStyleHelper.VhsWhite, TextAlignmentOptions.BottomLeft, 68f);
        StretchFull(vhsClockText.rectTransform);

        // VHS OSD: Нижний правый угол ([C] СМЕНИТЬ ВИД)
        RectTransform camBtnRect = CreatePanelRect(panel.transform, "CameraSwitchHolder", new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-245f, 24f), new Vector2(-36f, 68f), Color.clear);
        Button switchCamBtn = CreateButton(camBtnRect, "SwitchCameraButton", "[C] CAM_VIEW", UIStyleHelper.PanelDark, UIStyleHelper.VhsWhite, 42f, 16f);
        StretchFull(switchCamBtn.GetComponent<RectTransform>());

        // Нижняя консоль линий и пресса (компактная, плоская, с тонкими 1.5px зелёными рамками)
        RectTransform bottomBar = CreateRetroBox(panel.transform, "LaneDock", new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-340f, 20f), new Vector2(340f, 88f), new Color(0.008f, 0.025f, 0.015f, 0.72f), true);
        HorizontalLayoutGroup dockHlg = GetOrAdd<HorizontalLayoutGroup>(bottomBar.gameObject);
        dockHlg.padding = new RectOffset(8, 8, 8, 8);
        dockHlg.spacing = 8f;
        dockHlg.childControlWidth = true;
        dockHlg.childControlHeight = true;
        dockHlg.childForceExpandWidth = true;
        dockHlg.childForceExpandHeight = true;

        Button lane0Btn = CreateButton(bottomBar, "Lane0_Plastic", "[1/Q] ПЛАСТИК", UIStyleHelper.CardDark, UIStyleHelper.TextPrimary, 52f, 15f);
        Button lane1Btn = CreateButton(bottomBar, "Lane1_Cardboard", "[2/W] КАРТОН", UIStyleHelper.CardDark, UIStyleHelper.TextPrimary, 52f, 15f);
        Button lane2Btn = CreateButton(bottomBar, "Lane2_Metal", "[3/E] МЕТАЛЛ", UIStyleHelper.CardDark, UIStyleHelper.TextPrimary, 52f, 15f);
        Button pressBtn = CreateButton(bottomBar, "PressButton", "[SPACE] ПРЕСС", UIStyleHelper.AccentAmber, UIStyleHelper.TextDark, 52f, 16f);

        if (camLabel == null || playLabel == null) { }

        GameplayHudUI hud = GetOrAdd<GameplayHudUI>(panel);
        SerializedObject so = new SerializedObject(hud);
        so.FindProperty("inputManager").objectReferenceValue = inputManager;
        so.FindProperty("trashSpawner").objectReferenceValue = trashSpawner;
        so.FindProperty("uiManager").objectReferenceValue = uiManager;

        SerializedProperty indicatorsProp = so.FindProperty("laneIndicators");
        indicatorsProp.arraySize = 3;
        indicatorsProp.GetArrayElementAtIndex(0).objectReferenceValue = lane0Btn.GetComponent<Image>();
        indicatorsProp.GetArrayElementAtIndex(1).objectReferenceValue = lane1Btn.GetComponent<Image>();
        indicatorsProp.GetArrayElementAtIndex(2).objectReferenceValue = lane2Btn.GetComponent<Image>();

        SerializedProperty buttonsProp = so.FindProperty("laneButtons");
        buttonsProp.arraySize = 3;
        buttonsProp.GetArrayElementAtIndex(0).objectReferenceValue = lane0Btn;
        buttonsProp.GetArrayElementAtIndex(1).objectReferenceValue = lane1Btn;
        buttonsProp.GetArrayElementAtIndex(2).objectReferenceValue = lane2Btn;

        so.FindProperty("activeLaneColor").colorValue = UIStyleHelper.AccentAmber;
        so.FindProperty("inactiveLaneColor").colorValue = UIStyleHelper.CardDark;
        so.FindProperty("scoreText").objectReferenceValue = scoreText;
        so.FindProperty("comboText").objectReferenceValue = comboText;
        so.FindProperty("trackTitleText").objectReferenceValue = trackTitleText;
        so.FindProperty("feedbackText").objectReferenceValue = feedbackText;
        so.FindProperty("songProgressBar").objectReferenceValue = songProgressBar;
        so.FindProperty("songTimeText").objectReferenceValue = songTimeText;
        so.FindProperty("pressButton").objectReferenceValue = pressBtn;
        so.FindProperty("switchCameraButton").objectReferenceValue = switchCamBtn;
        so.FindProperty("pauseButton").objectReferenceValue = pauseBtn;
        so.FindProperty("exitToMenuButton").objectReferenceValue = exitBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildPausePanel(GameObject panel, UIManager uiManager, TracksMenuUI tracksMenuUI)
    {
        AddBuiltMarker(panel.transform);

        Image bg = GetOrAdd<Image>(panel);
        bg.color = new Color(0.05f, 0.06f, 0.055f, 0.78f);
        bg.sprite = null;

        CreateRetroWindow(panel.transform, "PauseWindow", new Vector2(460f, 380f), @"C:\UtilCat\pause.exe", out Transform body);
        VerticalLayoutGroup vlg = GetOrAdd<VerticalLayoutGroup>(body.gameObject);
        vlg.padding = new RectOffset(32, 32, 22, 24);
        vlg.spacing = 12f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CreateText(body, "PauseTitle", "ПАУЗА СМЕНЫ", 30f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Center, 38f);
        CreateDivider(body, UIStyleHelper.BorderColor);

        Button resumeBtn = CreateButton(body, "ResumeButton", "[ ПРОДОЛЖИТЬ ]", UIStyleHelper.AccentGreen, UIStyleHelper.TextDark, 48f, 18f);
        Button restartBtn = CreateButton(body, "RestartButton", "ЗАНОВО", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 46f, 17f);
        Button settingsBtn = CreateButton(body, "SettingsButton", "НАСТРОЙКИ", UIStyleHelper.CardDark, UIStyleHelper.TextPrimary, 46f, 17f);
        Button exitBtn = CreateButton(body, "ExitToTracksButton", "К СПИСКУ ТРЕКОВ", new Color(0.25f, 0.15f, 0.15f, 1f), UIStyleHelper.TextPrimary, 46f, 17f);

        PauseMenuUI pauseUi = GetOrAdd<PauseMenuUI>(panel);
        SerializedObject so = new SerializedObject(pauseUi);
        so.FindProperty("uiManager").objectReferenceValue = uiManager;
        so.FindProperty("tracksMenuUI").objectReferenceValue = tracksMenuUI;
        so.FindProperty("resumeButton").objectReferenceValue = resumeBtn;
        so.FindProperty("restartButton").objectReferenceValue = restartBtn;
        so.FindProperty("settingsButton").objectReferenceValue = settingsBtn;
        so.FindProperty("exitToTracksButton").objectReferenceValue = exitBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildResultsPanel(GameObject panel, TrackApiClient apiClient, UIManager uiManager, TracksMenuUI tracksMenuUI)
    {
        AddBuiltMarker(panel.transform);

        Image bg = GetOrAdd<Image>(panel);
        bg.color = new Color(0.05f, 0.06f, 0.055f, 0.84f);
        bg.sprite = null;

        CreateRetroWindow(panel.transform, "ResultsWindow", new Vector2(640f, 540f), @"C:\UtilCat\shift_report.txt", out Transform body);
        VerticalLayoutGroup vlg = GetOrAdd<VerticalLayoutGroup>(body.gameObject);
        vlg.padding = new RectOffset(34, 34, 22, 24);
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        TMP_Text trackTitleText = CreateText(body, "TrackTitleText", "Трек [Normal]", 22f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center, 30f);
        TMP_Text rankText = CreateText(body, "RankText", "S", 74f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Center, 82f);
        TMP_Text scoreText = CreateText(body, "ScoreText", "SCORE: 000000", 28f, FontStyles.Bold, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, 34f);

        RectTransform statsRow = CreateRow(body, "StatsRow", 30f, 12f);
        TMP_Text accuracyText = CreateText(statsRow, "AccuracyText", "ACCURACY: 100.0%", 19f, FontStyles.Bold, UIStyleHelper.AccentGreen, TextAlignmentOptions.Center, 28f);
        TMP_Text maxComboText = CreateText(statsRow, "MaxComboText", "MAX COMBO: x0", 19f, FontStyles.Bold, UIStyleHelper.AccentCyan, TextAlignmentOptions.Center, 28f);

        TMP_Text breakdownText = CreateText(body, "BreakdownText", "PERFECT: 0   |   GOOD: 0\nBAD: 0   |   MISS: 0   |   EMPTY: 0", 17f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center, 48f);
        breakdownText.textWrappingMode = TextWrappingModes.Normal;

        TMP_Text submitStatusText = CreateText(body, "SubmitStatusText", "", 15f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center, 36f);
        submitStatusText.textWrappingMode = TextWrappingModes.Normal;

        RectTransform btnRow = CreateRow(body, "ResultsButtons", 50f, 14f);
        Button retryBtn = CreateButton(btnRow, "RetryButton", "[ ПОВТОРИТЬ ]", UIStyleHelper.AccentAmber, UIStyleHelper.TextDark, 50f, 18f);
        Button backBtn = CreateButton(btnRow, "BackToTracksButton", "К ТРЕКАМ", UIStyleHelper.AccentIndigo, UIStyleHelper.TextPrimary, 50f, 18f);

        ResultsScreenUI resultsUi = GetOrAdd<ResultsScreenUI>(panel);
        SerializedObject so = new SerializedObject(resultsUi);
        so.FindProperty("apiClient").objectReferenceValue = apiClient;
        so.FindProperty("uiManager").objectReferenceValue = uiManager;
        so.FindProperty("tracksMenuUI").objectReferenceValue = tracksMenuUI;
        so.FindProperty("trackTitleText").objectReferenceValue = trackTitleText;
        so.FindProperty("rankText").objectReferenceValue = rankText;
        so.FindProperty("scoreText").objectReferenceValue = scoreText;
        so.FindProperty("accuracyText").objectReferenceValue = accuracyText;
        so.FindProperty("maxComboText").objectReferenceValue = maxComboText;
        so.FindProperty("breakdownText").objectReferenceValue = breakdownText;
        so.FindProperty("submitStatusText").objectReferenceValue = submitStatusText;
        so.FindProperty("retryButton").objectReferenceValue = retryBtn;
        so.FindProperty("backToTracksButton").objectReferenceValue = backBtn;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static TrackItemUI CreateOrUpdateTrackItemPrefab()
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/Prefabs/UI");

        GameObject root = new GameObject("TrackItemCard", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        RectTransform rt = root.GetComponent<RectTransform>();
        rt.sizeDelta = new Vector2(0f, 72f);

        ApplyRetroSurface(root, UIStyleHelper.CardDark, true);

        LayoutElement le = root.GetComponent<LayoutElement>();
        le.preferredHeight = 72f;
        le.minHeight = 72f;

        HorizontalLayoutGroup hlg = root.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(0, 14, 10, 10);
        hlg.spacing = 12f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = true;

        GameObject accent = new GameObject("AccentStripe", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        accent.transform.SetParent(root.transform, false);
        accent.GetComponent<Image>().color = UIStyleHelper.AccentAmber;
        LayoutElement accentLe = accent.GetComponent<LayoutElement>();
        accentLe.preferredWidth = 6f;
        accentLe.minWidth = 6f;
        accentLe.flexibleWidth = 0f;

        GameObject textCol = new GameObject("InfoColumn", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(LayoutElement));
        textCol.transform.SetParent(root.transform, false);
        LayoutElement textColLe = GetOrAdd<LayoutElement>(textCol);
        textColLe.minWidth = 180f;
        textColLe.flexibleWidth = 1f;
        VerticalLayoutGroup textVlg = textCol.GetComponent<VerticalLayoutGroup>();
        textVlg.spacing = 2f;
        textVlg.childAlignment = TextAnchor.MiddleLeft;
        textVlg.childControlWidth = true;
        textVlg.childControlHeight = true;
        textVlg.childForceExpandWidth = true;
        textVlg.childForceExpandHeight = false;

        TMP_Text titleText = CreateText(textCol.transform, "TitleText", "Название трека", 20f, FontStyles.Bold, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, 28f);
        titleText.textWrappingMode = TextWrappingModes.NoWrap;
        titleText.overflowMode = TextOverflowModes.Truncate;
        TMP_Text metaText = CreateText(textCol.transform, "MetaText", "Исполнитель  •  120 BPM", 14f, FontStyles.Normal, UIStyleHelper.TextSecondary, TextAlignmentOptions.Left, 22f);
        metaText.textWrappingMode = TextWrappingModes.NoWrap;
        metaText.overflowMode = TextOverflowModes.Truncate;

        TMP_Text durationText = CreateText(root.transform, "DurationText", "02:30", 16f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Right, 36f);
        LayoutElement durLe = GetOrAdd<LayoutElement>(durationText.gameObject);
        durLe.preferredWidth = 76f;
        durLe.minWidth = 76f;
        durLe.flexibleWidth = 0f;

        Button playButton = CreateFixedButton(root.transform, "PlayButton", "ИГРАТЬ", UIStyleHelper.AccentAmber, UIStyleHelper.TextDark, 116f, 48f, 16f);
        GetOrAdd<LayoutElement>(playButton.gameObject).flexibleWidth = 0f;
        Button deleteButton = CreateFixedButton(root.transform, "DeleteButton", "X", new Color(0.32f, 0.14f, 0.14f, 1f), UIStyleHelper.TextPrimary, 46f, 48f, 16f);
        GetOrAdd<LayoutElement>(deleteButton.gameObject).flexibleWidth = 0f;
        Button selectButton = GetOrAdd<Button>(root);
        selectButton.targetGraphic = root.GetComponent<Image>();

        TrackItemUI item = root.AddComponent<TrackItemUI>();
        SerializedObject so = new SerializedObject(item);
        so.FindProperty("titleText").objectReferenceValue = titleText;
        so.FindProperty("metaText").objectReferenceValue = metaText;
        so.FindProperty("durationText").objectReferenceValue = durationText;
        so.FindProperty("backgroundImage").objectReferenceValue = root.GetComponent<Image>();
        so.FindProperty("selectButton").objectReferenceValue = selectButton;
        so.FindProperty("playButton").objectReferenceValue = playButton;
        so.FindProperty("deleteButton").objectReferenceValue = deleteButton;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefabAsset = PrefabUtility.SaveAsPrefabAsset(root, TrackItemPrefabPath);
        Object.DestroyImmediate(root);
        return prefabAsset.GetComponent<TrackItemUI>();
    }

    private static void WireUIManager(
        UIManager uiManager,
        GameObject loginPanel,
        GameObject settingsPanel,
        GameObject tracksPanel,
        GameObject gameplayPanel,
        GameObject pausePanel,
        GameObject resultsPanel,
        TrackApiClient apiClient,
        TrashSpawner trashSpawner,
        AudioSource musicSource)
    {
        SerializedObject so = new SerializedObject(uiManager);
        so.FindProperty("loginPanel").objectReferenceValue = loginPanel;
        so.FindProperty("settingsPanel").objectReferenceValue = settingsPanel;
        so.FindProperty("tracksPanel").objectReferenceValue = tracksPanel;
        so.FindProperty("gameplayPanel").objectReferenceValue = gameplayPanel;
        so.FindProperty("pausePanel").objectReferenceValue = pausePanel;
        so.FindProperty("resultsPanel").objectReferenceValue = resultsPanel;
        so.FindProperty("apiClient").objectReferenceValue = apiClient;
        so.FindProperty("trashSpawner").objectReferenceValue = trashSpawner;
        so.FindProperty("musicSource").objectReferenceValue = musicSource;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void EnsureCrtOverlayLayer(Canvas canvas, TMP_Text osHeaderLabel, TMP_Text vhsClockLabel)
    {
        if (canvas == null) return;

        Transform existing = canvas.transform.Find("CrtOverlayLayer");
        if (existing != null)
        {
            Object.DestroyImmediate(existing.gameObject);
        }

        GameObject overlayRoot = new GameObject("CrtOverlayLayer", typeof(RectTransform), typeof(CanvasGroup), typeof(RetroCrtEffectUI));
        overlayRoot.transform.SetParent(canvas.transform, false);
        RectTransform rootRt = overlayRoot.GetComponent<RectTransform>();
        StretchFull(rootRt);
        overlayRoot.transform.SetAsLastSibling();

        // Полностью отключаем перехват кликов для всего CRT-оверлея
        CanvasGroup cg = overlayRoot.GetComponent<CanvasGroup>();
        cg.interactable = false;
        cg.blocksRaycasts = false;

        // Плотные сканлайны ЭЛТ-монитора (raycastTarget = false)
        GameObject scanObj = new GameObject("ScanlineOverlay", typeof(RectTransform), typeof(RawImage));
        scanObj.transform.SetParent(overlayRoot.transform, false);
        StretchFull(scanObj.GetComponent<RectTransform>());
        RawImage scanImg = scanObj.GetComponent<RawImage>();
        scanImg.texture = UIStyleHelper.GetScanlineTexture();
        scanImg.uvRect = new Rect(0f, 0f, 1f, 240f);
        scanImg.color = new Color(1f, 1f, 1f, 0.24f);
        scanImg.raycastTarget = false;

        // Виньетка выпуклого стекла CRT
        GameObject vigObj = new GameObject("CrtVignetteOverlay", typeof(RectTransform), typeof(RawImage));
        vigObj.transform.SetParent(overlayRoot.transform, false);
        StretchFull(vigObj.GetComponent<RectTransform>());
        RawImage vigImg = vigObj.GetComponent<RawImage>();
        vigImg.texture = UIStyleHelper.GetCrtVignetteTexture();
        vigImg.color = Color.white;
        vigImg.raycastTarget = false;

        RetroCrtEffectUI crtFx = overlayRoot.GetComponent<RetroCrtEffectUI>();
        crtFx.Bind(scanImg, osHeaderLabel, vhsClockLabel);
    }

    #region Retro UI Primitives

    private static TMP_Text CreateVhsText(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align, float height)
    {
        TMP_Text tmp = CreateText(parent, name, text, fontSize, style, color, align, height);
        Shadow s = GetOrAdd<Shadow>(tmp.gameObject);
        s.effectColor = new Color(0f, 0f, 0f, 0.92f);
        s.effectDistance = new Vector2(2f, -2f);
        return tmp;
    }

    private static void ApplyRetroSurface(GameObject go, Color color, bool withBorder)
    {
        Image img = GetOrAdd<Image>(go);
        img.sprite = null;
        img.type = Image.Type.Simple;
        img.color = color;

        if (withBorder)
        {
            Outline outline = GetOrAdd<Outline>(go);
            outline.effectColor = UIStyleHelper.BorderColor;
            outline.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }

    private static RectTransform CreateRetroWindow(Transform parent, string name, Vector2 size, string title, out Transform body)
    {
        GameObject win = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(VerticalLayoutGroup));
        win.transform.SetParent(parent, false);
        RectTransform rt = win.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = Vector2.zero;

        ApplyRetroSurface(win, UIStyleHelper.PanelDark, true);

        VerticalLayoutGroup vlg = win.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 0f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        CreateTitleBar(win.transform, title);

        GameObject bodyObj = new GameObject("Body", typeof(RectTransform), typeof(LayoutElement));
        bodyObj.transform.SetParent(win.transform, false);
        GetOrAdd<LayoutElement>(bodyObj).flexibleHeight = 1f;
        body = bodyObj.transform;
        return rt;
    }

    private static void CreateTitleBar(Transform parent, string title)
    {
        GameObject bar = new GameObject("TitleBar", typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        bar.transform.SetParent(parent, false);
        LayoutElement barLe = GetOrAdd<LayoutElement>(bar);
        barLe.minHeight = 36f;
        barLe.preferredHeight = 36f;
        barLe.flexibleHeight = 0f;
        ApplyRetroSurface(bar, UIStyleHelper.TitleBarBg, false);

        HorizontalLayoutGroup hlg = bar.GetComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(10, 10, 6, 6);
        hlg.spacing = 8f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        // Кнопка [-] как на WireFrame.png
        GameObject minBox = new GameObject("MinimizeBox", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
        minBox.transform.SetParent(bar.transform, false);
        LayoutElement minLe = minBox.GetComponent<LayoutElement>();
        minLe.preferredWidth = 22f;
        minLe.minWidth = 22f;
        minLe.flexibleWidth = 0f;
        minLe.preferredHeight = 22f;
        minLe.minHeight = 22f;
        ApplyRetroSurface(minBox, UIStyleHelper.PanelDark, true);
        TMP_Text minTxt = CreateText(minBox.transform, "MinGlyph", "-", 15f, FontStyles.Bold, UIStyleHelper.TextSecondary, TextAlignmentOptions.Center, 22f);
        StretchFull(minTxt.rectTransform);

        TMP_Text barTitle = CreateText(bar.transform, "WindowTitle", title, 15f, FontStyles.Bold, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, 24f);
        barTitle.textWrappingMode = TextWrappingModes.NoWrap;
        barTitle.overflowMode = TextOverflowModes.Truncate;
        LayoutElement barTitleLe = GetOrAdd<LayoutElement>(barTitle.gameObject);
        barTitleLe.minWidth = 80f;
        barTitleLe.flexibleWidth = 1f;

        // Декоративные кнопки окна старой ОС справа: [_] [X]
        string[] glyphs = { "_", "X" };
        for (int i = 0; i < glyphs.Length; i++)
        {
            GameObject winBtn = new GameObject($"WinGlyph_{i}", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            winBtn.transform.SetParent(bar.transform, false);
            LayoutElement wbLe = winBtn.GetComponent<LayoutElement>();
            wbLe.preferredWidth = 22f;
            wbLe.minWidth = 22f;
            wbLe.flexibleWidth = 0f;
            wbLe.preferredHeight = 22f;
            wbLe.minHeight = 22f;
            ApplyRetroSurface(winBtn, i == 1 ? new Color(0.28f, 0.14f, 0.14f, 1f) : UIStyleHelper.PanelDark, true);
            TMP_Text gText = CreateText(winBtn.transform, "Glyph", glyphs[i], 13f, FontStyles.Bold, UIStyleHelper.TextPrimary, TextAlignmentOptions.Center, 22f);
            StretchFull(gText.rectTransform);
        }
    }

    private static void CreateDivider(Transform parent, Color color)
    {
        GameObject line = new GameObject("Divider", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        line.transform.SetParent(parent, false);
        line.GetComponent<Image>().color = color;
        line.GetComponent<Image>().raycastTarget = false;
        line.GetComponent<LayoutElement>().preferredHeight = 2f;
    }

    private static RectTransform CreateRetroBox(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color, bool withBorder)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        ApplyRetroSurface(go, color, withBorder);
        return rt;
    }

    private static RectTransform CreatePanelRect(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        Image img = go.GetComponent<Image>();
        img.color = color;
        if (color.a <= 0.001f)
        {
            img.raycastTarget = false;
        }
        return rt;
    }

    private static void CreateSpacer(Transform parent, float height)
    {
        GameObject go = new GameObject("Spacer", typeof(RectTransform), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
    }

    private static RectTransform CreateRow(Transform parent, string name, float height, float spacing)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        LayoutElement le = go.GetComponent<LayoutElement>();
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;
        HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = spacing;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = true;
        hlg.childForceExpandHeight = true;
        return go.GetComponent<RectTransform>();
    }

    private static TMP_Text CreateText(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = fontSize;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
        if (uiFont != null)
        {
            tmp.font = uiFont;
        }
        return tmp;
    }

    private static TMP_Text CreateTextWithPadding(Transform parent, string name, string text, float fontSize, FontStyles style, Color color, TextAlignmentOptions align)
    {
        TMP_Text tmp = CreateText(parent, name, text, fontSize, style, color, align, 24f);
        StretchFull(tmp.rectTransform);
        tmp.rectTransform.offsetMin = new Vector2(12f, 6f);
        tmp.rectTransform.offsetMax = new Vector2(-12f, -6f);
        return tmp;
    }

    private static Button CreateButton(Transform parent, string name, string label, Color bgColor, Color textColor, float height, float fontSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        ApplyRetroSurface(go, bgColor, true);

        Button btn = go.GetComponent<Button>();
        ColorBlock cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
        cb.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        btn.colors = cb;

        TMP_Text tmp = CreateText(go.transform, "Label", label, fontSize, FontStyles.Bold, textColor, TextAlignmentOptions.Center, height);
        StretchFull(tmp.rectTransform);
        return btn;
    }

    private static Button CreateFixedButton(Transform parent, string name, string label, Color bgColor, Color textColor, float width, float height, float fontSize)
    {
        Button btn = CreateButton(parent, name, label, bgColor, textColor, height, fontSize);
        LayoutElement le = GetOrAdd<LayoutElement>(btn.gameObject);
        le.preferredWidth = width;
        le.minWidth = width;
        return btn;
    }

    private static TMP_InputField CreateInputField(Transform parent, string name, string placeholderText, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(TMP_InputField), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        ApplyRetroSurface(go, UIStyleHelper.InputBg, true);

        GameObject textArea = new GameObject("Text Area", typeof(RectTransform), typeof(RectMask2D));
        textArea.transform.SetParent(go.transform, false);
        RectTransform areaRt = textArea.GetComponent<RectTransform>();
        areaRt.anchorMin = Vector2.zero;
        areaRt.anchorMax = Vector2.one;
        areaRt.offsetMin = new Vector2(14f, 6f);
        areaRt.offsetMax = new Vector2(-14f, -6f);

        TMP_Text placeholder = CreateText(textArea.transform, "Placeholder", placeholderText, 17f, FontStyles.Italic, new Color(0.55f, 0.62f, 0.58f, 0.75f), TextAlignmentOptions.Left, height);
        StretchFull(placeholder.rectTransform);

        TMP_Text inputText = CreateText(textArea.transform, "Text", "", 18f, FontStyles.Normal, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, height);
        StretchFull(inputText.rectTransform);

        TMP_InputField field = go.GetComponent<TMP_InputField>();
        field.textViewport = areaRt;
        field.textComponent = inputText;
        field.placeholder = placeholder;
        if (uiFont != null)
        {
            field.fontAsset = uiFont;
        }
        return field;
    }

    private static TMP_Dropdown CreateDropdown(Transform parent, string name, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(TMP_Dropdown), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;
        ApplyRetroSurface(go, UIStyleHelper.InputBg, true);

        TMP_Text caption = CreateText(go.transform, "Label", "Гость", 18f, FontStyles.Normal, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, height);
        caption.rectTransform.anchorMin = Vector2.zero;
        caption.rectTransform.anchorMax = Vector2.one;
        caption.rectTransform.offsetMin = new Vector2(14f, 4f);
        caption.rectTransform.offsetMax = new Vector2(-42f, -4f);

        TMP_Text arrow = CreateText(go.transform, "Arrow", "▼", 15f, FontStyles.Bold, UIStyleHelper.AccentAmber, TextAlignmentOptions.Center, height);
        arrow.rectTransform.anchorMin = new Vector2(1f, 0f);
        arrow.rectTransform.anchorMax = new Vector2(1f, 1f);
        arrow.rectTransform.offsetMin = new Vector2(-38f, 0f);
        arrow.rectTransform.offsetMax = new Vector2(-8f, 0f);

        GameObject template = new GameObject("Template", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(ScrollRect));
        template.transform.SetParent(go.transform, false);
        RectTransform tplRt = template.GetComponent<RectTransform>();
        tplRt.anchorMin = new Vector2(0f, 0f);
        tplRt.anchorMax = new Vector2(1f, 0f);
        tplRt.pivot = new Vector2(0.5f, 1f);
        tplRt.anchoredPosition = new Vector2(0f, -2f);
        tplRt.sizeDelta = new Vector2(0f, 162f);
        ApplyRetroSurface(template, UIStyleHelper.CardDark, true);

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(template.transform, false);
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        StretchFull(vpRt);

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.sizeDelta = new Vector2(0f, 50f);

        VerticalLayoutGroup cvlg = content.GetComponent<VerticalLayoutGroup>();
        cvlg.childControlWidth = true;
        cvlg.childControlHeight = true;
        cvlg.childForceExpandWidth = true;
        cvlg.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        GameObject item = new GameObject("Item", typeof(RectTransform), typeof(Toggle), typeof(LayoutElement));
        item.transform.SetParent(content.transform, false);
        item.GetComponent<LayoutElement>().preferredHeight = 50f;

        GameObject itemBg = new GameObject("Item Background", typeof(RectTransform), typeof(Image));
        itemBg.transform.SetParent(item.transform, false);
        StretchFull(itemBg.GetComponent<RectTransform>());
        itemBg.GetComponent<Image>().color = UIStyleHelper.CardDark;

        GameObject checkmark = new GameObject("Item Checkmark", typeof(RectTransform), typeof(Image));
        checkmark.transform.SetParent(item.transform, false);
        RectTransform chkRt = checkmark.GetComponent<RectTransform>();
        chkRt.anchorMin = new Vector2(0f, 0.5f);
        chkRt.anchorMax = new Vector2(0f, 0.5f);
        chkRt.sizeDelta = new Vector2(8f, 28f);
        chkRt.anchoredPosition = new Vector2(10f, 0f);
        checkmark.GetComponent<Image>().color = UIStyleHelper.AccentAmber;

        TMP_Text itemLabel = CreateText(item.transform, "Item Label", "Option", 17f, FontStyles.Normal, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, 50f);
        itemLabel.rectTransform.anchorMin = Vector2.zero;
        itemLabel.rectTransform.anchorMax = Vector2.one;
        itemLabel.rectTransform.offsetMin = new Vector2(26f, 0f);
        itemLabel.rectTransform.offsetMax = new Vector2(-10f, 0f);

        Toggle toggle = item.GetComponent<Toggle>();
        toggle.targetGraphic = itemBg.GetComponent<Image>();
        toggle.graphic = checkmark.GetComponent<Image>();
        toggle.isOn = true;

        ScrollRect sr = template.GetComponent<ScrollRect>();
        sr.content = contentRt;
        sr.viewport = vpRt;
        sr.horizontal = false;
        sr.vertical = true;
        sr.movementType = ScrollRect.MovementType.Clamped;

        template.SetActive(false);

        TMP_Dropdown dropdown = go.GetComponent<TMP_Dropdown>();
        dropdown.targetGraphic = go.GetComponent<Image>();
        dropdown.template = tplRt;
        dropdown.captionText = caption;
        dropdown.itemText = itemLabel;
        return dropdown;
    }

    private static Slider CreateSlider(Transform parent, string name, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Slider), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;

        CreateRetroBox(go.transform, "Background", new Vector2(0f, 0.30f), new Vector2(1f, 0.70f), Vector2.zero, Vector2.zero, UIStyleHelper.InputBg, true);

        RectTransform fillArea = new GameObject("Fill Area", typeof(RectTransform)).GetComponent<RectTransform>();
        fillArea.SetParent(go.transform, false);
        fillArea.anchorMin = new Vector2(0f, 0.30f);
        fillArea.anchorMax = new Vector2(1f, 0.70f);
        fillArea.offsetMin = new Vector2(4f, 2f);
        fillArea.offsetMax = new Vector2(-4f, -2f);

        RectTransform fill = CreateRetroBox(fillArea, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, UIStyleHelper.AccentAmber, false);

        RectTransform handleArea = new GameObject("Handle Slide Area", typeof(RectTransform)).GetComponent<RectTransform>();
        handleArea.SetParent(go.transform, false);
        StretchFull(handleArea);
        handleArea.offsetMin = new Vector2(10f, 0f);
        handleArea.offsetMax = new Vector2(-10f, 0f);

        GameObject handle = new GameObject("Handle", typeof(RectTransform), typeof(Image), typeof(Outline));
        handle.transform.SetParent(handleArea, false);
        RectTransform handleRt = handle.GetComponent<RectTransform>();
        handleRt.sizeDelta = new Vector2(18f, 28f);
        ApplyRetroSurface(handle, UIStyleHelper.TextPrimary, true);

        Slider slider = go.GetComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handleRt;
        slider.targetGraphic = handle.GetComponent<Image>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 0.8f;
        return slider;
    }

    private static (ScrollRect, Transform) CreateScrollList(Transform parent, string name)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(ScrollRect));
        go.transform.SetParent(parent, false);
        ApplyRetroSurface(go, UIStyleHelper.InputBg, true);

        GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(go.transform, false);
        RectTransform vpRt = viewport.GetComponent<RectTransform>();
        StretchFull(vpRt);
        vpRt.offsetMin = new Vector2(12f, 12f);
        vpRt.offsetMax = new Vector2(-12f, -12f);

        GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        content.transform.SetParent(viewport.transform, false);
        RectTransform contentRt = content.GetComponent<RectTransform>();
        contentRt.anchorMin = new Vector2(0f, 1f);
        contentRt.anchorMax = new Vector2(1f, 1f);
        contentRt.pivot = new Vector2(0.5f, 1f);
        contentRt.sizeDelta = Vector2.zero;

        VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
        vlg.spacing = 10f;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        ScrollRect sr = go.GetComponent<ScrollRect>();
        sr.viewport = vpRt;
        sr.content = contentRt;
        sr.horizontal = false;
        sr.vertical = true;
        sr.scrollSensitivity = 32f;

        return (sr, contentRt);
    }

    private static Toggle CreateToggle(Transform parent, string name, string labelText, bool defaultOn, float height)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Toggle), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<LayoutElement>().preferredHeight = height;

        HorizontalLayoutGroup hlg = go.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 10f;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;

        GameObject box = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
        box.transform.SetParent(go.transform, false);
        box.GetComponent<RectTransform>().sizeDelta = new Vector2(24f, 24f);
        box.GetComponent<LayoutElement>().preferredWidth = 24f;
        box.GetComponent<LayoutElement>().preferredHeight = 24f;
        ApplyRetroSurface(box, UIStyleHelper.InputBg, true);

        GameObject check = new GameObject("Checkmark", typeof(RectTransform), typeof(Image));
        check.transform.SetParent(box.transform, false);
        RectTransform chkRt = check.GetComponent<RectTransform>();
        StretchFull(chkRt);
        chkRt.offsetMin = new Vector2(4f, 4f);
        chkRt.offsetMax = new Vector2(-4f, -4f);
        check.GetComponent<Image>().color = UIStyleHelper.AccentAmber;

        TMP_Text label = CreateText(go.transform, "Label", labelText, 15f, FontStyles.Normal, UIStyleHelper.TextPrimary, TextAlignmentOptions.Left, height);
        GetOrAdd<LayoutElement>(label.gameObject).flexibleWidth = 1f;

        Toggle toggle = go.GetComponent<Toggle>();
        toggle.targetGraphic = box.GetComponent<Image>();
        toggle.graphic = check.GetComponent<Image>();
        toggle.isOn = defaultOn;
        return toggle;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        return comp != null ? comp : go.AddComponent<T>();
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
        {
            return;
        }

        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string name = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
        {
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    #endregion
}
