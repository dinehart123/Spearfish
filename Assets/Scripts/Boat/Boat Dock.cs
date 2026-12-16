using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Getting back on the boat, and selling your catch there.
///   - In the water at the surface, close to the hull: "[E] Climb aboard" lifts you over the side onto the deck
///     (the same free spot the BoatManager uses at the start), following the boat as it rocks.
///   - On deck with fish: "[E] Sell catch" sells everything (FishBag) and adds the money to the PlayerWallet.
///   - On deck: "[U] Upgrades" opens a small panel listing the upgrades (a bigger belt, a better boat beacon):
///     [Up]/[Down] picks one, [Enter] buys its next tier, [U] closes.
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

    [Header("Selling")]
    [Tooltip("How far (m) outside the boat's outline still counts as on board (for selling)")]
    public float onBoardMargin = 0.6f;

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

    enum Prompt { None, Board, Deck }
    Prompt prompt;
    bool panelOpen;
    int panelRow;   // 0 = belt, 1 = beacon
    BoatWaypoint waypoint;

    public bool UpgradePanelOpen => panelOpen;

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
                 && transform.position.y > boat.transform.position.y - 1f)
        {
            prompt = Prompt.Deck;
            if (wallet == null) wallet = GetComponent<PlayerWallet>();
            if (pressE && bag.Count > 0)
            {
                int money = bag.SellAll();
                if (wallet != null) wallet.Add(money);
            }
            bool locked = Cursor.lockState == CursorLockMode.Locked;
            if (kb != null && locked && kb.uKey.wasPressedThisFrame) { panelOpen = !panelOpen; panelRow = 0; }
            if (panelOpen && kb != null && locked)
            {
                if (waypoint == null) waypoint = GetComponent<BoatWaypoint>();
                int rows = waypoint != null ? 2 : 1;
                if (kb.downArrowKey.wasPressedThisFrame) panelRow = (panelRow + 1) % rows;
                if (kb.upArrowKey.wasPressedThisFrame) panelRow = (panelRow - 1 + rows) % rows;
                if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
                {
                    if (panelRow == 0) bag.UpgradeBelt(wallet);
                    else if (waypoint != null) waypoint.Upgrade(wallet, bag);
                }
            }
        }
        if (prompt != Prompt.Deck) panelOpen = false;   // walked off the boat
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
        if (GameMenu.IsOpen) return;
        if (prompt == Prompt.Board)
            CatchHud.Box("[E]  Climb aboard", new Vector2(0.5f, 0.62f), 0.028f, TextAnchor.MiddleCenter, Color.white);
        else if (prompt == Prompt.Deck && bag != null)
        {
            var gold = new Color(1f, 0.88f, 0.35f);
            if (bag.Count > 0)
                CatchHud.Box("[E]  Sell catch   $" + bag.TotalValue, new Vector2(0.5f, 0.62f), 0.028f, TextAnchor.MiddleCenter, gold);
            CatchHud.Box(panelOpen ? "[U]  Close upgrades" : "[U]  Upgrades", new Vector2(0.5f, bag.Count > 0 ? 0.675f : 0.62f), 0.022f, TextAnchor.MiddleCenter, Color.white);
            if (panelOpen) DrawUpgrades(gold);
        }
    }

    // Upgrade panel, centre of the screen: one line per upgrade (what you have, the next tier and its price).
    void DrawUpgrades(Color gold)
    {
        int money = wallet != null ? wallet.Money : 0;
        float y = 0.28f, step = 0.05f;
        CatchHud.Box("UPGRADES        Money: $" + money, new Vector2(0.5f, y), 0.026f, TextAnchor.MiddleCenter, gold);

        var belt = bag.Belt; var nextBelt = bag.NextBelt;
        Row(0, y + step, "Belt: " + (belt != null ? belt.name : "-") + " (" + bag.BeltSlots + " slots)",
            nextBelt == null ? null : nextBelt.name + ", " + nextBelt.slots + " slots", nextBelt != null ? nextBelt.price : 0, money, gold);

        if (waypoint != null)
        {
            var cur = waypoint.Current; var next = waypoint.Next;
            Row(1, y + step * 2f, "Beacon: " + (cur != null ? cur.name : "-"),
                next == null ? null : next.name + " (" + Describe(next) + ")", next != null ? next.price : 0, money, gold);
        }
        CatchHud.Box("[Up/Down] choose     [Enter] buy     [U] close", new Vector2(0.5f, y + step * 3.2f), 0.018f, TextAnchor.MiddleCenter, new Color(1f, 1f, 1f, 0.75f));
    }

    void Row(int row, float y, string have, string next, int price, int money, Color gold)
    {
        bool sel = row == panelRow;
        string text = (sel ? "> " : "   ") + have + "      " + (next == null ? "best there is" : "Next: " + next + "   $" + price);
        Color col = next == null ? new Color(1f, 1f, 1f, 0.7f) : money >= price ? gold : new Color(1f, 0.45f, 0.4f);
        CatchHud.Box(text, new Vector2(0.5f, y), 0.021f, TextAnchor.MiddleCenter, sel ? col : new Color(col.r, col.g, col.b, 0.75f), sel ? 1.4f : 1f);
    }

    static string Describe(BoatWaypoint.BeaconTier t)
    {
        string d = t.underwater ? "works underwater" : "above water only";
        if (t.edgePointer) d += ", points off-screen";
        if (t.distanceAndDepth) d += ", distance and depth";
        d += t.range > 0f ? ", " + Mathf.RoundToInt(t.range) + " m range" : ", any range";
        return d;
    }

    void OnDisable()
    {
        if (!climbing) return;
        climbing = false;
        if (controller != null) controller.enabled = true;
        if (movement != null) movement.enabled = true;
    }
}
