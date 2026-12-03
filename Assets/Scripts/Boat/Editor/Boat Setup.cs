using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HardArtcore.ShoreLine;

/// <summary>
/// Spearfish/Boat menu: turns the boat object you made by hand into a managed boat (BoatManager) with an upgrade
/// ladder built from the Boats folder, previews the tiers, and puts the player on the deck.
/// Nothing in the old boat is deleted: it is only switched off, so you can compare and delete it yourself.
/// </summary>
public static class BoatSetup
{
    const string Dir = "Assets/Imported Assets/Boats/Boats LowPoly/Prefabs/";

    class Def { public string file, name; public float length; public int price, fish, slots; public float range, speed; }
    static readonly Def[] Defs =
    {
        new Def { file = "Wood_BoatV1", name = "Rowboat",      length = 4.5f, price = 0,     fish = 10,  slots = 2,  range = 150f,  speed = 0f },
        new Def { file = "Wood_BoatV2", name = "Wood Boat",    length = 5.5f, price = 500,   fish = 20,  slots = 3,  range = 250f,  speed = 0f },
        new Def { file = "Fisher_Boat", name = "Fishing Boat", length = 7.5f, price = 2000,  fish = 40,  slots = 5,  range = 400f,  speed = 3f },
        new Def { file = "Scout_Boat",  name = "Scout Boat",   length = 9.5f, price = 6000,  fish = 70,  slots = 8,  range = 700f,  speed = 5f },
        new Def { file = "Speed_Boat",  name = "Speed Boat",   length = 8.5f, price = 15000, fish = 100, slots = 10, range = 1200f, speed = 9f },
    };

    [MenuItem("Spearfish/Boat/Set Up Boat")]
    static void Setup()
    {
        var mgr = Object.FindAnyObjectByType<BoatManager>();
        if (mgr == null)
        {
            var old = Object.FindAnyObjectByType<BoatWaveMotion>();
            var water = old != null ? old.water : Object.FindAnyObjectByType<WaterSurface>();

            var root = new GameObject("Boat");
            Undo.RegisterCreatedObjectUndo(root, "Set Up Boat");
            if (old != null)
            {
                root.transform.position = old.transform.position;
                root.transform.rotation = Quaternion.Euler(0f, old.transform.eulerAngles.y, 0f);
            }
            else if (water != null) root.transform.position = new Vector3(0f, water.transform.position.y, 0f);

            var rock = root.AddComponent<BoatWaveMotion>();
            rock.water = water;
            if (old != null)
            {
                rock.heightOffset = old.heightOffset; rock.verticalFollow = old.verticalFollow; rock.movementSmoothness = old.movementSmoothness;
                rock.rockingStrength = old.rockingStrength; rock.maxTilt = old.maxTilt;
            }
            mgr = root.AddComponent<BoatManager>();
            mgr.rocking = rock;

            if (old != null)
            {
                if (old.GetComponentInChildren<PlayerMovement>(true) != null)
                    Debug.LogWarning("Boat Setup: your old boat object has the player inside it, so I left it switched on. Move the player out of it, then switch the old boat off.");
                else
                {
                    Undo.RecordObject(old.gameObject, "Hide old boat");
                    old.gameObject.SetActive(false);
                    Debug.Log("Boat Setup: switched off the old boat object '" + old.gameObject.name + "' (not deleted). Delete it once the new boat looks right.");
                }
            }
        }

        if (mgr.tiers.Count == 0)
        {
            foreach (var d in Defs)
            {
                var pf = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + d.file + ".prefab");
                if (pf == null) { Debug.LogWarning("Boat Setup: missing " + d.file); continue; }
                mgr.tiers.Add(new BoatManager.BoatTier
                {
                    name = d.name, prefab = pf, length = d.length, price = d.price,
                    fishCapacity = d.fish, equipmentSlots = d.slots, travelRange = d.range, boatSpeed = d.speed,
                });
            }
        }

