using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// The boat ping, bought at the marketplace. Press the key (P) while swimming and the boat drives, not too fast, to the spot where
/// you pinged and stops a little short of it. It only works on the Scout, Speed and Fishing boats (the ones with an engine and a wheel).
/// The player is never carried: the ping needs you to be away from the boat, and it stops before it reaches you.
/// Added to the player automatically by the FishBag.
/// </summary>
public class BoatPing : MonoBehaviour
{
    [Header("Shop")]
    public int price = 1500;
    [Tooltip("Turn on to have the ping without buying it (testing)")]
    public bool startOwned = false;
    public Key pingKey = Key.P;

    [Header("Boats it works on (names of the boat model prefabs)")]
    public List<string> boatPrefabs = new List<string> { "Scout_Boat", "Speed_Boat", "Fisher_Boat" };

    [Header("Driving")]
    [Tooltip("Slowest and fastest the boat will go (m/s). It uses the tier's Boat Speed, held between these.")]
    public Vector2 speedRange = new Vector2(2f, 6f);
    [Tooltip("Degrees per second the boat turns")] public float turnRate = 25f;
    [Tooltip("The boat stops this far (m) from where you pinged")] public float arriveDistance = 9f;
    [Tooltip("You must be at least this far (m) from the boat to ping. The boat also stops this far from you.")]
    public float minPlayerDistance = 14f;
    [Header("Gas")]
    [Tooltip("Gas the boat burns per meter driven")] public float gasPerMeter = 0.04f;
    [Tooltip("You need at least this much gas to ping")] public float minGas = 5f;
    [Tooltip("Gives up after this many seconds")] public float maxDriveTime = 240f;

    public bool Owned { get; private set; }
    public bool Driving { get; private set; }
    public event System.Action Changed;

    BoatManager boat;
    BoatWaveMotion rocking;
    FishBag bag;
    BoatFuel fuel;
    PlayerMovement movement;
    PlayerStats stats;
    Vector3 target;
    float driveTime;
    LineRenderer ring;
    float ringTime = -10f;

    void Awake()
    {
        bag = GetComponent<FishBag>();
        fuel = GetComponent<BoatFuel>();
        movement = GetComponent<PlayerMovement>();
        Owned = startOwned;
    }

    BoatManager Boat { get { if (boat == null) boat = FindAnyObjectByType<BoatManager>(); return boat; } }

    /// <summary>True if the boat you have right now can use the ping.</summary>
    public bool Supported
    {
        get
        {
            var b = Boat;
            if (b == null || b.Current == null || b.Current.prefab == null) return false;
            return boatPrefabs.Contains(b.Current.prefab.name);
        }
    }

    public bool Buy(PlayerWallet wallet)
    {
        if (Owned) return false;
        if (wallet == null || !wallet.Spend(price)) { if (bag != null) bag.Say("Not enough money for the ping ($" + price + ")."); return false; }
        Owned = true;
        if (bag != null) bag.Say("Bought the ping. Press [" + pingKey + "] while swimming to call your boat (Scout, Speed and Fishing boats).");
        Changed?.Invoke();
        return true;
    }

    void Update()
    {
        var kb = Keyboard.current;
        if (kb != null && Owned && !GameMenu.IsOpen && !Marketplace.IsOpen && kb[pingKey].wasPressedThisFrame) Ping();
        if (Driving) Drive();
        UpdateRing();
    }

    void Ping()
    {
        var b = Boat;
        if (b == null) return;
        if (!Supported) { Say("Your boat can't answer the ping. It needs a Scout, Speed or Fishing boat."); return; }
        if (fuel == null) fuel = GetComponent<BoatFuel>();
        if (fuel != null && fuel.Gas < minGas) { Say("The boat has no gas. Buy some at the marketplace."); return; }
        float away = FlatDistance(transform.position, b.transform.position);
        if (away < minPlayerDistance) { Say("You are right next to the boat."); return; }

        target = transform.position;
        rocking = b.GetComponent<BoatWaveMotion>();
        Driving = true;
        driveTime = 0f;
        ringTime = Time.time;
        Say("Ping sent. The boat is on its way.");
    }

