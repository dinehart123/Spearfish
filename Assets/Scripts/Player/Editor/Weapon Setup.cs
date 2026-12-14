using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Spearfish -> Player -> Add Weapons: turns the downloaded weapon models into ready-to-use prefabs
/// (URP materials, correct size, forward = +Z, 'GripR' / 'GripL' / 'Muzzle' points) and gives the player a WeaponHolder.
/// Safe to run again: it rebuilds the prefabs and keeps your slot settings.
/// </summary>
public static class WeaponSetup
{
    const string Folder = "Assets/Imported Assets/Weapons";
    const string Converted = Folder + "/Converted";
    const string GunFbx = Folder + "/speargun-with-arms/source/Speargun.fbx";
    const string GunTex = Folder + "/speargun-with-arms/textures";
    const string PrefabDir = "Assets/Prefabs/Weapons";
    const string MatDir = "Assets/Materials/Weapons";

    // v4: grips turned so the wrist is behind the handle (no folded arms) and the thumb wraps the handle.
    [MenuItem("Spearfish/Player/Add Weapons")]
    static void Run()
    {
        Directory.CreateDirectory(PrefabDir); Directory.CreateDirectory(MatDir);
        AssetDatabase.Refresh();
        FixTextureImports();

        var knife = BuildSimple("Knife", Converted + "/Knife.obj", new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0.18f), Quaternion.LookRotation(new Vector3(0f, -0.342f, -0.940f), Vector3.right), 180f);   // reverse grip; the handle lies flat in the palm, crossing it at 20 degrees
        var spear = BuildSimple("Spear", Converted + "/Spear.obj", new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0.68f), Quaternion.LookRotation(new Vector3(-0.766f, 0f, 0.643f), Vector3.up), 0f);   // handle across the palm at 50 degrees (natural wrist)
        var gun = BuildSpeargun();

        AddHolder(knife, spear, gun);
        AssetDatabase.SaveAssets();
        Debug.Log("Weapons ready. Press Play: keys 1-4 (or the mouse wheel) switch Hands / Knife / Spear / Speargun. " +
                  "Tune how each one sits in the hand on the player's Weapon Holder (position / rotation / scale per slot).");
    }

    // ---------- textures ----------
    static void FixTextureImports()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            string n = Path.GetFileNameWithoutExtension(path);
            bool changed = false;
            if (n.EndsWith("_Normal")) { if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; } }
            else if (n.EndsWith("_MetalSmooth") || n.EndsWith("_MetallicSmoothness")) { if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; } }
            if (changed) ti.SaveAndReimport();
        }
    }

    static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

    static Material MakeMaterial(string name, string color, string metal, string normal, Color fallback, float fallbackMetal, float fallbackSmooth)
    {
        string path = MatDir + "/" + name + ".mat";
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, path); }
        mat.shader = shader;
        var c = color != null ? Tex(color) : null;
        var m = metal != null ? Tex(metal) : null;
        var nm = normal != null ? Tex(normal) : null;
        mat.SetTexture("_BaseMap", c);
        mat.SetColor("_BaseColor", c != null ? Color.white : fallback);
        if (m != null)
        {
            mat.SetTexture("_MetallicGlossMap", m); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 1f); mat.SetFloat("_Metallic", 1f);
        }
        else
        {
            mat.SetTexture("_MetallicGlossMap", null); mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", fallbackMetal); mat.SetFloat("_Smoothness", fallbackSmooth);
        }
        if (nm != null) { mat.SetTexture("_BumpMap", nm); mat.EnableKeyword("_NORMALMAP"); mat.SetFloat("_BumpScale", 1f); }
        else { mat.SetTexture("_BumpMap", null); mat.DisableKeyword("_NORMALMAP"); }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---------- knife and spear (converted .obj files) ----------
    static GameObject BuildSimple(string name, string objPath, Vector3 gripR, Vector3 muzzle, Quaternion gripRot, float roll)
    {
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(objPath);
        if (model == null) { Debug.LogError("WeaponSetup: " + objPath + " not found (is it imported yet?)."); return null; }

        var root = new GameObject(name);
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(model);
        inst.name = "Model";
        inst.transform.SetParent(root.transform, false);
        inst.transform.localRotation = Quaternion.Euler(0f, 0f, roll);   // roll round its length (knife: edge down)
        PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

        foreach (var r in inst.GetComponentsInChildren<Renderer>())
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string key = mats[i] != null ? mats[i].name : name;
                string baseName = Converted + "/" + key;
                if (Tex(baseName + "_Color.png") == null) { Debug.LogWarning("WeaponSetup: no textures for material '" + key + "' on " + name); continue; }
                mats[i] = MakeMaterial(key, baseName + "_Color.png", baseName + "_MetalSmooth.png", baseName + "_Normal.png", Color.gray, 0f, 0.4f);
            }
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        foreach (var c in inst.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);

        var grip = AddPoint(root.transform, "GripR", gripR);
        grip.localRotation = gripRot;
        // The handle runs along the weapon: the hand may turn around this line to keep the wrist straight.
        var handle = AddPoint(grip, "Handle", Vector3.zero);
        handle.rotation = root.transform.rotation;
        AddPoint(root.transform, "Muzzle", muzzle);
        if (name == "Knife") AddPoint(root.transform, "Rear", new Vector3(0f, 0f, -0.045f));   // butt of the handle
        string path = PrefabDir + "/" + name + ".prefab";
        var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static Transform AddPoint(Transform parent, string name, Vector3 local)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = local;
        return t;
    }

    // ---------- speargun (FBX with arms: keep only the gun, no arms) ----------
    static List<Vector3> WorldVerts(Renderer r)
    {
        var list = new List<Vector3>();
        var mf = r.GetComponent<MeshFilter>();
        Mesh mesh = mf != null ? mf.sharedMesh : (r is SkinnedMeshRenderer s ? s.sharedMesh : null);
        if (mesh == null) return list;
        foreach (var v in mesh.vertices) list.Add(r.transform.TransformPoint(v));
        return list;
    }

    static Vector3 Center(Renderer r)
    {
        var v = WorldVerts(r);
        if (v.Count == 0) return r.transform.position;
        Vector3 lo = v[0], hi = v[0];
        foreach (var p in v) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); }
        return (lo + hi) * 0.5f;
    }

    static GameObject BuildSpeargun()
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(GunFbx);
        if (fbx == null) { Debug.LogError("WeaponSetup: " + GunFbx + " not found."); return null; }
        var inst = Object.Instantiate(fbx);
        inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        inst.transform.localScale = Vector3.one;

        Transform gun = null;
        foreach (var t in inst.GetComponentsInChildren<Transform>(true)) if (t.name == "SpearGun") { gun = t; break; }
        if (gun == null) { Object.DestroyImmediate(inst); Debug.LogError("WeaponSetup: no 'SpearGun' part found in the speargun model."); return null; }

        Renderer arrow = null, trigger = null; var body = new List<Renderer>();
        foreach (var r in gun.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.name;
            if (n.Contains("Arrow")) arrow = r;
            else { if (n.Contains("Trigger")) trigger = r; body.Add(r); }
        }
        if (arrow == null || trigger == null || body.Count == 0) { Object.DestroyImmediate(inst); Debug.LogError("WeaponSetup: could not find the arrow / trigger / body parts."); return null; }

        // Which way is the muzzle? The arrow sticks out past the front, the trigger is near the rear.
        Vector3 trigC = Center(trigger);
        var av = WorldVerts(arrow);
        Vector3 far = av[0], near = av[0]; float fd = -1f, nd = float.MaxValue;
        foreach (var v in av) { float d = (v - trigC).sqrMagnitude; if (d > fd) { fd = d; far = v; } if (d < nd) { nd = d; near = v; } }
        Vector3 axis = (far - near).normalized;
        Vector3 arrowC = Center(arrow);
        Vector3 down = trigC - arrowC; down -= axis * Vector3.Dot(down, axis);
        down = down.sqrMagnitude > 1e-10f ? down.normalized : Vector3.down;

        // Bring the gun into a frame where forward (muzzle) = +Z and up = +Y.
        Quaternion toCanon = Quaternion.Inverse(Quaternion.LookRotation(axis, -down));

        // New root; move the gun part onto it (leaving the arms and skeleton behind).
        var root = new GameObject("Speargun");
        gun.SetParent(root.transform, true);
        foreach (var a in inst.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);
        Object.DestroyImmediate(inst);
        foreach (var a in gun.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(a);

        gun.SetPositionAndRotation(toCanon * gun.position, toCanon * gun.rotation);

        // Size: arrow tip to rear of the body = 1.05 m.
        float zmin = float.MaxValue, zmax = float.MinValue;
        foreach (var r in gun.GetComponentsInChildren<Renderer>(true))
            foreach (var v in WorldVerts(r)) { zmin = Mathf.Min(zmin, v.z); zmax = Mathf.Max(zmax, v.z); }
        float f = 1.05f / Mathf.Max(0.0001f, zmax - zmin);
        gun.localScale *= f; gun.position *= f;

        // Measure in the new frame.
        Vector3 arrowTip = Vector3.zero; float bestZ = float.MinValue;
        foreach (var v in WorldVerts(arrow)) if (v.z > bestZ) { bestZ = v.z; arrowTip = v; }
        trigC = Center(trigger);
        float bz0 = float.MaxValue, bz1 = float.MinValue, lowest = float.MaxValue;
        foreach (var r in body) foreach (var v in WorldVerts(r)) { bz0 = Mathf.Min(bz0, v.z); bz1 = Mathf.Max(bz1, v.z); lowest = Mathf.Min(lowest, v.y); }
        Vector3 ac = Center(arrow);

        // Right hand: the handle just below the trigger. Left hand: under the barrel, a bit past the middle.
        Vector3 gripR = new Vector3(trigC.x, Mathf.Lerp(trigC.y, lowest, 0.45f), trigC.z - 0.01f);
        Vector3 gripL = new Vector3(ac.x, Mathf.Lerp(ac.y, lowest, 0.8f), gripR.z + 0.15f);   // 15 cm ahead of the right hand: within reach of the left arm

        gun.position -= gripR;                      // the grip is the origin of the prefab
        // Right hand on the pistol grip: index finger up toward the trigger/barrel, back of the hand to the right.
        // Grips worked out on a model of the diver's arm for the most natural wrist. 'Handle' = the handle's own line,
        // which the hand may turn around.
        var gR = AddPoint(root.transform, "GripR", Vector3.zero);
        gR.localRotation = Quaternion.LookRotation(new Vector3(-0.433f, 0.901f, 0.009f), new Vector3(0f, 0.009f, -0.901f));
        AddPoint(gR, "Handle", Vector3.zero).rotation = root.transform.rotation * Quaternion.LookRotation(new Vector3(0f, 1f, 0.3f), Vector3.back);
        // Left hand under the barrel: index forward along it, palm up, fingers wrapping round the side.
        var gL = AddPoint(root.transform, "GripL", gripL - gripR);
        gL.localRotation = Quaternion.LookRotation(new Vector3(0.663f, -0.383f, 0.643f), new Vector3(0f, 0.643f, 0.383f));
        AddPoint(gL, "Handle", Vector3.zero).rotation = root.transform.rotation;
        AddPoint(root.transform, "Muzzle", arrowTip - gripR);
        // Points the body guard keeps out of the chest: the back end of the gun and the bottom of the handle.
        AddPoint(root.transform, "Rear", new Vector3(0f, 0f, bz0 - gripR.z));
        AddPoint(root.transform, "HandleBottom", new Vector3(0f, lowest - gripR.y, 0f));
        gun.name = "Model";

        // URP materials. The FBX textures are named after the materials (zipkin1_MAT_SpearGun_N_...).
        foreach (var r in gun.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                string mn = mats[i] != null ? mats[i].name : "Speargun";
                string stem = GunTex + "/zipkin1_" + mn;
                bool has = Tex(stem + "_AlbedoTransparency.png") != null;
                Color fb = mn.Contains("Arrow") ? new Color(0.62f, 0.64f, 0.67f) : new Color(0.12f, 0.12f, 0.13f);
                mats[i] = MakeMaterial("Speargun_" + mn, has ? stem + "_AlbedoTransparency.png" : null, has ? stem + "_MetallicSmoothness.png" : null,
                    has ? stem + "_Normal.png" : null, fb, mn.Contains("Arrow") ? 0.9f : 0.6f, 0.6f);
            }
            r.sharedMaterials = mats;
        }
        foreach (var c in root.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabDir + "/Speargun.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ---------- player ----------
    static void AddHolder(GameObject knife, GameObject spear, GameObject gun)
    {
        var pm = Object.FindFirstObjectByType<PlayerMovement>();
        if (pm == null) { Debug.LogError("WeaponSetup: no player (PlayerMovement) found in the open scene. Open your game scene and run this again."); return; }
        var holder = pm.GetComponent<WeaponHolder>();
        if (holder == null) holder = Undo.AddComponent<WeaponHolder>(pm.gameObject);
        Undo.RecordObject(holder, "Add weapons");

        holder.body = pm.GetComponentInChildren<DiverBody>(true);
        if (pm.GetComponent<FishBag>() == null) Undo.AddComponent<FishBag>(pm.gameObject);
        if (pm.GetComponent<WeaponAttacks>() == null) Undo.AddComponent<WeaponAttacks>(pm.gameObject);
        holder.cameraTransform = pm.playerCamera;
        if (holder.slots == null) holder.slots = new List<WeaponHolder.Slot>();
        while (holder.slots.Count < 4) holder.slots.Add(new WeaponHolder.Slot());

        // Poses (camera space: x right, y up, z forward). Land = on foot / on the boat, Swim = in the water.
        //  Hands    : nothing in them.
        //  Knife    : a dive knife held low and relaxed at the side, blade forward; in the water the hand trails along the body.
        //  Spear    : a hunting pole spear. On land it is carried upright like a walking staff, leaning forward;
        //             in the water it is held at the balance point, streamlined along the body with the tip leading.
        //  Speargun : both hands. On land it is carried low with the muzzle pointing down and forward (safe carry);
        //             in the water it is held out in front, ready.
        // Poses v3: higher and further forward so the weapon (and the hand on it) is in view, and within arm's reach.
        // Camera space: x right, y up, z forward (meters). Rotation x: + tip down / - tip up.
        if (holder.poseVersion < 3)
        {
            Pose(holder.slots[0], "Hands", null, V(0, 0, 0), V(0, 0, 0), V(0, 0, 0), V(0, 0, 0), 1f, 1f, 0.025f);
            Pose(holder.slots[1], "Knife", knife, V(0.20f, -0.19f, 0.32f), V(-4, -8, 0), V(0.20f, -0.15f, 0.34f), V(-2, -6, 0), 0.7f, 1.05f, 0.018f);
            Pose(holder.slots[2], "Spear", spear, V(0.22f, -0.20f, 0.32f), V(-50, 5, 0), V(0.20f, -0.15f, 0.36f), V(-4, -4, 0), 1.2f, 1f, 0.02f);
            Pose(holder.slots[3], "Speargun", gun, V(0.05f, -0.21f, 0.24f), V(14, -2, 0), V(0.04f, -0.13f, 0.22f), V(0, -1, 0), 0.6f, 1f, 0.025f);
            holder.poseVersion = 3;
        }
        else
        {
            // Already set up: only make sure the weapon prefabs are the rebuilt ones. Your own tuning is kept.
            if (holder.slots.Count > 1) holder.slots[1].prefab = knife;
            if (holder.slots.Count > 2) holder.slots[2].prefab = spear;
            if (holder.slots.Count > 3) holder.slots[3].prefab = gun;
        }
        holder.ApplyPoseV19();

        // The camera at the diver's eyes (not in front of the face).
        if (holder.body != null && holder.body.eyeVersion < 2)
        {
            Undo.RecordObject(holder.body, "Camera at the eyes");
            holder.body.eyeOffset = new Vector3(0f, 0.10f, 0.10f);
            holder.body.eyeVersion = 2;
            EditorUtility.SetDirty(holder.body);
        }

        EditorUtility.SetDirty(holder);
        EditorSceneManager.MarkSceneDirty(pm.gameObject.scene);
    }

    static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);

    static void Pose(WeaponHolder.Slot s, string name, GameObject prefab, Vector3 pos, Vector3 rot, Vector3 swimPos, Vector3 swimRot, float sway, float curl, float gap)
    {
        s.name = name; s.prefab = prefab;
        s.position = pos; s.rotation = rot; s.swimPosition = swimPos; s.swimRotation = swimRot;
        s.scale = 1f; s.sway = sway; s.gripCurl = curl; s.palmGap = gap;
    }
}
