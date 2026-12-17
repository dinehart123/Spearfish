using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Big creatures (the ones marked Tow in the FishBag's species list: manta, sunfish, tuna, swordfish, sharks) are not taken on the belt.
/// When you kill one it stays in the water. Swim next to it and press [T] to tie it on and tow it behind you (FishStringer's rope).
/// While you tow, sprinting is switched off (you have to swim it back). Back on the boat, press [T] again to haul it aboard and
/// into the cooler (the boat needs a cooler with room; without one, sell it at the wheel).
/// Added to the player automatically by the FishBag.
/// </summary>
public class TowControl : MonoBehaviour
{
    [Tooltip("How close (m) you must be to a dead big fish to tow it")] public float grabRange = 7f;

    FishBag bag;
    PlayerMovement movement;
    BoatCooler cooler;
    BoatManager boat;

    void Awake()
    {
        bag = GetComponent<FishBag>();
        movement = GetComponent<PlayerMovement>();
        cooler = GetComponent<BoatCooler>();
    }

    void Update()
    {
        if (bag == null) return;
        bool towing = bag.IsTowing;
        if (movement != null) movement.sprintBlocked = towing;

        var kb = Keyboard.current;
        if (kb == null || !kb.tKey.wasPressedThisFrame) return;
        if (Marketplace.IsOpen || GameMenu.IsOpen) return;
        if (towing) HaulAboard(); else StartTow();
    }

    Fish prompted;
    float promptTimer;
    bool aboardPrompt;

    void OnGUI()
    {
        if (bag == null || Event.current.type != EventType.Repaint) return;
        if (Marketplace.IsOpen || GameMenu.IsOpen) return;
        promptTimer -= Time.unscaledDeltaTime;
        if (promptTimer <= 0f)
        {
            promptTimer = 0.2f;
            prompted = bag.IsTowing ? null : FindBig();
            if (boat == null) boat = FindAnyObjectByType<BoatManager>();
            aboardPrompt = bag.IsTowing && boat != null && boat.PlayerAboard;
        }
        if (aboardPrompt && bag.Towed != null) CatchHud.Box("[T] Haul the " + bag.Towed.species + " aboard", new Vector2(0.5f, 0.58f), 0.024f, TextAnchor.MiddleCenter, Color.white);
        else if (!bag.IsTowing && prompted != null && prompted.IsDead)
            CatchHud.Box("[T] Tow the " + (string.IsNullOrEmpty(prompted.speciesName) ? "fish" : prompted.speciesName), new Vector2(0.5f, 0.58f), 0.024f, TextAnchor.MiddleCenter, Color.white);
    }

    void StartTow()
    {
        var best = FindBig();
        if (best == null) { bag.Say("No big fish close enough to tow."); return; }
        bag.Add(best, true);
    }

    Fish FindBig()
    {
        Fish best = null; float bd = grabRange * grabRange;
        foreach (var f in FindObjectsByType<Fish>(FindObjectsSortMode.None))
        {
            if (f == null || !f.IsDead || f.IsGrabbed) continue;
            string sp = string.IsNullOrEmpty(f.speciesName) ? f.name : f.speciesName;
            if (!bag.Lookup(sp).tow) continue;
            if (InBag(f)) continue;
            Vector3 p = f.transform.position;
            var col = f.GetComponentInChildren<Collider>();
            if (col != null && col.enabled) p = col.ClosestPoint(transform.position);
            float d = (p - transform.position).sqrMagnitude;
            if (d < bd) { bd = d; best = f; }
        }
        return best;
    }

    bool InBag(Fish f)
    {
        var list = bag.Caught;
        for (int i = 0; i < list.Count; i++) if (list[i] == f) return true;
        return false;
    }

    void HaulAboard()
    {
        var c = bag.Towed;
        if (c == null) return;
        if (boat == null) boat = FindAnyObjectByType<BoatManager>();
        if (boat == null || !boat.PlayerAboard) { bag.Say("Swim it back to the boat, then press [T] to haul it aboard."); return; }
        if (cooler == null) { bag.Say("Sell the " + c.species + " at the wheel instead ([E])."); return; }
        cooler.StoreBig(c);   // says what happened (or that the storage is full / the boat has none)
    }
}
