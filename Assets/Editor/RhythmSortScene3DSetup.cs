using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class RhythmSortScene3DSetup
{
    private const string SceneBuiltMarker = "__Wireframe3DSceneV1";

    static RhythmSortScene3DSetup()
    {
        EditorApplication.delayCall += AutoSetupIfNeeded;
    }

    private static GameObject FindSceneRootObject(string objName)
    {
        Scene activeScene = SceneManager.GetActiveScene();
        if (!activeScene.IsValid()) return null;

        GameObject[] roots = activeScene.GetRootGameObjects();
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == objName)
            {
                return roots[i];
            }
        }
        return null;
    }

    private static void AutoSetupIfNeeded()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            return;
        }

        GameObject worldRoot = FindSceneRootObject("GameWorldRoot");
        if (worldRoot != null && worldRoot.transform.Find(SceneBuiltMarker) != null)
        {
            Transform catStation = worldRoot.transform.Find("CatOperatorStation");
            Transform catChar = catStation != null ? catStation.Find("CatCharacter") : null;
            if (catChar != null && catChar.Find("__Cat3DModelsV9") == null)
            {
                SetupCatModelFromMenu();
            }

            if (worldRoot.transform.Find("__PsxStyleV4") == null)
            {
                EnablePsxPixelationFromMenu();
            }

            if (worldRoot.transform.Find("__Room3DV15") == null)
            {
                SetupRoomAndBeltFromMenu();
            }
            return;
        }

        if (worldRoot != null)
        {
            Setup3DScene(saveScene: true);
        }
    }

    [MenuItem("Tools/RhythmSort/Setup 3D Scene (Wireframe)")]
    public static void Setup3DSceneFromMenu()
    {
        Setup3DScene(saveScene: true);
    }

    [MenuItem("Tools/RhythmSort/Setup Cat Model")]
    public static void SetupCatModelFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            Debug.LogWarning("RhythmSortScene3DSetup: остановите Play Mode перед обновлением модели Кота.");
            return;
        }

        GameObject worldRoot = FindSceneRootObject("GameWorldRoot");
        GameObject catStation = worldRoot != null
            ? worldRoot.transform.Find("CatOperatorStation")?.gameObject
            : FindSceneRootObject("CatOperatorStation");

        if (catStation == null)
        {
            Debug.LogWarning("RhythmSortScene3DSetup: не найден объект CatOperatorStation.");
            return;
        }

        bool wasWorldActive = worldRoot != null && worldRoot.activeSelf;
        if (worldRoot != null) worldRoot.SetActive(true);

        GameObject torsoAsset = LoadCatPartAsset("Torso");
        GameObject headAsset = LoadCatPartAsset("Head");
        GameObject handsAsset = LoadCatPartAsset("Hands");

        if (torsoAsset == null || headAsset == null || handsAsset == null)
        {
            Debug.LogWarning("RhythmSortScene3DSetup: не найдены 3D-модели Torso, Head, Hands в Assets/Art/Models/Cat/ (экспортируйте .blend в .fbx, .glb или .obj — Unity не импортирует .blend без установленного Blender).");
            return;
        }

        Transform catRootTr = catStation.transform.Find("CatCharacter");
        GameObject catRoot = catRootTr != null ? catRootTr.gameObject : new GameObject("CatCharacter");
        if (catRootTr == null)
        {
            catRoot.transform.SetParent(catStation.transform, false);
            catRoot.transform.localPosition = new Vector3(0f, 0f, 0.85f);
        }

        for (int i = catRoot.transform.childCount - 1; i >= 0; i--)
        {
            Object.DestroyImmediate(catRoot.transform.GetChild(i).gameObject);
        }

        // 1. Туловище (Torso)
        GameObject catBody = new GameObject("CatBodyRoot");
        catBody.transform.SetParent(catRoot.transform, false);
        catBody.transform.localPosition = Vector3.zero;

        GameObject torsoObj = (GameObject)PrefabUtility.InstantiatePrefab(torsoAsset, catBody.transform);
        torsoObj.name = "TorsoModel";
        FitModelToHeightAndBase(torsoObj, targetHeight: 1.25f, baseY: 0.45f, localOffset: Vector3.zero, eulerRotation: new Vector3(0f, 180f, 0f));
        ApplyCatPartTexture(torsoObj, "Assets/Art/Models/Cat/torso_texture.png", "Assets/Art/Materials/Cat_Torso.mat");

        // 2. Голова (Head) — дочерняя к телу, чтобы качалась вместе с телом + поворачивалась к дорожкам
        GameObject catHead = new GameObject("CatHeadBone");
        catHead.transform.SetParent(catBody.transform, false);
        catHead.transform.localPosition = new Vector3(0f, 1.70f, 0f);

        GameObject headObj = (GameObject)PrefabUtility.InstantiatePrefab(headAsset, catHead.transform);
        headObj.name = "HeadModel";
        FitModelToHeightAndBase(headObj, targetHeight: 0.78f, baseY: 0f, localOffset: Vector3.zero, eulerRotation: new Vector3(-90f, 0f, 180f));
        ApplyCatPartTexture(headObj, "Assets/Art/Models/Cat/Head.png", "Assets/Art/Materials/Cat_Head.mat");

        // 3. Лапа (Hands) — компактная, над кнопкой пульта для удара при нажатии Space
        GameObject catPaw = new GameObject("CatPawPivot");
        catPaw.transform.SetParent(catBody.transform, false);
        catPaw.transform.localPosition = new Vector3(0.24f, 1.38f, -0.58f);

        GameObject handsObj = (GameObject)PrefabUtility.InstantiatePrefab(handsAsset, catPaw.transform);
        handsObj.name = "HandsModel";
        FitModelToHeightAndBase(handsObj, targetHeight: 0.22f, baseY: -0.05f, localOffset: Vector3.zero, eulerRotation: new Vector3(0f, 180f, 0f));
        ApplyCatPartTexture(handsObj, "Assets/Art/Models/Cat/hand_texture.png", "Assets/Art/Materials/Cat_Hands.mat");

        // Привязываем ссылки в CatCharacterController
        CatCharacterController catCtrl = GetOrAdd<CatCharacterController>(catRoot);
        Transform deskBtn = catStation.transform.Find("DeskBigButton");
        Transform lever = catStation.transform.Find("LaneLever");

        SerializedObject catSo = new SerializedObject(catCtrl);
        catSo.FindProperty("bodyRoot").objectReferenceValue = catBody.transform;
        catSo.FindProperty("headBone").objectReferenceValue = catHead.transform;
        catSo.FindProperty("pawPressTransform").objectReferenceValue = catPaw.transform;
        if (deskBtn != null) catSo.FindProperty("deskButtonTransform").objectReferenceValue = deskBtn;
        if (lever != null) catSo.FindProperty("laneSwitchLeverTransform").objectReferenceValue = lever;
        catSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject catMarker = new GameObject("__Cat3DModelsV9");
        catMarker.transform.SetParent(catRoot.transform, false);

        if (worldRoot != null) worldRoot.SetActive(wasWorldActive);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (!string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }

        Debug.Log("RhythmSortScene3DSetup: 3D-модели Кота (Torso, Head, Hands) подключены и привязаны к анимации!");
    }

    private static void ApplyCatPartTexture(GameObject partRoot, string texturePath, string materialPath)
    {
        if (partRoot == null) return;

        TextureImporter texImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (texImporter != null)
        {
            bool needsReimport =
                texImporter.filterMode != FilterMode.Point ||
                texImporter.textureCompression != TextureImporterCompression.Uncompressed ||
                texImporter.npotScale != TextureImporterNPOTScale.None ||
                texImporter.mipmapEnabled ||
                texImporter.wrapMode != TextureWrapMode.Clamp;

            if (needsReimport)
            {
                texImporter.filterMode = FilterMode.Point;
                texImporter.textureCompression = TextureImporterCompression.Uncompressed;
                texImporter.npotScale = TextureImporterNPOTScale.None;
                texImporter.mipmapEnabled = false;
                texImporter.wrapMode = TextureWrapMode.Clamp;
                texImporter.SaveAndReimport();
            }
        }

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        if (tex == null) return;

        EnsureMaterialsFolder();
        LowPolyModelGenerator.GenerateAllModels();
        Material mat = GetOrCreateMaterial(materialPath, Color.white);
        mat.color = Color.white;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.08f);
        EditorUtility.SetDirty(mat);

        Renderer[] rends = partRoot.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < rends.Length; i++)
        {
            if (rends[i] == null) continue;
            int matCount = Mathf.Max(1, rends[i].sharedMaterials.Length);
            Material[] mats = new Material[matCount];
            for (int m = 0; m < matCount; m++)
            {
                mats[m] = mat;
            }
            rends[i].sharedMaterials = mats;
        }
    }

    private static GameObject LoadCatPartAsset(string partName)
    {
        string[] extensions = { ".fbx", ".glb", ".gltf", ".obj", ".blend" };
        foreach (string ext in extensions)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Art/Models/Cat/{partName}{ext}");
            if (asset != null)
            {
                return asset;
            }
        }
        return null;
    }

    private static void FitModelToHeightAndBase(GameObject modelObj, float targetHeight, float baseY, Vector3 localOffset, Vector3 eulerRotation)
    {
        modelObj.transform.localPosition = Vector3.zero;
        modelObj.transform.localRotation = Quaternion.Euler(eulerRotation);
        modelObj.transform.localScale = Vector3.one;

        Renderer[] rends = modelObj.GetComponentsInChildren<Renderer>(true);
        if (rends == null || rends.Length == 0)
        {
            return;
        }

        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
        {
            b.Encapsulate(rends[i].bounds);
        }

        float currentHeight = Mathf.Max(0.01f, b.size.y);
        float scaleFactor = targetHeight / currentHeight;
        modelObj.transform.localScale = Vector3.one * scaleFactor;

        // Пересчитываем границы после масштабирования и ставим низ модели точно на baseY, центр по X/Z в 0
        Bounds scaledBounds = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
        {
            scaledBounds.Encapsulate(rends[i].bounds);
        }

        Vector3 parentPos = modelObj.transform.parent != null ? modelObj.transform.parent.position : Vector3.zero;
        Vector3 worldCenterOffset = scaledBounds.center - parentPos;
        float bottomY = scaledBounds.min.y - parentPos.y;

        modelObj.transform.localPosition = new Vector3(
            -worldCenterOffset.x + localOffset.x,
            baseY - bottomY + localOffset.y,
            -worldCenterOffset.z + localOffset.z
        );
    }

    [MenuItem("Tools/RhythmSort/Enable PSX Pixelation")]
    public static void EnablePsxPixelationFromMenu()
    {
        // 1. Добавляем PixelationRenderFeature и DitheringRenderFeature в PC_Renderer.asset
        var rendererData = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.Universal.UniversalRendererData>("Assets/Settings/PC_Renderer.asset");
        if (rendererData != null)
        {
            bool hasPixelation = false;
            bool hasDithering = false;
            foreach (var f in rendererData.rendererFeatures)
            {
                if (f is PSX.PixelationRenderFeature) hasPixelation = true;
                if (f is PSX.DitheringRenderFeature) hasDithering = true;
            }

            if (!hasDithering)
            {
                var ditherFeature = ScriptableObject.CreateInstance<PSX.DitheringRenderFeature>();
                ditherFeature.name = "DitheringRenderFeature";
                AssetDatabase.AddObjectToAsset(ditherFeature, rendererData);
                rendererData.rendererFeatures.Add(ditherFeature);
            }

            if (!hasPixelation)
            {
                var feature = ScriptableObject.CreateInstance<PSX.PixelationRenderFeature>();
                feature.name = "PixelationRenderFeature";
                AssetDatabase.AddObjectToAsset(feature, rendererData);
                rendererData.rendererFeatures.Add(feature);
            }

            EditorUtility.SetDirty(rendererData);
            AssetDatabase.SaveAssets();
        }

        // 2. Настраиваем Global Volume с агрессивным PSP/PS1 профилем (192x108 + 10-bit color + Dithering)
        var profile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
        if (profile != null)
        {
            if (!profile.TryGet(out PSX.Pixelation pix))
            {
                pix = profile.Add<PSX.Pixelation>(true);
            }
            pix.active = true;
            pix.widthPixelation.overrideState = true;
            pix.widthPixelation.value = 540f;
            pix.heightPixelation.overrideState = true;
            pix.heightPixelation.value = 304f;
            pix.colorPrecision.overrideState = true;
            pix.colorPrecision.value = 24f;

            if (!profile.TryGet(out PSX.Dithering dither))
            {
                dither = profile.Add<PSX.Dithering>(true);
            }
            dither.active = true;
            dither.patternIndex.overrideState = true;
            dither.patternIndex.value = 2;
            dither.ditherThreshold.overrideState = true;
            dither.ditherThreshold.value = 1.0f;
            dither.ditherStrength.overrideState = true;
            dither.ditherStrength.value = 0.22f;
            dither.ditherScale.overrideState = true;
            dither.ditherScale.value = 1f;

            EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();

            var volume = Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include);
            if (volume == null)
            {
                GameObject volObj = new GameObject("Global Volume");
                volume = volObj.AddComponent<UnityEngine.Rendering.Volume>();
            }
            volume.isGlobal = true;
            volume.sharedProfile = profile;
            EditorUtility.SetDirty(volume);
        }

        GameObject worldRoot = FindSceneRootObject("GameWorldRoot");
        if (worldRoot != null && worldRoot.transform.Find("__PsxStyleV4") == null)
        {
            RemoveChildIfExists(worldRoot.transform, "__PsxStyleV1");
            RemoveChildIfExists(worldRoot.transform, "__PsxStyleV2");
            RemoveChildIfExists(worldRoot.transform, "__PsxStyleV3");
            GameObject marker = new GameObject("__PsxStyleV4");
            marker.transform.SetParent(worldRoot.transform, false);
        }

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (!string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }

        Debug.Log("RhythmSort: Агрессивная PSP/PS1 стилистика (440x248 + ColorPrecision 20 + Dithering) включена!");
    }

    [MenuItem("Tools/RhythmSort/Setup Room & Conveyor Belt")]
    public static void SetupRoomAndBeltFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            Debug.LogWarning("RhythmSortScene3DSetup: остановите Play Mode перед сборкой комнаты.");
            return;
        }

        EnsureMaterialsFolder();
        LowPolyModelGenerator.GenerateAllModels();

        GameObject worldRoot = FindSceneRootObject("GameWorldRoot");
        if (worldRoot == null)
        {
            Debug.LogWarning("RhythmSortScene3DSetup: не найден GameWorldRoot.");
            return;
        }

        bool wasActive = worldRoot.activeSelf;
        worldRoot.SetActive(true);

        // 1. Импортируем текстуры комнаты, ленты, стола, кнопки и пресса в пиксельном стиле
        Material floorMat = CreateRoomMaterial("Assets/Art/Textures/Room/factory_floor.png", "Assets/Art/Materials/Room_Floor.mat", new Vector2(5f, 4f), true);
        Material ceilingMat = CreateRoomMaterial("Assets/Art/Textures/Room/factory_ceiling.png", "Assets/Art/Materials/Room_Ceiling.mat", new Vector2(4f, 4f), true);
        Material wallBackMat = CreateRoomMaterial("Assets/Art/Textures/Room/factory_wall1.png", "Assets/Art/Materials/Room_WallBack.mat", new Vector2(1f, 1f), false);
        Material wallSideMat = CreateRoomMaterial("Assets/Art/Textures/Room/factory_wall2.png", "Assets/Art/Materials/Room_WallSide.mat", new Vector2(1f, 1f), false);
        Material beltMat = CreateRoomMaterial("Assets/Art/Textures/Room/conveyor_belt.png", "Assets/Art/Materials/Retro_BeltMat.mat", new Vector2(1f, 7f), true);

        Material tableMat = CreateRoomMaterial("Assets/Art/Textures/Room/table.png", "Assets/Art/Materials/Room_Table.mat", new Vector2(1f, 1f), false);
        Material buttonMat = CreateRoomMaterial("Assets/Art/Textures/Room/button.png", "Assets/Art/Materials/Room_Button.mat", new Vector2(1f, 1f), false);
        Material conveyorWallMat = CreateRoomMaterial("Assets/Art/Textures/Room/conveyor_belt_wall.png", "Assets/Art/Materials/Room_ConveyorWall.mat", new Vector2(6f, 1f), true);
        Material pressWarnMat = CreateRoomMaterial("Assets/Art/Textures/Room/press_warning_markings.png", "Assets/Art/Materials/Room_PressWarning.mat", new Vector2(2f, 1f), true);
        Material pressWallMat = CreateRoomMaterial("Assets/Art/Textures/Room/press_wall.png", "Assets/Art/Materials/Room_PressWall.mat", new Vector2(2f, 2f), true);
        Material darkMetalMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_DarkTrim.mat", new Color(0.24f, 0.27f, 0.25f));

        // 2. Создаём компактную комнату цеха (15 x 16 x 5.6 м)
        RemoveChildIfExists(worldRoot.transform, "FactoryFloor");
        RemoveChildIfExists(worldRoot.transform, "FactoryRoom");

        GameObject room = new GameObject("FactoryRoom");
        room.transform.SetParent(worldRoot.transform, false);

        // Пол (Y = -0.01)
        GameObject floor = CreatePrimitiveChild(room.transform, "RoomFloor", PrimitiveType.Quad, new Vector3(0f, -0.01f, -1.5f), new Vector3(15f, 16f, 1f), floorMat);
        floor.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        floor.GetComponent<Collider>().enabled = false;

        // Потолок (Y = 5.6)
        GameObject ceiling = CreatePrimitiveChild(room.transform, "RoomCeiling", PrimitiveType.Quad, new Vector3(0f, 5.6f, -1.5f), new Vector3(15f, 16f, 1f), ceilingMat);
        ceiling.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        ceiling.GetComponent<Collider>().enabled = false;

        // Задняя стена за Котом с плакатами и воротами (Z = +6.5)
        GameObject wallBack = CreatePrimitiveChild(room.transform, "RoomWallBack", PrimitiveType.Quad, new Vector3(0f, 2.8f, 6.5f), new Vector3(15f, 5.6f, 1f), wallBackMat);
        wallBack.transform.localRotation = Quaternion.identity;
        wallBack.GetComponent<Collider>().enabled = false;

        // Левая и правая стены (X = -7.5, +7.5)
        GameObject wallLeft = CreatePrimitiveChild(room.transform, "RoomWallLeft", PrimitiveType.Quad, new Vector3(-7.5f, 2.8f, -1.5f), new Vector3(16f, 5.6f, 1f), wallSideMat);
        wallLeft.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        wallLeft.GetComponent<Collider>().enabled = false;

        GameObject wallRight = CreatePrimitiveChild(room.transform, "RoomWallRight", PrimitiveType.Quad, new Vector3(7.5f, 2.8f, -1.5f), new Vector3(16f, 5.6f, 1f), wallSideMat);
        wallRight.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
        wallRight.GetComponent<Collider>().enabled = false;

        // Передняя стена за спиной камеры (Z = -9.5)
        GameObject wallFront = CreatePrimitiveChild(room.transform, "RoomWallFront", PrimitiveType.Quad, new Vector3(0f, 2.8f, -9.5f), new Vector3(15f, 5.6f, 1f), wallSideMat);
        wallFront.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        wallFront.GetComponent<Collider>().enabled = false;

        // Подвесные промышленные лампы (плафон с текстурой + светящаяся колба + Point Light)
        Material lampShadeMat = CreateRoomMaterial("Assets/Art/Textures/Environment/Lamp_Shade.png", "Assets/Art/Materials/Room_LampShade.mat", Vector2.one, false);
        Material lampBulbMat = GetOrCreateEmissiveMaterial("Assets/Art/Materials/Room_LampBulb.mat", new Color(1.0f, 0.94f, 0.78f), new Color(1.4f, 1.25f, 0.90f));
        GameObject lampShadeModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Environment/Lamp_Shade.obj");
        GameObject lampBulbModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Environment/Lamp_Bulb.obj");

        Vector3[] lampPositions =
        {
            new Vector3(-2.2f, 4.5f, 0.2f),
            new Vector3(2.2f, 4.5f, 0.2f)
        };
        Light[] ceilingLights = new Light[lampPositions.Length];
        for (int i = 0; i < lampPositions.Length; i++)
        {
            GameObject lampRoot = new GameObject($"FactoryLamp_{i}");
            lampRoot.transform.SetParent(room.transform, false);
            lampRoot.transform.localPosition = lampPositions[i];

            if (lampShadeModel != null)
            {
                GameObject shadeInst = Object.Instantiate(lampShadeModel, lampRoot.transform);
                shadeInst.name = "Shade";
                ApplyMaterialRecursive(shadeInst, lampShadeMat);
            }
            if (lampBulbModel != null)
            {
                GameObject bulbInst = Object.Instantiate(lampBulbModel, lampRoot.transform);
                bulbInst.name = "Bulb";
                ApplyMaterialRecursive(bulbInst, lampBulbMat);
            }

            GameObject pointLightObj = new GameObject("PointLight");
            pointLightObj.transform.SetParent(lampRoot.transform, false);
            pointLightObj.transform.localPosition = new Vector3(0f, -0.05f, 0f);
            Light lamp = pointLightObj.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 18f;
            lamp.intensity = 10.5f;
            lamp.color = new Color(0.98f, 0.94f, 0.84f);
            ceilingLights[i] = lamp;
        }

        VfxManager vfxManager = Object.FindAnyObjectByType<VfxManager>(FindObjectsInactive.Include);
        if (vfxManager != null)
        {
            SerializedObject vfxSo = new SerializedObject(vfxManager);
            SerializedProperty pulseProp = vfxSo.FindProperty("beatPulseLights");
            if (pulseProp != null)
            {
                pulseProp.arraySize = ceilingLights.Length;
                for (int i = 0; i < ceilingLights.Length; i++)
                {
                    pulseProp.GetArrayElementAtIndex(i).objectReferenceValue = ceilingLights[i];
                }
                vfxSo.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        Light[] sceneLights = Object.FindObjectsByType<Light>(FindObjectsInactive.Include);
        for (int i = 0; i < sceneLights.Length; i++)
        {
            if (sceneLights[i] != null && sceneLights[i].type == LightType.Directional)
            {
                sceneLights[i].intensity = 0.55f;
                EditorUtility.SetDirty(sceneLights[i]);
            }
        }
        RenderSettings.ambientIntensity = 0.60f;

        // 3. Обновляем ленты конвейера (направление движения справа налево + боковая стенка)
        Transform conveyorAssembly = worldRoot.transform.Find("ConveyorAssembly");
        if (conveyorAssembly != null)
        {
            Transform convBase = conveyorAssembly.Find("ConveyorBase");
            if (convBase != null && convBase.TryGetComponent(out Renderer baseRend) && conveyorWallMat != null)
            {
                baseRend.sharedMaterial = conveyorWallMat;
            }

            Transform chute = conveyorAssembly.Find("LeftDischargeChute");
            if (chute != null && chute.TryGetComponent(out Renderer chuteRend) && conveyorWallMat != null)
            {
                chuteRend.sharedMaterial = conveyorWallMat;
            }

            for (int i = 0; i < 3; i++)
            {
                Transform laneTr = conveyorAssembly.Find($"Lane_{i}");
                if (laneTr == null) continue;

                Transform beltTr = laneTr.Find("BeltSurface");
                if (beltTr != null)
                {
                    beltTr.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    beltTr.localScale = new Vector3(1.48f, 0.08f, 10.2f);
                    if (beltTr.TryGetComponent(out Renderer rend) && beltMat != null)
                    {
                        rend.sharedMaterial = beltMat;
                    }
                }

                if (laneTr.TryGetComponent(out ConveyorBeltVisualController beltCtrl))
                {
                    SerializedObject bSo = new SerializedObject(beltCtrl);
                    bSo.FindProperty("uvTilesPerMeter").floatValue = 0.7f;
                    bSo.FindProperty("scrollAxis").vector2Value = new Vector2(0f, -1f);
                    bSo.FindProperty("uvTiling").vector2Value = new Vector2(1f, 7f);
                    bSo.ApplyModifiedPropertiesWithoutUndo();
                }
            }
        }

        // 4. Назначаем текстуры на стол и уменьшаем кнопку пульта Кота
        Transform catStation = worldRoot.transform.Find("CatOperatorStation");
        if (catStation != null)
        {
            Transform desk = catStation.Find("ControlDesk");
            if (desk != null)
            {
                MeshRenderer deskMr = desk.GetComponent<MeshRenderer>();
                if (deskMr != null) Object.DestroyImmediate(deskMr);
                MeshFilter deskMf = desk.GetComponent<MeshFilter>();
                if (deskMf != null) Object.DestroyImmediate(deskMf);
                Collider deskCol = desk.GetComponent<Collider>();
                if (deskCol != null) Object.DestroyImmediate(deskCol);
                RemoveChildIfExists(desk, "DeskMesh");

                desk.localPosition = Vector3.zero;
                desk.localScale = Vector3.one;

                GameObject catDeskObj = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Environment/CatDesk.obj");
                if (catDeskObj != null)
                {
                    GameObject deskInst = Object.Instantiate(catDeskObj, desk);
                    deskInst.name = "DeskMesh";
                    if (tableMat != null)
                    {
                        ApplyMaterialRecursive(deskInst, tableMat);
                    }
                }
            }

            RemoveChildIfExists(catStation, "DeskButtonBase");
            Material btnBaseMat = CreateRoomMaterial("Assets/Art/Textures/Environment/DeskButtonBase.png", "Assets/Art/Materials/Room_DeskButtonBase.mat", Vector2.one, false);
            Material btnCapMat = CreateRoomMaterial("Assets/Art/Textures/Environment/DeskButtonCap.png", "Assets/Art/Materials/Room_DeskButtonCap.mat", Vector2.one, false);

            GameObject btnBaseObj = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Environment/DeskButtonBase.obj");
            if (btnBaseObj != null)
            {
                GameObject baseInst = Object.Instantiate(btnBaseObj, catStation);
                baseInst.name = "DeskButtonBase";
                baseInst.transform.localPosition = new Vector3(0f, 1.10f, -0.1f);
                baseInst.transform.localScale = Vector3.one;
                ApplyMaterialRecursive(baseInst, btnBaseMat);
            }

            Transform deskBtn = catStation.Find("DeskBigButton");
            if (deskBtn != null)
            {
                MeshRenderer oldMr = deskBtn.GetComponent<MeshRenderer>();
                if (oldMr != null) Object.DestroyImmediate(oldMr);
                MeshFilter oldMf = deskBtn.GetComponent<MeshFilter>();
                if (oldMf != null) Object.DestroyImmediate(oldMf);
                Collider oldCol = deskBtn.GetComponent<Collider>();
                if (oldCol != null) Object.DestroyImmediate(oldCol);
                RemoveChildIfExists(deskBtn, "CapMesh");

                deskBtn.localScale = Vector3.one;
                deskBtn.localPosition = new Vector3(0f, 1.20f, -0.1f);

                GameObject btnCapObj = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Art/Models/Environment/DeskButtonCap.obj");
                if (btnCapObj != null)
                {
                    GameObject capInst = Object.Instantiate(btnCapObj, deskBtn);
                    capInst.name = "CapMesh";
                    ApplyMaterialRecursive(capInst, btnCapMat);
                }
            }
        }

        // 5. Удаляем старый серый столб слева, жёлто-чёрная разметка — на 3 ударных молотках
        RemoveChildIfExists(worldRoot.transform, "PressStationLeft");

        string[] hitZoneNames = { "HitZone_Plastic", "HitZone_Cardboard", "HitZone_Metal" };
        for (int i = 0; i < hitZoneNames.Length; i++)
        {
            Transform hz = worldRoot.transform.Find(hitZoneNames[i]);
            Transform piston = hz != null ? hz.Find("PressPiston") : null;
            if (piston != null && piston.TryGetComponent(out Renderer pistonRend) && pressWarnMat != null)
            {
                pistonRend.sharedMaterial = pressWarnMat;
            }
        }

        RemoveChildIfExists(worldRoot.transform, "PressGantryFrame");
        GameObject gantry = new GameObject("PressGantryFrame");
        gantry.transform.SetParent(worldRoot.transform, false);

        Material frameMat = pressWallMat != null ? pressWallMat : GetOrCreateMaterial("Assets/Art/Materials/Press_IndustrialGreen.mat", new Color(0.36f, 0.50f, 0.37f));
        Material guardMat = pressWarnMat != null ? pressWarnMat : GetOrCreateMaterial("Assets/Art/Materials/Press_SafetyYellow.mat", new Color(0.86f, 0.68f, 0.16f));

        // Массивные боковые станины (колонны) по краям конвейера на X = -3.6 с текстурой press_wall
        CreatePrimitiveChild(gantry.transform, "GantryPillarFront", PrimitiveType.Cube, new Vector3(-3.6f, 1.65f, -2.90f), new Vector3(0.95f, 3.35f, 0.72f), frameMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(gantry.transform, "GantryPillarBack", PrimitiveType.Cube, new Vector3(-3.6f, 1.65f, 2.90f), new Vector3(0.95f, 3.35f, 0.72f), frameMat).GetComponent<Collider>().enabled = false;

        // Башмаки станин у пола
        CreatePrimitiveChild(gantry.transform, "GantryBaseFront", PrimitiveType.Cube, new Vector3(-3.6f, 0.22f, -2.90f), new Vector3(1.20f, 0.44f, 0.96f), darkMetalMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(gantry.transform, "GantryBaseBack", PrimitiveType.Cube, new Vector3(-3.6f, 0.22f, 2.90f), new Vector3(1.20f, 0.44f, 0.96f), darkMetalMat).GetComponent<Collider>().enabled = false;

        // Массивная верхняя траверса (перекладина)
        CreatePrimitiveChild(gantry.transform, "GantryCrossBeam", PrimitiveType.Cube, new Vector3(-3.6f, 2.95f, 0f), new Vector3(1.08f, 0.78f, 6.45f), frameMat).GetComponent<Collider>().enabled = false;

        // Верхняя гидростанция: большой центральный цилиндр + 2 боковых цилиндра + трубы
        CreatePrimitiveChild(gantry.transform, "MainHydroCylinder", PrimitiveType.Cylinder, new Vector3(-3.6f, 3.68f, 0f), new Vector3(0.88f, 0.48f, 0.88f), frameMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(gantry.transform, "SideHydroCylLeft", PrimitiveType.Cylinder, new Vector3(-3.6f, 3.55f, -1.75f), new Vector3(0.46f, 0.36f, 0.46f), darkMetalMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(gantry.transform, "SideHydroCylRight", PrimitiveType.Cylinder, new Vector3(-3.6f, 3.55f, 1.75f), new Vector3(0.46f, 0.36f, 0.46f), darkMetalMat).GetComponent<Collider>().enabled = false;

        GameObject topPipe = CreatePrimitiveChild(gantry.transform, "TopHydroPipe", PrimitiveType.Cylinder, new Vector3(-3.6f, 3.96f, 0f), new Vector3(0.18f, 2.15f, 0.18f), frameMat);
        topPipe.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        topPipe.GetComponent<Collider>().enabled = false;

        // Защитный кожух-козырёк с жёлто-чёрной разметкой press_warning_markings
        CreatePrimitiveChild(gantry.transform, "SafetyGuardBarFront", PrimitiveType.Cube, new Vector3(-3.04f, 2.38f, 0f), new Vector3(0.10f, 0.48f, 5.15f), guardMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(gantry.transform, "SafetyGuardTrimBottom", PrimitiveType.Cube, new Vector3(-3.02f, 2.12f, 0f), new Vector3(0.14f, 0.08f, 5.20f), darkMetalMat).GetComponent<Collider>().enabled = false;

        // Мощные направляющие штоки от траверсы к трём ударным молоткам
        float[] laneZ = { -1.75f, 0f, 1.75f };
        for (int i = 0; i < laneZ.Length; i++)
        {
            GameObject rod = CreatePrimitiveChild(gantry.transform, $"PressGuideRod_{i}", PrimitiveType.Cylinder, new Vector3(-3.6f, 2.22f, laneZ[i]), new Vector3(0.30f, 0.62f, 0.30f), darkMetalMat);
            rod.GetComponent<Collider>().enabled = false;
        }

        // 6. Закрытый полый короб-приёмник мусора слева от конвейера (снаружи закрыт, со стороны конвейера входная щель)
        RemoveChildIfExists(worldRoot.transform, "TrashDisposalChuteBox");
        GameObject chuteBox = new GameObject("TrashDisposalChuteBox");
        chuteBox.transform.SetParent(worldRoot.transform, false);

        Material chuteBodyMat = conveyorWallMat != null ? conveyorWallMat : darkMetalMat;

        // Левая внешняя стенка (X = -6.95)
        CreatePrimitiveChild(chuteBox.transform, "ChuteOuterWall", PrimitiveType.Cube, new Vector3(-6.95f, 0.65f, 0f), new Vector3(0.14f, 1.30f, 5.85f), chuteBodyMat).GetComponent<Collider>().enabled = false;
        // Передняя стенка со стороны камеры (Z = -2.88) — закрывает внутренности от зрителя
        CreatePrimitiveChild(chuteBox.transform, "ChuteFrontWall", PrimitiveType.Cube, new Vector3(-6.05f, 0.65f, -2.88f), new Vector3(1.90f, 1.30f, 0.14f), chuteBodyMat).GetComponent<Collider>().enabled = false;
        // Дальняя стенка (Z = +2.88)
        CreatePrimitiveChild(chuteBox.transform, "ChuteBackWall", PrimitiveType.Cube, new Vector3(-6.05f, 0.65f, 2.88f), new Vector3(1.90f, 1.30f, 0.14f), chuteBodyMat).GetComponent<Collider>().enabled = false;
        // Верхняя крышка (Y = 1.25)
        CreatePrimitiveChild(chuteBox.transform, "ChuteTopRoof", PrimitiveType.Cube, new Vector3(-6.05f, 1.25f, 0f), new Vector3(1.90f, 0.12f, 5.85f), frameMat).GetComponent<Collider>().enabled = false;
        // Дно короба (Y = 0.04)
        CreatePrimitiveChild(chuteBox.transform, "ChuteBottom", PrimitiveType.Cube, new Vector3(-6.05f, 0.04f, 0f), new Vector3(1.90f, 0.08f, 5.85f), darkMetalMat).GetComponent<Collider>().enabled = false;
        // Верхняя кромка над входом с конвейера (щель 0.08..0.96 остаётся открытой для влёта мусора)
        CreatePrimitiveChild(chuteBox.transform, "ChuteIntakeLip", PrimitiveType.Cube, new Vector3(-5.15f, 1.12f, 0f), new Vector3(0.12f, 0.30f, 5.76f), guardMat).GetComponent<Collider>().enabled = false;

        // 6b. Закрытый полый короб-диспенсер справа от конвейера (мусор спавнится внутри и выезжает на ленту)
        RemoveChildIfExists(worldRoot.transform, "TrashSpawnDispenserBox");
        GameObject dispenserBox = new GameObject("TrashSpawnDispenserBox");
        dispenserBox.transform.SetParent(worldRoot.transform, false);

        CreatePrimitiveChild(dispenserBox.transform, "DispenserOuterWall", PrimitiveType.Cube, new Vector3(6.95f, 0.74f, 0f), new Vector3(0.14f, 1.48f, 5.85f), chuteBodyMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(dispenserBox.transform, "DispenserFrontWall", PrimitiveType.Cube, new Vector3(6.05f, 0.74f, -2.88f), new Vector3(1.90f, 1.48f, 0.14f), chuteBodyMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(dispenserBox.transform, "DispenserBackWall", PrimitiveType.Cube, new Vector3(6.05f, 0.74f, 2.88f), new Vector3(1.90f, 1.48f, 0.14f), chuteBodyMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(dispenserBox.transform, "DispenserTopRoof", PrimitiveType.Cube, new Vector3(6.05f, 1.42f, 0f), new Vector3(1.90f, 0.12f, 5.85f), frameMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(dispenserBox.transform, "DispenserBottom", PrimitiveType.Cube, new Vector3(6.05f, 0.04f, 0f), new Vector3(1.90f, 0.08f, 5.85f), darkMetalMat).GetComponent<Collider>().enabled = false;
        CreatePrimitiveChild(dispenserBox.transform, "DispenserOutletLip", PrimitiveType.Cube, new Vector3(5.15f, 1.28f, 0f), new Vector3(0.12f, 0.30f, 5.76f), guardMat).GetComponent<Collider>().enabled = false;

        string[] spawnPointNames = { "SpawnPoint_Plastic", "SpawnPoint_Cardboard", "SpawnPoint_Metal" };
        float[] spawnLaneZ = { -1.75f, 0f, 1.75f };
        for (int i = 0; i < spawnPointNames.Length; i++)
        {
            Transform sp = worldRoot.transform.Find(spawnPointNames[i]);
            if (sp != null)
            {
                sp.localPosition = new Vector3(5.95f, 0.56f, spawnLaneZ[i]);
            }
        }

        // 7. Создаём и привязываем 9 лоу-поли вариантов мусора (по 3 на каждый тип: цельный + сплющенный)
        SetupTrashVariantPrefabsAndPool(worldRoot);

        RemoveChildIfExists(worldRoot.transform, "__Room3DV1");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV2");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV3");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV4");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV5");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV6");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV7");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV8");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV9");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV10");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV11");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV12");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV13");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV14");
        RemoveChildIfExists(worldRoot.transform, "__Room3DV15");
        GameObject marker = new GameObject("__Room3DV15");
        marker.transform.SetParent(worldRoot.transform, false);

        worldRoot.SetActive(wasActive);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (!string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("RhythmSortScene3DSetup: Комната цеха и текстура конвейерной ленты собраны!");
    }

    private static Material CreateRoomMaterial(string texturePath, string materialPath, Vector2 tiling, bool repeatTexture)
    {
        TextureWrapMode targetWrap = repeatTexture ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
        TextureImporter texImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
        if (texImporter != null)
        {
            bool needsReimport =
                texImporter.filterMode != FilterMode.Point ||
                texImporter.textureCompression != TextureImporterCompression.Uncompressed ||
                texImporter.npotScale != TextureImporterNPOTScale.None ||
                texImporter.mipmapEnabled ||
                texImporter.wrapMode != targetWrap;

            if (needsReimport)
            {
                texImporter.filterMode = FilterMode.Point;
                texImporter.textureCompression = TextureImporterCompression.Uncompressed;
                texImporter.npotScale = TextureImporterNPOTScale.None;
                texImporter.mipmapEnabled = false;
                texImporter.wrapMode = targetWrap;
                texImporter.SaveAndReimport();
            }
        }

        Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
        Material mat = GetOrCreateMaterial(materialPath, Color.white);
        mat.color = Color.white;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_BaseMap"))
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
        }
        if (mat.HasProperty("_MainTex"))
        {
            mat.SetTexture("_MainTex", tex);
            mat.SetTextureScale("_MainTex", tiling);
        }
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.05f);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    public static void Setup3DScene(bool saveScene)
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying)
        {
            Debug.LogWarning("RhythmSortScene3DSetup: остановите Play Mode перед пересборкой 3D-сцены.");
            return;
        }

        EnsureMaterialsFolder();
        LowPolyModelGenerator.GenerateAllModels();

        GameObject worldRoot = FindSceneRootObject("GameWorldRoot");
        if (worldRoot == null)
        {
            worldRoot = new GameObject("GameWorldRoot");
        }

        bool wasActive = worldRoot.activeSelf;
        worldRoot.SetActive(true);

        // Очищаем старую декоративную геометрию, сохраняя логические узлы (Spawn, HitZone)
        RemoveChildIfExists(worldRoot.transform, SceneBuiltMarker);
        RemoveChildIfExists(worldRoot.transform, "ConveyorAssembly");
        RemoveChildIfExists(worldRoot.transform, "PressStationLeft");
        RemoveChildIfExists(worldRoot.transform, "CatOperatorStation");
        RemoveChildIfExists(worldRoot.transform, "FactoryFloor");

        Material baseMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_BaseGray.mat", new Color(0.82f, 0.83f, 0.80f));
        Material darkMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_DarkTrim.mat", new Color(0.24f, 0.27f, 0.25f));
        Material beltMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_BeltMat.mat", new Color(0.72f, 0.74f, 0.71f));
        Material railMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_RailMat.mat", new Color(0.20f, 0.23f, 0.21f));
        Material catMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_CatBody.mat", new Color(0.92f, 0.88f, 0.80f));
        Material accentAmberMat = GetOrCreateMaterial("Assets/Art/Materials/Retro_Amber.mat", new Color(0.91f, 0.60f, 0.24f));

        // 1. Пол цеха
        GameObject floor = CreatePrimitiveChild(worldRoot.transform, "FactoryFloor", PrimitiveType.Plane, new Vector3(0f, -0.5f, 1.5f), new Vector3(3.5f, 1f, 2.5f), darkMat);
        floor.GetComponent<Collider>().enabled = false;

        // 2. Конвейерная установка (идёт справа налево по оси X: от +5.2 до -5.2)
        GameObject conveyorAssembly = new GameObject("ConveyorAssembly");
        conveyorAssembly.transform.SetParent(worldRoot.transform, false);

        // Основание конвейерного стола
        CreatePrimitiveChild(conveyorAssembly.transform, "ConveyorBase", PrimitiveType.Cube, new Vector3(0f, 0.22f, 0f), new Vector3(10.6f, 0.44f, 5.6f), baseMat);

        // Боковой наклонный лоток сброса слева (как на рисунке)
        GameObject leftChute = CreatePrimitiveChild(conveyorAssembly.transform, "LeftDischargeChute", PrimitiveType.Cube, new Vector3(-5.85f, 0.30f, 0f), new Vector3(1.1f, 0.16f, 5.8f), darkMat);
        leftChute.transform.localRotation = Quaternion.Euler(0f, 0f, 28f);

        // 3 параллельные дорожки по оси Z:
        // 0 - Plastic (ближняя Z = -1.75), 1 - Cardboard (средняя Z = 0), 2 - Metal (дальняя Z = +1.75)
        float[] laneZ = { -1.75f, 0f, 1.75f };
        string[] spawnNames = { "PlasticSpawn", "CardboardSpawn", "MetalSpawn" };
        string[] hitNames = { "HitZone_Plastic", "HitZone_Cardboard", "HitZone_Metal" };
        Color[] laneColors =
        {
            new Color(0.91f, 0.60f, 0.24f),
            new Color(0.91f, 0.60f, 0.24f),
            new Color(0.91f, 0.60f, 0.24f)
        };

        Transform[] spawnPoints = new Transform[3];
        Transform[] hitPoints = new Transform[3];
        LaneHitZone[] hitZones = new LaneHitZone[3];

        for (int i = 0; i < 3; i++)
        {
            float z = laneZ[i];
            GameObject laneObj = new GameObject($"Lane_{i}");
            laneObj.transform.SetParent(conveyorAssembly.transform, false);

            // Полотно ленты
            GameObject belt = CreatePrimitiveChild(laneObj.transform, "BeltSurface", PrimitiveType.Cube, new Vector3(0f, 0.48f, z), new Vector3(10.2f, 0.08f, 1.48f), beltMat);
            // Борта подсветки линии
            GameObject railFront = CreatePrimitiveChild(laneObj.transform, "RailFront", PrimitiveType.Cube, new Vector3(0f, 0.54f, z - 0.78f), new Vector3(10.2f, 0.08f, 0.08f), railMat);
            GameObject railBack = CreatePrimitiveChild(laneObj.transform, "RailBack", PrimitiveType.Cube, new Vector3(0f, 0.54f, z + 0.78f), new Vector3(10.2f, 0.08f, 0.08f), railMat);

            // Ролики по краям
            GameObject rollerLeft = CreatePrimitiveChild(laneObj.transform, "RollerLeft", PrimitiveType.Cylinder, new Vector3(-5.15f, 0.44f, z), new Vector3(0.24f, 0.72f, 0.24f), darkMat);
            rollerLeft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            GameObject rollerRight = CreatePrimitiveChild(laneObj.transform, "RollerRight", PrimitiveType.Cylinder, new Vector3(5.15f, 0.44f, z), new Vector3(0.24f, 0.72f, 0.24f), darkMat);
            rollerRight.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            // Точка спавна (справа, внутри короба-диспенсера)
            Transform sp = EnsureChildTransform(worldRoot.transform, spawnNames[i]);
            sp.localPosition = new Vector3(5.95f, 0.56f, z);
            sp.localRotation = Quaternion.identity;
            spawnPoints[i] = sp;

            // Хит-зона (слева, напротив пресса)
            Transform hzTr = EnsureChildTransform(worldRoot.transform, hitNames[i]);
            hzTr.localPosition = new Vector3(-3.6f, 0.56f, z);
            hzTr.localRotation = Quaternion.identity;
            hitPoints[i] = hzTr;

            BoxCollider hzCol = GetOrAdd<BoxCollider>(hzTr.gameObject);
            hzCol.isTrigger = true;
            hzCol.size = new Vector3(1.5f, 1.4f, 1.3f);

            LaneHitZone hz = GetOrAdd<LaneHitZone>(hzTr.gameObject);
            hz.laneType = (TrashType)i;
            hitZones[i] = hz;

            // Визуальный маркер хит-зоны + 3D-поршень пресса над дорожкой
            GameObject hitPad = CreatePrimitiveChild(hzTr, "HitPad", PrimitiveType.Cube, new Vector3(0f, -0.02f, 0f), new Vector3(1.1f, 0.04f, 1.44f), railMat);
            hitPad.GetComponent<Collider>().enabled = false;

            GameObject piston = CreatePrimitiveChild(hzTr, "PressPiston", PrimitiveType.Cylinder, new Vector3(0f, 1.35f, 0f), new Vector3(0.55f, 0.45f, 0.55f), baseMat);
            piston.GetComponent<Collider>().enabled = false;

            PressMachineController pressCtrl = GetOrAdd<PressMachineController>(hzTr.gameObject);
            SerializedObject pressSo = new SerializedObject(pressCtrl);
            pressSo.FindProperty("pistonTransform").objectReferenceValue = piston.transform;
            SerializedProperty highlightArr = pressSo.FindProperty("laneHighlightRenderers");
            highlightArr.arraySize = 1;
            highlightArr.GetArrayElementAtIndex(0).objectReferenceValue = hitPad.GetComponent<Renderer>();
            pressSo.ApplyModifiedPropertiesWithoutUndo();
            pressCtrl.Initialize(i, laneColors[i]);

            SerializedObject hzSo = new SerializedObject(hz);
            hzSo.FindProperty("pressMachine").objectReferenceValue = pressCtrl;
            hzSo.ApplyModifiedPropertiesWithoutUndo();

            // Контроллер ленты
            ConveyorBeltVisualController beltCtrl = GetOrAdd<ConveyorBeltVisualController>(laneObj);
            SerializedObject beltSo = new SerializedObject(beltCtrl);
            beltSo.FindProperty("spawnPoint").objectReferenceValue = sp;
            beltSo.FindProperty("hitPoint").objectReferenceValue = hzTr;
            beltSo.FindProperty("scrollAxis").vector2Value = new Vector2(-1f, 0f);
            SerializedProperty beltRends = beltSo.FindProperty("beltRenderers");
            beltRends.arraySize = 1;
            beltRends.GetArrayElementAtIndex(0).objectReferenceValue = belt.GetComponent<Renderer>();
            SerializedProperty railRends = beltSo.FindProperty("sideRailRenderers");
            railRends.arraySize = 2;
            railRends.GetArrayElementAtIndex(0).objectReferenceValue = railFront.GetComponent<Renderer>();
            railRends.GetArrayElementAtIndex(1).objectReferenceValue = railBack.GetComponent<Renderer>();
            SerializedProperty rollerArr = beltSo.FindProperty("rollerTransforms");
            rollerArr.arraySize = 2;
            rollerArr.GetArrayElementAtIndex(0).objectReferenceValue = rollerLeft.transform;
            rollerArr.GetArrayElementAtIndex(1).objectReferenceValue = rollerRight.transform;
            beltSo.ApplyModifiedPropertiesWithoutUndo();
            beltCtrl.ConfigureGeometry(sp, hzTr, 1.0f, 0.24f);
        }

        // 3. Декоративная высокая колонна Пресса слева (как на рисунке слева сверху)
        GameObject pressStation = new GameObject("PressStationLeft");
        pressStation.transform.SetParent(worldRoot.transform, false);
        pressStation.transform.localPosition = new Vector3(-4.8f, 0f, 2.9f);
        CreatePrimitiveChild(pressStation.transform, "PressPlatform", PrimitiveType.Cube, new Vector3(0f, 0.18f, 0f), new Vector3(1.6f, 0.36f, 3.2f), baseMat);
        CreatePrimitiveChild(pressStation.transform, "PressTowerColumn", PrimitiveType.Cylinder, new Vector3(0f, 1.85f, 0.2f), new Vector3(0.65f, 1.6f, 0.65f), baseMat);

        // 4. Станция Кота-оператора за пультом (позади конвейера, чуть левее центра как на рисунке)
        GameObject catStation = new GameObject("CatOperatorStation");
        catStation.transform.SetParent(worldRoot.transform, false);
        catStation.transform.localPosition = new Vector3(-1.35f, 0f, 4.35f);

        // Пульт с большой круглой кнопкой и рычагом выбора дорожки
        CreatePrimitiveChild(catStation.transform, "ControlDesk", PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f), new Vector3(2.0f, 1.1f, 1.2f), baseMat);
        GameObject deskBtn = CreatePrimitiveChild(catStation.transform, "DeskBigButton", PrimitiveType.Cylinder, new Vector3(0f, 1.18f, -0.1f), new Vector3(0.68f, 0.14f, 0.68f), accentAmberMat);
        GameObject lever = CreatePrimitiveChild(catStation.transform, "LaneLever", PrimitiveType.Cube, new Vector3(-0.65f, 1.22f, -0.15f), new Vector3(0.08f, 0.32f, 0.08f), darkMat);

        // 3D-заглушка Кота за пультом (лицом к конвейеру)
        GameObject catRoot = new GameObject("CatCharacter");
        catRoot.transform.SetParent(catStation.transform, false);
        catRoot.transform.localPosition = new Vector3(0f, 0f, 0.85f);

        GameObject catBody = new GameObject("CatBodyRoot");
        catBody.transform.SetParent(catRoot.transform, false);
        CreatePrimitiveChild(catBody.transform, "Torso", PrimitiveType.Capsule, new Vector3(0f, 1.15f, 0f), new Vector3(0.65f, 0.60f, 0.55f), catMat);

        GameObject catHead = new GameObject("CatHeadBone");
        catHead.transform.SetParent(catBody.transform, false);
        catHead.transform.localPosition = new Vector3(0f, 1.92f, 0f);
        CreatePrimitiveChild(catHead.transform, "Head", PrimitiveType.Sphere, Vector3.zero, new Vector3(0.62f, 0.56f, 0.58f), catMat);
        CreatePrimitiveChild(catHead.transform, "Ear_L", PrimitiveType.Cube, new Vector3(-0.20f, 0.30f, 0f), new Vector3(0.14f, 0.20f, 0.10f), catMat).transform.localRotation = Quaternion.Euler(0f, 0f, 18f);
        CreatePrimitiveChild(catHead.transform, "Ear_R", PrimitiveType.Cube, new Vector3(0.20f, 0.30f, 0f), new Vector3(0.14f, 0.20f, 0.10f), catMat).transform.localRotation = Quaternion.Euler(0f, 0f, -18f);

        CatCharacterController catCtrl = GetOrAdd<CatCharacterController>(catRoot);
        SerializedObject catSo = new SerializedObject(catCtrl);
        catSo.FindProperty("bodyRoot").objectReferenceValue = catBody.transform;
        catSo.FindProperty("headBone").objectReferenceValue = catHead.transform;
        catSo.FindProperty("deskButtonTransform").objectReferenceValue = deskBtn.transform;
        catSo.FindProperty("laneSwitchLeverTransform").objectReferenceValue = lever.transform;
        catSo.ApplyModifiedPropertiesWithoutUndo();

        // 5. Обновляем ссылки в TrashSpawner и SortingInputManager
        TrashSpawner spawner = Object.FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        if (spawner != null)
        {
            SerializedObject spSo = new SerializedObject(spawner);
            SerializedProperty spArr = spSo.FindProperty("laneSpawnPoints");
            spArr.arraySize = 3;
            SerializedProperty htArr = spSo.FindProperty("laneHitPoints");
            htArr.arraySize = 3;

            for (int i = 0; i < 3; i++)
            {
                spArr.GetArrayElementAtIndex(i).objectReferenceValue = spawnPoints[i];
                htArr.GetArrayElementAtIndex(i).objectReferenceValue = hitPoints[i];
            }
            spSo.ApplyModifiedPropertiesWithoutUndo();
        }

        SortingInputManager inputMgr = Object.FindAnyObjectByType<SortingInputManager>(FindObjectsInactive.Include);
        if (inputMgr != null)
        {
            SerializedObject inSo = new SerializedObject(inputMgr);
            SerializedProperty lanesArr = inSo.FindProperty("lanes");
            lanesArr.arraySize = 3;
            for (int i = 0; i < 3; i++)
            {
                lanesArr.GetArrayElementAtIndex(i).objectReferenceValue = hitZones[i];
            }
            inSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 6. Настраиваем пресеты камеры (игровой ракурс точно под картинку)
        if (Camera.main != null)
        {
            CameraViewController camCtrl = GetOrAdd<CameraViewController>(Camera.main.gameObject);
            SerializedObject camSo = new SerializedObject(camCtrl);

            SerializedProperty mainMenuPreset = camSo.FindProperty("mainMenuPreset");
            mainMenuPreset.FindPropertyRelative("position").vector3Value = new Vector3(-2.6f, 2.4f, 0.2f);
            mainMenuPreset.FindPropertyRelative("eulerAngles").vector3Value = new Vector3(12f, 22f, 0f);
            mainMenuPreset.FindPropertyRelative("fieldOfView").floatValue = 45f;

            SerializedProperty gpPresets = camSo.FindProperty("gameplayPresets");
            gpPresets.arraySize = 3;

            // Пресет 0: Изометрия точно по картинке (конвейер горизонтально, Кот за пультом, пресс слева)
            SerializedProperty p0 = gpPresets.GetArrayElementAtIndex(0);
            p0.FindPropertyRelative("id").enumValueIndex = (int)CameraViewPresetId.GameplayIsometric;
            p0.FindPropertyRelative("position").vector3Value = new Vector3(0.4f, 5.4f, -8.8f);
            p0.FindPropertyRelative("eulerAngles").vector3Value = new Vector3(23f, -4f, 0f);
            p0.FindPropertyRelative("fieldOfView").floatValue = 46f;

            // Пресет 1: Вид сверху
            SerializedProperty p1 = gpPresets.GetArrayElementAtIndex(1);
            p1.FindPropertyRelative("id").enumValueIndex = (int)CameraViewPresetId.GameplayTopDown;
            p1.FindPropertyRelative("position").vector3Value = new Vector3(0f, 10.5f, -2.5f);
            p1.FindPropertyRelative("eulerAngles").vector3Value = new Vector3(72f, 0f, 0f);
            p1.FindPropertyRelative("fieldOfView").floatValue = 48f;

            // Пресет 2: Динамичный сбоку
            SerializedProperty p2 = gpPresets.GetArrayElementAtIndex(2);
            p2.FindPropertyRelative("id").enumValueIndex = (int)CameraViewPresetId.GameplayAction;
            p2.FindPropertyRelative("position").vector3Value = new Vector3(4.5f, 4.2f, -6.5f);
            p2.FindPropertyRelative("eulerAngles").vector3Value = new Vector3(22f, -32f, 0f);
            p2.FindPropertyRelative("fieldOfView").floatValue = 52f;

            camSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // 7. Обновляем префабы мусора (Plastic, Cardboard, Metal) под силуэты с картинки и MeshSwap
        UpdateTrashPrefab("Assets/Prefabs/Plastic.prefab", TrashType.Plastic, baseMat, new Color(0.86f, 0.90f, 0.94f));
        UpdateTrashPrefab("Assets/Prefabs/Cardboard.prefab", TrashType.Cardboard, baseMat, new Color(0.85f, 0.72f, 0.52f));
        UpdateTrashPrefab("Assets/Prefabs/Metal.prefab", TrashType.Metal, baseMat, new Color(0.75f, 0.78f, 0.80f));

        // Маркер, чтобы автонастройка не перезатирала ручные правки повторно
        GameObject marker = new GameObject(SceneBuiltMarker);
        marker.transform.SetParent(worldRoot.transform, false);

        worldRoot.SetActive(wasActive);

        Scene activeScene = SceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(activeScene);
        if (saveScene && !string.IsNullOrEmpty(activeScene.path))
        {
            EditorSceneManager.SaveScene(activeScene);
        }

        AssetDatabase.SaveAssets();
        Debug.Log("RhythmSortScene3DSetup: 3D-сцена перестроена по вайрфрейму игровой сцены!");
    }

    private static void UpdateTrashPrefab(string prefabPath, TrashType trashType, Material baseMat, Color tint)
    {
        if (!File.Exists(prefabPath))
        {
            return;
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        if (root == null) return;

        // Удаляем лишние меш-компоненты с корня, оставляя логику и коллайдер
        MeshRenderer rootMr = root.GetComponent<MeshRenderer>();
        if (rootMr != null) Object.DestroyImmediate(rootMr);
        MeshFilter rootMf = root.GetComponent<MeshFilter>();
        if (rootMf != null) Object.DestroyImmediate(rootMf);

        BoxCollider col = GetOrAdd<BoxCollider>(root);
        col.center = new Vector3(0f, 0.35f, 0f);
        col.size = new Vector3(0.65f, 0.7f, 0.65f);

        RemoveChildIfExists(root.transform, "IntactModelRoot");
        RemoveChildIfExists(root.transform, "CrushedModelRoot");

        Material mat = GetOrCreateMaterial($"Assets/Art/Materials/Trash_{trashType}.mat", tint);

        GameObject intact = new GameObject("IntactModelRoot");
        intact.transform.SetParent(root.transform, false);

        if (trashType == TrashType.Plastic)
        {
            // Лист/пакет (как на ближней дорожке рисунка)
            CreatePrimitiveChild(intact.transform, "Sheet", PrimitiveType.Cube, new Vector3(0f, 0.35f, 0f), new Vector3(0.45f, 0.65f, 0.14f), mat).GetComponent<Collider>().enabled = false;
        }
        else if (trashType == TrashType.Cardboard)
        {
            // Цилиндр/тубус (как на средней дорожке рисунка)
            CreatePrimitiveChild(intact.transform, "Tube", PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.44f, 0.36f, 0.44f), mat).GetComponent<Collider>().enabled = false;
        }
        else
        {
            // Комок/облачко (как на дальней дорожке рисунка)
            CreatePrimitiveChild(intact.transform, "LumpA", PrimitiveType.Sphere, new Vector3(-0.14f, 0.28f, 0f), new Vector3(0.38f, 0.34f, 0.36f), mat).GetComponent<Collider>().enabled = false;
            CreatePrimitiveChild(intact.transform, "LumpB", PrimitiveType.Sphere, new Vector3(0.14f, 0.28f, 0f), new Vector3(0.38f, 0.34f, 0.36f), mat).GetComponent<Collider>().enabled = false;
            CreatePrimitiveChild(intact.transform, "LumpC", PrimitiveType.Sphere, new Vector3(0f, 0.42f, 0f), new Vector3(0.40f, 0.34f, 0.38f), mat).GetComponent<Collider>().enabled = false;
        }

        // Сплющенный вариант (брикет) для MeshSwap
        GameObject crushed = new GameObject("CrushedModelRoot");
        crushed.transform.SetParent(root.transform, false);
        CreatePrimitiveChild(crushed.transform, "Briquette", PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(0.66f, 0.15f, 0.56f), mat).GetComponent<Collider>().enabled = false;
        crushed.SetActive(false);

        TrashVisualController vis = GetOrAdd<TrashVisualController>(root);
        SerializedObject visSo = new SerializedObject(vis);
        visSo.FindProperty("crushMode").enumValueIndex = (int)TrashCrushVisualMode.MeshSwap;
        visSo.FindProperty("intactModelRoot").objectReferenceValue = intact;
        visSo.FindProperty("crushedModelRoot").objectReferenceValue = crushed;
        visSo.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    private static Transform EnsureChildTransform(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null)
        {
            return existing;
        }

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    private static void RemoveChildIfExists(Transform parent, string name)
    {
        Transform tr = parent.Find(name);
        if (tr != null)
        {
            Object.DestroyImmediate(tr.gameObject);
        }
    }

    private static GameObject CreatePrimitiveChild(Transform parent, string name, PrimitiveType type, Vector3 localPos, Vector3 localScale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = localScale;
        if (mat != null && go.TryGetComponent(out Renderer rend))
        {
            rend.sharedMaterial = mat;
        }
        return go;
    }

    private static void EnsureMaterialsFolder()
    {
        EnsureFolder("Assets/Art");
        EnsureFolder("Assets/Art/Materials");
    }

    private static Material GetOrCreateMaterial(string path, Color color)
    {
        Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            return existing;
        }

        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        Material mat = new Material(shader);
        mat.color = color;
        if (mat.HasProperty("_BaseColor"))
        {
            mat.SetColor("_BaseColor", color);
        }
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    private static void EnsureFolder(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath)) return;
        string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
        string name = Path.GetFileName(folderPath);
        if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(name))
        {
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, name);
        }
    }

    private static void SetupTrashVariantPrefabsAndPool(GameObject worldRoot)
    {
        EnsureFolder("Assets/Prefabs");
        EnsureFolder("Assets/Prefabs/Trash");

        Material plasticMat0 = CreateRoomMaterial("Assets/Art/Textures/Trash/Plastic_Bottle.png", "Assets/Art/Materials/Trash_Plastic_0.mat", Vector2.one, false);
        Material plasticMat1 = CreateRoomMaterial("Assets/Art/Textures/Trash/Plastic_Cup.png", "Assets/Art/Materials/Trash_Plastic_1.mat", Vector2.one, false);
        Material plasticMat2 = CreateRoomMaterial("Assets/Art/Textures/Trash/Plastic_Canister.png", "Assets/Art/Materials/Trash_Plastic_2.mat", Vector2.one, false);

        Material cardboardMat0 = CreateRoomMaterial("Assets/Art/Textures/Trash/Cardboard_Box.png", "Assets/Art/Materials/Trash_Cardboard_0.mat", Vector2.one, false);
        Material cardboardMat1 = CreateRoomMaterial("Assets/Art/Textures/Trash/Cardboard_Tube.png", "Assets/Art/Materials/Trash_Cardboard_1.mat", Vector2.one, false);
        Material cardboardMat2 = CreateRoomMaterial("Assets/Art/Textures/Trash/Cardboard_Carton.png", "Assets/Art/Materials/Trash_Cardboard_2.mat", Vector2.one, false);

        Material metalMat0 = CreateRoomMaterial("Assets/Art/Textures/Trash/Metal_Can.png", "Assets/Art/Materials/Trash_Metal_0.mat", Vector2.one, false);
        Material metalMat1 = CreateRoomMaterial("Assets/Art/Textures/Trash/Metal_Barrel.png", "Assets/Art/Materials/Trash_Metal_1.mat", Vector2.one, false);
        Material metalMat2 = CreateRoomMaterial("Assets/Art/Textures/Trash/Metal_Gear.png", "Assets/Art/Materials/Trash_Metal_2.mat", Vector2.one, false);

        GameObject[] plasticVariants =
        {
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Plastic_0.prefab", TrashType.Plastic,
                "Assets/Art/Models/Trash/Plastic/Plastic_Bottle_Intact.obj",
                "Assets/Art/Models/Trash/Plastic/Plastic_Bottle_Crushed.obj", plasticMat0),
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Plastic_1.prefab", TrashType.Plastic,
                "Assets/Art/Models/Trash/Plastic/Plastic_Cup_Intact.obj",
                "Assets/Art/Models/Trash/Plastic/Plastic_Cup_Crushed.obj", plasticMat1),
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Plastic_2.prefab", TrashType.Plastic,
                "Assets/Art/Models/Trash/Plastic/Plastic_Canister_Intact.obj",
                "Assets/Art/Models/Trash/Plastic/Plastic_Canister_Crushed.obj", plasticMat2)
        };

        GameObject[] cardboardVariants =
        {
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Cardboard_0.prefab", TrashType.Cardboard,
                "Assets/Art/Models/Trash/Cardboard/Cardboard_Box_Intact.obj",
                "Assets/Art/Models/Trash/Cardboard/Cardboard_Box_Crushed.obj", cardboardMat0),
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Cardboard_1.prefab", TrashType.Cardboard,
                "Assets/Art/Models/Trash/Cardboard/Cardboard_Tube_Intact.obj",
                "Assets/Art/Models/Trash/Cardboard/Cardboard_Tube_Crushed.obj", cardboardMat1),
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Cardboard_2.prefab", TrashType.Cardboard,
                "Assets/Art/Models/Trash/Cardboard/Cardboard_Carton_Intact.obj",
                "Assets/Art/Models/Trash/Cardboard/Cardboard_Carton_Crushed.obj", cardboardMat2)
        };

        GameObject[] metalVariants =
        {
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Metal_0.prefab", TrashType.Metal,
                "Assets/Art/Models/Trash/Metal/Metal_Can_Intact.obj",
                "Assets/Art/Models/Trash/Metal/Metal_Can_Crushed.obj", metalMat0),
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Metal_1.prefab", TrashType.Metal,
                "Assets/Art/Models/Trash/Metal/Metal_Barrel_Intact.obj",
                "Assets/Art/Models/Trash/Metal/Metal_Barrel_Crushed.obj", metalMat1),
            CreateOrUpdateObjTrashPrefab("Assets/Prefabs/Trash/Metal_2.prefab", TrashType.Metal,
                "Assets/Art/Models/Trash/Metal/Metal_Gear_Intact.obj",
                "Assets/Art/Models/Trash/Metal/Metal_Gear_Crushed.obj", metalMat2)
        };

        TrashSpawner spawner = Object.FindAnyObjectByType<TrashSpawner>(FindObjectsInactive.Include);
        TrashObjectPool pool = Object.FindAnyObjectByType<TrashObjectPool>(FindObjectsInactive.Include);
        if (pool == null)
        {
            Transform parent = (spawner != null && spawner.transform.parent != null)
                ? spawner.transform.parent
                : (worldRoot != null ? worldRoot.transform : null);
            GameObject poolGo = new GameObject("TrashObjectPool");
            if (parent != null)
            {
                poolGo.transform.SetParent(parent, false);
            }
            pool = poolGo.AddComponent<TrashObjectPool>();
        }

        SerializedObject poolSo = new SerializedObject(pool);
        SerializedProperty groupsProp = poolSo.FindProperty("variantGroups");
        if (groupsProp != null)
        {
            groupsProp.arraySize = 3;
            AssignTrashVariantGroup(groupsProp.GetArrayElementAtIndex(0), TrashType.Plastic, plasticVariants);
            AssignTrashVariantGroup(groupsProp.GetArrayElementAtIndex(1), TrashType.Cardboard, cardboardVariants);
            AssignTrashVariantGroup(groupsProp.GetArrayElementAtIndex(2), TrashType.Metal, metalVariants);
            poolSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pool);
        }

        if (spawner != null)
        {
            SerializedObject spawnerSo = new SerializedObject(spawner);
            SerializedProperty poolRef = spawnerSo.FindProperty("objectPool");
            if (poolRef != null)
            {
                poolRef.objectReferenceValue = pool;
            }
            SerializedProperty fallbacksProp = spawnerSo.FindProperty("trashPrefabs");
            if (fallbacksProp != null)
            {
                fallbacksProp.arraySize = 3;
                fallbacksProp.GetArrayElementAtIndex(0).objectReferenceValue = plasticVariants[0];
                fallbacksProp.GetArrayElementAtIndex(1).objectReferenceValue = cardboardVariants[0];
                fallbacksProp.GetArrayElementAtIndex(2).objectReferenceValue = metalVariants[0];
            }
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(spawner);
        }
    }

    private static void AssignTrashVariantGroup(SerializedProperty groupProp, TrashType type, GameObject[] variants)
    {
        groupProp.FindPropertyRelative("trashType").enumValueIndex = (int)type;
        SerializedProperty arrProp = groupProp.FindPropertyRelative("variantPrefabs");
        arrProp.arraySize = variants.Length;
        for (int i = 0; i < variants.Length; i++)
        {
            arrProp.GetArrayElementAtIndex(i).objectReferenceValue = variants[i];
        }
    }

    private static GameObject CreateOrUpdateObjTrashPrefab(
        string prefabPath,
        TrashType trashType,
        string intactObjPath,
        string crushedObjPath,
        Material mat)
    {
        bool loadedFromPrefab = File.Exists(prefabPath);
        GameObject root = loadedFromPrefab
            ? PrefabUtility.LoadPrefabContents(prefabPath)
            : new GameObject(Path.GetFileNameWithoutExtension(prefabPath));

        BoxCollider col = GetOrAdd<BoxCollider>(root);
        col.isTrigger = true;
        col.center = new Vector3(0f, 0.30f, 0f);
        col.size = new Vector3(0.55f, 0.60f, 0.55f);

        Rigidbody rb = GetOrAdd<Rigidbody>(root);
        rb.isKinematic = true;
        rb.useGravity = false;

        TrashController tc = GetOrAdd<TrashController>(root);
        tc.trashType = trashType;

        RemoveChildIfExists(root.transform, "IntactModelRoot");
        RemoveChildIfExists(root.transform, "CrushedModelRoot");

        GameObject intact = new GameObject("IntactModelRoot");
        intact.transform.SetParent(root.transform, false);
        GameObject intactObj = AssetDatabase.LoadAssetAtPath<GameObject>(intactObjPath);
        if (intactObj != null)
        {
            GameObject inst = Object.Instantiate(intactObj, intact.transform);
            inst.name = "Mesh";
            ApplyMaterialRecursive(inst, mat);
        }

        GameObject crushed = new GameObject("CrushedModelRoot");
        crushed.transform.SetParent(root.transform, false);
        GameObject crushedObj = AssetDatabase.LoadAssetAtPath<GameObject>(crushedObjPath);
        if (crushedObj != null)
        {
            GameObject inst = Object.Instantiate(crushedObj, crushed.transform);
            inst.name = "Mesh";
            ApplyMaterialRecursive(inst, mat);
        }
        crushed.SetActive(false);

        TrashVisualController vis = GetOrAdd<TrashVisualController>(root);
        SerializedObject visSo = new SerializedObject(vis);
        visSo.FindProperty("crushMode").enumValueIndex = (int)TrashCrushVisualMode.MeshSwap;
        visSo.FindProperty("intactModelRoot").objectReferenceValue = intact;
        visSo.FindProperty("crushedModelRoot").objectReferenceValue = crushed;
        visSo.ApplyModifiedPropertiesWithoutUndo();

        GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        if (loadedFromPrefab)
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        else
        {
            Object.DestroyImmediate(root);
        }

        return savedPrefab;
    }

    private static Material GetOrCreateEmissiveMaterial(string path, Color baseColor, Color emissionColor)
    {
        Material mat = GetOrCreateMaterial(path, baseColor);
        if (mat != null && mat.HasProperty("_EmissionColor"))
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emissionColor);
            EditorUtility.SetDirty(mat);
        }
        return mat;
    }

    private static void ApplyMaterialRecursive(GameObject root, Material mat)
    {
        if (root == null || mat == null) return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].sharedMaterial = mat;
        }
    }

    private static T GetOrAdd<T>(GameObject go) where T : Component
    {
        T comp = go.GetComponent<T>();
        return comp != null ? comp : go.AddComponent<T>();
    }
}
