using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Spearfish/Player/Add Diver Body (Male): builds the diver prefab from the Universal Base Characters male model
/// (materials included) and adds it to the player in the open scene. Safe to run again: it reuses what exists.
/// </summary>
public static class DiverSetup
{
    const string Root = "Assets/Imported Assets/Characters/Universal Base Characters[Standard]/Base Characters/";
    const string Fbx = Root + "Unity/Superhero_Male_FullBody.fbx";
    const string SkinTex = Root + "Textures/T_Superhero_Male_Ligh.png";
    const string SkinTexDark = Root + "Textures/T_Superhero_Male_Dark.png";
    const string NormalTex = Root + "Textures/Normals Unity - Godot/T_Superhero_Male_Normal.png";
    const string MatDir = "Assets/Materials/Diver";
    const string PrefabDir = "Assets/Prefabs/Player";
    const string PrefabPath = PrefabDir + "/DiverMale.prefab";

    [MenuItem("Spearfish/Player/Add Diver Body (Male)")]
    static void Add() => Run(false);

    [MenuItem("Spearfish/Player/Add Diver Body (Male, dark skin)")]
    static void AddDark() => Run(true);

    static void Run(bool dark)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx);
        if (fbx == null) { Debug.LogError("Diver Setup: model not found at " + Fbx); return; }
        var pm = Object.FindAnyObjectByType<PlayerMovement>();
        if (pm == null) { Debug.LogError("Diver Setup: no Player Movement in the open scene."); return; }

        EnsureFolder("Assets", "Materials"); EnsureFolder("Assets/Materials", "Diver");
        EnsureFolder("Assets", "Prefabs"); EnsureFolder("Assets/Prefabs", "Player");

        // The normal map has to be imported as a normal map.
        var ti = AssetImporter.GetAtPath(NormalTex) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ti.SaveAndReimport(); }

        var skin = Mat("Diver_Skin", new Color(1, 1, 1), AssetDatabase.LoadAssetAtPath<Texture2D>(dark ? SkinTexDark : SkinTex), AssetDatabase.LoadAssetAtPath<Texture2D>(NormalTex), 0.3f);
        var eyes = Mat("Diver_Eyes", new Color(0.85f, 0.88f, 0.9f), null, null, 0.6f);
        var hair = Mat("Diver_Hair", new Color(0.18f, 0.12f, 0.08f), null, null, 0.2f);

        // Build the prefab (rebuilt each time so the skin choice applies).
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        inst.name = "DiverMale";
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string n = r.name.ToLowerInvariant();
            Material m = n.Contains("eyebrow") ? hair : n.Contains("eye") ? eyes : skin;
            var mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
            for (int i = 0; i < mats.Length; i++) mats[i] = m;
            r.sharedMaterials = mats;
            r.updateWhenOffscreen = true;   // the pose is changed in code, so the automatic bounds would be wrong
        }
        RemoveHead(inst);
        var an = inst.GetComponentInChildren<Animator>(true); if (an != null) Object.DestroyImmediate(an);
        if (inst.GetComponent<DiverBody>() == null) inst.AddComponent<DiverBody>();
        var prefab = PrefabUtility.SaveAsPrefabAsset(inst, PrefabPath);
        Object.DestroyImmediate(inst);

        // Put it on the player (under the player root, not the camera: the script follows the camera itself).
        var existing = pm.GetComponentInChildren<DiverBody>(true);
        if (existing != null) { Undo.DestroyObjectImmediate(existing.gameObject); }
        var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pm.transform);
        Undo.RegisterCreatedObjectUndo(body, "Add Diver Body");
        body.name = "DiverBody";
        body.transform.localPosition = Vector3.zero;
        body.transform.localRotation = Quaternion.identity;
        var db = body.GetComponent<DiverBody>();
        db.movement = pm;
        db.cameraTransform = pm.playerCamera != null ? pm.playerCamera : (Camera.main != null ? Camera.main.transform : null);

        // Hide the old capsule's mesh (the collider/controller stays so movement and collisions are unchanged).
        foreach (var mr in pm.GetComponents<MeshRenderer>()) { Undo.RecordObject(mr, "Hide capsule"); mr.enabled = false; }
        foreach (var mr in pm.GetComponentsInChildren<MeshRenderer>(true))
            if (mr.transform != body.transform && !mr.transform.IsChildOf(body.transform) && mr.GetComponent<MeshFilter>() != null
                && mr.GetComponent<MeshFilter>().sharedMesh != null && mr.GetComponent<MeshFilter>().sharedMesh.name == "Capsule")
            { Undo.RecordObject(mr, "Hide capsule"); mr.enabled = false; }

        EditorUtility.SetDirty(body);
        EditorSceneManager.MarkSceneDirty(pm.gameObject.scene);
        Selection.activeGameObject = body;
        Debug.Log("Diver Setup: diver added to the player (" + (dark ? "dark" : "light") + " skin). Save the scene (Ctrl+S) and press Play.");
    }

    // First person: take the head out of the body mesh (and drop the separate eyes/eyebrows) so the camera never
    // sits inside a head and shrinking the head bone is not needed.
    static void RemoveHead(GameObject inst)
    {
        int headLayer = EnsureLayer("PlayerHead");
        foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string n = r.name.ToLowerInvariant();
            if (n.Contains("eye"))
            {
                // Eyes and eyebrows stay, but on the layer the player's own camera does not draw.
                r.gameObject.layer = headLayer;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
        foreach (var r in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true).Clone() as SkinnedMeshRenderer[])
        {
            var mesh = r.sharedMesh; if (mesh == null) continue;
            if (r.name.ToLowerInvariant().Contains("eye")) continue;
            var bones = r.bones; int headIdx = -1;
            for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == "Head") headIdx = i;
            if (headIdx < 0) continue;

            var bw = mesh.boneWeights;
            var isHead = new bool[bw.Length];
            for (int v = 0; v < bw.Length; v++)
            {
                float h = 0f;
                if (bw[v].boneIndex0 == headIdx) h += bw[v].weight0;
                if (bw[v].boneIndex1 == headIdx) h += bw[v].weight1;
                if (bw[v].boneIndex2 == headIdx) h += bw[v].weight2;
                if (bw[v].boneIndex3 == headIdx) h += bw[v].weight3;
                isHead[v] = h > 0.5f;
            }

            var copy = Object.Instantiate(mesh);
            copy.name = "DiverMale_Body";
            int removed = 0;
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var tris = mesh.GetTriangles(sm);
                var keep = new System.Collections.Generic.List<int>(tris.Length);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    if (isHead[tris[t]] || isHead[tris[t + 1]] || isHead[tris[t + 2]]) { removed++; continue; }
                    keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]);
                }
                copy.SetTriangles(keep, sm);
            }
            copy.RecalculateBounds();
            string path = PrefabDir + "/DiverMale_Body.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(copy, path);
            // Keep the head as a second mesh that only casts a shadow (you never see it, but your shadow still has a head).
            var headMesh = Object.Instantiate(mesh);
            headMesh.name = "DiverMale_Head";
            for (int sm = 0; sm < mesh.subMeshCount; sm++)
            {
                var tris = mesh.GetTriangles(sm);
                var keep = new System.Collections.Generic.List<int>();
                for (int t = 0; t < tris.Length; t += 3)
                    if (isHead[tris[t]] || isHead[tris[t + 1]] || isHead[tris[t + 2]]) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
                headMesh.SetTriangles(keep, sm);
            }
            headMesh.RecalculateBounds();
            string hpath = PrefabDir + "/DiverMale_Head.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(hpath) != null) AssetDatabase.DeleteAsset(hpath);
            AssetDatabase.CreateAsset(headMesh, hpath);
            var headGo = Object.Instantiate(r.gameObject, r.transform.parent);
            headGo.name = "Head (shadow only)";
            var hr = headGo.GetComponent<SkinnedMeshRenderer>();
            hr.sharedMesh = headMesh;
            hr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            hr.receiveShadows = false;
            // The same head again, drawn normally but on the layer your own camera skips (so you see it in the Scene view).
            var visHead = Object.Instantiate(headGo, headGo.transform.parent);
            visHead.name = "Head (hidden from player camera)";
            visHead.layer = headLayer;
            var vr = visHead.GetComponent<SkinnedMeshRenderer>();
            vr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            vr.receiveShadows = true;
            r.sharedMesh = copy;
            Debug.Log("Diver Setup: removed " + removed + " head triangles from the body mesh.");
        }
    }

    static int EnsureLayer(string name)
    {
        int existing = LayerMask.NameToLayer(name);
        if (existing >= 0) return existing;
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset");
        if (assets == null || assets.Length == 0) return 0;
        var tm = new SerializedObject(assets[0]);
        var layers = tm.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            var el = layers.GetArrayElementAtIndex(i);
            if (string.IsNullOrEmpty(el.stringValue)) { el.stringValue = name; tm.ApplyModifiedProperties(); AssetDatabase.SaveAssets(); return i; }
        }
        Debug.LogWarning("Diver Setup: no free layer for '" + name + "'; the head will use the Default layer.");
        return 0;
    }

    static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }

    static Material Mat(string name, Color color, Texture2D tex, Texture2D normal, float smooth)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
        m.SetColor("_BaseColor", color);
        m.SetTexture("_BaseMap", tex);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        if (normal != null) { m.SetTexture("_BumpMap", normal); m.EnableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }
}
