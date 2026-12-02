using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

/// <summary>
/// MinAgeCinemaBuilder — Live visible Age of Empires IV world, terrain, biome, prefab,
/// water, lighting, shadow, and NavMesh builder executed directly inside the open Unity Editor.
/// </summary>
public static class MinAgeCinemaBuilder
{
    private const string BlenderDir = "Assets/Models/BlenderCrafted";
    private const string PrefabDir = "Assets/Prefabs";
    private const string PropsDir = "Assets/Prefabs/Props";
    private const string LayerDir = "Assets/Materials/AoE4PBR/TerrainLayers";
    private const string PbrTexDir = "Assets/Textures/PBR";

    [MenuItem("Tools/MinAge Cinema/Build Complete AoE World")]
    public static string BuildCompleteAoEWorld()
    {
        Debug.Log("[MinAgeCinemaBuilder] === STARTING AGE OF EMPIRES CINEMA WORLD BUILD ===");

        EnsureFolders();
        ConfigureBlenderFbxImporters();
        PBRAndEnvironmentUpgrader.ConfigurePbrTextureImporters();

        // 1. Upgrade resource, deer, house & prop prefabs with live Blender 5.2 FBX meshes
        var builtPrefabs = BuildAndUpgradeBlenderPrefabs();
        UpgradeAnimatedDeerPrefab();
        GameObject housePrefab = BuildHousePrefab();
        if (housePrefab != null) builtPrefabs["House"] = housePrefab;

        // 2. Sculpt AoE "Golden Valley" Terrain + paint 6-layer multi-biome splatmaps & dirt roads
        SculptAndPaintAoETerrain();

        // 3. Create shimmering animated medieval ponds + NavMesh carving + shoreline rocks
        BuildScenicWaterPonds();

        // 4. Add ambient golden valley dust motes emitter
        EnsureValleyAtmosphereObject();

        // 5. Upgrade Lighting, 2-cascade fast soft shadows, procedural golden-hour skybox & warm valley haze
        ApplyCinemaLightingAndShadows();

        // 6. Wire all brand-new Blender prefabs onto ResourceSpawner, BuildingSpawner & Mirror NetworkManager
        WireSceneSpawners(builtPrefabs);
        RegisterNetworkSpawnPrefabs(housePrefab);

        // 7. Rebuild NavMeshSurface over the sculpted hills & ponds
        RebuildNavMesh();

        // 8. Frame Scene View visibly over Player 0's valley so the user sees the transformation live!
        FocusSceneViewOnBase();

        var scene = EditorSceneManager.GetActiveScene();
        if (scene.isLoaded && !Application.isPlaying)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string summary = $"AoE World Built: 6-biome sculpted terrain, 2 animated ponds, {builtPrefabs.Count} Blender-crafted prefabs wired, 4-cascade golden shadows & NavMesh baked!";
        Debug.Log($"[MinAgeCinemaBuilder] {summary}");
        return summary;
    }

    private static void EnsureFolders()
    {
        if (!AssetDatabase.IsValidFolder(PropsDir))
            AssetDatabase.CreateFolder(PrefabDir, "Props");
        if (!AssetDatabase.IsValidFolder("Assets/Materials/AoE4PBR"))
            AssetDatabase.CreateFolder("Assets/Materials", "AoE4PBR");
        if (!AssetDatabase.IsValidFolder(LayerDir))
            AssetDatabase.CreateFolder("Assets/Materials/AoE4PBR", "TerrainLayers");
    }

