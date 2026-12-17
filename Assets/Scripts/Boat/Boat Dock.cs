using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Getting back on the boat, and selling your catch there.
///   - In the water at the surface, close to the hull: "[E] Climb aboard" lifts you over the side onto the deck
///     (the same free spot the BoatManager uses at the start), following the boat as it rocks.
///   - At the steering wheel (the engine on the wooden boats): "[E] Marketplace" opens the Marketplace screen (see Marketplace.cs):
///     the game freezes, you get the mouse, and you sell fish, buy gear and weapons, and (later) use the skill tree.
///     Nothing else is shown on screen on the boat, and your money is only shown in the marketplace.
/// Added to the player automatically by the FishBag; add it yourself to change these settings.
/// </summary>
public class BoatDock : MonoBehaviour
{
    [Header("Climbing aboard")]
    [Tooltip("How close (m) to the side of the boat you must be to climb aboard")]
    public float boardDistance = 2f;
    [Tooltip("How far (m) below the surface your eyes can be and still climb aboard")]
    public float surfaceDepth = 1.5f;
    [Tooltip("Seconds the climb takes")]
    public float climbTime = 1.1f;

    [Header("Marketplace")]
    [Tooltip("How far (m) outside the boat's outline still counts as on board")]
    public float onBoardMargin = 0.6f;
    [Tooltip("How close (m) you must stand to the steering wheel (the engine on the wooden boats) for the marketplace prompt to show")]
    public float marketRadius = 1.0f;
    [Tooltip("Where the marketplace is on each boat. Along: from the boat's origin as a share of its length (negative = toward the front, positive = toward the back, like Spawn Along). Side: share of its width. Select the player to see the spot as a gizmo.")]
    public List<MarketSpot> marketSpots = DefaultSpots();

    [System.Serializable]
    public class MarketSpot
    {
        [Tooltip("Name of the boat's prefab (Wood_BoatV1, Wood_BoatV2, Scout_Boat, Speed_Boat, Fisher_Boat)")]
        public string prefabName;
        [Tooltip("What it is (for your own reference)")]
        public string where;
        [Range(-0.5f, 0.5f)] public float along;
        [Range(-0.5f, 0.5f)] public float side;
    }

    static List<MarketSpot> DefaultSpots() => new List<MarketSpot>
    {
        new MarketSpot { prefabName = "Wood_BoatV1", where = "Stern seat (this boat has no engine)", along = 0.415f, side = -0.03f },
        new MarketSpot { prefabName = "Wood_BoatV2", where = "Engine",         along = 0.407f,  side = -0.03f },
        new MarketSpot { prefabName = "Fisher_Boat", where = "Steering wheel", along = -0.060f, side = 0f },
        new MarketSpot { prefabName = "Scout_Boat",  where = "Steering wheel", along = -0.048f, side = 0f },
        new MarketSpot { prefabName = "Speed_Boat",  where = "Steering wheel", along = -0.048f, side = 0f },
    };

    public bool IsClimbing => climbing;

    BoatManager boat;
    PlayerMovement movement;
    CharacterController controller;
    FishBag bag;
    PlayerWallet wallet;
    Transform cam;

    Transform measuredModel;
    Bounds hull;            // the boat model's outline in the boat's own space
    bool climbing;
    float climbStart;
    Vector3 climbFrom, climbToLocal;

    enum Prompt { None, Board, Market }
    Prompt prompt;
    BoatWaypoint waypoint;

    public bool MarketplaceOpen => Marketplace.IsOpen;
    public bool UpgradePanelOpen => Marketplace.IsOpen;   // old name

    void Start()
    {
        boat = FindAnyObjectByType<BoatManager>();
        movement = GetComponent<PlayerMovement>();
        controller = GetComponent<CharacterController>();
        bag = GetComponent<FishBag>();
        wallet = GetComponent<PlayerWallet>();
        waypoint = GetComponent<BoatWaypoint>();
        cam = movement != null && movement.playerCamera != null ? movement.playerCamera : (Camera.main != null ? Camera.main.transform : null);
    }

    void Update()
    {
        prompt = Prompt.None;
        if (Marketplace.IsOpen) return;   // the marketplace screen has the game frozen
        if (boat == null || boat.Model == null || movement == null || cam == null) return;
        if (measuredModel != boat.Model) MeasureHull();   // the boat was upgraded

        if (climbing) { Climb(); return; }

        var kb = Keyboard.current;
        bool pressE = kb != null && kb.eKey.wasPressedThisFrame && Cursor.lockState == CursorLockMode.Locked;

        if (movement.IsSwimming)
        {
            bool atSurface = cam.position.y > movement.waterSurfaceY - surfaceDepth;
            if (atSurface && DistanceToHull(transform.position) <= boardDistance)
            {
                prompt = Prompt.Board;
                if (pressE) StartClimb();
            }
        }
        else if (bag != null && DistanceToHull(transform.position) <= onBoardMargin
                 && transform.position.y > boat.transform.position.y - 1f
                 && NearMarketSpot())
        {
            prompt = Prompt.Market;
            if (wallet == null) wallet = GetComponent<PlayerWallet>();
            if (pressE && Marketplace.ClosedFrame != Time.frameCount) Marketplace.Open(gameObject);
        }
    }

