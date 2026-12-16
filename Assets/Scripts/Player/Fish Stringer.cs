using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The stringer on the diver's belt. A caught fish glides from the spear tip (or your hands) onto a cord at your left
/// hip and hangs there by the gills: the fish sway and trail behind you as you swim and settle when you stop.
/// Fish are shown smaller on the belt than in the water (Belt Fish Length) so they don't swamp the view.
/// Creatures marked Tow in the FishBag are dragged behind you on a rope instead.
/// Added to the player automatically by the FishBag; add it yourself to change these settings.
/// </summary>
[DefaultExecutionOrder(200)]   // after DiverBody (100) has posed the body for this frame
public class FishStringer : MonoBehaviour
{
    [Header("Belt")]
    [Tooltip("Where the cord is tied, from the left hip joint: x = out to the side, y = up toward the chest, z = forward (meters)")]
    public Vector3 beltOffset = new Vector3(0.10f, 0.08f, 0.02f);
    [Tooltip("Longest a fish is shown on the belt (m). Bigger fish are shrunk to this; smaller ones keep their size.")]
    public float beltFishLength = 0.5f;
    [Tooltip("Length of each fish's cord from the belt to its gills (m)")]
    public float cordLength = 0.10f;
    [Tooltip("Spacing between fish along the belt (m)")]
    public float spacing = 0.06f;
    [Tooltip("Fish per row: bigger belts hang the rest on a second row, a little further out")]
    public int fishPerRow = 6;
    [Tooltip("How far out from the first row each extra row hangs (m)")]
    public float rowGap = 0.06f;
    [Tooltip("Seconds for a caught fish to glide onto the belt")]
    public float stowTime = 0.45f;

    [Header("Swinging")]
    [Tooltip("How far the fish trail behind you per m/s of swimming")]
    public float trail = 0.35f;
    [Tooltip("How quickly the fish follow your movement (higher = stiffer)")]
    public float swingSpeed = 5f;

    [Header("Towing")]
    [Tooltip("Rope length to a towed creature (m)")]
    public float towRopeLength = 3f;
    [Tooltip("How fast a towed creature sinks when the rope is slack (m/s)")]
    public float towSinkSpeed = 0.3f;

    class Hung
    {
        public Fish fish;
        public bool towed;
        public float born;
        public Vector3 fromPos; public Quaternion fromRot; public Vector3 fromScale, toScale;
        public float halfLength;          // half the fish's length as shown (m)
        public Vector3 hang = Vector3.down;   // smoothed direction from the belt to the fish
        public Vector3 head;              // towed: where the rope is tied (the head)
        public LineRenderer cord;
        public List<Collider> turnedOff = new List<Collider>();   // to switch back on if the fish is dropped
        public List<Rigidbody> madeKinematic = new List<Rigidbody>();
    }

    readonly List<Hung> hung = new List<Hung>();
    Transform thighL, thighR, neck;
    Vector3 lastAnchor, velocity; bool hasLast;
    float waterY;
    Material cordMaterial;

    void Start()
    {
        var body = GetComponentInChildren<DiverBody>(true);
        Transform r = body != null ? body.transform : transform;
        thighL = Find(r, "thigh_l"); thighR = Find(r, "thigh_r"); neck = Find(r, "neck_01");
        var pm = GetComponent<PlayerMovement>();
        waterY = pm != null ? pm.waterSurfaceY : 0f;
    }