    private static void ConfigureBlenderFbxImporters()
    {
        if (!AssetDatabase.IsValidFolder(BlenderDir)) return;
        string[] guids = AssetDatabase.FindAssets("t:Model", new[] { BlenderDir });
        foreach (string guid in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            ModelImporter imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) continue;
            bool dirty = false;
            if (imp.materialImportMode != ModelImporterMaterialImportMode.ImportStandard)
            {
                imp.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
                dirty = true;
            }
            if (imp.materialLocation != ModelImporterMaterialLocation.InPrefab)
            {
                imp.materialLocation = ModelImporterMaterialLocation.InPrefab;
                dirty = true;
            }
            if (!imp.isReadable)
            {
                imp.isReadable = true;
                dirty = true;
            }
            bool isAnimatedRig = path.EndsWith("AoE_Deer_Animated.fbx", System.StringComparison.OrdinalIgnoreCase);
            if (!isAnimatedRig && !imp.bakeAxisConversion)
            {
                imp.bakeAxisConversion = true;
                dirty = true;
            }
            if (dirty) imp.SaveAndReimport();
        }
    }

    // =========================================================================
    // 1. BLENDER 5.2 FBX -> UNITY GAME PREFABS
    // =========================================================================
    private static float SmoothStep01(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / Mathf.Max(1e-5f, edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    private static Dictionary<string, GameObject> BuildAndUpgradeBlenderPrefabs()
    {
        var map = new Dictionary<string, GameObject>();

        // Smaller, crisp tactical Age of Empires tree & prop proportions!
        GameObject treeA = SwapPrefabVisual("Assets/Prefabs/Tree.prefab", $"{BlenderDir}/AoE_OakTree_A.fbx", "Visual", Vector3.one * 0.50f, 0.42f, 2.5f);
        if (treeA != null) map["OakTreeA"] = treeA;

        map["OakTreeB"] = CreateResourceVariantFromTemplate("Assets/Prefabs/Tree.prefab", $"{PrefabDir}/OakTreeB.prefab", $"{BlenderDir}/AoE_OakTree_B.fbx", Vector3.one * 0.52f, ResourceType.Wood, 200, false);
        map["PineTree"] = CreateResourceVariantFromTemplate("Assets/Prefabs/Tree.prefab", $"{PrefabDir}/PineTree.prefab", $"{BlenderDir}/AoE_PineTree.fbx", Vector3.one * 0.56f, ResourceType.Wood, 200, false);

        GameObject goldMine = SwapPrefabVisual("Assets/Prefabs/GoldMine.prefab", $"{BlenderDir}/AoE_GoldMine.fbx", "Visual", Vector3.one * 0.85f, 1.3f, 1.6f);
        if (goldMine != null) map["GoldMine"] = goldMine;

        map["BerryBush"] = CreateResourceVariantFromTemplate("Assets/Prefabs/Tree.prefab", $"{PrefabDir}/BerryBush.prefab", $"{BlenderDir}/AoE_BerryBush.fbx", Vector3.one * 0.72f, ResourceType.Food, 250, false);
        map["StoneQuarry"] = CreateResourceVariantFromTemplate("Assets/Prefabs/Tree.prefab", $"{PrefabDir}/StoneQuarry.prefab", $"{BlenderDir}/AoE_StoneQuarry.fbx", Vector3.one * 0.78f, ResourceType.Gold, 300, false);
        map["RelicShrine"] = CreatePropPrefab($"{PrefabDir}/RelicShrine.prefab", $"{BlenderDir}/AoE_RelicShrine.fbx", Vector3.one * 0.82f, MedievalPropAtmosphere.PropEffectKind.RelicShrine, addFX: true);

        map["VillageWell"] = CreatePropPrefab($"{PropsDir}/VillageWell.prefab", $"{BlenderDir}/AoE_VillageWell.fbx", Vector3.one * 0.68f, default, addFX: false);
        map["TorchBrazier"] = CreatePropPrefab($"{PropsDir}/TorchBrazier.prefab", $"{BlenderDir}/AoE_TorchBrazier.fbx", Vector3.one * 0.64f, MedievalPropAtmosphere.PropEffectKind.TorchBrazier, addFX: true);
        map["RallyBanner"] = CreatePropPrefab($"{PropsDir}/RallyBanner.prefab", $"{BlenderDir}/AoE_RallyBanner.fbx", Vector3.one * 0.74f, default, addFX: false);
        map["SupplyCart"] = CreatePropPrefab($"{PropsDir}/SupplyCart.prefab", $"{BlenderDir}/AoE_SupplyCart.fbx", Vector3.one * 0.68f, default, addFX: false);
        map["Campfire"] = CreatePropPrefab($"{PropsDir}/Campfire.prefab", $"{BlenderDir}/AoE_Campfire.fbx", Vector3.one * 0.70f, MedievalPropAtmosphere.PropEffectKind.Campfire, addFX: true);
        map["WoodenFence"] = CreatePropPrefab($"{PropsDir}/WoodenFence.prefab", $"{BlenderDir}/AoE_WoodenFence.fbx", Vector3.one * 0.72f, default, addFX: false);
        map["BoulderCluster"] = CreatePropPrefab($"{PropsDir}/BoulderCluster.prefab", $"{BlenderDir}/AoE_BoulderCluster.fbx", Vector3.one * 0.88f, default, addFX: false);

        return map;
    }

    /// <summary>
    /// Wires the brand-new Blender-rigged Woodland Stag (Idle, Walk, Die clips) into
    /// Assets/Animations/DeerAnimator.controller and Assets/Prefabs/Animal.prefab.
    /// </summary>
    private static void UpgradeAnimatedDeerPrefab()
    {
        string deerFbxPath = $"{BlenderDir}/AoE_Deer_Animated.fbx";
        ModelImporter imp = AssetImporter.GetAtPath(deerFbxPath) as ModelImporter;
        if (imp != null)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = true;
            imp.bakeAxisConversion = false; // Generic rig handles orientation natively
            var clips = imp.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    bool isDie = clips[i].name.IndexOf("Die", System.StringComparison.OrdinalIgnoreCase) >= 0;
                    clips[i].loopTime = !isDie;
                }
                imp.clipAnimations = clips;
            }
            imp.SaveAndReimport();
        }

        GameObject deerFbx = AssetDatabase.LoadAssetAtPath<GameObject>(deerFbxPath);
        if (deerFbx == null) { Debug.LogWarning("[MinAgeCinemaBuilder] AoE_Deer_Animated.fbx not found."); return; }

        // Extract Idle, Walk, Die clips
        AnimationClip idleClip = null, walkClip = null, dieClip = null;
        foreach (Object sub in AssetDatabase.LoadAllAssetsAtPath(deerFbxPath))
        {
            if (sub is AnimationClip c && !c.name.StartsWith("__preview__"))
            {
                if (c.name.IndexOf("Walk", System.StringComparison.OrdinalIgnoreCase) >= 0) walkClip = c;
                else if (c.name.IndexOf("Die", System.StringComparison.OrdinalIgnoreCase) >= 0) dieClip = c;
                else if (c.name.IndexOf("Idle", System.StringComparison.OrdinalIgnoreCase) >= 0) idleClip = c;
            }
        }

        // Build clean DeerAnimator.controller
        if (!AssetDatabase.IsValidFolder("Assets/Animations"))
            AssetDatabase.CreateFolder("Assets", "Animations");
        string ctrlPath = "Assets/Animations/DeerAnimator.controller";
        var ctrl = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        ctrl.AddParameter("IsWalking", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var stIdle = sm.AddState("Idle"); stIdle.motion = idleClip;
        var stWalk = sm.AddState("Walk"); stWalk.motion = walkClip;
        var stDie  = sm.AddState("Die");  stDie.motion = dieClip;
        sm.defaultState = stIdle;

        var t1 = stIdle.AddTransition(stWalk); t1.hasExitTime = false; t1.duration = 0.15f; t1.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "IsWalking");
        var t2 = stWalk.AddTransition(stIdle); t2.hasExitTime = false; t2.duration = 0.18f; t2.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0, "IsWalking");
        var t3 = sm.AddAnyStateTransition(stDie); t3.hasExitTime = false; t3.duration = 0.12f; t3.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0, "Die");

        EditorUtility.SetDirty(ctrl);
        AssetDatabase.SaveAssets();

        // Update Assets/Prefabs/Animal.prefab with our sleek new rigged Stag!
        string animalPrefabPath = "Assets/Prefabs/Animal.prefab";
        if (!File.Exists(animalPrefabPath)) return;

        GameObject root = PrefabUtility.LoadPrefabContents(animalPrefabPath);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(deerFbx, root.transform);
            vis.name = "Visual";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = Quaternion.identity;
            vis.transform.localScale = Vector3.one * 0.72f;

            Animator anim = vis.GetComponent<Animator>();
            if (anim == null) anim = vis.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            // Remove stray root Animator if present so child rig Animator is authoritative
            Animator rootAnim = root.GetComponent<Animator>();
            if (rootAnim != null) Object.DestroyImmediate(rootAnim);

            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            AnimalNode an = root.GetComponent<AnimalNode>();
            if (an != null)
            {
                an.visualRoot = vis;
                an.animator = anim;
                EditorUtility.SetDirty(an);
            }

            PrefabUtility.SaveAsPrefabAsset(root, animalPrefabPath);
            Debug.Log($"[MinAgeCinemaBuilder] Upgraded Animal.prefab with rigged Blender Stag (Idle={idleClip?.name}, Walk={walkClip?.name}, Die={dieClip?.name})!");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>
    /// Creates Assets/Prefabs/House.prefab AND Assets/Resources/Prefabs/House.prefab (+10 Max Pop, 50 Wood).
    /// </summary>
    private static GameObject BuildHousePrefab()
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{BlenderDir}/AoE_House.fbx");
        if (fbx == null) return null;

        if (!AssetDatabase.IsValidFolder("Assets/Resources/Prefabs"))
            AssetDatabase.CreateFolder("Assets/Resources", "Prefabs");

        string outPath = $"{PrefabDir}/House.prefab";
        string resPath = "Assets/Resources/Prefabs/House.prefab";

        GameObject root = new GameObject("House");
        try
        {
            int bLayer = LayerMask.NameToLayer("Building");
            if (bLayer >= 0) root.layer = bLayer;

            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            vis.name = "Visual";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = fbx.transform.localRotation;
            vis.transform.localScale = Vector3.one * 0.92f;
            if (bLayer >= 0) vis.layer = bLayer;

            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                if (bLayer >= 0) r.gameObject.layer = bLayer;
            }

            BoxCollider bc = root.AddComponent<BoxCollider>();
            bc.size = new Vector3(2.8f, 3.0f, 2.5f);
            bc.center = new Vector3(0f, 1.5f, 0f);

            root.AddComponent<Mirror.NetworkIdentity>();
            House house = root.AddComponent<House>();
            FogRevealer fr = root.AddComponent<FogRevealer>();
            fr.VisionRadius = 14f;

            PrefabUtility.SaveAsPrefabAsset(root, outPath);
            PrefabUtility.SaveAsPrefabAsset(root, resPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(outPath);
    }

    private static void RegisterNetworkSpawnPrefabs(GameObject housePrefab)
    {
        if (housePrefab == null) return;
        GameObject resHouse = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Resources/Prefabs/House.prefab");
        // Register in active scene RTSNetworkManager (if present) and MainMenu.unity
        void RegisterInCurrentScene()
        {
            foreach (var nm in Object.FindObjectsOfType<RTSNetworkManager>(true))
            {
                if (nm == null) continue;
                bool changed = false;
                if (!nm.spawnPrefabs.Contains(housePrefab)) { nm.spawnPrefabs.Add(housePrefab); changed = true; }
                if (resHouse != null && !nm.spawnPrefabs.Contains(resHouse)) { nm.spawnPrefabs.Add(resHouse); changed = true; }
                if (changed) EditorUtility.SetDirty(nm);
            }
        }
        RegisterInCurrentScene();
    }

    private static GameObject SwapPrefabVisual(string prefabPath, string fbxPath, string visualChildName, Vector3 visualScale, float colRadius, float colHeight)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null || !File.Exists(prefabPath)) return null;

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            // Remove old visual children (keep colliders/scripts on root)
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            // Also remove any stray MeshRenderer directly on root
            var rootMr = root.GetComponent<MeshRenderer>();
            if (rootMr != null) Object.DestroyImmediate(rootMr);
            var rootMf = root.GetComponent<MeshFilter>();
            if (rootMf != null) Object.DestroyImmediate(rootMf);

            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            vis.name = visualChildName;
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = fbx.transform.localRotation;
            vis.transform.localScale = visualScale;

            // Reset root rotation so prefab always spawns cleanly upright
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            // Ensure ResourceNode points to our clean new Visual child
            ResourceNode rn = root.GetComponent<ResourceNode>();
            if (rn != null)
            {
                rn.visualRoot = vis;
                EditorUtility.SetDirty(rn);
            }

            // Ensure clean clickable collider on root
            CapsuleCollider cc = root.GetComponent<CapsuleCollider>();
            if (cc != null)
            {
                cc.radius = colRadius;
                cc.height = colHeight;
                cc.center = new Vector3(0f, colHeight * 0.5f, 0f);
            }

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
    }

    private static GameObject CreateResourceVariantFromTemplate(string templatePath, string outPrefabPath, string fbxPath, Vector3 visualScale, ResourceType resType, int totalAmount, bool requiresKill)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null) return null;

        if (!File.Exists(outPrefabPath) && File.Exists(templatePath))
            AssetDatabase.CopyAsset(templatePath, outPrefabPath);

        if (!File.Exists(outPrefabPath)) return null;

        GameObject root = PrefabUtility.LoadPrefabContents(outPrefabPath);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
                Object.DestroyImmediate(root.transform.GetChild(i).gameObject);

            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            vis.name = "Visual";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = fbx.transform.localRotation;
            vis.transform.localScale = visualScale;

            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            ResourceNode rn = root.GetComponent<ResourceNode>();
            if (rn != null)
            {
                rn.visualRoot = vis;
                rn.requiresKill = requiresKill;
                SerializedObject so = new SerializedObject(rn);
                so.FindProperty("resourceType").enumValueIndex = (int)resType;
                so.FindProperty("totalAmount").intValue = totalAmount;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, outPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(outPrefabPath);
    }

    private static GameObject CreatePropPrefab(string outPath, string fbxPath, Vector3 scale, MedievalPropAtmosphere.PropEffectKind fxKind, bool addFX)
    {
        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
        if (fbx == null) return null;

        GameObject root = new GameObject(Path.GetFileNameWithoutExtension(outPath));
        try
        {
            GameObject vis = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            vis.name = "Visual";
            vis.transform.localPosition = Vector3.zero;
            vis.transform.localRotation = fbx.transform.localRotation;
            vis.transform.localScale = scale;

            foreach (var r in vis.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }

            if (addFX)
            {
                var fx = root.AddComponent<MedievalPropAtmosphere>();
                fx.kind = fxKind;
            }

            PrefabUtility.SaveAsPrefabAsset(root, outPath);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
        return AssetDatabase.LoadAssetAtPath<GameObject>(outPath);
    }

    // =========================================================================
    // 2. TRUE AGE OF EMPIRES TERRAIN SCULPTING & 6-BIOME SPLATMAPS
    // =========================================================================
    private static void SculptAndPaintAoETerrain()
    {
        Terrain terrain = Object.FindObjectOfType<Terrain>();
        if (terrain == null || terrain.terrainData == null)
        {
            Debug.LogWarning("[MinAgeCinemaBuilder] No Terrain found in GameScene!");
            return;
        }

        TerrainData td = terrain.terrainData;
        // Normalize Terrain size to 200x30x200 at (-100, 0, -100) for crisp 16-bit heightmap precision
        terrain.transform.position = new Vector3(-100f, 0f, -100f);
        td.size = new Vector3(200f, 30f, 200f);
        td.alphamapResolution = 512;

        Vector3 tPos = terrain.transform.position;
        Vector3 tSize = td.size;

        // Collect all player base positions from SpawnAreaManager so every spawn gets a fair flat plateau + trade road!
        List<Vector3> baseSpots = new List<Vector3>();
        SpawnAreaManager area = Object.FindObjectOfType<SpawnAreaManager>();
        float mapHalf = 100f;
        MapBoundary mb = Object.FindObjectOfType<MapBoundary>();
        if (mb != null) mapHalf = mb.HalfSize;
        if (mapHalf < 40f) mapHalf = 100f;

        if (area != null)
        {
            int n = 10;
            float inset = 36f;
            float radius = Mathf.Max(mapHalf - inset, mapHalf * 0.45f);
            for (int i = 0; i < n; i++)
            {
                float a = ((i + 0.5f) / n) * Mathf.PI * 2f;
                Vector3 sp = new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius);
                Vector3 toCenter = (Vector3.zero - sp).normalized;
                baseSpots.Add(sp + toCenter * 4f);
            }
        }
        else
        {
            baseSpots.Add(new Vector3(-60f, 0f, -60f));
            baseSpots.Add(new Vector3( 60f, 0f,  60f));
        }

        // --- A. SCULPT ROLLING MEDIEVAL HILLS, FAIR BASE PLATEAUS & POND BASINS ---
        int hmRes = td.heightmapResolution;
        float[,] heights = new float[hmRes, hmRes];
        float maxTerrainH = td.size.y;
        const float basePlateauHeight = 1.00f; // meters above y=0 so ponds dip cleanly to 0.15m!

        for (int y = 0; y < hmRes; y++)
        {
            float tz = (float)y / (hmRes - 1);
            float wz = tPos.z + tz * tSize.z;
            for (int x = 0; x < hmRes; x++)
            {
                float tx = (float)x / (hmRes - 1);
                float wx = tPos.x + tx * tSize.x;

                // Multi-octave rolling Age of Empires pastoral hills
                float n1 = Mathf.PerlinNoise(wx * 0.015f + 13.7f, wz * 0.015f + 29.3f);
                float n2 = Mathf.PerlinNoise(wx * 0.038f + 51.1f, wz * 0.038f + 8.4f);
                float n3 = Mathf.PerlinNoise(wx * 0.080f + 2.3f,  wz * 0.080f + 91.2f);
                float hill = (n1 * 0.60f + n2 * 0.28f + n3 * 0.12f);

                // Dramatic natural perimeter ridges at map edges
                float edgeDist = Mathf.Max(Mathf.Abs(wx), Mathf.Abs(wz));
                float rimBoost = SmoothStep01(mapHalf - 12f, mapHalf + 4f, edgeDist) * 4.2f;

                // Contested central sacred plateau at (0, 0) for Relic Shrines
                float centerDist = Mathf.Sqrt(wx * wx + wz * wz);
                float centerHill = (1f - SmoothStep01(8f, 24f, centerDist)) * 1.15f;

                float hMeters = basePlateauHeight + (hill - 0.35f) * 2.8f + rimBoost + centerHill;

                // Flatten smooth fair plateaus around every player base spawn
                for (int b = 0; b < baseSpots.Count; b++)
                {
                    float dx = wx - baseSpots[b].x;
                    float dz = wz - baseSpots[b].z;
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d < 30f)
                    {
                        float flatT = 1f - SmoothStep01(18f, 30f, d);
                        hMeters = Mathf.Lerp(hMeters, basePlateauHeight, flatT);
                    }
                }

                // Gently smooth trade roads so armies march cleanly
                float roadDist = DistToTradeNetwork(wx, wz, baseSpots);
                if (roadDist < 8f)
                {
                    float rt = 1f - SmoothStep01(2.8f, 8f, roadDist);
                    hMeters = Mathf.Lerp(hMeters, Mathf.Min(hMeters, basePlateauHeight + 0.55f), rt * 0.65f);
                }

                // Carve 2 scenic valley pond basins (below water surface y = 0.66m!)
                for (int p = 0; p < ResourceSpawner.ScenicPondZones.Length; p++)
                {
                    Vector3 pc = ResourceSpawner.ScenicPondZones[p];
                    float pd = Vector2.Distance(new Vector2(wx, wz), new Vector2(pc.x, pc.z));
                    if (pd < 15.5f)
                    {
                        float basinT = 1f - SmoothStep01(6.5f, 15.5f, pd);
                        hMeters = Mathf.Lerp(hMeters, 0.12f, basinT);
                    }
                }

                heights[y, x] = Mathf.Clamp01(hMeters / maxTerrainH);
            }
        }
        td.SetHeights(0, 0, heights);

        // --- B. CREATE 6 SEAMLESS PBR TERRAIN LAYERS ---
        TerrainLayer[] layers = new TerrainLayer[]
        {
            CreateOrUpdateLayer("L0_Meadow",      "aoe4_meadow_albedo.png",            "aoe4_meadow_normal.png",            7.5f, 0.18f),
            CreateOrUpdateLayer("L1_Wildflowers", "aoe4_wildflower_meadow_albedo.png", "aoe4_wildflower_meadow_normal.png", 8.5f, 0.20f),
            CreateOrUpdateLayer("L2_DirtRoad",    "aoe4_dirt_road_albedo.png",         "aoe4_dirt_road_normal.png",         6.0f, 0.14f),
            CreateOrUpdateLayer("L3_ForestFloor", "aoe4_forest_floor_albedo.png",      "aoe4_forest_floor_normal.png",      6.5f, 0.12f),
            CreateOrUpdateLayer("L4_CliffRock",   "aoe4_cliff_rock_albedo.png",        "aoe4_cliff_rock_normal.png",        7.0f, 0.22f),
            CreateOrUpdateLayer("L5_RiverSand",   "aoe4_river_sand_albedo.png",        "aoe4_river_sand_normal.png",        5.5f, 0.16f),
        };
        td.terrainLayers = layers;

        // --- C. PAINT ORGANIC 6-LAYER BIOME SPLATMAPS ---
        int amW = td.alphamapWidth;
        int amH = td.alphamapHeight;
        float[,,] maps = new float[amH, amW, layers.Length];

        for (int y = 0; y < amH; y++)
        {
            float tz = (float)y / (amH - 1);
            float wz = tPos.z + tz * tSize.z;
            for (int x = 0; x < amW; x++)
            {
                float tx = (float)x / (amW - 1);
                float wx = tPos.x + tx * tSize.x;

                float hWorld = td.GetInterpolatedHeight(tx, tz);
                float steep = td.GetSteepness(tx, tz);

                float macro = Mathf.PerlinNoise(wx * 0.028f + 4.1f, wz * 0.028f + 19.7f);
                float detail = Mathf.PerlinNoise(wx * 0.085f + 77.2f, wz * 0.085f + 33.9f);
                float forestNoise = Mathf.PerlinNoise(wx * 0.042f + 120.5f, wz * 0.042f + 61.3f);

                // Base grass vs wildflower clover variation (breaks up tiling naturally!)
                float wMeadow = 0.55f + 0.35f * (1f - macro);
                float wWild = SmoothStep01(0.36f, 0.78f, macro * 0.7f + detail * 0.3f) * 0.95f;

                // Forest floor mulch in shaded pockets & hillsides
                float wForest = SmoothStep01(0.56f, 0.82f, forestNoise) * 0.85f;
                if (hWorld > 1.95f) wForest += 0.35f;

                // Beaten medieval dirt roads & soft organic worn earth around Town Centers
                float wRoad = 0f;
                float rDist = DistToTradeNetwork(wx, wz, baseSpots);
                float jitter = (detail - 0.5f) * 1.4f;
                if (rDist + jitter < 3.8f)
                    wRoad = Mathf.Max(wRoad, (1f - SmoothStep01(1.4f, 3.8f, rDist + jitter)) * 1.45f);

                for (int b = 0; b < baseSpots.Count; b++)
                {
                    float bd = Vector2.Distance(new Vector2(wx, wz), new Vector2(baseSpots[b].x, baseSpots[b].z));
                    if (bd + jitter < 11.5f)
                    {
                        float plaza = (1f - SmoothStep01(4.2f, 11.5f, bd + jitter)) * 0.95f;
                        wRoad = Mathf.Max(wRoad, plaza);
                        wForest *= (1f - plaza);
                    }
                }

                // Central relic plaza worn stone/earth crossroads
                float cDist = Mathf.Sqrt(wx * wx + wz * wz);
                if (cDist + jitter < 9.5f)
                    wRoad = Mathf.Max(wRoad, (1f - SmoothStep01(4.2f, 9.5f, cDist + jitter)) * 0.95f);

                // Weathered cliff rock on steep slopes & perimeter ridges
                float wRock = SmoothStep01(9.5f, 22f, steep) * 1.6f;
                if (hWorld > 2.8f) wRock += SmoothStep01(2.8f, 4.8f, hWorld) * 0.95f;

                // Warm golden riverbank sand ringing every pond
                float wSand = 0f;
                for (int p = 0; p < ResourceSpawner.ScenicPondZones.Length; p++)
                {
                    Vector3 pc = ResourceSpawner.ScenicPondZones[p];
                    float pd = Vector2.Distance(new Vector2(wx, wz), new Vector2(pc.x, pc.z));
                    if (pd + jitter < 14.5f)
                    {
                        wSand = Mathf.Max(wSand, (1f - SmoothStep01(8.2f, 14.5f, pd + jitter)) * 2.0f);
                    }
                }

                float sum = wMeadow + wWild + wRoad + wForest + wRock + wSand + 1e-5f;
                maps[y, x, 0] = wMeadow / sum;
                maps[y, x, 1] = wWild / sum;
                maps[y, x, 2] = wRoad / sum;
                maps[y, x, 3] = wForest / sum;
                maps[y, x, 4] = wRock / sum;
                maps[y, x, 5] = wSand / sum;
            }
        }
        td.SetAlphamaps(0, 0, maps);
        td.SyncHeightmap();

        // Terrain detail / shadow polish (fast LOD for 60 FPS on any PC)
        terrain.shadowCastingMode = ShadowCastingMode.On;
        terrain.drawInstanced = false;
        terrain.basemapDistance = 115f;
        terrain.heightmapPixelError = 10f;
        terrain.Flush();

        EditorUtility.SetDirty(td);
        EditorUtility.SetDirty(terrain);
    }

    private static float DistToTradeNetwork(float wx, float wz, List<Vector3> baseSpots)
    {
        Vector2 p = new Vector2(wx, wz);
        float best = 999f;
        // Connect key opposite bases + ring road through central crossroads (0,0) with graceful sine meander!
        int step = Mathf.Max(1, baseSpots.Count / 4);
        for (int i = 0; i < baseSpots.Count; i += step)
        {
            Vector2 a = new Vector2(baseSpots[i].x, baseSpots[i].z);
            Vector2 b = Vector2.zero;
            float d = DistanceToWindingSegment(p, a, b, i * 1.7f);
            if (d < best) best = d;
        }
        return best;
    }

    private static float DistanceToWindingSegment(Vector2 p, Vector2 a, Vector2 b, float phase)
    {
        Vector2 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-4f) return Vector2.Distance(p, a);
        float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq);
        Vector2 perp = new Vector2(-ab.y, ab.x).normalized;
        float curve = Mathf.Sin(t * Mathf.PI) * Mathf.Sin(t * Mathf.PI * 2.0f + phase) * 5.2f;
        Vector2 closest = a + ab * t + perp * curve;
        return Vector2.Distance(p, closest);
    }

    private static TerrainLayer CreateOrUpdateLayer(string layerName, string albedoFile, string normalFile, float tileMeters, float smoothness)
    {
        string path = $"{LayerDir}/{layerName}.terrainlayer";
        TerrainLayer layer = AssetDatabase.LoadAssetAtPath<TerrainLayer>(path);
        if (layer == null)
        {
            layer = new TerrainLayer();
            AssetDatabase.CreateAsset(layer, path);
        }
        layer.diffuseTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexDir}/{albedoFile}");
        layer.normalMapTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"{PbrTexDir}/{normalFile}");
        layer.tileSize = new Vector2(tileMeters, tileMeters);
        layer.normalScale = 1.15f;
        layer.smoothness = smoothness;
        layer.metallic = 0f;
        EditorUtility.SetDirty(layer);
        return layer;
    }

    // =========================================================================
    // 3. SHIMMERING MEDIEVAL WATER PONDS + NAVMESH CARVING + SHORELINE PROPS
    // =========================================================================
    private static void BuildScenicWaterPonds()
    {
        GameObject old = GameObject.Find("AoE_ScenicPonds");
        if (old != null) Object.DestroyImmediate(old);

        GameObject root = new GameObject("AoE_ScenicPonds");
        Shader waterShader = Shader.Find("Custom/AoE4Water");
        Material waterMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/AoE4PBR/AoE4Water.mat");
        if (waterMat == null && waterShader != null)
        {
            waterMat = new Material(waterShader);
            AssetDatabase.CreateAsset(waterMat, "Assets/Materials/AoE4PBR/AoE4Water.mat");
        }
        else if (waterMat != null && waterShader != null)
        {
            waterMat.shader = waterShader;
        }

        Terrain terrain = Object.FindObjectOfType<Terrain>();
        float baseY = terrain != null ? terrain.transform.position.y : 0f;
        GameObject boulderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PropsDir}/BoulderCluster.prefab");
        GameObject pinePrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PrefabDir}/PineTree.prefab");

        for (int i = 0; i < ResourceSpawner.ScenicPondZones.Length; i++)
        {
            Vector3 c = ResourceSpawner.ScenicPondZones[i];
            GameObject pond = GameObject.CreatePrimitive(PrimitiveType.Plane);
            pond.name = $"ScenicPond_{i + 1}";
            pond.transform.SetParent(root.transform, false);
            pond.transform.position = new Vector3(c.x, baseY + 0.68f, c.z);
            pond.transform.localScale = new Vector3(2.35f, 1f, 2.35f);
            Object.DestroyImmediate(pond.GetComponent<Collider>());

            MeshRenderer mr = pond.GetComponent<MeshRenderer>();
            if (waterMat != null) mr.sharedMaterial = waterMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;

            // NavMeshObstacle carving so villagers & armies cleanly path around deep ponds
            NavMeshObstacle obs = pond.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Capsule;
            obs.radius = 4.2f; // in local space * 2.35 ~= 9.9m water exclusion
            obs.height = 3f;
            obs.carving = true;

            // Dress pond shoreline with scenic mossy boulders
            if (boulderPrefab != null)
            {
                for (int r = 0; r < 5; r++)
                {
                    float ang = (r / 5f) * Mathf.PI * 2f + i * 0.9f;
                    Vector3 bp = new Vector3(c.x + Mathf.Cos(ang) * 11.2f, 0f, c.z + Mathf.Sin(ang) * 11.2f);
                    bp.y = terrain != null ? terrain.SampleHeight(bp) + baseY - 0.1f : baseY;
                    GameObject rock = (GameObject)PrefabUtility.InstantiatePrefab(boulderPrefab, root.transform);
                    rock.transform.position = bp;
                    rock.transform.rotation = Quaternion.Euler(0f, ang * Mathf.Rad2Deg, 0f);
                    rock.transform.localScale = Vector3.one * (0.75f + (r % 3) * 0.25f);
                }
            }
        }
    }

    private static void EnsureValleyAtmosphereObject()
    {
        GameObject existing = GameObject.Find("AoE_ValleySunMotes");
        if (existing != null) Object.DestroyImmediate(existing);
        GameObject go = new GameObject("AoE_ValleySunMotes");
        var fx = go.AddComponent<MedievalPropAtmosphere>();
        fx.kind = MedievalPropAtmosphere.PropEffectKind.AmbientValley;
    }

    // =========================================================================
    // 4. GOLDEN-HOUR CINEMA LIGHTING, 4-CASCADE SOFT SHADOWS & SKYBOX
    // =========================================================================
    [MenuItem("Tools/MinAge Cinema/Apply Golden-Hour Cinema Lighting")]
    public static void ApplyCinemaLightingAndShadows()
    {
        // Balanced high-FPS RTS shadows (runs smoothly at 60 FPS on GTX 1650 & laptops!)
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowProjection = ShadowProjection.StableFit;
        QualitySettings.shadowCascades = 2;
        QualitySettings.shadowCascade2Split = 0.35f;
        QualitySettings.shadowDistance = 72f;
        QualitySettings.antiAliasing = 0;

        // Warm golden afternoon directional sun (38 deg elev, 35 deg azimuth for crisp Age of Empires shadows)
        Light sun = RenderSettings.sun;
        if (sun == null)
        {
            foreach (Light l in Object.FindObjectsOfType<Light>())
                if (l.type == LightType.Directional) { sun = l; break; }
        }
        if (sun != null)
        {
            sun.transform.rotation = Quaternion.Euler(38f, 35f, 0f);
            sun.color = MinAgePalette.SunGolden;
            sun.intensity = 1.42f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            RenderSettings.sun = sun;
            EditorUtility.SetDirty(sun);
        }

        // Cool-sky / warm-earth Trilight ambient so shadow sides glow rich slate-blue, never muddy grey
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = MinAgePalette.AmbientSky;
        RenderSettings.ambientEquatorColor = MinAgePalette.AmbientEquator;
        RenderSettings.ambientGroundColor = MinAgePalette.AmbientGround;
        RenderSettings.ambientIntensity = 1.05f;

        // Subtle warm valley atmospheric haze for cinematic depth
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = MinAgePalette.ValleyHaze;
        RenderSettings.fogDensity = 0.0036f;

        // Procedural Golden-Hour Skybox (clean reflections on water & metallic gold)
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            string skyPath = "Assets/Materials/AoE4PBR/AoE4_GoldenSkybox.mat";
            Material skyMat = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
            if (skyMat == null)
            {
                skyMat = new Material(skyShader);
                AssetDatabase.CreateAsset(skyMat, skyPath);
            }
            skyMat.SetFloat("_SunSize", 0.055f);
            skyMat.SetFloat("_SunSizeConvergence", 6f);
            skyMat.SetFloat("_AtmosphereThickness", 1.15f);
            skyMat.SetColor("_SkyTint", new Color(0.42f, 0.56f, 0.78f));
            skyMat.SetColor("_GroundColor", new Color(0.32f, 0.30f, 0.24f));
            skyMat.SetFloat("_Exposure", 1.15f);
            RenderSettings.skybox = skyMat;
            EditorUtility.SetDirty(skyMat);
        }

        // Ensure Main Camera uses crisp lightweight rendering (no heavy MSAA+HDR overhead on entry GPUs)
        Camera mainCam = Camera.main ?? Object.FindObjectOfType<Camera>();
        if (mainCam != null)
        {
            mainCam.allowHDR = false;
            mainCam.allowMSAA = false;
            mainCam.farClipPlane = 240f;
            EditorUtility.SetDirty(mainCam);
        }
    }

    // =========================================================================
    // 5. WIRE PREFABS ONTO SCENE SPAWNERS & REBAKE NAVMESH
    // =========================================================================
    private static void WireSceneSpawners(Dictionary<string, GameObject> prefabs)
    {
        ResourceSpawner rs = Object.FindObjectOfType<ResourceSpawner>();
        if (rs != null)
        {
            SerializedObject so = new SerializedObject(rs);
            SetObjProp(so, "treePrefab", prefabs, "OakTreeA");
            SetObjProp(so, "oakTreeBPrefab", prefabs, "OakTreeB");
            SetObjProp(so, "pineTreePrefab", prefabs, "PineTree");
            SetObjProp(so, "minePrefab", prefabs, "GoldMine");
            SetObjProp(so, "berryBushPrefab", prefabs, "BerryBush");
            SetObjProp(so, "stoneQuarryPrefab", prefabs, "StoneQuarry");
            SetObjProp(so, "relicShrinePrefab", prefabs, "RelicShrine");
            SetObjProp(so, "boulderClusterPrefab", prefabs, "BoulderCluster");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rs);
        }

        BuildingSpawner[] bss = Object.FindObjectsOfType<BuildingSpawner>();
        GameObject cavPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cavarly.prefab");
        foreach (var bs in bss)
        {
            SerializedObject so = new SerializedObject(bs);
            if (cavPrefab != null)
            {
                var p = so.FindProperty("scoutPrefab");
                if (p != null) p.objectReferenceValue = cavPrefab;
            }
            var vCount = so.FindProperty("startingVillagerCount");
            if (vCount != null) vCount.intValue = 4;
            SetObjProp(so, "villageWellPrefab", prefabs, "VillageWell");
            SetObjProp(so, "torchBrazierPrefab", prefabs, "TorchBrazier");
            SetObjProp(so, "supplyCartPrefab", prefabs, "SupplyCart");
            SetObjProp(so, "campfirePrefab", prefabs, "Campfire");
            SetObjProp(so, "rallyBannerPrefab", prefabs, "RallyBanner");
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(bs);
        }
    }

    private static void SetObjProp(SerializedObject so, string propName, Dictionary<string, GameObject> map, string key)
    {
        if (!map.TryGetValue(key, out GameObject obj) || obj == null) return;
        SerializedProperty p = so.FindProperty(propName);
        if (p != null) p.objectReferenceValue = obj;
    }

    private static void RebuildNavMesh()
    {
        NavMeshSurface[] surfaces = Object.FindObjectsOfType<NavMeshSurface>();
        foreach (var s in surfaces)
        {
            if (s == null) continue;
            s.BuildNavMesh();
            EditorUtility.SetDirty(s);
        }
        Debug.Log($"[MinAgeCinemaBuilder] Rebuilt {surfaces.Length} NavMeshSurface(s) over sculpted AoE terrain.");
    }

    public static void FocusSceneViewOnBase()
    {
        SceneView sv = SceneView.lastActiveSceneView;
        if (sv != null)
        {
            sv.LookAt(new Vector3(0f, 1.5f, 0f), Quaternion.Euler(36f, -32f, 0f), 78f);
            sv.Repaint();
        }
    }

    public static string GetDiagnosticsJson()
    {
        Terrain t = Object.FindObjectOfType<Terrain>();
        string tInfo = "none";
        if (t != null && t.terrainData != null)
        {
            var td = t.terrainData;
            var layers = td.terrainLayers;
            string lNames = "";
            if (layers != null)
                foreach (var l in layers)
                    lNames += (l != null ? $"{l.name}(tex={(l.diffuseTexture!=null?l.diffuseTexture.name:"NULL")},tile={l.tileSize})" : "null") + "; ";
            tInfo = $"pos={t.transform.position}, size={td.size}, mat={(t.materialTemplate!=null?t.materialTemplate.shader.name:"default")}, layers={layers?.Length}: [{lNames}], amRes={td.alphamapResolution}, hmRes={td.heightmapResolution}, sample0={t.SampleHeight(Vector3.zero):F2}";
        }
        GameObject fog = GameObject.Find("FogPlane");
        string fogInfo = fog != null ? $"pos={fog.transform.position}, scale={fog.transform.localScale}, active={fog.activeSelf}" : "none";
        BuildingSpawner bs = Object.FindObjectOfType<BuildingSpawner>();
        string bsInfo = bs != null ? $"name={bs.name}" : "none";
        GameObject berry = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/BerryBush.prefab");
        string berryRot = berry != null ? $"rootRot={berry.transform.localEulerAngles}, childRot={(berry.transform.childCount>0?berry.transform.GetChild(0).localEulerAngles.ToString():"none")}" : "none";
        GameObject gold = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/GoldMine.prefab");
        string goldInfo = gold != null ? $"rootRot={gold.transform.localEulerAngles}, children={gold.transform.childCount}, first={(gold.transform.childCount>0?gold.transform.GetChild(0).name:"none")}" : "none";
        return $"{{\"terrain\":\"{tInfo}\",\"fog\":\"{fogInfo}\",\"bs\":\"{bsInfo}\",\"berry\":\"{berryRot}\",\"gold\":\"{goldInfo}\"}}";
    }
}
