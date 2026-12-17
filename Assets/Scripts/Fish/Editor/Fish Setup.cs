using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Editor menus for building the fish prefabs and adding the fish spawner to the open scene.</summary>
public static partial class FishSetup
{
    const string Dir = "Assets/Imported Assets/3D Fish Pack Low Poly/Converted/";
    const string PrefabDir = "Assets/Prefabs/Fish";
    const string BassPath = PrefabDir + "/LargemouthBass.prefab";
    const string MantaPath = PrefabDir + "/MantaRay.prefab";
    const string AnglerPath = PrefabDir + "/Anglerfish.prefab";
    const string TroutPath = PrefabDir + "/RainbowTrout.prefab";
    const string SunfishPath = PrefabDir + "/OceanSunfish.prefab";

    [MenuItem("Spearfish/Fish/Build Largemouth Bass Prefab")]
    static void BuildBass()
    {
        Build("LargemouthBass", "Largemouth Bass", "Spearfish/Fish Swim", -90f, 20f, bass: true);
    }

    [MenuItem("Spearfish/Fish/Build Anglerfish Prefab")]
    static void BuildAngler()
    {
        Build("Anglerfish", "Anglerfish", "Spearfish/Fish Swim", -90f, 40f, bass: true, angler: true);
    }

    [MenuItem("Spearfish/Fish/Flip Anglerfish Facing")]
    static void FlipAngler() => Flip(AnglerPath);