    static Transform Find(Transform r, string n)
    {
        foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    /// <summary>Takes a caught (dead) fish onto the belt, or onto the tow rope.</summary>
    public void Attach(Fish f, bool towed)
    {
        if (f == null) return;
        f.Grab(transform, false);   // marks it as held: its own swimming, sinking and hit checks stop
        f.SetSwim(0f, 0f);

        float length = Mathf.Max(0.05f, f.transform.lossyScale.x);   // fish models are 1 m long at scale 1
        float shrink = towed ? 1f : Mathf.Min(1f, beltFishLength / length);
        var h = new Hung
        {
            fish = f, towed = towed, born = Time.time,
            fromPos = f.transform.position, fromRot = f.transform.rotation,
            fromScale = f.transform.localScale, toScale = f.transform.localScale * shrink,
            halfLength = length * shrink * 0.5f,
        };
        h.head = f.transform.position + f.transform.forward * h.halfLength * 0.9f;
        Vector3 a = Anchor(out _, out _, out _);
        Vector3 toFish = h.fromPos - a;
        h.hang = toFish.sqrMagnitude > 0.0001f ? toFish.normalized : Vector3.down;
        h.cord = MakeCord(towed ? 0.015f : 0.005f);
        // Don't bump the player or get hit again while on the belt.
        foreach (var c in f.GetComponentsInChildren<Collider>()) if (c.enabled) { c.enabled = false; h.turnedOff.Add(c); }
        foreach (var rb in f.GetComponentsInChildren<Rigidbody>()) if (!rb.isKinematic) { rb.isKinematic = true; h.madeKinematic.Add(rb); }
        hung.Add(h);
    }

    /// <summary>Takes a fish off the belt or the tow rope: full size again, colliders back on. The FishBag then lets go of it.</summary>
    public void Detach(Fish f)
    {
        int i = hung.FindIndex(x => x.fish == f);
        if (i < 0) return;
        var h = hung[i];
        hung.RemoveAt(i);
        if (h.cord != null) Destroy(h.cord.gameObject);
        if (f == null) return;
        f.transform.localScale = h.fromScale;
        // Lay it level again (on the belt it hangs head-up), facing the way you face.
        Vector3 flat = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
        if (!h.towed && flat.sqrMagnitude > 0.001f) f.transform.rotation = Quaternion.LookRotation(flat.normalized, Vector3.up);
        foreach (var c in h.turnedOff) if (c != null) c.enabled = true;
        foreach (var rb in h.madeKinematic) if (rb != null) rb.isKinematic = false;
    }

    /// <summary>Lets go of everything (the FishBag removes the fish themselves after selling).</summary>
    public void Clear()
    {
        foreach (var h in hung) if (h.cord != null) Destroy(h.cord.gameObject);
        hung.Clear();
    }

    void LateUpdate()
    {
        hung.RemoveAll(h => h.fish == null);
        Vector3 a = Anchor(out Vector3 side, out Vector3 up, out Vector3 fwd);

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        if (hasLast) velocity = Vector3.Lerp(velocity, (a - lastAnchor) / dt, 1f - Mathf.Exp(-8f * dt));
        lastAnchor = a; hasLast = true;
        bool inWater = a.y < waterY;

        int beltCount = 0;
        foreach (var h in hung) if (!h.towed) beltCount++;
        int perRow = Mathf.Max(1, fishPerRow);
        int i = 0;
        foreach (var h in hung)
        {
            if (h.towed) { UpdateTowed(h, a, dt); continue; }

            // Fish spread out a little along the belt, in rows.
            int row = i / perRow, inRow = i % perRow;
            int rowCount = Mathf.Min(perRow, beltCount - row * perRow);
            Vector3 ring = a + fwd * ((inRow - (rowCount - 1) * 0.5f) * spacing) + side * (row * rowGap) - up * (row * 0.02f);
            i++;

            // In the water they trail behind you; out of it they just hang down.
            Vector3 want = Vector3.down - (inWater ? velocity * trail : Vector3.zero);
            want = want.sqrMagnitude > 0.0001f ? want.normalized : Vector3.down;
            h.hang = Vector3.Slerp(h.hang, want, 1f - Mathf.Exp(-swingSpeed * dt)).normalized;

            Vector3 pos = ring + h.hang * (cordLength + h.halfLength * 0.9f);
            // Head up toward the belt, back fin facing forward, flank against the leg.
            Quaternion rot = Quaternion.LookRotation(-h.hang, fwd);

            // Glide onto the belt first.
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.time - h.born) / Mathf.Max(0.01f, stowTime)));
            if (s < 1f)
            {
                Vector3 mid = Vector3.Lerp(h.fromPos, pos, s) + up * (Mathf.Sin(s * Mathf.PI) * 0.15f);
                h.fish.transform.position = mid;
                h.fish.transform.rotation = Quaternion.Slerp(h.fromRot, rot, s);
                h.fish.transform.localScale = Vector3.Lerp(h.fromScale, h.toScale, s);
            }
            else
            {
                h.fish.transform.position = pos;
                h.fish.transform.rotation = rot;
                h.fish.transform.localScale = h.toScale;
            }

