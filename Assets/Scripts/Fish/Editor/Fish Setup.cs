using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Editor menus for building the fish prefabs and adding the fish spawner to the open scene.</summary>
public static class FishSetup
{
    const string Dir = "Assets/Imported Assets/3D Fish Pack Low Poly/Converted/";
    const string PrefabDir = "Assets/Prefabs/Fish";
    const string BassPath = PrefabDir + "/LargemouthBass.prefab";
    const string MantaPath = PrefabDir + "/MantaRay.prefab";
    const string TroutPath = PrefabDir + "/RainbowTrout.prefab";
    const string SunfishPath = PrefabDir + "/OceanSunfish.prefab";

    [MenuItem("Spearfish/Fish/Build Largemouth Bass Prefab")]
    static void BuildBass()
    {
        Build("LargemouthBass", "Largemouth Bass", "Spearfish/Fish Swim", -90f, 20f, bass: true);
    }

    [MenuItem("Spearfish/Fish/Build Rainbow Trout Prefab")]
    static void BuildTrout()
    {
        Build("RainbowTrout", "Rainbow Trout", "Spearfish/Fish Swim", -90f, 12f, bass: true);
    }

    [MenuItem("Spearfish/Fish/Flip Trout Facing")]
    static void FlipTrout() => Flip(TroutPath);

    [MenuItem("Spearfish/Fish/Build Manta Ray Prefab")]
    static void BuildManta()
    {
        // The manta's head is on the model's -X side after Unity's OBJ import; yaw +90 turns it to face +Z.
        Build("MantaRay", "Manta Ray", "Spearfish/Fish Flap", 90f, 80f, bass: false);
    }

    [MenuItem("Spearfish/Fish/Build Ocean Sunfish Prefab")]
    static void BuildSunfish()
    {
        // The sunfish faces +Z in the model file, which stays +Z after Unity's OBJ import, so no yaw is needed.
        Build("OceanSunfish", "Ocean Sunfish", "Spearfish/Fish Scull", 0f, 150f, bass: false, sunfish: true);
    }

