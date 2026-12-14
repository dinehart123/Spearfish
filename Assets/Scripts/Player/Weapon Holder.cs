using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The weapon the player is holding. Keys 1-4 (or the mouse wheel) switch between Hands, Knife, Spear and Speargun.
/// The weapon is held in front of the camera, and the diver's arm(s) reach for its grip(s).
/// Each slot has its own position / rotation / scale (relative to the camera) so you can tune how every weapon sits.
/// </summary>
public class WeaponHolder : MonoBehaviour
{
    [Serializable]
    public class Slot
    {
        public string name = "Hands";
        [Tooltip("Leave empty for bare hands.")]
        public GameObject prefab;
        [Tooltip("Turn off to lock this weapon until it is bought / unlocked.")]
        public bool unlocked = true;
        [Header("On land / on the boat")]
        [Tooltip("Where the grip sits, relative to the camera: x right, y up, z forward (meters).")]
        public Vector3 position = new Vector3(0.22f, -0.22f, 0.4f);
        [Tooltip("Turn of the weapon in degrees (x = tip down(+)/up(-), y = tip left(-)/right(+), z = roll).")]
        public Vector3 rotation;
        [Header("Swimming")]
        public Vector3 swimPosition = new Vector3(0.22f, -0.22f, 0.4f);
        public Vector3 swimRotation;
        [Tooltip("Extra offset while swimming, used only when 'Raise In Water' is ticked (x right, y up, z forward).")]
        public Vector3 swimRaise;
        [Header("Feel")]
        public float scale = 1f;
        [Tooltip("Turns the weapon's model around its own length (degrees) without moving the grip, e.g. to make a blade's edge face the other way. Works live while playing.")]
        public float modelRoll;
        [Tooltip("Place the weapon into the hand after the arm has moved, so it always sits in the grip and turns with the wrist (the animation steers the hand). Good for small one-handed weapons like the knife.")]
        public bool fitToHand;
        [Tooltip("With Fit To Hand: the wrist on land / in the water as (forearm roll, wrist bend, wrist tilt) in degrees. Roll turns the blade over.")]
        public Vector3 wristLand, wristSwim;
        [Tooltip("How much the weapon sways with walking and swimming (0 = rigid).")]
        public float sway = 1f;
        [Tooltip("How far the fingers close around this weapon's grip (1 = full grip).")]
        [Range(0f, 1.3f)] public float gripCurl = 1f;
        [Tooltip("Distance from the handle's centre to the middle of the palm (meters). Bigger for thick handles.")]
        public float palmGap = 0.025f;
        [Tooltip("Two-handed weapons: keep the second hand on it while swimming. Off = aim one-handed underwater, the other arm swims (as spearfishers do).")]
        public bool twoHandedInWater = true;
    }

    public Transform cameraTransform;
    public DiverBody body;
    public List<Slot> slots = new List<Slot>();
    [Tooltip("Which slot you start with (0 = hands).")]
    public int startSlot = 0;
    [Tooltip("On land: when you look further down than this (degrees), the weapon stops following your view, so it stays in front of you instead of going into your chest.")]
    [Range(0f, 90f)] public float maxLookDownOnLand = 35f;
    [Tooltip("Seconds the weapon takes to come up when you switch to it.")]
    public float raiseTime = 0.4f;
    [Tooltip("Use each slot's 'Swim Raise' offset, which brings a weapon higher into view while swimming (the knife). Untick to go back to the plain swim poses.")]
    public bool raiseInWater = true;
    [HideInInspector] public int poseVersion;
    public bool numberKeys = true;
    public bool mouseWheel = true;

    public int Current { get; private set; } = -1;
    public GameObject CurrentModel { get; private set; }
    /// <summary>The 'Muzzle' / tip point of the held weapon if the prefab has one (used later for shooting).</summary>
    public Transform CurrentMuzzle { get; private set; }
    public event Action<int, Slot> Equipped;

    Transform mount;
    float equipTime = -10f;
    Transform modelChild; Quaternion modelChildBase;
    Transform currentGripL;