    [MenuItem("Spearfish/Fish/Build Rainbow Trout Prefab")]
    static void BuildTrout()
    {
        Build("RainbowTrout", "Rainbow Trout", "Spearfish/Fish Swim", -90f, 15f, bass: true);   // 30 health after the x2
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

    // Every fish has twice the health listed below (the species' relative toughness stays the same).
    const float HealthScale = 2f;

    static void Build(string file, string displayName, string shaderName, float bodyYaw, float health, bool bass, bool sunfish = false, bool angler = false)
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
            col.direction = 2; col.radius = angler ? 0.28f : 0.14f; col.height = 1f;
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
        fish.maxHealth = health * HealthScale;
        fish.body = bodyInst.transform;

        var sw = root.AddComponent<FishSwimmer>();
        if (file == "LargemouthBass" || file == "RainbowTrout") { sw.swimDetectionMultiplier = 0.85f; sw.sprintDetectionMultiplier = 1.35f; }

        if (angler)
        {
            // Slow, heavy deep-sea ambusher with a glowing lure on the stalk at the front.
            sw.minimumTurnSpeed = 25f; sw.maximumTurnSpeed = 50f;
            sw.maximumPitch = 25f;
            sw.acceleration = 0.8f;
            sw.fleeDistance = 4f;
            sw.wiggleFrequency = 0.6f; sw.wigglePerSpeed = 1.2f;
            sw.maximumWiggleFrequency = 2f;
            sw.swimAmplitudeSlow = 0.05f; sw.swimAmplitudeFast = 0.1f;

            var lure = new GameObject("Lure");
            lure.transform.SetParent(root.transform, false);
            lure.transform.localPosition = new Vector3(0f, 0.25f, 0.44f);   // the bulb at the end of the stalk, in the fish's own space
            var light = lure.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.45f, 0.95f, 1f);
            light.range = 9f;
            light.intensity = 4f;
            light.shadows = LightShadows.None;
            lure.AddComponent<FishLure>();
        }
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
        var angler = AssetDatabase.LoadAssetAtPath<GameObject>(AnglerPath);
        bool anyReef = false;
        foreach (var d in ReefDefs) if (AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + d.file + ".prefab") != null) anyReef = true;
        if (bass == null && manta == null && sunfish == null && trout == null && angler == null && !anyReef) { Debug.LogError("Fish Setup: build a fish prefab first."); return; }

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
        sp.coralSpawner = Object.FindAnyObjectByType<CoralReefSpawner>();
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

        if (angler != null && !sp.species.Exists(e => e.prefab == angler))
            sp.species.Add(new FishSpawner.FishEntry
            {
                name = "Anglerfish", prefab = angler,
                togglesMigrated = true,
                livesInKelpForests = false, livesInMeadows = false, livesInOpenWater = false, livesInDeepTrenches = true,
                deepFraction = 1f, deepMinFloorDepth = 100f,
                deepMinHeightAboveFloor = 3f, deepMaxHeightAboveFloor = 25f,
                minimumCount = 8, maximumCount = 14,
                minimumGroupSize = 1, maximumGroupSize = 2, groupSpread = 6f,
                minimumPerForest = 0, maximumPerForest = 0, minimumPerMeadow = 0, maximumPerMeadow = 0,
                minimumLength = 1.2f, maximumLength = 2.2f, useGlobalSizeMultiplier = false,
                minimumCruiseSpeed = 0.3f, maximumCruiseSpeed = 0.7f,
                minimumFleeSpeed = 1.5f, maximumFleeSpeed = 2.5f,
                minimumSkittishness = 0f, maximumSkittishness = 0.2f,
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

        foreach (var d in ReefDefs)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDir + "/" + d.file + ".prefab");
            if (pf == null || sp.species.Exists(x => x.prefab == pf)) continue;
            var en = d.entry();
            en.name = d.display; en.prefab = pf; en.togglesMigrated = true;
            en.livesInKelpForests = false; en.livesInMeadows = false; en.livesInOpenWater = false; en.livesInDeepTrenches = false;
            en.livesOnCoralReefs = true; en.reefFraction = 1f;
            en.minimumCount = 0; en.maximumCount = 0;
            en.useGlobalSizeMultiplier = false;
            sp.species.Add(en);
        }

        EditorUtility.SetDirty(sp);
        EditorSceneManager.MarkSceneDirty(sp.gameObject.scene);
        Selection.activeGameObject = sp.gameObject;
        Debug.Log("Fish Setup: Fish Spawner ready. Save the scene (Ctrl+S) and press Play.");
    }

    // ---------------------------------------------------------------- Coral reef fish

    class ReefDef
    {
        public string file, display, shader;
        public float health;
        public bool box; public Vector3 size; public float radius;
        public System.Action<Fish, FishSwimmer> tune;
        public System.Func<FishSpawner.FishEntry> entry;
    }

    static FishSpawner.FishEntry Entry(float lenMin, float lenMax, int perMin, int perMax, bool scale, float terrMin, float terrMax,
        float hMin, float hMax, float cruiseMin, float cruiseMax, float fleeMin, float fleeMax, float skMin, float skMax,
        int grpMin, int grpMax, float grpSpread, float trip)
    {
        return new FishSpawner.FishEntry
        {
            minimumLength = lenMin, maximumLength = lenMax,
            minimumPerReef = perMin, maximumPerReef = perMax, scalePerReefWithSize = scale,
            reefTerritoryMinRadius = terrMin, reefTerritoryMaxRadius = terrMax,
            reefMinHeightAboveFloor = hMin, reefMaxHeightAboveFloor = hMax,
            minimumCruiseSpeed = cruiseMin, maximumCruiseSpeed = cruiseMax,
            minimumFleeSpeed = fleeMin, maximumFleeSpeed = fleeMax,
            minimumSkittishness = skMin, maximumSkittishness = skMax,
            minimumGroupSize = grpMin, maximumGroupSize = grpMax, groupSpread = grpSpread,
            tripChance = trip,
        };
    }

    static readonly ReefDef[] ReefDefs =
    {
        new ReefDef { file = "Clownfish", display = "Clownfish", shader = "Spearfish/Fish Swim", health = 6, radius = 0.18f,
            tune = (f, s) => { s.swimAmplitudeSlow = 0.07f; s.swimAmplitudeFast = 0.14f; s.wiggleFrequency = 1.5f; s.wigglePerSpeed = 2f; s.maximumWiggleFrequency = 5f; s.minimumHeightAboveFloor = 0.3f; s.fleeDistance = 21f; },
            entry = () => Entry(0.4f, 0.6f, 6, 14, true, 1.5f, 3f, 0.15f, 1.0f, 0.4f, 0.8f, 2f, 3f, 0.8f, 1f, 1, 3, 1.5f, 0f) },
        new ReefDef { file = "BlueTang", display = "Blue Tang", shader = "Spearfish/Fish Swim", health = 8, radius = 0.14f,
            tune = (f, s) => { s.swimAmplitudeSlow = 0.06f; s.swimAmplitudeFast = 0.12f; s.wiggleFrequency = 1.2f; s.wigglePerSpeed = 1.6f; s.maximumWiggleFrequency = 4f; s.minimumHeightAboveFloor = 0.4f; s.fleeDistance = 23f; },
            entry = () => Entry(0.6f, 0.9f, 5, 12, true, 0f, 0f, 0.25f, 1.8f, 0.7f, 1.2f, 3f, 4.5f, 0.8f, 1f, 2, 5, 2f, 0.1f) },
        new ReefDef { file = "Mandarinfish", display = "Mandarinfish", shader = "Spearfish/Fish Swim", health = 5, radius = 0.2f,
            tune = (f, s) => { s.swimAmplitudeSlow = 0.05f; s.swimAmplitudeFast = 0.1f; s.wiggleFrequency = 1.8f; s.wigglePerSpeed = 2.5f; s.maximumWiggleFrequency = 5f; s.minimumHeightAboveFloor = 0.25f; s.fleeDistance = 20f; },
            entry = () => Entry(0.3f, 0.45f, 3, 8, true, 1f, 2.5f, 0.1f, 0.6f, 0.2f, 0.5f, 1.5f, 2.5f, 0.8f, 1f, 1, 2, 1f, 0f) },
        new ReefDef { file = "Betta", display = "Betta", shader = "Spearfish/Fish Swim", health = 5, radius = 0.15f,
            tune = (f, s) => { s.swimAmplitudeSlow = 0.07f; s.swimAmplitudeFast = 0.14f; s.wiggleFrequency = 1.2f; s.wigglePerSpeed = 1.8f; s.maximumWiggleFrequency = 4f; s.minimumHeightAboveFloor = 0.3f; s.fleeDistance = 20f; },
            entry = () => Entry(0.35f, 0.5f, 4, 10, true, 2f, 5f, 0.15f, 1.2f, 0.25f, 0.6f, 1.5f, 2.5f, 0.8f, 1f, 1, 2, 1.5f, 0f) },
        new ReefDef { file = "Angelfish", display = "Angelfish", shader = "Spearfish/Fish Swim", health = 8, box = true, size = new Vector3(0.22f, 0.7f, 0.78f),
            tune = (f, s) => { s.swimAmplitudeSlow = 0.06f; s.swimAmplitudeFast = 0.11f; s.wiggleFrequency = 1f; s.wigglePerSpeed = 1.4f; s.maximumWiggleFrequency = 3.5f; s.minimumHeightAboveFloor = 0.5f; s.fleeDistance = 23f; },
            entry = () => Entry(0.5f, 0.8f, 4, 10, true, 0f, 0f, 0.3f, 2f, 0.5f, 0.9f, 2.5f, 3.5f, 0.8f, 1f, 1, 3, 2f, 0.15f) },
        new ReefDef { file = "Seahorse", display = "Seahorse", shader = "Universal Render Pipeline/Lit", health = 5, box = true, size = new Vector3(0.3f, 1f, 0.65f),
            tune = (f, s) => { s.maximumPitch = 10f; s.tailSwingAngle = 6f; s.wiggleFrequency = 0.8f; s.wigglePerSpeed = 1f; s.maximumWiggleFrequency = 2f; s.minimumTurnSpeed = 30f; s.maximumTurnSpeed = 60f; s.minimumHeightAboveFloor = 0.4f; s.fleeDistance = 15f; },
            entry = () => Entry(0.35f, 0.55f, 1, 3, true, 1f, 2f, 0.15f, 1.2f, 0.1f, 0.3f, 0.8f, 1.5f, 0.2f, 0.6f, 1, 1, 1f, 0f) },
        new ReefDef { file = "Lionfish", display = "Lionfish", shader = "Spearfish/Fish Swim", health = 18, radius = 0.25f,
            tune = (f, s) => { s.swimAmplitudeSlow = 0.05f; s.swimAmplitudeFast = 0.1f; s.wiggleFrequency = 0.8f; s.wigglePerSpeed = 1.2f; s.maximumWiggleFrequency = 3f; s.minimumTurnSpeed = 30f; s.maximumTurnSpeed = 70f; s.minimumHeightAboveFloor = 0.5f; s.fleeDistance = 8f; },
            entry = () => Entry(0.9f, 1.4f, 1, 2, true, 3f, 6f, 0.25f, 1.5f, 0.2f, 0.5f, 1.2f, 2.2f, 0.1f, 0.3f, 1, 1, 1f, 0f) },
        new ReefDef { file = "MorayEel", display = "Moray Eel", shader = "Spearfish/Fish Swim", health = 40, radius = 0.12f,
            tune = (f, s) => { f.swimWaveLength = 0.6f; s.swimAmplitudeSlow = 0.07f; s.swimAmplitudeFast = 0.12f; s.wiggleFrequency = 0.8f; s.wigglePerSpeed = 1.5f; s.maximumWiggleFrequency = 3f; s.minimumTurnSpeed = 40f; s.maximumTurnSpeed = 80f; s.minimumHeightAboveFloor = 0.25f; s.fleeDistance = 0f; },
            entry = () => { var e = Entry(1.8f, 3f, 1, 2, true, 2.5f, 5f, 0.05f, 0.4f, 0.2f, 0.5f, 2f, 3f, 0f, 0f, 1, 1, 1f, 0f); e.aggressive = true; e.aggroDistance = 8f; e.attackSpeed = 4.5f; e.biteDamage = 15f; e.biteCooldown = 2.5f; return e; } },
        new ReefDef { file = "Piranha", display = "Piranha", shader = "Spearfish/Fish Swim", health = 10, radius = 0.15f,
            tune = (f, s) => { s.swimAmplitudeSlow = 0.07f; s.swimAmplitudeFast = 0.14f; s.wiggleFrequency = 1.2f; s.wigglePerSpeed = 1.8f; s.maximumWiggleFrequency = 4.5f; s.minimumHeightAboveFloor = 0.4f; s.fleeDistance = 9f; },
            entry = () => Entry(0.5f, 0.8f, 2, 5, true, 0f, 0f, 0.25f, 1.6f, 0.7f, 1.2f, 3f, 4f, 0.2f, 0.6f, 2, 4, 2f, 0.2f) },
    };

    [MenuItem("Spearfish/Fish/Build All Reef Fish Prefabs")]
    static void BuildAllReef()
    {
        foreach (var d in ReefDefs) BuildReef(d);
        Debug.Log("Fish Setup: built the reef fish prefabs. If one swims backwards, use Spearfish/Fish/Flip Reef Fish Facing.");
    }

    [MenuItem("Spearfish/Fish/Flip Reef Fish Facing (selected prefab)")]
    static void FlipSelectedReef()
    {
        var go = Selection.activeObject as GameObject;
        string path = go != null ? AssetDatabase.GetAssetPath(go) : null;
        if (string.IsNullOrEmpty(path) || !path.EndsWith(".prefab")) { Debug.LogError("Fish Setup: select a fish prefab in the Project window (Assets/Prefabs/Fish) first."); return; }
        Flip(path);
    }

    static void BuildReef(ReefDef d)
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
        if (sh != null) mat.shader = sh; else Debug.LogWarning("Fish Setup: shader '" + d.shader + "' not found; using plain Lit.");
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
        bodyInst.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
        foreach (var r in bodyInst.GetComponentsInChildren<Renderer>()) r.sharedMaterial = mat;

        if (d.box) { var col = root.AddComponent<BoxCollider>(); col.size = d.size; }
        else { var col = root.AddComponent<CapsuleCollider>(); col.direction = 2; col.radius = d.radius; col.height = 1f; }
        var rb = root.AddComponent<Rigidbody>(); rb.isKinematic = true; rb.useGravity = false;

        var fish = root.AddComponent<Fish>();
        fish.speciesName = d.display; fish.maxHealth = d.health * HealthScale; fish.body = bodyInst.transform;
        var sw = root.AddComponent<FishSwimmer>();
        d.tune?.Invoke(fish, sw);

        PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/" + file + ".prefab");
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();
    }
}