    static void Build(string file, string displayName, string shaderName, float bodyYaw, float health, bool bass, bool sunfish = false)
    {
        AssetDatabase.Refresh();
        string path = PrefabDir + "/" + file + ".prefab";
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
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        var sh = Shader.Find(shaderName);
        if (sh != null) mat.shader = sh; else Debug.LogWarning("Fish Setup: shader '" + shaderName + "' not found (check the Console for shader errors); using plain Lit.");
        mat.SetTexture("_BaseMap", color);
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_MetallicGlossMap", ms);
        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
        mat.SetFloat("_Metallic", 1f);
        mat.SetFloat("_Smoothness", 1f);
        mat.SetFloat("_Cull", 0f);
        EditorUtility.SetDirty(mat);

        var root = new GameObject(file);
        var bodyInst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        bodyInst.name = "Body";
        bodyInst.transform.SetParent(root.transform, false);
        bodyInst.transform.localRotation = Quaternion.Euler(0f, bodyYaw, 0f);
        foreach (var r in bodyInst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;

        if (bass)
        {
            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; col.radius = 0.14f; col.height = 1f;
        }
        else if (sunfish)
        {
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(0.4f, 0.75f, 0.9f);   // the body; the thin fin tips are left out
        }
        else
        {
            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(1f, 0.25f, 0.95f);
        }
        var rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true; rb.useGravity = false;

        var fish = root.AddComponent<Fish>();
        fish.speciesName = displayName;
        fish.maxHealth = health;
        fish.body = bodyInst.transform;

        var sw = root.AddComponent<FishSwimmer>();
        if (sunfish)
        {
            // Huge, slow and unafraid of the player: very lazy turns, gentle climbs, slow fin sweeps.
            fish.swimWaveLength = 0.6f;
            fish.struggleSpeed = 5f;
            sw.minimumTurnSpeed = 10f; sw.maximumTurnSpeed = 22f;
            sw.maximumPitch = 15f;
            sw.acceleration = 0.3f;
            sw.minimumHeightAboveFloor = 2f;
            sw.fleeDistance = 0f;                      // never runs from the player; only a hit makes it flee
            sw.minimumFleeTime = 3f; sw.maximumFleeTime = 5f;
            sw.wiggleFrequency = 0.3f; sw.wigglePerSpeed = 0.35f;
            sw.maximumWiggleFrequency = 0.8f;
            sw.sprintAnimationSpeed = 1f;
            sw.swimAmplitudeSlow = 0.1f; sw.swimAmplitudeFast = 0.18f;
            sw.worldEdgeMargin = 60f;
        }
        else if (!bass)
        {
            // Big, calm, slow and powerful: wide lazy turns, gentle climbs, slow powerful wing beats.
            fish.swimWaveLength = 0.6f;
            fish.struggleSpeed = 6f;
            sw.minimumTurnSpeed = 18f; sw.maximumTurnSpeed = 35f;
            sw.maximumPitch = 20f;
            sw.acceleration = 0.5f;
            sw.minimumHeightAboveFloor = 1.5f;
            sw.fleeDistance = 3f;
            sw.minimumFleeTime = 3f; sw.maximumFleeTime = 5f;
            sw.wiggleFrequency = 0.35f; sw.wigglePerSpeed = 0.25f;
            sw.maximumWiggleFrequency = 0.9f;
            sw.sprintAnimationSpeed = 1f;
            sw.swimAmplitudeSlow = 0.12f; sw.swimAmplitudeFast = 0.2f;
            sw.worldEdgeMargin = 50f;
        }

        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
        Debug.Log("Fish Setup: built " + path + ". If it swims backwards, use the matching Flip Facing menu.");
    }

    [MenuItem("Spearfish/Fish/Flip Bass Facing")]
    static void FlipBass() => Flip(BassPath);

    [MenuItem("Spearfish/Fish/Flip Manta Facing")]
    static void FlipManta() => Flip(MantaPath);

    [MenuItem("Spearfish/Fish/Flip Sunfish Facing")]
    static void FlipSunfish() => Flip(SunfishPath);

    static void Flip(string path)
    {
        var root = PrefabUtility.LoadPrefabContents(path);
        if (root == null) { Debug.LogError("Fish Setup: build the prefab first."); return; }
        var body = root.transform.Find("Body");
        body.localRotation *= Quaternion.Euler(0f, 180f, 0f);
        var fish = root.GetComponent<Fish>();
        fish.body = body;
        fish.swimHeadSign = -fish.swimHeadSign;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("Fish Setup: flipped facing of " + path);
    }

    [MenuItem("Spearfish/Fish/Add Fish Spawner To Scene")]
    static void AddSpawner()
    {
        var bass = AssetDatabase.LoadAssetAtPath<GameObject>(BassPath);
        var manta = AssetDatabase.LoadAssetAtPath<GameObject>(MantaPath);
        var sunfish = AssetDatabase.LoadAssetAtPath<GameObject>(SunfishPath);
        var trout = AssetDatabase.LoadAssetAtPath<GameObject>(TroutPath);
        if (bass == null && manta == null && sunfish == null && trout == null) { Debug.LogError("Fish Setup: build a fish prefab first."); return; }

        var sp = Object.FindAnyObjectByType<FishSpawner>();
        if (sp == null)
        {
            var go = new GameObject("Fish Spawner");
            Undo.RegisterCreatedObjectUndo(go, "Add Fish Spawner");
            sp = go.AddComponent<FishSpawner>();
        }
        Undo.RecordObject(sp, "Set up Fish Spawner");
        var kelp = Object.FindAnyObjectByType<KelpForestSpawner>();
        sp.kelpSpawner = kelp;
        sp.seagrassSpawner = Object.FindAnyObjectByType<SeagrassMeadowSpawner>();
        sp.oceanFloor = kelp != null && kelp.oceanFloor != null ? kelp.oceanFloor : Object.FindAnyObjectByType<Terrain>();
        if (kelp != null) sp.waterSurfaceY = kelp.waterSurfaceY;
        if (sp.fishPrefabs.Count > 0 && sp.species.Count == 0) { sp.species.AddRange(sp.fishPrefabs); sp.fishPrefabs.Clear(); }

        if (bass != null && !sp.species.Exists(e => e.prefab == bass))
            sp.species.Add(new FishSpawner.FishEntry { name = "Largemouth Bass", prefab = bass });

        if (manta != null && !sp.species.Exists(e => e.prefab == manta))
            sp.species.Add(new FishSpawner.FishEntry
            {
                name = "Manta Ray", prefab = manta,
                minimumCount = 8, maximumCount = 14,
                forestFraction = 0f, meadowFraction = 0.9f,
                minimumGroupSize = 1, maximumGroupSize = 1,
                minimumPerForest = 0, maximumPerForest = 0,
                minimumPerMeadow = 1, maximumPerMeadow = 2,
                minimumLength = 2.5f, maximumLength = 4f, useGlobalSizeMultiplier = false,
                meadowMinHeightAboveFloor = 2f, meadowMaxHeightAboveFloor = 7f,
                openWaterMinHeightAboveFloor = 4f, openWaterMaxHeightAboveFloor = 15f,
                openWaterMinDepth = 6f, openWaterMaxDepth = 35f,
                minimumCruiseSpeed = 0.8f, maximumCruiseSpeed = 1.4f,
                minimumFleeSpeed = 2f, maximumFleeSpeed = 2.6f,
                minimumSkittishness = 0f, maximumSkittishness = 0.1f,
                tripChance = 0.5f,
            });

        if (sunfish != null && !sp.species.Exists(e => e.prefab == sunfish))
            sp.species.Add(new FishSpawner.FishEntry
            {
                name = "Ocean Sunfish", prefab = sunfish,
                minimumCount = 6, maximumCount = 10,
                forestFraction = 0f, meadowFraction = 0f,
                minimumGroupSize = 1, maximumGroupSize = 1,
                minimumPerForest = 0, maximumPerForest = 0,
                minimumPerMeadow = 0, maximumPerMeadow = 0,
                minimumLength = 2.5f, maximumLength = 5f, useGlobalSizeMultiplier = false,
                openWaterMinHeightAboveFloor = 6f, openWaterMaxHeightAboveFloor = 35f,
                openWaterMinDepth = 4f, openWaterMaxDepth = 45f,
                minimumCruiseSpeed = 0.4f, maximumCruiseSpeed = 0.8f,
                minimumFleeSpeed = 1.5f, maximumFleeSpeed = 2.2f,
                minimumSkittishness = 0f, maximumSkittishness = 0f,
                tripChance = 0f,
            });

        if (trout != null && !sp.species.Exists(e => e.prefab == trout))
            sp.species.Add(new FishSpawner.FishEntry
            {
                name = "Rainbow Trout", prefab = trout,
                schooling = true,
                minimumSchoolCount = 4, maximumSchoolCount = 7,
                minimumSchoolSize = 12, maximumSchoolSize = 25,
                schoolSpread = 6f, schoolGatherDistance = 30f, schoolLooseSpread = 5f, schoolFleeDistance = 1.5f, schoolAvoidRadius = 2.5f, schoolRetreatDistance = 12f, schoolCohesionRadius = 3.5f,
                forestFraction = 0f, meadowFraction = 0f,
                minimumLength = 0.7f, maximumLength = 1.1f,
                openWaterMinHeightAboveFloor = 3f, openWaterMaxHeightAboveFloor = 25f,
                openWaterMinDepth = 4f, openWaterMaxDepth = 40f,
                minimumCruiseSpeed = 1.8f, maximumCruiseSpeed = 2.6f,
                minimumFleeSpeed = 5f, maximumFleeSpeed = 7f,
                minimumSkittishness = 1f, maximumSkittishness = 1f,
                tripChance = 0f,
            });

        EditorUtility.SetDirty(sp);
        EditorSceneManager.MarkSceneDirty(sp.gameObject.scene);
        Selection.activeGameObject = sp.gameObject;
        Debug.Log("Fish Setup: Fish Spawner ready. Save the scene (Ctrl+S) and press Play.");
    }
}