    void Awake()
    {
        var pm = GetComponent<PlayerMovement>();
        if (cameraTransform == null && pm != null) cameraTransform = pm.playerCamera;
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (body == null) body = GetComponentInChildren<DiverBody>(true);
        if (GetComponent<WeaponAttacks>() == null) gameObject.AddComponent<WeaponAttacks>();   // left click light / right click heavy attack
        var existing = cameraTransform != null ? cameraTransform.Find("WeaponMount") : null;
        if (existing != null) mount = existing;
        else if (cameraTransform != null)
        {
            mount = new GameObject("WeaponMount").transform;
            mount.SetParent(cameraTransform, false);
        }
    }

    void Start()
    {
        Equip(Mathf.Clamp(startSlot, 0, Mathf.Max(0, slots.Count - 1)));
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && numberKeys)
        {
            if (kb.digit1Key.wasPressedThisFrame) Equip(0);
            if (kb.digit2Key.wasPressedThisFrame) Equip(1);
            if (kb.digit3Key.wasPressedThisFrame) Equip(2);
            if (kb.digit4Key.wasPressedThisFrame) Equip(3);
        }
        if (mouseWheel && Mouse.current != null)
        {
            float w = Mouse.current.scroll.ReadValue().y;
            if (w > 0.5f) Cycle(1);
            else if (w < -0.5f) Cycle(-1);
        }