    void Drive()
    {
        var b = Boat;
        driveTime += Time.deltaTime;
        if (b == null || !Supported || driveTime > maxDriveTime) { Driving = false; return; }
        if (rocking == null) rocking = b.GetComponent<BoatWaveMotion>();

        Transform t = b.transform;
        float toTarget = FlatDistance(t.position, target);
        float toPlayer = FlatDistance(t.position, transform.position);
        if (toTarget <= arriveDistance || toPlayer <= minPlayerDistance * 0.7f)
        {
            Driving = false;
            Say("The boat has arrived.");
            return;
        }

        // Turn the bow (the boat's -X side) toward the target, then drive the way it points.
        Vector3 dir = target - t.position; dir.y = 0f; dir.Normalize();
        float want = Heading(dir);
        Vector3 bow = -t.right; bow.y = 0f;
        float have = bow.sqrMagnitude > 0.0001f ? Heading(bow.normalized) : want;
        float delta = Mathf.DeltaAngle(have, want);
        if (rocking != null) rocking.extraYaw += Mathf.Clamp(delta, -turnRate * Time.deltaTime, turnRate * Time.deltaTime);

        float speed = b.Current != null && b.Current.boatSpeed > 0f ? b.Current.boatSpeed : speedRange.x;
        speed = Mathf.Clamp(speed, speedRange.x, speedRange.y);
        float straight = Mathf.Clamp01(1f - Mathf.Abs(delta) / 90f);   // slows right down in a sharp turn
        speed *= Mathf.Lerp(0.25f, 1f, straight);
        if (toTarget < arriveDistance * 3f) speed *= Mathf.Clamp(toTarget / (arriveDistance * 3f), 0.3f, 1f);   // eases in
        if (bow.sqrMagnitude > 0.0001f)
        {
            bow.Normalize();
            if (fuel != null && !fuel.Use(speed * Time.deltaTime * gasPerMeter)) { Driving = false; Say("The boat ran out of gas."); return; }
            t.position += bow * speed * Time.deltaTime;
        }
    }

    // The angle (degrees about the vertical axis) that points the bow along this flat direction.
    static float Heading(Vector3 flat) => Mathf.Atan2(flat.z, -flat.x) * Mathf.Rad2Deg;
    static float FlatDistance(Vector3 a, Vector3 b) { a.y = 0f; b.y = 0f; return Vector3.Distance(a, b); }
    void Say(string text) { if (bag != null) bag.Say(text); }

    // ---------- a ring on the water where you pinged ----------

    void UpdateRing()
    {
        float age = Time.time - ringTime;
        if (age > 3f) { if (ring != null) ring.enabled = false; return; }
        if (ring == null)
        {
            var go = new GameObject("Ping Ring");
            
            ring = go.AddComponent<LineRenderer>();
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = 48;
            ring.startWidth = ring.endWidth = 0.15f;
            ring.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            if (shader != null) ring.material = new Material(shader);
        }
        ring.enabled = true;
        float surface = movement != null ? movement.waterSurfaceY : transform.position.y;
        float radius = Mathf.Lerp(0.5f, 8f, age / 3f);
        for (int i = 0; i < ring.positionCount; i++)
        {
            float a = i / (float)ring.positionCount * Mathf.PI * 2f;
            ring.SetPosition(i, new Vector3(target.x + Mathf.Cos(a) * radius, surface + 0.05f, target.z + Mathf.Sin(a) * radius));
        }
        var c = new Color(0.7f, 0.95f, 1f, 1f - age / 3f);
        ring.startColor = ring.endColor = c;
        if (ring.material != null && ring.material.HasProperty("_BaseColor")) ring.material.SetColor("_BaseColor", c);
        if (ring.material != null && ring.material.HasProperty("_Color")) ring.material.SetColor("_Color", c);
    }

    void OnDestroy() { if (ring != null) Destroy(ring.gameObject); }
}
