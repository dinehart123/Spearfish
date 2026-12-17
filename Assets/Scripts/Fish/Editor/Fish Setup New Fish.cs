using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menus for the seven fish added after the first batch: flounder, sockeye salmon, channel catfish, bluefin tuna, swordfish,
/// hammerhead shark and great white shark. The models were converted from the .glb files in the fish pack
/// (Converted/*.obj + _Color.png + _MetalSmooth.png). Run "Build All New Fish And Add To Spawner", then save the scene.
/// </summary>
public static partial class FishSetup
{
    const string TunaPath = PrefabDir + "/BluefinTuna.prefab";

    class NewDef
    {
        public string file, display, shader = "Spearfish/Fish Swim";
        public float health;
        public float metallic = 1f, smoothness = 1f;   // sharks are matte: low values
        public bool box; public Vector3 size; public float radius = 0.14f;
        [Tooltip("Builds its own colliders (the hits must land on the body, not in empty space around it)")] public System.Action<GameObject> colliders;
        public System.Action<GameObject, Fish, FishSwimmer> tune;
        public System.Func<FishSpawner.FishEntry> entry;
    }

    static FishSpawner.FishEntry Open(string kind)
    {
        // The common starting point of every new entry: only its own habitat is ticked and no extra fish are scattered about.
        return new FishSpawner.FishEntry
        {
            togglesMigrated = true,
            livesInKelpForests = false, livesInMeadows = false, livesInOpenWater = false, livesInDeepTrenches = false, livesOnCoralReefs = false,
            forestFraction = 0f, meadowFraction = 0f,
            minimumCount = 0, maximumCount = 0,
            minimumGroupSize = 1, maximumGroupSize = 1,
            minimumPerForest = 0, maximumPerForest = 0, minimumPerMeadow = 0, maximumPerMeadow = 0,
            useGlobalSizeMultiplier = false,
        };
    }