        // Hold pose: blends between the land pose and the swim pose, with a little weapon-specific motion on top.
        if (CurrentModel != null && Current >= 0 && Current < slots.Count)
        {
            var s = slots[Current];
            float swim = body != null ? body.SwimAmount : 0f;
            float walk = body != null ? body.WalkAmount : 0f;
            float speed = body != null ? body.SpeedAmount : 0f;
            float wp = body != null ? body.WalkPhase : 0f;
            float kp = body != null ? body.KickPhase : 0f;
            float k = Mathf.Max(0f, s.sway);

            Vector3 pos = Vector3.Lerp(s.position, s.swimPosition, swim);
            if (raiseInWater) pos += s.swimRaise * swim;
            Quaternion rot = Quaternion.Slerp(Quaternion.Euler(s.rotation), Quaternion.Euler(s.swimRotation), swim);

            // Walking: the weapon rises and falls with each step and rocks a little side to side.
            float land = (1f - swim) * walk * k;
            pos += new Vector3(Mathf.Sin(wp) * 0.012f, Mathf.Abs(Mathf.Sin(wp)) * 0.02f - 0.01f, 0f) * land;
            rot *= Quaternion.Euler(Mathf.Sin(wp * 2f) * 1.5f * land, 0f, Mathf.Sin(wp) * 2.5f * land);
            // Swimming: it drifts with each kick, a gentle roll and nod.
            float sw = swim * (0.25f + 0.75f * speed) * k;
            pos += new Vector3(0f, Mathf.Sin(kp * 0.5f) * 0.01f, 0f) * sw;
            rot *= Quaternion.Euler(Mathf.Sin(kp * 0.5f) * 2f * sw, Mathf.Sin(kp * 0.25f) * 1.5f * sw, Mathf.Sin(kp * 0.5f + 1f) * 3f * sw);
            // Breathing.
            pos.y += Mathf.Sin(Time.time * 1.4f) * 0.0035f * k;

            // Coming up when switched to.
            float e = raiseTime <= 0.001f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - equipTime) / raiseTime));
            pos += new Vector3(0.03f, -0.3f, -0.08f) * (1f - e);
            rot = Quaternion.Euler(35f * (1f - e), 0f, 0f) * rot;

            if (body != null)
            {
                body.gripCurl = s.gripCurl; body.palmGap = s.palmGap;
                body.fitWeaponToHand = s.fitToHand;
                body.wristLand = s.wristLand; body.wristSwim = s.wristSwim;
                body.leftHandTarget = (!s.twoHandedInWater && swim > 0.5f) ? null : currentGripL;
            }
            // On land, looking far down: hold the weapon at a set angle in front of the chest.
            if (mount != null && cameraTransform != null)
            {
                float pitch = cameraTransform.localEulerAngles.x; if (pitch > 180f) pitch -= 360f;   // + = looking down
                float over = Mathf.Max(0f, pitch - maxLookDownOnLand) * (1f - swim);
                mount.localRotation = Quaternion.Euler(-over, 0f, 0f);
            }
            if (modelChild != null) modelChild.localRotation = modelChildBase * Quaternion.Euler(0f, 0f, s.modelRoll);
            var t = CurrentModel.transform;
            t.localPosition = pos;
            t.localRotation = rot;
            t.localScale = Vector3.one * Mathf.Max(0.01f, s.scale);
        }
    }

    /// <summary>Pose update v4: swim poses pulled in within arm's reach, knife on land tipped up. Keeps everything else.</summary>
    public void ApplyPoseV4()
    {
        if (poseVersion >= 4 || slots == null || slots.Count < 4) return;
        if (slots[1] != null) { slots[1].rotation = new Vector3(-28f, -8f, 0f); slots[1].swimPosition = new Vector3(0.19f, -0.12f, 0.25f); slots[1].swimRotation = new Vector3(-8f, -6f, 0f); }
        if (slots[2] != null) { slots[2].swimPosition = new Vector3(0.19f, -0.12f, 0.27f); }
        if (slots[3] != null) { slots[3].swimPosition = new Vector3(0.03f, -0.12f, 0.16f); }
        poseVersion = 4;
    }

    /// <summary>Pose update v5: knife on land a little lower and further out, tipped up (natural wrist, still in view).</summary>
    public void ApplyPoseV5()
    {
        if (poseVersion < 4) ApplyPoseV4();
        if (poseVersion >= 5 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) { slots[1].position = new Vector3(0.23f, -0.26f, 0.48f); slots[1].rotation = new Vector3(-34f, -8f, 0f); }
        poseVersion = 5;
    }

    /// <summary>Pose update v6 (worked out on a model of the diver's arm): spear and speargun with natural wrists,
    /// speargun one-handed underwater, all swim poses for the head-up swimming body.</summary>
    public void ApplyPoseV6()
    {
        if (poseVersion < 5) ApplyPoseV5();
        if (poseVersion >= 6 || slots == null || slots.Count < 4) return;
        if (slots[1] != null) { slots[1].swimPosition = new Vector3(0.16f, -0.15f, 0.21f); slots[1].swimRotation = new Vector3(-60f, -6f, 0f); }
        if (slots[2] != null) { slots[2].swimPosition = new Vector3(0.25f, -0.16f, 0.31f); slots[2].swimRotation = new Vector3(-4f, -4f, 0f); }
        if (slots[3] != null)
        {
            slots[3].position = new Vector3(0.05f, -0.28f, 0.23f); slots[3].rotation = new Vector3(0f, -2f, 0f);
            slots[3].swimPosition = new Vector3(0.14f, -0.11f, 0.24f); slots[3].swimRotation = new Vector3(8f, -3f, 0f);
            slots[3].twoHandedInWater = false;
        }
        poseVersion = 6;
    }

    /// <summary>v7: the knife rides a little higher and further out while swimming (only with 'Raise In Water').</summary>
    public void ApplyPoseV7()
    {
        if (poseVersion < 6) ApplyPoseV6();
        if (poseVersion >= 7 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) slots[1].swimRaise = new Vector3(-0.03f, 0.045f, 0.03f);
        poseVersion = 7;
    }

    /// <summary>v8: knife in a reverse (combat) grip, blade down — poses worked out on a model of the diver's arm.</summary>
    public void ApplyPoseV8()
    {
        if (poseVersion < 7) ApplyPoseV7();
        if (poseVersion >= 8 || slots == null || slots.Count < 2) return;
        if (slots[1] != null)
        {
            slots[1].position = new Vector3(0.18f, -0.16f, 0.30f); slots[1].rotation = new Vector3(60f, -25f, 0f);
            slots[1].swimPosition = new Vector3(0.15f, -0.12f, 0.27f); slots[1].swimRotation = new Vector3(100f, -25f, 0f);
            slots[1].swimRaise = Vector3.zero;
        }
        poseVersion = 8;
    }

    /// <summary>v9: reverse-grip knife held with the blade across the chest (horizontal), not straight down.</summary>
    public void ApplyPoseV9()
    {
        if (poseVersion < 8) ApplyPoseV8();
        if (poseVersion >= 9 || slots == null || slots.Count < 2) return;
        if (slots[1] != null)
        {
            slots[1].position = new Vector3(0.05f, -0.11f, 0.27f); slots[1].rotation = new Vector3(20f, -75f, 0f);
            slots[1].swimPosition = new Vector3(0.03f, -0.11f, 0.25f); slots[1].swimRotation = new Vector3(25f, -85f, 0f);
        }
        poseVersion = 9;
    }

    /// <summary>v10: reverse-grip knife with the blade pointing out, away from the body.</summary>
    public void ApplyPoseV10()
    {
        if (poseVersion < 9) ApplyPoseV9();
        if (poseVersion >= 10 || slots == null || slots.Count < 2) return;
        if (slots[1] != null)
        {
            slots[1].position = new Vector3(0.20f, -0.13f, 0.27f); slots[1].rotation = new Vector3(20f, 75f, 0f);
            slots[1].swimPosition = new Vector3(0.12f, -0.10f, 0.25f); slots[1].swimRotation = new Vector3(20f, 75f, 0f);
        }
        poseVersion = 10;
    }

    /// <summary>v11: the knife's blade turned 90 degrees around its length so the edge faces out.</summary>
    public void ApplyPoseV11()
    {
        if (poseVersion < 10) ApplyPoseV10();
        if (poseVersion >= 11 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) slots[1].modelRoll = 90f;
        poseVersion = 11;
    }

    /// <summary>v12: the knife is placed into the hand after the arm moves (always snug, turns with the wrist).</summary>
    public void ApplyPoseV12()
    {
        if (poseVersion < 11) ApplyPoseV11();
        if (poseVersion >= 12 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) slots[1].fitToHand = true;
        poseVersion = 12;
    }

    /// <summary>v13: knife handle flat in the palm (snug fingers), edge turned to face away from you.</summary>
    public void ApplyPoseV13()
    {
        if (poseVersion < 12) ApplyPoseV12();
        if (poseVersion >= 13 || slots == null || slots.Count < 2) return;
        var k = slots[1];
        if (k != null)
        {
            k.position = new Vector3(0.20f, -0.13f, 0.27f); k.rotation = new Vector3(40f, 60f, 0f);
            k.swimPosition = new Vector3(0.18f, -0.11f, 0.24f); k.swimRotation = new Vector3(20f, 90f, 0f);
            k.gripCurl = 1.1f; k.palmGap = 0.024f;
            k.modelRoll = -90f;
        }
        poseVersion = 13;
    }

    /// <summary>v14: knife hand stays in line with the forearm; the forearm roll keeps the blade pointing away from the body.</summary>
    public void ApplyPoseV14()
    {
        if (poseVersion < 13) ApplyPoseV13();
        if (poseVersion >= 14 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) { slots[1].wristLand = new Vector3(60f, 0f, 0f); slots[1].wristSwim = new Vector3(20f, 0f, -30f); }
        poseVersion = 14;
    }

    /// <summary>v15: knife edge turned another 90 degrees so it faces forward (toward what you stab).</summary>
    public void ApplyPoseV15()
    {
        if (poseVersion < 14) ApplyPoseV14();
        if (poseVersion >= 15 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) slots[1].modelRoll = 0f;
        poseVersion = 15;
    }

    /// <summary>v16: knife edge turned 180 degrees (it was facing back).</summary>
    public void ApplyPoseV16()
    {
        if (poseVersion < 15) ApplyPoseV15();
        if (poseVersion >= 16 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) slots[1].modelRoll = 180f;
        poseVersion = 16;
    }

    /// <summary>v17: the knife rests nearer the middle while swimming, so you can see the hand holding it.</summary>
    public void ApplyPoseV17()
    {
        if (poseVersion < 16) ApplyPoseV16();
        if (poseVersion >= 17 || slots == null || slots.Count < 2) return;
        if (slots[1] != null) { slots[1].swimPosition = new Vector3(0.06f, -0.06f, 0.26f); slots[1].wristSwim = new Vector3(60f, 0f, -15f); }
        poseVersion = 17;
    }

    /// <summary>v18: spear 25% bigger; knife hand a little further toward the edge of your view while swimming.</summary>
    public void ApplyPoseV18()
    {
        if (poseVersion < 17) ApplyPoseV17();
        if (poseVersion >= 18 || slots == null || slots.Count < 3) return;
        if (slots[1] != null) { slots[1].swimPosition = new Vector3(0.08f, -0.07f, 0.255f); slots[1].wristSwim = new Vector3(50f, 0f, -15f); }
        if (slots[2] != null) { slots[2].scale = 1.25f; slots[2].palmGap = 0.024f; }
        poseVersion = 18;
    }

    /// <summary>v19: spear a little bigger again (1.4x).</summary>
    public void ApplyPoseV19()
    {
        if (poseVersion < 18) ApplyPoseV18();
        if (poseVersion >= 19 || slots == null || slots.Count < 3) return;
        if (slots[2] != null) { slots[2].scale = 1.4f; slots[2].palmGap = 0.026f; }
        poseVersion = 19;
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // Existing setups get the pose updates once; the scene is marked changed so Ctrl+S keeps them.
        if (poseVersion >= 3 && poseVersion < 19)
        {
            ApplyPoseV19();
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || Application.isPlaying) return;
                UnityEditor.EditorUtility.SetDirty(this);
                if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            };
        }
    }