            Vector3 gills = h.fish.transform.position + h.fish.transform.forward * h.halfLength * 0.8f;
            SetCord(h.cord, ring, gills);
        }
    }

    // A towed creature is pulled along by its head on a rope that never gets longer than Tow Rope Length.
    void UpdateTowed(Hung h, Vector3 anchor, float dt)
    {
        Vector3 head = h.head + Vector3.down * towSinkSpeed * dt;
        Vector3 d = head - anchor;
        if (d.magnitude > towRopeLength) head = anchor + d.normalized * towRopeLength;

        // Stay in the water and above the seafloor.
        head.y = Mathf.Min(head.y, waterY - 0.4f);
        var t = FishSwimmer.TerrainRef;
        if (t != null) head.y = Mathf.Max(head.y, t.SampleHeight(head) + t.transform.position.y + 0.3f);
        h.head = head;

        Vector3 toAnchor = anchor - head;
        Vector3 forward = toAnchor.sqrMagnitude > 0.01f ? toAnchor.normalized : h.fish.transform.forward;
        Quaternion want = Quaternion.LookRotation(forward, Vector3.up);
        h.fish.transform.rotation = Quaternion.Slerp(h.fish.transform.rotation, want, 1f - Mathf.Exp(-2f * dt));
        h.fish.transform.position = head - h.fish.transform.forward * h.halfLength * 0.9f;
        SetCord(h.cord, anchor, head);
    }

    // The belt point at the left hip, with the body's side / up / forward directions.
    Vector3 Anchor(out Vector3 side, out Vector3 up, out Vector3 fwd)
    {
        if (thighL != null && thighR != null)
        {
            Vector3 hips = (thighL.position + thighR.position) * 0.5f;
            side = thighL.position - thighR.position;
            side = side.sqrMagnitude > 0.0001f ? side.normalized : -transform.right;
            up = neck != null ? neck.position - hips : transform.up;
            up = Vector3.ProjectOnPlane(up, side);
            up = up.sqrMagnitude > 0.0001f ? up.normalized : transform.up;
            fwd = Vector3.Cross(-side, up);   // right x up = forward
            return thighL.position + side * beltOffset.x + up * beltOffset.y + fwd * beltOffset.z;
        }
        side = -transform.right; up = transform.up; fwd = transform.forward;
        return transform.position + side * 0.2f + up * 0.9f;
    }

    LineRenderer MakeCord(float width)
    {
        if (cordMaterial == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            cordMaterial = new Material(sh != null ? sh : Shader.Find("Sprites/Default")) { name = "Stringer Cord (runtime)" };
            var col = new Color(0.12f, 0.11f, 0.09f);
            cordMaterial.color = col;
            if (cordMaterial.HasProperty("_BaseColor")) cordMaterial.SetColor("_BaseColor", col);
        }
        var go = new GameObject("Stringer Cord");
        var lr = go.AddComponent<LineRenderer>();
        lr.positionCount = 2;
        lr.widthMultiplier = width;
        lr.numCapVertices = 2;
        lr.material = cordMaterial;
        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return lr;
    }

    static void SetCord(LineRenderer lr, Vector3 from, Vector3 to)
    {
        if (lr == null) return;
        lr.SetPosition(0, from);
        lr.SetPosition(1, to);
    }

    void OnDestroy()
    {
        Clear();
        if (cordMaterial != null) Destroy(cordMaterial);
    }
}