    static readonly NewDef[] NewDefs =
    {
        // Flounder: lies on the bottom, hardly moves, then explodes away when something comes close. Its body ripples up and down.
        new NewDef { file = "Flounder", display = "Flounder", shader = "Spearfish/Fish Swim Ext", health = 25, box = true, size = new Vector3(1f, 0.2f, 0.72f),
            tune = (go, f, s) =>
            {
                f.swimStyle = Fish.SwimStyle.Flat; f.swimWaveLength = 1.1f; f.struggleSpeed = 22f;
                s.floorClearance = 0.12f; s.minimumHeightAboveFloor = 0.12f; s.maximumPitch = 12f;
                s.minimumTurnSpeed = 150f; s.maximumTurnSpeed = 260f; s.acceleration = 14f;
                s.fleeDistance = 6f; s.minimumSkittishness = 0.85f; s.maximumSkittishness = 1f;
                s.minimumFleeTime = 0.7f; s.maximumFleeTime = 1.4f;
                s.swimDetectionMultiplier = 0.7f; s.sprintDetectionMultiplier = 1.4f;
                s.minimumRoamStep = 2f; s.maximumRoamStep = 7f;
                s.wiggleFrequency = 0.5f; s.wigglePerSpeed = 0.9f; s.maximumWiggleFrequency = 6.5f; s.sprintAnimationSpeed = 0.9f;
                s.swimAmplitudeSlow = 0.03f; s.swimAmplitudeFast = 0.16f;
                s.farDistance = 90f;
            },
            entry = () => { var e = Open("open"); e.livesInOpenWater = true;
                e.minimumCount = 16; e.maximumCount = 24;
                e.minimumLength = 0.7f; e.maximumLength = 1.2f;
                e.openWaterMinHeightAboveFloor = 0.25f; e.openWaterMaxHeightAboveFloor = 0.9f; e.openWaterMinDepth = 0f; e.openWaterMaxDepth = 1000f;
                e.minimumCruiseSpeed = 0.15f; e.maximumCruiseSpeed = 0.45f; e.minimumFleeSpeed = 10f; e.maximumFleeSpeed = 13f;
                e.minimumSkittishness = 0.85f; e.maximumSkittishness = 1f; e.tripChance = 0f; return e; } },

        // Sockeye salmon: schools like the trout, but quicker and heavier.
        new NewDef { file = "SockeyeSalmon", display = "Sockeye Salmon", health = 22, radius = 0.14f,
            tune = (go, f, s) =>
            {
                s.swimDetectionMultiplier = 0.85f; s.sprintDetectionMultiplier = 1.35f;
                s.wiggleFrequency = 1.5f; s.wigglePerSpeed = 1.5f; s.maximumWiggleFrequency = 5f;
                s.swimAmplitudeSlow = 0.05f; s.swimAmplitudeFast = 0.12f;
            },
            entry = () => { var e = Open("school"); e.livesInOpenWater = true; e.schooling = true;
                e.minimumSchoolCount = 4; e.maximumSchoolCount = 6; e.minimumSchoolSize = 10; e.maximumSchoolSize = 20;
                e.schoolSpread = 6f; e.schoolGatherDistance = 30f; e.schoolLooseSpread = 5f; e.schoolFleeDistance = 1.5f; e.schoolAvoidRadius = 2.5f; e.schoolRetreatDistance = 12f; e.schoolCohesionRadius = 3.5f;
                e.minimumLength = 0.8f; e.maximumLength = 1.3f;
                e.openWaterMinHeightAboveFloor = 3f; e.openWaterMaxHeightAboveFloor = 25f; e.openWaterMinDepth = 5f; e.openWaterMaxDepth = 35f;
                e.minimumCruiseSpeed = 2.8f; e.maximumCruiseSpeed = 3.6f; e.minimumFleeSpeed = 8f; e.maximumFleeSpeed = 10f;
                e.minimumSkittishness = 1f; e.maximumSkittishness = 1f; e.tripChance = 0f; return e; } },

        // Channel catfish: bottom feeder that stays down in the seagrass.
        new NewDef { file = "Catfish", display = "Channel Catfish", health = 35, radius = 0.13f,
            tune = (go, f, s) =>
            {
                s.floorClearance = 0.15f; s.minimumHeightAboveFloor = 0.2f; s.maximumPitch = 15f;
                s.fleeDistance = 5f; s.minimumTurnSpeed = 40f; s.maximumTurnSpeed = 80f;
                s.wiggleFrequency = 0.8f; s.wigglePerSpeed = 1.3f; s.maximumWiggleFrequency = 3.2f;
                s.swimAmplitudeSlow = 0.05f; s.swimAmplitudeFast = 0.1f;
            },
            entry = () => { var e = Open("meadow"); e.livesInMeadows = true; e.meadowFraction = 1f;
                e.meadowUseSurfaceDepth = false; e.meadowInsideGrass = true; e.meadowMinHeightAboveFloor = 0.15f; e.meadowMaxHeightAboveFloor = 0.7f;
                e.minimumPerMeadow = 1; e.maximumPerMeadow = 3; e.minimumGroupSize = 1; e.maximumGroupSize = 2; e.groupSpread = 3f;
                e.minimumLength = 0.7f; e.maximumLength = 1.2f;
                e.minimumCruiseSpeed = 0.2f; e.maximumCruiseSpeed = 0.6f; e.minimumFleeSpeed = 2.5f; e.maximumFleeSpeed = 3.5f;
                e.minimumSkittishness = 0.5f; e.maximumSkittishness = 0.9f; e.tripChance = 0.05f; return e; } },

        // Bluefin tuna: the fastest fish in the sea. Packs of 1 to 3. A diver in its way gets hurt (RamDamage).
        new NewDef { file = "BluefinTuna", display = "Bluefin Tuna", shader = "Spearfish/Fish Swim Ext", health = 120, radius = 0.13f,
            tune = (go, f, s) =>
            {
                f.swimStyle = Fish.SwimStyle.Stiff; f.swimWaveLength = 1.2f; f.struggleSpeed = 14f;
                s.minimumHeightAboveFloor = 2f; s.minimumTurnSpeed = 60f; s.maximumTurnSpeed = 100f; s.maximumPitch = 25f; s.acceleration = 6f;
                s.swimDetectionMultiplier = 0.8f; s.sprintDetectionMultiplier = 1.3f;
                s.wiggleFrequency = 2.5f; s.wigglePerSpeed = 0.5f; s.maximumWiggleFrequency = 7f;
                s.swimAmplitudeSlow = 0.05f; s.swimAmplitudeFast = 0.1f;
                s.farDistance = 160f;
                GetOrAdd<RamDamage>(go);
            },
            entry = () => { var e = Open("school"); e.livesInOpenWater = true; e.schooling = true;
                e.minimumSchoolCount = 5; e.maximumSchoolCount = 8; e.minimumSchoolSize = 1; e.maximumSchoolSize = 3;
                e.schoolSpread = 4f; e.schoolGatherDistance = 12f; e.schoolLooseSpread = 3f; e.schoolFleeDistance = 3f; e.schoolAvoidRadius = 0f; e.schoolRetreatDistance = 0f; e.schoolCohesionRadius = 4f;
                e.minimumLength = 1.5f; e.maximumLength = 2.4f;
                e.openWaterMinHeightAboveFloor = 3f; e.openWaterMaxHeightAboveFloor = 60f; e.openWaterMinDepth = 3f; e.openWaterMaxDepth = 28f;
                e.minimumCruiseSpeed = 5.5f; e.maximumCruiseSpeed = 7.5f; e.minimumFleeSpeed = 13f; e.maximumFleeSpeed = 17f;
                e.minimumSkittishness = 1f; e.maximumSkittishness = 1f; e.tripChance = 0f; return e; } },

        // Swordfish: patrols the middle water, shadows schools of trout and salmon, slashes at anyone who hunts them (Predator).
        new NewDef { file = "Swordfish", display = "Swordfish", shader = "Spearfish/Fish Swim Ext", health = 150, radius = 0.09f,
            tune = (go, f, s) =>
            {
                f.swimStyle = Fish.SwimStyle.Stiff; f.swimWaveLength = 1.3f; f.struggleSpeed = 12f;
                s.fleeDistance = 0f; s.minimumHeightAboveFloor = 3f; s.minimumDepthBelowSurface = 6f;
                s.minimumTurnSpeed = 75f; s.maximumTurnSpeed = 125f; s.maximumPitch = 35f; s.acceleration = 8f;
                s.wiggleFrequency = 2f; s.wigglePerSpeed = 0.5f; s.maximumWiggleFrequency = 6.5f;
                s.swimAmplitudeSlow = 0.04f; s.swimAmplitudeFast = 0.09f;
                s.farDistance = 400f;
                var p = GetOrAdd<Predator>(go);
                p.kind = Predator.Kind.Swordfish;
                p.damage = new Vector2(30f, 45f); p.strikeCooldown = 3f;
                p.farSpeed = 10f; p.chargeSpeed = 14.5f; p.chargeDistance = 15f; p.turnBoost = 3f;
                p.maxChaseDistance = 80f; p.noticeDistance = 45f; p.huntSeconds = 22f; p.provokedSeconds = 30f;
            },
            entry = () => { var e = Open("school"); e.livesInOpenWater = true; e.schooling = true;
                e.minimumSchoolCount = 3; e.maximumSchoolCount = 4; e.minimumSchoolSize = 1; e.maximumSchoolSize = 2;
                e.schoolSpread = 6f; e.schoolGatherDistance = 0f; e.schoolLooseSpread = 3f; e.schoolFleeDistance = 0f; e.schoolAvoidRadius = 0f; e.schoolRetreatDistance = 0f; e.schoolCohesionRadius = 6f;
                e.minimumLength = 3f; e.maximumLength = 4.6f;
                e.openWaterMinHeightAboveFloor = 4f; e.openWaterMaxHeightAboveFloor = 40f; e.openWaterMinDepth = 8f; e.openWaterMaxDepth = 30f;
                e.minimumCruiseSpeed = 3.4f; e.maximumCruiseSpeed = 4.6f; e.minimumFleeSpeed = 10f; e.maximumFleeSpeed = 12f;
                e.minimumSkittishness = 0f; e.maximumSkittishness = 0f; e.tripChance = 0f; return e; } },

        // Hammerhead shark: patrols kelp forests (at most 1 each) and coral reefs (at most 2 each). Docile until blood is in the water.
        new NewDef { file = "HammerheadShark", display = "Hammerhead Shark", shader = "Spearfish/Fish Swim Ext", metallic = 0f, smoothness = 0.25f, health = 220, colliders = HammerheadColliders,
            tune = (go, f, s) =>
            {
                f.swimStyle = Fish.SwimStyle.Stiff; f.swimWaveLength = 1.4f; f.struggleSpeed = 8f;
                s.fleeDistance = 0f; s.minimumHeightAboveFloor = 1.5f; s.minimumDepthBelowSurface = 4f;
                s.minimumTurnSpeed = 35f; s.maximumTurnSpeed = 60f; s.maximumPitch = 20f; s.acceleration = 3.5f;
                s.wiggleFrequency = 0.9f; s.wigglePerSpeed = 0.6f; s.maximumWiggleFrequency = 3.5f;
                s.swimAmplitudeSlow = 0.04f; s.swimAmplitudeFast = 0.08f;
                s.farDistance = 400f;
                var p = GetOrAdd<Predator>(go);
                p.kind = Predator.Kind.Hammerhead;
                p.damage = new Vector2(20f, 32f); p.strikeCooldown = 3.2f;
                p.farSpeed = 6f; p.chargeSpeed = 9f; p.chargeDistance = 12f; p.turnBoost = 2f;
                p.maxChaseDistance = 80f; p.huntSeconds = 18f; p.provokedSeconds = 22f;
            },
            entry = () => { var e = Open("forest and reef"); e.livesInKelpForests = true; e.livesOnCoralReefs = true;
                e.minimumPerForest = 0; e.maximumPerForest = 1; e.forestMinHeightAboveFloor = 3f; e.forestMaxHeightAboveFloor = 12f;
                e.minimumPerReef = 0; e.maximumPerReef = 2; e.scalePerReefWithSize = false;
                e.reefTerritoryMinRadius = 0f; e.reefTerritoryMaxRadius = 0f; e.reefMinHeightAboveFloor = 1.5f; e.reefMaxHeightAboveFloor = 8f;
                e.minimumLength = 3f; e.maximumLength = 4.2f;
                e.minimumCruiseSpeed = 1.8f; e.maximumCruiseSpeed = 2.8f; e.minimumFleeSpeed = 4f; e.maximumFleeSpeed = 5f;
                e.minimumSkittishness = 0f; e.maximumSkittishness = 0f; e.tripChance = 0.15f; return e; } },

        // Great white shark: rare, roams the whole ocean, very hard to kill. Hurting a manta, sunfish or tuna draws it.
        new NewDef { file = "GreatWhiteShark", display = "Great White Shark", shader = "Spearfish/Fish Swim Ext", metallic = 0f, smoothness = 0.25f, health = 600, colliders = GreatWhiteColliders,
            tune = (go, f, s) =>
            {
                f.swimStyle = Fish.SwimStyle.Stiff; f.swimWaveLength = 1.5f; f.struggleSpeed = 5f;
                s.fleeDistance = 0f; s.minimumHeightAboveFloor = 3f; s.minimumDepthBelowSurface = 5f; s.worldEdgeMargin = 50f;
                s.minimumTurnSpeed = 75f; s.maximumTurnSpeed = 125f; s.maximumPitch = 35f; s.acceleration = 6f;
                s.minimumRoamStep = 40f; s.maximumRoamStep = 110f;
                s.wiggleFrequency = 0.8f; s.wigglePerSpeed = 0.5f; s.maximumWiggleFrequency = 3.2f;
                s.swimAmplitudeSlow = 0.035f; s.swimAmplitudeFast = 0.07f;
                s.farDistance = 400f;
                var p = GetOrAdd<Predator>(go);
                p.kind = Predator.Kind.GreatWhite;
                p.damage = new Vector2(35f, 55f); p.strikeCooldown = 3.2f;
                p.farSpeed = 6.5f; p.chargeSpeed = 11.5f; p.chargeDistance = 16f; p.turnBoost = 3.2f;
                p.maxChaseDistance = 150f; p.noticeDistance = 45f; p.huntSeconds = 30f; p.provokedSeconds = 45f;
            },
            entry = () => { var e = Open("open"); e.livesInOpenWater = true;
                e.minimumCount = 2; e.maximumCount = 3;
                e.minimumLength = 5f; e.maximumLength = 7f;
                e.openWaterMinHeightAboveFloor = 4f; e.openWaterMaxHeightAboveFloor = 45f; e.openWaterMinDepth = 6f; e.openWaterMaxDepth = 45f;
                e.minimumCruiseSpeed = 2.2f; e.maximumCruiseSpeed = 3.2f; e.minimumFleeSpeed = 4f; e.maximumFleeSpeed = 5f;
                e.minimumSkittishness = 0f; e.maximumSkittishness = 0f; e.tripChance = 0f; return e; } },
    };