#endif

    public void Cycle(int dir)
    {
        if (slots.Count == 0) return;
        int i = Current;
        for (int n = 0; n < slots.Count; n++)
        {
            i = (i + dir + slots.Count) % slots.Count;
            if (slots[i].unlocked) { Equip(i); return; }
        }
    }

    public void Unlock(int index)
    {
        if (index >= 0 && index < slots.Count) slots[index].unlocked = true;
    }

    public bool Equip(int index)
    {
        if (mount == null || index < 0 || index >= slots.Count) return false;
        var s = slots[index];
        if (!s.unlocked) return false;

        if (CurrentModel != null)
        {
            CurrentModel.SetActive(false);   // Destroy() happens at the end of the frame
            Destroy(CurrentModel);
            CurrentModel = null;
        }
        CurrentMuzzle = null;
        currentGripL = null;
        modelChild = null;

        Transform gripR = null, gripL = null;
        if (s.prefab != null)
        {
            CurrentModel = Instantiate(s.prefab, mount);
            CurrentModel.name = s.name;
            foreach (var c in CurrentModel.GetComponentsInChildren<Collider>(true)) Destroy(c);   // a held weapon must not push the player around
            gripR = Find(CurrentModel.transform, "GripR");
            gripL = Find(CurrentModel.transform, "GripL");
            currentGripL = gripL;
            CurrentMuzzle = Find(CurrentModel.transform, "Muzzle");
            modelChild = CurrentModel.transform.Find("Model");
            if (modelChild != null) modelChildBase = modelChild.localRotation;
        }

        equipTime = Time.time;
        if (body != null)
        {
            body.rightHandTarget = gripR; body.leftHandTarget = gripL;
            body.gripCurl = s.gripCurl; body.palmGap = s.palmGap;
            body.fitWeaponToHand = s.fitToHand;
        }
        Current = index;
        Equipped?.Invoke(index, s);
        return true;
    }

    static Transform Find(Transform root, string n)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }
}
