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
        [Header("Feel")]
        public float scale = 1f;
        [Tooltip("How much the weapon sways with walking and swimming (0 = rigid).")]
        public float sway = 1f;
        [Tooltip("How far the fingers close around this weapon's grip (1 = full grip).")]
        [Range(0f, 1.3f)] public float gripCurl = 1f;
        [Tooltip("Distance from the handle's centre to the middle of the palm (meters). Bigger for thick handles.")]
        public float palmGap = 0.025f;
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

    void Awake()
    {
        var pm = GetComponent<PlayerMovement>();
        if (cameraTransform == null && pm != null) cameraTransform = pm.playerCamera;
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        if (body == null) body = GetComponentInChildren<DiverBody>(true);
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

            if (body != null) { body.gripCurl = s.gripCurl; body.palmGap = s.palmGap; }
            // On land, looking far down: hold the weapon at a set angle in front of the chest.
            if (mount != null && cameraTransform != null)
            {
                float pitch = cameraTransform.localEulerAngles.x; if (pitch > 180f) pitch -= 360f;   // + = looking down
                float over = Mathf.Max(0f, pitch - maxLookDownOnLand) * (1f - swim);
                mount.localRotation = Quaternion.Euler(-over, 0f, 0f);
            }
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

#if UNITY_EDITOR
    void OnValidate()
    {
        // Existing setups (made with Add Weapons v3) get the v4 pose update once; save the scene to keep it.
        if (poseVersion == 3) ApplyPoseV4();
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

        Transform gripR = null, gripL = null;
        if (s.prefab != null)
        {
            CurrentModel = Instantiate(s.prefab, mount);
            CurrentModel.name = s.name;
            foreach (var c in CurrentModel.GetComponentsInChildren<Collider>(true)) Destroy(c);   // a held weapon must not push the player around
            gripR = Find(CurrentModel.transform, "GripR");
            gripL = Find(CurrentModel.transform, "GripL");
            CurrentMuzzle = Find(CurrentModel.transform, "Muzzle");
        }

        equipTime = Time.time;
        if (body != null)
        {
            body.rightHandTarget = gripR; body.leftHandTarget = gripL;
            body.gripCurl = s.gripCurl; body.palmGap = s.palmGap;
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
