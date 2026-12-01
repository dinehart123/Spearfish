using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Updates the reef spawner in the open scene. Run it from the menu: Spearfish > Update Reef Spawner.
///
/// It takes seaweed out of the reefs, lets plateau-only corals grow on plateaus or below, and makes sure the fan coral
/// is in the list. It keeps everything else in the spawner's list. Nothing is saved automatically:
/// review the result, then save the scene yourself. Ctrl+Z undoes the scene change. Safe to run more than once.
/// </summary>
public static class ReefExtrasSetup
{
    const string FanRoot = "Assets/Imported Assets/Fan Coral";
    const string SeaweedRoot = "Assets/Imported Assets/Reef Seaweed";
    const string FanColonies = FanRoot + "/source/FanCoral_Colonies.obj";
    const string SeaweedFbx = SeaweedRoot + "/source/seaweed02.fbx";
    const string SeaweedColorAlpha = SeaweedRoot + "/textures/seaweed_colour_alpha.png";

    class MatSpec
    {
        public string slot;        // material name inside the FBX
        public string asset;       // name of the .mat file we create
        public string diffuse;
        public string normal;
        public bool cutout;        // alpha-clipped, double-sided (leaves, seaweed)
        public float smoothness = 0.25f;
    }

    [MenuItem("Spearfish/Update Reef Spawner")]
    public static void Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) { Fail("Exit Play mode first, then run this again."); return; }

        var spawner = Object.FindFirstObjectByType<CoralReefSpawner>(FindObjectsInactive.Include);
        if (spawner == null) { Fail("There is no CoralReefSpawner in the open scene. Run Spearfish > Set Up Corals first."); return; }

        Undo.RecordObject(spawner, "Update reef spawner");
        if (spawner.corals == null) spawner.corals = new List<CoralReefSpawner.CoralEntry>();

        // 1. Seaweed comes out of the reefs. The seaweed model, material and prefab stay in the project for a meadow.
        int removedSeaweed = spawner.corals.RemoveAll(e => e != null && e.prefab != null &&
            AssetDatabase.GetAssetPath(e.prefab).StartsWith(SeaweedRoot));

        // 2. Corals that were limited to plateaus can now grow on plateaus or below them.
        int widened = 0;
        foreach (var e in spawner.corals)
        {
            if (e != null && e.spawnsOn == CoralReefSpawner.Zone.Plateau)
            {
                e.spawnsOn = CoralReefSpawner.Zone.Both;
                widened++;
            }
        }

        // 3. Fan coral: the original model was 12 colonies fused into one object. FanCoral_Colonies.obj holds them as
        //    12 separate, upright models. Build one prefab per colony and use those instead of the single cluster.
        string fanNote = "";
        int removedCluster = spawner.corals.RemoveAll(e => e != null && e.prefab != null &&
            AssetDatabase.GetAssetPath(e.prefab) == FanRoot + "/Prefabs/FanCoral_Cluster.prefab");
        if (removedCluster > 0) fanNote += "Removed the old fused fan coral cluster from the list.\n";

        var colonyObj = AssetDatabase.LoadAssetAtPath<GameObject>(FanColonies);
        Shader lit = Shader.Find("Universal Render Pipeline/Lit");
        if (colonyObj == null)
        {
            fanNote += "Could not find FanCoral_Colonies.obj. Let Unity finish importing it, then run this again.\n";
        }
        else if (lit != null)
        {
            EnsureFolder(FanRoot, "Materials");
            EnsureFolder(FanRoot, "Prefabs");
            var specs = new[] { "Orange", "Violet", "White", "Yellow" }.Select(c => new MatSpec
            {
                slot = $"FanCoralSkin_{c}_Mat",
                asset = $"FanCoral_{c}",
                diffuse = $"{FanRoot}/textures/FanCoralSkin_{c}_Color.png",
                normal = $"{FanRoot}/textures/FanCoralSkin_{c}_Normal.png",
                smoothness = 0.3f
            }).ToArray();
            var mats = BuildMaterials(lit, FanRoot + "/Materials", specs);

            int added = 0;
            foreach (Transform child in colonyObj.transform)
            {
                var prefab = BuildColonyPrefab(colonyObj, child.name, FanRoot + "/Prefabs", mats);
                if (prefab == null || spawner.corals.Any(e => e != null && e.prefab == prefab)) continue;
                spawner.corals.Add(new CoralReefSpawner.CoralEntry
                {
                    prefab = prefab,
                    spawnsOn = CoralReefSpawner.Zone.Both,
                    spawnWeight = 0.5f,
                    targetSizeMeters = 4.5f,
                    spacingMultiplier = 2f,
                    upright = CoralReefSpawner.UprightMode.None
                });
                added++;
            }
            if (added > 0) fanNote += $"Added {added} individual fan coral colonies to the list.\n";
        }

        EditorUtility.SetDirty(spawner);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        AssetDatabase.SaveAssets();

        string summary =
            $"Removed {removedSeaweed} seaweed entr{(removedSeaweed == 1 ? "y" : "ies")} from the reef spawner.\n" +
            $"Set {widened} plateau-only coral(s) to grow on plateaus or below.\n" +
            fanNote +
            $"The spawner now has {spawner.corals.Count} corals.\n\n" +
            "The scene has unsaved changes. Review it, then press Ctrl+S to save.";
        Debug.Log("ReefExtrasSetup: " + summary.Replace("\n\n", "\n"));
        EditorUtility.DisplayDialog("Reef spawner updated", summary, "OK");
    }

    // ---------- Materials ----------

    static Dictionary<string, Material> BuildMaterials(Shader lit, string folder, MatSpec[] specs)
    {
        var result = new Dictionary<string, Material>();
        foreach (var s in specs)
        {
            string path = $"{folder}/{s.asset}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                // Only configure brand-new materials, so any tweaks you make later survive a re-run.
                mat = new Material(lit);
                AssetDatabase.CreateAsset(mat, path);

                var diffuse = LoadTexture(s.diffuse, false, s.cutout);
                var normal = string.IsNullOrEmpty(s.normal) ? null : LoadTexture(s.normal, true, false);

                if (diffuse != null) mat.SetTexture("_BaseMap", diffuse);
                mat.SetColor("_BaseColor", Color.white);
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                mat.SetFloat("_Smoothness", s.smoothness);
                mat.SetFloat("_Metallic", 0f);
                mat.enableInstancing = true;

                if (s.cutout)
                {
                    mat.SetFloat("_AlphaClip", 1f);
                    mat.SetFloat("_Cutoff", 0.5f);
                    mat.EnableKeyword("_ALPHATEST_ON");
                    mat.SetOverrideTag("RenderType", "TransparentCutout");
                    mat.renderQueue = (int)RenderQueue.AlphaTest;
                    mat.SetFloat("_Cull", 0f);   // draw both sides
                }
                EditorUtility.SetDirty(mat);
            }
            result[s.slot] = mat;
        }
        return result;
    }

    static Texture2D LoadTexture(string path, bool isNormal, bool alphaIsTransparency)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null)
        {
            bool changed = false;
            if (isNormal && importer.textureType != TextureImporterType.NormalMap) { importer.textureType = TextureImporterType.NormalMap; changed = true; }
            if (alphaIsTransparency && !importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
            if (changed) importer.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (tex == null) Debug.LogWarning("ReefExtrasSetup: texture not found: " + path);
        return tex;
    }

    // One colony out of the colonies model -> its own prefab. Pivot is the base of the trunk, resting at y = 0.
    static GameObject BuildColonyPrefab(GameObject colonies, string colonyName, string folder, Dictionary<string, Material> mats)
    {
        GameObject result = null;
        var previewScene = EditorSceneManager.NewPreviewScene();
        GameObject inst = null, wrapper = null;
        try
        {
            inst = Object.Instantiate(colonies);
            SceneManager.MoveGameObjectToScene(inst, previewScene);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            Transform keep = null;
            foreach (Transform c in inst.transform) if (c.name == colonyName) keep = c;
            if (keep == null) return null;
            for (int i = inst.transform.childCount - 1; i >= 0; i--)
            {
                var c = inst.transform.GetChild(i);
                if (c != keep) Object.DestroyImmediate(c.gameObject);
            }

            var rend = keep.GetComponent<Renderer>();
            var mf = keep.GetComponent<MeshFilter>();
            if (rend == null || mf == null || mf.sharedMesh == null) return null;

            // Base of the trunk: average x/z of the lowest vertices.
            var verts = mf.sharedMesh.vertices;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var v in verts) { var w = keep.TransformPoint(v); minY = Mathf.Min(minY, w.y); maxY = Mathf.Max(maxY, w.y); }
            float cut = minY + (maxY - minY) * 0.03f;
            Vector3 baseSum = Vector3.zero; int n = 0;
            foreach (var v in verts) { var w = keep.TransformPoint(v); if (w.y <= cut) { baseSum += w; n++; } }
            Vector3 basePos = n > 0 ? baseSum / n : keep.position;

            wrapper = new GameObject(colonyName);
            SceneManager.MoveGameObjectToScene(wrapper, previewScene);
            keep.SetParent(wrapper.transform, true);
            keep.position -= new Vector3(basePos.x, minY, basePos.z);

            var slots = rend.sharedMaterials;
            for (int s = 0; s < slots.Length; s++)
            {
                if (slots[s] != null && mats.TryGetValue(slots[s].name, out var m)) slots[s] = m;
                else if (slots[s] != null) Debug.LogWarning($"ReefExtrasSetup: '{colonyName}' uses material '{slots[s].name}', which has no mapping.");
            }
            rend.sharedMaterials = slots;

            result = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{folder}/{colonyName}.prefab");
        }
        finally
        {
            if (wrapper != null) Object.DestroyImmediate(wrapper);
            if (inst != null) Object.DestroyImmediate(inst);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
        return result;
    }

    // ---------- Prefab ----------

    // Whole model -> one prefab, with the pivot at the bottom-center so it sits exactly on the ground.
    static GameObject BuildPrefab(GameObject fbx, string prefabName, string folder, Dictionary<string, Material> mats, bool standUpByUv)
    {
        GameObject result = null;
        var previewScene = EditorSceneManager.NewPreviewScene();
        GameObject inst = null;
        GameObject wrapper = null;
        try
        {
            inst = Object.Instantiate(fbx);
            SceneManager.MoveGameObjectToScene(inst, previewScene);
            inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            inst.transform.localScale = Vector3.one;

            if (standUpByUv) StandUpByUv(inst, prefabName);

            var rends = inst.GetComponentsInChildren<Renderer>();
            if (rends.Length == 0) { Debug.LogWarning($"ReefExtrasSetup: no renderers found in {prefabName}."); return null; }

            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);

            wrapper = new GameObject(prefabName);
            SceneManager.MoveGameObjectToScene(wrapper, previewScene);
            inst.transform.SetParent(wrapper.transform, true);
            inst.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);

            foreach (var r in rends)
            {
                var slots = r.sharedMaterials;
                for (int s = 0; s < slots.Length; s++)
                {
                    if (slots[s] == null) continue;
                    if (mats.TryGetValue(slots[s].name, out var m)) slots[s] = m;
                    else Debug.LogWarning($"ReefExtrasSetup: '{prefabName}' uses material '{slots[s].name}', which has no mapping. It keeps its imported material.");
                }
                r.sharedMaterials = slots;
            }

            result = PrefabUtility.SaveAsPrefabAsset(wrapper, $"{folder}/{prefabName}.prefab");
            Debug.Log($"ReefExtrasSetup: built {prefabName} (size at import scale {b.size.x:F2} x {b.size.y:F2} x {b.size.z:F2}).");
        }
        finally
        {
            if (wrapper != null) Object.DestroyImmediate(wrapper);
            if (inst != null) Object.DestroyImmediate(inst);
            EditorSceneManager.ClosePreviewScene(previewScene);
        }
        return result;
    }

    // For flat cards such as the seaweed: the bottom of the texture (low V) is the base of the plant.
    // Rotate the model so the low-V end points down and the high-V end points up, whatever way it was exported.
    static void StandUpByUv(GameObject inst, string label)
    {
        var mf = inst.GetComponentInChildren<MeshFilter>();
        if (mf == null || mf.sharedMesh == null) return;

        var mesh = mf.sharedMesh;
        var uv = mesh.uv;
        var verts = mesh.vertices;
        if (uv.Length != verts.Length || verts.Length < 10) return;

        var order = Enumerable.Range(0, verts.Length).OrderBy(i => uv[i].y).ToArray();
        int n = Mathf.Max(3, verts.Length / 10);
        Vector3 low = Vector3.zero, high = Vector3.zero;
        for (int i = 0; i < n; i++)
        {
            low += verts[order[i]];
            high += verts[order[order.Length - 1 - i]];
        }
        low /= n; high /= n;

        Vector3 dir = mf.transform.TransformDirection(high - low);
        if (dir.sqrMagnitude < 1e-8f) return;

        inst.transform.rotation = Quaternion.FromToRotation(dir.normalized, Vector3.up) * inst.transform.rotation;
        Debug.Log($"ReefExtrasSetup: stood {label} upright using its texture layout.");
    }

    // ---------- Helpers ----------

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static void Fail(string message)
    {
        Debug.LogError("ReefExtrasSetup: " + message);
        EditorUtility.DisplayDialog("Fan coral and seaweed", message, "OK");
    }
}
