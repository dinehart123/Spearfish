using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// One-click setup for the Soft Coral Set. Run it from the menu: Spearfish > Set Up Corals.
///
/// It (1) creates URP materials, (2) turns every coral mesh in Corals.fbx into its own prefab with the pivot at its base,
/// (3) adds / updates a CoralReefSpawner in the open scene with every prefab assigned, and
/// (4) removes loose copies of the coral model that were dragged into the scene.
/// Nothing is saved automatically: review the result, then save the scene yourself. Ctrl+Z undoes the scene changes.
/// Safe to run more than once.
/// </summary>
public static class CoralSetup
{
    const string Root = "Assets/Imported Assets/Soft Coral Set";
    const string FbxPath = Root + "/source/Corals.fbx";
    const string TexFolder = Root + "/textures/";
    const string MatFolder = Root + "/Materials";
    const string PrefabFolder = Root + "/Prefabs";

    // FBX material name -> diffuse texture, normal texture.
    // Matched by overlaying each coral's UV layout on the textures: the big corals use the colorful coral atlas, the 4 small round ones use the Big_coral atlas. The order inside each pair (V1 vs V2) is a guess. If a coral's color looks wrong,
    // open its material in Materials/ and swap the Base Map here or in the Inspector.
    static readonly string[,] MaterialMap =
    {
        { "M_coral",    "coralV1_diff.png",      "coral_normal.png" },
        { "M_coral_01", "coralV2_diff.png",      "coral_normal.png" },
        { "M_coral_02", "Big_coral_Diff.png",    "Big_coral_normal.png" },
        { "M_coral_03", "Big_coral_V2_Diff.png", "Big_coral_normal.png" },
    };

    class Built
    {
        public string name;
        public GameObject prefab;
        public float size;   // largest dimension at import scale
    }

    [MenuItem("Spearfish/Set Up Corals")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Exit Play mode first, then run this again."); return; }

        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (fbx == null) { Fail("Could not find " + FbxPath); return; }

        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (lit == null) { Fail("The URP Lit shader was not found. Is this project using URP?"); return; }

        EnsureFolder(Root, "Materials");
        EnsureFolder(Root, "Prefabs");

        var materials = BuildMaterials(lit);
        var built = BuildPrefabs(fbx, materials);
        if (built.Count == 0) { Fail("No meshes were found in Corals.fbx."); return; }

        string spawnerNote = WireSpawner(built);
        int removed = RemoveLooseModels();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        string summary =
            $"Created {built.Count} coral prefabs in\n{PrefabFolder}\n\n" +
            $"{spawnerNote}\n\n" +
            (removed > 0 ? $"Removed {removed} loose coral object(s) from the scene (Ctrl+Z brings them back).\n\n" : "") +
            "The scene has unsaved changes. Review it, then press Ctrl+S to save.";
        Debug.Log("CoralSetup: " + summary.Replace("\n\n", "\n"));
        EditorUtility.DisplayDialog("Corals set up", summary, "OK");
    }

    // ---------- Materials ----------