        BuildMaterialSwaps(mgr);
        mgr.SetTier(mgr.startTier);
        EditorUtility.SetDirty(mgr);
        EditorSceneManager.MarkSceneDirty(mgr.gameObject.scene);
        Selection.activeGameObject = mgr.gameObject;
        Debug.Log("Boat Setup: boat ready (" + (mgr.Current != null ? mgr.Current.name : "no tier") + "). Press Page Up / Page Down in Play mode to look at the other boats. Save the scene (Ctrl+S).");
    }

    // The boat models use built-in-pipeline materials (pink in URP). Make a URP Lit copy of each and register the swap.
    static void BuildMaterialSwaps(BoatManager mgr)
    {
        if (!AssetDatabase.IsValidFolder("Assets/Materials")) AssetDatabase.CreateFolder("Assets", "Materials");
        if (!AssetDatabase.IsValidFolder("Assets/Materials/Boats")) AssetDatabase.CreateFolder("Assets/Materials", "Boats");
        var urp = Shader.Find("Universal Render Pipeline/Lit");
        int made = 0;
        foreach (var t in mgr.tiers)
        {
            if (t == null || t.prefab == null) continue;
            foreach (var r in t.prefab.GetComponentsInChildren<Renderer>(true))
                foreach (var src in r.sharedMaterials)
                {
                    if (src == null || src.shader == null || src.shader.name.Contains("Universal Render Pipeline")) continue;
                    if (mgr.materialSwaps.Exists(s => s.from == src && s.to != null)) continue;

                    string path = "Assets/Materials/Boats/" + src.name + "_URP.mat";
                    var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                    if (m == null) { m = new Material(urp); AssetDatabase.CreateAsset(m, path); }
                    Texture tex = src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                    m.SetTexture("_BaseMap", tex);
                    m.SetColor("_BaseColor", src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white);
                    m.SetFloat("_Smoothness", src.HasProperty("_Glossiness") ? src.GetFloat("_Glossiness") : 0.4f);
                    m.SetFloat("_Metallic", src.HasProperty("_Metallic") ? src.GetFloat("_Metallic") : 0f);
                    EditorUtility.SetDirty(m);

                    var existing = mgr.materialSwaps.Find(s => s.from == src);
                    if (existing != null) existing.to = m; else mgr.materialSwaps.Add(new BoatManager.MaterialSwap { from = src, to = m });
                    made++;
                }
        }
        AssetDatabase.SaveAssets();
        if (made > 0) Debug.Log("Boat Setup: made " + made + " URP material(s) in Assets/Materials/Boats so the boats are not pink.");
    }

    [MenuItem("Spearfish/Boat/Preview Next Boat")]
    static void Next() { var m = Object.FindAnyObjectByType<BoatManager>(); if (m != null) { m.SetTier(Mathf.Min(m.tiers.Count - 1, Mathf.Max(0, m.CurrentIndex) + 1)); Report(m); } }

    [MenuItem("Spearfish/Boat/Preview Previous Boat")]
    static void Prev() { var m = Object.FindAnyObjectByType<BoatManager>(); if (m != null) { m.SetTier(Mathf.Max(0, m.CurrentIndex - 1)); Report(m); } }

    [MenuItem("Spearfish/Boat/Refit All Sizes (after changing Length)")]
    static void Refit() { var m = Object.FindAnyObjectByType<BoatManager>(); if (m != null) { m.SetTier(Mathf.Max(0, m.CurrentIndex)); EditorUtility.SetDirty(m); Report(m); } }

    static void Report(BoatManager m)
    {
        EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
        var t = m.Current; if (t == null) return;
        Debug.Log("Boat: " + t.name + "  size " + t.measuredSize.x.ToString("F1") + " long x " + t.measuredSize.z.ToString("F1") + " wide x " + t.measuredSize.y.ToString("F1") + " high (m)");
    }

    [MenuItem("Spearfish/Boat/Put Player On Boat Deck")]
    static void PlacePlayer()
    {
        var m = Object.FindAnyObjectByType<BoatManager>();
        var pm = Object.FindAnyObjectByType<PlayerMovement>();
        if (m == null || pm == null) { Debug.LogError("Boat: need both a boat and a player in the scene."); return; }
        Undo.RecordObject(pm.transform, "Put player on boat");
        if (!m.PlacePlayerOnDeck()) { Debug.LogWarning("Boat: could not find a free spot on the deck (does the model have a collider?)."); return; }
        EditorSceneManager.MarkSceneDirty(pm.gameObject.scene);
        Debug.Log("Boat: player placed on the deck, on open floor nearest the middle."); 
    }

    [MenuItem("Spearfish/Boat/Make Boat Follow Waves More (0.4)")]
    static void FollowWavesMore()
    {
        var m = Object.FindFirstObjectByType<BoatWaveMotion>();
        if (m == null) { Debug.LogWarning("No BoatWaveMotion found in the open scene."); return; }
        Undo.RecordObject(m, "Boat wave follow");
        string old = "Vertical Follow " + m.verticalFollow + ", Movement Smoothness " + m.movementSmoothness + ", Rocking Strength " + m.rockingStrength;
        m.verticalFollow = 0.8f;
        m.movementSmoothness = 7f;
        m.rockingStrength = 0.45f;
        EditorUtility.SetDirty(m);
        EditorSceneManager.MarkSceneDirty(m.gameObject.scene);
        Debug.Log("Boat wave settings changed to Vertical Follow 0.8, Movement Smoothness 7, Rocking Strength 0.45. (Before: " + old + ".) Save the scene with Ctrl+S.", m);
    }
}