    // The marketplace spot on this boat (the wheel, or the engine on the wooden boats), in the boat's own space.
    Vector3 MarketSpotLocal()
    {
        string prefabName = boat.Current != null && boat.Current.prefab != null ? boat.Current.prefab.name : "";
        float along = 0f, side = 0f;
        foreach (var m in marketSpots)
            if (m != null && m.prefabName == prefabName) { along = m.along; side = m.side; break; }
        return new Vector3(along * hull.size.x, 0f, side * hull.size.z);
    }

    // Standing within marketRadius (m, along the deck) of the wheel / engine.
    bool NearMarketSpot()
    {
        Vector3 spot = MarketSpotLocal();
        Vector3 me = boat.transform.InverseTransformPoint(transform.position);
        Vector3 scale = boat.transform.lossyScale;
        return new Vector2((me.x - spot.x) * scale.x, (me.z - spot.z) * scale.z).magnitude <= marketRadius;
    }

    void StartClimb()
    {
        // Ask the BoatManager for its free spot on deck, then put the player back and climb there instead of jumping.
        Vector3 from = transform.position;
        Quaternion rot = transform.rotation;
        if (!boat.PlacePlayerOnDeck())
        {
            if (bag != null) bag.Say("No room on deck to climb aboard.");
            return;
        }
        Vector3 deck = transform.position;
        SetPosition(from);
        transform.rotation = rot;   // keep facing where you were looking

        climbFrom = from;
        climbToLocal = boat.transform.InverseTransformPoint(deck);
        climbStart = Time.time;
        climbing = true;
        movement.enabled = false;
        if (controller != null) controller.enabled = false;
    }

    // Up first (hauling yourself over the side), then in over the deck.
    void Climb()
    {
        float p = Mathf.Clamp01((Time.time - climbStart) / Mathf.Max(0.1f, climbTime));
        Vector3 to = boat.transform.TransformPoint(climbToLocal);   // follows the boat as it rocks
        float lift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(p / 0.6f));
        float across = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((p - 0.35f) / 0.65f));
        float overTheSide = Mathf.Sin(Mathf.Clamp01(p / 0.85f) * Mathf.PI) * 0.35f;   // a little higher than the deck on the way over

        Vector3 pos = Vector3.Lerp(climbFrom, to, across);
        pos.y = Mathf.Lerp(climbFrom.y, to.y, lift) + overTheSide;
        transform.position = pos;

        if (p >= 1f)
        {
            transform.position = to;
            climbing = false;
            if (controller != null) controller.enabled = true;
            movement.enabled = true;
        }
    }

    void SetPosition(Vector3 p)
    {
        bool was = controller != null && controller.enabled;
        if (was) controller.enabled = false;
        transform.position = p;
        if (was) controller.enabled = true;
    }

    // Horizontal distance (m) from a point to the boat's outline, measured in the boat's own space so it turns with it.
    float DistanceToHull(Vector3 world)
    {
        Vector3 local = boat.transform.InverseTransformPoint(world);
        float dx = Mathf.Max(0f, Mathf.Abs(local.x - hull.center.x) - hull.extents.x);
        float dz = Mathf.Max(0f, Mathf.Abs(local.z - hull.center.z) - hull.extents.z);
        Vector3 scale = boat.transform.lossyScale;
        return new Vector2(dx * scale.x, dz * scale.z).magnitude;
    }

    void MeasureHull()
    {
        measuredModel = boat.Model;
        bool any = false;
        hull = new Bounds(Vector3.zero, Vector3.one);
        foreach (var r in measuredModel.GetComponentsInChildren<Renderer>())
        {
            Bounds b = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 c = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 p = boat.transform.InverseTransformPoint(r.transform.TransformPoint(c));
                if (!any) { hull = new Bounds(p, Vector3.zero); any = true; } else hull.Encapsulate(p);
            }
        }
    }

    void OnGUI()
    {
        if (GameMenu.IsOpen || Marketplace.IsOpen) return;
        if (prompt == Prompt.Board)
            CatchHud.Box("[E]  Climb aboard", new Vector2(0.5f, 0.62f), 0.028f, TextAnchor.MiddleCenter, Color.white);
        else if (prompt == Prompt.Market)
            CatchHud.Box("[E]  Marketplace", new Vector2(0.5f, 0.62f), 0.026f, TextAnchor.MiddleCenter, Color.white);
    }

    public static string Describe(BoatWaypoint.BeaconTier t)
    {
        string d = t.underwater ? "works underwater" : "above water only";
        if (t.edgePointer) d += ", points off-screen";
        if (t.distanceAndDepth) d += ", distance and depth";
        d += t.range > 0f ? ", " + Mathf.RoundToInt(t.range) + " m range" : ", any range";
        return d;
    }

#if UNITY_EDITOR
    // Select the player to see the marketplace spot on the boat (the circle is the area where the prompt shows).
    void OnDrawGizmosSelected()
    {
        if (!Application.isPlaying) return;
        if (boat == null) boat = FindAnyObjectByType<BoatManager>();
        if (boat == null || boat.Model == null || hull.size == Vector3.zero) return;
        Vector3 local = MarketSpotLocal();
        local.y = hull.center.y;
        Vector3 world = boat.transform.TransformPoint(local);
        Gizmos.color = new Color(1f, 0.88f, 0.35f);
        Gizmos.DrawWireSphere(world, 0.15f);
        Gizmos.DrawWireSphere(world, marketRadius);
    }
#endif

    void OnDisable()
    {
        if (!climbing) return;
        climbing = false;
        if (controller != null) controller.enabled = true;
        if (movement != null) movement.enabled = true;
    }
}
