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
        [Tooltip("Where the grip sits, relative to the camera: x right, y up, z forward (meters).")]
        public Vector3 position = new Vector3(0.22f, -0.22f, 0.4f);
        [Tooltip("Turn of the weapon in degrees (x = tip up/down, y = tip left/right, z = roll).")]
        public Vector3 rotation;
        public float scale = 1f;
    }

    public Transform cameraTransform;
    public DiverBody body;
    public List<Slot> slots = new List<Slot>();
    [Tooltip("Which slot you start with (0 = hands).")]
    public int startSlot = 0;
    public bool numberKeys = true;
    public bool mouseWheel = true;

    public int Current { get; private set; } = -1;
    public GameObject CurrentModel { get; private set; }
    /// <summary>The 'Muzzle' / tip point of the held weapon if the prefab has one (used later for shooting).</summary>
    public Transform CurrentMuzzle { get; private set; }
    public event Action<int, Slot> Equipped;

    Transform mount;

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

        // Keep the model where the slot says (so edits in the Inspector show up right away while playing).
        if (CurrentModel != null && Current >= 0 && Current < slots.Count)
        {
            var s = slots[Current];
            var t = CurrentModel.transform;
            t.localPosition = s.position;
            t.localRotation = Quaternion.Euler(s.rotation);
            t.localScale = Vector3.one * Mathf.Max(0.01f, s.scale);
        }
    }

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
            var t = CurrentModel.transform;
            t.localPosition = s.position;
            t.localRotation = Quaternion.Euler(s.rotation);
            t.localScale = Vector3.one * Mathf.Max(0.01f, s.scale);
        }

        if (body != null) { body.rightHandTarget = gripR; body.leftHandTarget = gripL; }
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
