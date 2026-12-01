using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// A shared list of circular areas that the decoration spawners (kelp forests, coral reefs, and any future ones such as
/// a seaweed meadow) record when they spawn. Each spawner checks the list so it doesn't place its patches on top of
/// another spawner's. Works whichever spawner runs first.
///
/// To use it in a new spawner: call SpawnZones.Register(this, center, radius) for each patch you place,
/// SpawnZones.Overlaps(x, z, radius, margin, this) before placing one, and SpawnZones.Clear(this) when you clear/respawn.
/// </summary>
public static class SpawnZones
{
    struct Zone
    {
        public object owner;
        public Vector2 center;
        public float radius;
    }

    static readonly List<Zone> zones = new List<Zone>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetOnPlay() => zones.Clear();

    public static void Register(object owner, Vector2 center, float radius)
    {
        zones.Add(new Zone { owner = owner, center = center, radius = radius });
    }

    public static void Register(object owner, Vector3 worldCenter, float radius)
    {
        Register(owner, new Vector2(worldCenter.x, worldCenter.z), radius);
    }

    /// <summary>True if a circle at (x, z) with this radius comes within 'margin' meters of a zone owned by someone else.</summary>
    public static bool Overlaps(float x, float z, float radius, float margin, object ignoreOwner)
    {
        var p = new Vector2(x, z);
        for (int i = 0; i < zones.Count; i++)
        {
            var zn = zones[i];
            if (ReferenceEquals(zn.owner, ignoreOwner)) continue;
            float need = zn.radius + radius + margin;
            if ((zn.center - p).sqrMagnitude < need * need) return true;
        }
        return false;
    }

    /// <summary>Removes every zone this owner registered (call when it clears or respawns).</summary>
    public static void Clear(object owner)
    {
        zones.RemoveAll(z => ReferenceEquals(z.owner, owner));
    }
}