    static Dictionary<string, Material> BuildMaterials(Shader lit)
    {
        var result = new Dictionary<string, Material>();
        for (int i = 0; i < MaterialMap.GetLength(0); i++)
        {
            string name = MaterialMap[i, 0];
            var diffuse = LoadTexture(MaterialMap[i, 1], false);
            var normal = LoadTexture(MaterialMap[i, 2], true);

            string path = $"{MatFolder}/{name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                // Only configure brand-new materials, so any tweaks you make later survive a re-run.
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);

                if (diffuse != null) mat.SetTexture("_BaseMap", diffuse);
                mat.SetColor("_BaseColor", Color.white);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Smoothness", 0.25f);
                mat.SetFloat("_Metallic", 0f);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
            }
            result[name] = mat;
        }
        return result;
    }

    static Texture2D LoadTexture(string file, bool isNormal)
    {
        string path = TexFolder + file;
        if (isNormal)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) Debug.LogWarning("CoralSetup: texture not found: " + path);
        return tex;
    }

    // ---------- Prefabs ----------

    static List<Built> BuildPrefabs(GameObject fbx, Dictionary<string, Material> mats)
    {
        var list = new List<Built>();
        var previewScene = EditorSceneManager.NewPreviewScene();
        GameObject inst = null;
        try
        {
            inst = Object.Instantiate(fbx);
            SceneManager.MoveGameObjectToScene(inst, previewScene);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            var children = new List<Transform>();
            foreach (Transform c in inst.transform) children.Add(c);

            foreach (var child in children)
            {
                var rends = child.GetComponentsInChildren<Renderer>();
                if (rends.Length == 0) continue;

                string meshName = child.name;

                Bounds b = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

                // Wrapper root with the pivot at the bottom-center of the coral, so it sits exactly on the ground.
                var wrapper = new GameObject("Coral_" + meshName);
                SceneManager.MoveGameObjectToScene(wrapper, previewScene);
                child.SetParent(wrapper.transform, true);
                child.position -= new Vector3(b.center.x, b.min.y, b.center.z);

                foreach (var r in rends)
                {
                    var slots = r.sharedMaterials;
                    for (int s = 0; s < slots.Length; s++)
                    {
                        if (slots[s] == null) continue;
                        if (mats.TryGetValue(slots[s].name, out var m)) slots[s] = m;
                        else Debug.LogWarning($"CoralSetup: '{meshName}' uses material '{slots[s].name}', which has no mapping. It keeps its imported material.");
                    }
                    r.sharedMaterials = slots;
                }

                string path = $"{PrefabFolder}/Coral_{meshName}.prefab";
                var prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, path);
                Object.DestroyImmediate(wrapper);

                if (prefab != null)
                    list.Add(new Built { name = meshName, prefab = prefab, size = Mathf.Max(b.size.x, b.size.y, b.size.z) });
            }
        }
        finally
        {
            if (inst != null) Object.DestroyImmediate(inst);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
        return list;
    }

    // ---------- Spawner ----------

    static string WireSpawner(List<Built> built)
    {
        var scene = SceneManager.GetActiveScene();

        var spawner = Object.FindFirstObjectByType<CoralReefSpawner>(FindObjectsInactive.Include);
        bool created = false;
        if (spawner == null)
        {
            var go = new GameObject("CoralReefSpawner");
            Undo.RegisterCreatedObjectUndo(go, "Create CoralReefSpawner");
            spawner = Undo.AddComponent<CoralReefSpawner>(go);
            created = true;
        }
        else
        {
            Undo.RecordObject(spawner, "Update CoralReefSpawner");
        }

        string note = "";
        var floor = Object.FindFirstObjectByType<RandomOceanFloor>(FindObjectsInactive.Include);
        if (floor != null)
        {
            spawner.oceanFloor = floor.GetComponent<Terrain>();
            spawner.floorGenerator = floor;
        }
        else
        {
            note = " (No RandomOceanFloor was found in the scene, so assign Ocean Floor yourself.)";
        }

        var kelp = Object.FindFirstObjectByType<KelpForestSpawner>(FindObjectsInactive.Include);
        if (kelp != null) spawner.waterSurfaceY = kelp.waterSurfaceY;

        // Sort by native size: smallest third -> flat ground, the rest -> plateaus or flat ground.
        var sorted = built.OrderBy(x => x.size).ToList();
        // Keep entries for anything that isn't from the Soft Coral Set (fan coral, seaweed, ...), so re-running this doesn't remove them.
        var keep = spawner.corals == null ? new List<CoralReefSpawner.CoralEntry>()
            : spawner.corals.Where(e => e != null && e.prefab != null && !AssetDatabase.GetAssetPath(e.prefab).StartsWith(PrefabFolder)).ToList();
        spawner.corals = new List<CoralReefSpawner.CoralEntry>();
        for (int i = 0; i < sorted.Count; i++)
        {
            float t = i / (float)sorted.Count;
            var entry = new CoralReefSpawner.CoralEntry { prefab = sorted[i].prefab, upright = CoralReefSpawner.UprightMode.None };
            if (t < 1f / 3f)      { entry.spawnsOn = CoralReefSpawner.Zone.FlatGround; entry.spawnWeight = 3f; entry.targetSizeMeters = 1.2f; entry.spacingMultiplier = 1f; }
            else if (t < 2f / 3f) { entry.spawnsOn = CoralReefSpawner.Zone.Both;       entry.spawnWeight = 2f; entry.targetSizeMeters = 2.0f; entry.spacingMultiplier = 1.2f; }
            else                  { entry.spawnsOn = CoralReefSpawner.Zone.Both;       entry.spawnWeight = 1f; entry.targetSizeMeters = 3.5f; entry.spacingMultiplier = 2f; }
            spawner.corals.Add(entry);
        }

        spawner.corals.AddRange(keep);
        EditorUtility.SetDirty(spawner);
        EditorSceneManager.MarkSceneDirty(scene);

        return (created ? "Added a CoralReefSpawner to the scene" : "Updated the existing CoralReefSpawner") +
               $" with {spawner.corals.Count} corals." + note;
    }

    // ---------- Scene cleanup ----------

    // Removes copies of the coral model that were dragged into the scene by hand. Undo-able.
    static int RemoveLooseModels()
    {
        var scene = SceneManager.GetActiveScene();
        var doomed = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects()) Collect(root, doomed);

        foreach (var go in doomed)
        {
            Debug.Log($"CoralSetup: removing loose coral object '{go.name}' from the scene.");
            Undo.DestroyObjectImmediate(go);
        }
        if (doomed.Count > 0) EditorSceneManager.MarkSceneDirty(scene);
        return doomed.Count;
    }

    static void Collect(GameObject go, List<GameObject> doomed)
    {
        // A whole copy of Corals.fbx.
        if (PrefabUtility.IsAnyPrefabInstanceRoot(go))
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(go);
            if (src != null && AssetDatabase.GetAssetPath(src) == FbxPath) { doomed.Add(go); return; }
        }

        // A single bare mesh from Corals.fbx (nothing else attached).
        var mf = go.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null && AssetDatabase.GetAssetPath(mf.sharedMesh) == FbxPath &&
            go.transform.childCount == 0 && go.GetComponents<Component>().Length <= 3)
        {
            doomed.Add(go);
            return;
        }

        foreach (Transform c in go.transform) Collect(c.gameObject, doomed);
    }

    // ---------- Helpers ----------

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static void Fail(string message)
    {
        Debug.LogError("CoralSetup: " + message);
        EditorUtility.DisplayDialog("Coral setup", message, "OK");
    }
}
