using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shows where the boat is while you're in the water: a gold diamond floating just above the boat. It fades out when
/// you're close and is hidden whenever you're out of the water. What it can do depends on your beacon (an upgrade
/// bought at the boat, BoatDock's [U] panel):
///   Boat Flag (start)  : only while your head is above the water, within range, and only when the boat is on screen
///   Dive Beacon        : also underwater; when the boat is off-screen or behind you, it sits on the screen edge with a pointer
///   Sonar Beacon       : any distance, with the distance and how far up the boat is ("Boat 64 m, 12 m up")
/// Added to the player automatically by the FishBag; add it yourself to change these settings.
/// </summary>
public class BoatWaypoint : MonoBehaviour
{
    [Serializable]
    public class BeaconTier
    {
        public string name;
        [Tooltip("Price at the boat (the first beacon is the one you start with)")]
        public int price;
        [Tooltip("Farthest you can be from the boat and still see the marker (m). 0 = any distance.")]
        public float range;
        [Tooltip("Also shows while you're underwater (otherwise only with your head above the water)")]
        public bool underwater;
        [Tooltip("When the boat is off-screen or behind you, show the marker on the screen edge with a pointer")]
        public bool edgePointer;
        [Tooltip("Show the distance and how far up the boat is")]
        public bool distanceAndDepth;

        public BeaconTier() { }
        public BeaconTier(string name, int price, float range, bool underwater, bool edgePointer, bool distanceAndDepth)
        { this.name = name; this.price = price; this.range = range; this.underwater = underwater; this.edgePointer = edgePointer; this.distanceAndDepth = distanceAndDepth; }
    }

    [Header("Beacon")]
    [Tooltip("The beacons you can own, from the starting one up. Buy the next one at the boat.")]
    public List<BeaconTier> tiers = new List<BeaconTier>
    {
        new BeaconTier("Boat Flag",    0,   80f,  false, false, false),
        new BeaconTier("Dive Beacon",  120, 150f, true,  true,  false),
        new BeaconTier("Sonar Beacon", 300, 0f,   true,  true,  true),
    };
    [Tooltip("Which beacon you have (0 = the first in the list)")]
    public int level = 0;

    public BeaconTier Current => tiers.Count > 0 ? tiers[Mathf.Clamp(level, 0, tiers.Count - 1)] : null;
    public BeaconTier Next => level + 1 < tiers.Count ? tiers[level + 1] : null;

    [Header("Look")]
    public Color color = new Color(1f, 0.85f, 0.3f, 1f);
    [Tooltip("How far above the boat the marker floats (m)")]
    public float heightAboveBoat = 3f;
    [Tooltip("The marker starts fading at this distance from the boat (m)...")]
    public float fadeFrom = 14f;
    [Tooltip("...and is gone at this distance (m)")]
    public float hideWithin = 8f;
    [Tooltip("Size of the diamond (pixels at 1080p)")]
    public float size = 18f;
    [Tooltip("Gap kept from the screen edge when the boat is off-screen (pixels at 1080p)")]
    public float edgeMargin = 50f;

    BoatManager boat;
    PlayerMovement movement;
    BoatDock dock;
    Camera cam;

    void Start()
    {
        boat = FindAnyObjectByType<BoatManager>();
        movement = GetComponent<PlayerMovement>();
        dock = GetComponent<BoatDock>();
    }

    /// <summary>Buys the next beacon with money from the wallet. Messages go to the FishBag's pop-ups.</summary>
    public bool Upgrade(PlayerWallet wallet, FishBag bag)
    {
        var next = Next;
        if (next == null) { if (bag != null) bag.Say("You already have the best beacon."); return false; }
        if (wallet == null || !wallet.Spend(next.price)) { if (bag != null) bag.Say("Not enough money for the " + next.name + " ($" + next.price + ")."); return false; }
        level++;
        if (bag != null) bag.Say("New beacon: " + next.name);
        return true;
    }

    void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        if (!GameSettings.ShowBoatMarker || GameMenu.IsOpen) return;
        if (boat == null || movement == null || !movement.IsSwimming) return;   // only in the water
        if (dock != null && dock.IsClimbing) return;
        var tier = Current;
        if (tier == null) return;
        if (cam == null)
        {
            cam = movement.playerCamera != null ? movement.playerCamera.GetComponentInChildren<Camera>() : null;
            if (cam == null) cam = Camera.main;
            if (cam == null) return;
        }

        if (!tier.underwater && cam.transform.position.y < movement.waterSurfaceY) return;   // Boat Flag: only with your head up
        float dist = Vector3.Distance(cam.transform.position, boat.transform.position);
        if (tier.range > 0f && dist > tier.range) return;
        float alpha = Mathf.InverseLerp(hideWithin, fadeFrom, dist);
        if (alpha <= 0.01f) return;

        float px = Screen.height / 1080f;
        float s = size * px, margin = edgeMargin * px;
        Vector3 sp = cam.WorldToScreenPoint(boat.transform.position + Vector3.up * heightAboveBoat);
        bool behind = sp.z < 0f;
        if (behind) { sp.x = Screen.width - sp.x; sp.y = Screen.height - sp.y; }   // behind the camera the projection is mirrored
        var p = new Vector2(sp.x, Screen.height - sp.y);                            // GUI y runs downward

        var centre = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);
        var safe = new Rect(margin, margin, Screen.width - margin * 2f, Screen.height - margin * 2f);
        bool onEdge = behind || !safe.Contains(p);
        if (onEdge && !tier.edgePointer) return;   // the Boat Flag only shows when the boat is in view
        Vector2 dir = Vector2.zero;
        if (onEdge)
        {
            // Slide the marker along the line from the screen centre until it meets the edge.
            Vector2 d = p - centre;
            if (d.sqrMagnitude < 1f) d = Vector2.up;
            float k = Mathf.Min(safe.width * 0.5f / Mathf.Max(0.001f, Mathf.Abs(d.x)), safe.height * 0.5f / Mathf.Max(0.001f, Mathf.Abs(d.y)));
            p = centre + d * k;
            dir = d.normalized;
        }

        var old = GUI.color;
        Diamond(p, s * 1.35f, new Color(0f, 0f, 0f, 0.5f * alpha));   // dark outline
        Diamond(p, s, new Color(color.r, color.g, color.b, alpha));
        if (onEdge) Diamond(p + dir * s * 1.25f, s * 0.45f, new Color(color.r, color.g, color.b, alpha));   // pointer toward the boat
        GUI.color = old;

        if (!tier.distanceAndDepth) return;
        float up = boat.transform.position.y - cam.transform.position.y;
        string depth = up > 1f ? ",  " + Mathf.RoundToInt(up) + " m up" : "";
        float labelY = p.y + s * 1.1f;
        if (labelY > Screen.height - margin * 1.5f) labelY = p.y - s * 1.1f - 34f * px;   // at the bottom edge, put it above
        CatchHud.Box("Boat  " + Mathf.RoundToInt(dist) + " m" + depth, new Vector2(p.x / Screen.width, labelY / Screen.height), 0.018f,
            TextAnchor.MiddleCenter, new Color(color.r, color.g, color.b, alpha), alpha);
    }

    static void Diamond(Vector2 at, float s, Color c)
    {
        var m = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, at);
        GUI.color = c;
        GUI.DrawTexture(new Rect(at.x - s * 0.5f, at.y - s * 0.5f, s, s), Texture2D.whiteTexture);
        GUI.matrix = m;
    }
}