    // Colliders that hug the body, so a dart or spear that hits one stops at the skin and goes into the shark, not into empty water around it.
    static void HammerheadColliders(GameObject root)
    {
        var body = root.AddComponent<BoxCollider>(); body.center = new Vector3(0f, 0f, -0.1f); body.size = new Vector3(0.2f, 0.26f, 0.8f);
        var head = root.AddComponent<BoxCollider>(); head.center = new Vector3(0f, -0.01f, 0.4f); head.size = new Vector3(0.56f, 0.12f, 0.22f);   // the hammer
    }

    static void GreatWhiteColliders(GameObject root)
    {
        var body = root.AddComponent<BoxCollider>(); body.center = new Vector3(0f, 0.03f, 0f); body.size = new Vector3(0.26f, 0.4f, 0.95f);
    }

    static T GetOrAdd<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

    [MenuItem("Spearfish/Fish/Retune Swordfish And Great White (size, speed, agility)")]
    static void RetunePredators()
    {
        FishSpawner sp = Object.FindAnyObjectByType<FishSpawner>();
        if (sp != null) Undo.RecordObject(sp, "Retune predators");
        foreach (var d in NewDefs)
        {
            if (d.file != "Swordfish" && d.file != "GreatWhiteShark") continue;
            string path = PrefabDir + "/" + d.file + ".prefab";
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (pf == null) { Debug.LogWarning("Fish Setup: " + d.file + " prefab not built yet."); continue; }
            var root = PrefabUtility.LoadPrefabContents(path);
            if (d.colliders != null) { foreach (var c in root.GetComponents<Collider>()) Object.DestroyImmediate(c); d.colliders(root); }
            d.tune?.Invoke(root, root.GetComponent<Fish>(), root.GetComponent<FishSwimmer>());
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);

            if (sp != null)
            {
                int i = sp.species.FindIndex(x => x.prefab == pf);
                if (i >= 0) { var en = d.entry(); en.name = d.display; en.prefab = pf; sp.species[i] = en; }
            }
            Debug.Log("Fish Setup: retuned " + d.file + " (prefab" + (sp != null ? " and spawner entry" : "") + ").");
        }
        if (sp != null) { EditorUtility.SetDirty(sp); EditorSceneManager.MarkSceneDirty(sp.gameObject.scene); }
    }

    [MenuItem("Spearfish/Fish/Update Shark Colliders (keeps your other prefab settings)")]
    static void UpdateSharkColliders()
    {
        foreach (var d in NewDefs)
        {
            if (d.colliders == null) continue;
            string path = PrefabDir + "/" + d.file + ".prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) { Debug.LogWarning("Fish Setup: " + d.file + " prefab not built yet."); continue; }
            var root = PrefabUtility.LoadPrefabContents(path);
            foreach (var c in root.GetComponents<Collider>()) Object.DestroyImmediate(c);
            d.colliders(root);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
            Debug.Log("Fish Setup: new colliders on " + path);
        }
    }

    [MenuItem("Spearfish/Fish/Build New Fish Prefabs (flounder, salmon, catfish, tuna, swordfish, sharks)")]
    static void BuildNewFish()
    {
        foreach (var d in NewDefs) BuildNew(d);
        Debug.Log("Fish Setup: built the new fish prefabs in " + PrefabDir + ". If one swims backwards, select its prefab and use Spearfish/Fish/Flip Reef Fish Facing (selected prefab).");
    }

    [MenuItem("Spearfish/Fish/Add New Fish To Spawner")]
    static void AddNewFishToSpawner()
    {
        var sp = Object.FindAnyObjectByType<FishSpawner>();
        if (sp == null) { AddSpawner(); sp = Object.FindAnyObjectByType<FishSpawner>(); }
        if (sp == null) { Debug.LogError("Fish Setup: no Fish Spawner in the scene."); return; }
        Undo.RecordObject(sp, "Add new fish");
        int added = 0;
        foreach (var d in NewDefs)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + d.file + ".prefab");
            if (pf == null) { Debug.LogWarning("Fish Setup: " + d.file + " prefab not built yet."); continue; }
            if (sp.species.Exists(x => x.prefab == pf)) continue;
            var en = d.entry();
            en.name = d.display; en.prefab = pf;
            sp.species.Add(en);
            added++;
        }
        EditorUtility.SetDirty(sp);
        EditorSceneManager.MarkSceneDirty(sp.gameObject.scene);
        Selection.activeGameObject = sp.gameObject;
        Debug.Log("Fish Setup: added " + added + " new fish species to the Fish Spawner. Save the scene (Ctrl+S) and press Play.");
    }

    [MenuItem("Spearfish/Fish/Build All New Fish And Add To Spawner")]
    static void BuildAllNewAndAdd()
    {
        BuildNewFish();
        AddNewFishToSpawner();
    }

    static void BuildNew(NewDef d)
    {
        AssetDatabase.Refresh();
        string file = d.file;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + file + ".obj");
        var color = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + file + "_Color.png");
        var ms = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + file + "_MetalSmooth.png");
        if (model == null || color == null || ms == null) { Debug.LogError("Fish Setup: converted files for " + file + " not found in " + Dir); return; }

        var imp = (TextureImporter)AssetImporter.GetAtPath(Dir + file + "_MetalSmooth.png");
        if (imp != null && imp.sRGBTexture) { imp.sRGBTexture = false; imp.SaveAndReimport(); ms = AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + file + "_MetalSmooth.png"); }

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(PrefabDir)) AssetDatabase.CreateFolder("Assets/Prefabs", "Fish");

        string matPath = PrefabDir + "/" + file + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
        var sh = Shader.Find(d.shader);
        if (sh != null) mat.shader = sh; else Debug.LogWarning("Fish Setup: shader '" + d.shader + "' not found (check the Console for shader errors); using plain Lit.");
        mat.SetTexture("_BaseMap", color);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_MetallicGlossMap", ms);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_Metallic", d.metallic);
        mat.SetFloat("_Smoothness", d.smoothness);
        mat.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(mat);

        // Sharper skin at a distance and at a slant.
        var cimp = (TextureImporter)AssetImporter.GetAtPath(Dir + file + "_Color.png");
        if (cimp != null && cimp.anisoLevel < 8) { cimp.anisoLevel = 8; cimp.SaveAndReimport(); }

        var root = new GameObject(file);
        var bodyInst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        bodyInst.name = "Body";
        bodyInst.transform.SetParent(root.transform, false);
        bodyInst.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);   // like the trout: the head ends up on +Z
        foreach (var r in bodyInst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;

        if (d.colliders != null) d.colliders(root);
        else if (d.box) { var col = root.AddComponent<BoxCollider>(); col.size = d.size; }
        else { var col = root.AddComponent<CapsuleCollider>(); col.direction = 2; col.radius = d.radius; col.height = 1f; }
        var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;

        var fish = root.AddComponent<Fish>();
        fish.speciesName = d.display; fish.maxHealth = d.health * HealthScale; fish.body = bodyInst.transform;
        var sw = root.AddComponent<FishSwimmer>();
        d.tune?.Invoke(root, fish, sw);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + file + ".prefab");
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
    }
}
