#if UNITY_EDITOR
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Editor-only testing keys for the predators (not in builds, nothing on screen, results go to the Console). Hold LEFT ALT and press:
///   1  nearest great white appears 30 m in front of you and hunts you
///   2  nearest swordfish appears 15 m in front of you and hunts you
///   3  nearest hammerhead appears 30 m away and a cloud of blood spills 8 m in front of you (shoot a fish to give it something to take)
///   4  nearest bluefin tuna appears 10 m in front, facing you (swim into its path to test the ram damage)
///   5  every predator stops hunting and goes back to patrolling
///   6  prints where every predator is
/// </summary>
public class PredatorDebug : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create() { new GameObject("Predator Debug").AddComponent<PredatorDebug>(); }

    void Update()
    {
        var k = Keyboard.current;
        if (k == null || !k.leftAltKey.isPressed || PlayerStats.Instance == null) return;
        var pl = PlayerStats.Instance.transform;
        Vector3 fwd = pl.forward; fwd.y = 0f; fwd = fwd.sqrMagnitude > 0.01f ? fwd.normalized : Vector3.forward;

        if (k.digit1Key.wasPressedThisFrame) Summon(Predator.Kind.GreatWhite, pl, fwd * 30f, true);
        if (k.digit2Key.wasPressedThisFrame) Summon(Predator.Kind.Swordfish, pl, fwd * 15f, true);
        if (k.digit3Key.wasPressedThisFrame)
        {
            Summon(Predator.Kind.Hammerhead, pl, -fwd * 30f, false);
            BloodFX.Spawn(pl.position + fwd * 8f, fwd, 30f);
        }
        if (k.digit4Key.wasPressedThisFrame)
        {
            Fish best = null; float bd = float.MaxValue;
            foreach (var r in FindObjectsByType<RamDamage>(FindObjectsSortMode.None)) { float d = (r.transform.position - pl.position).sqrMagnitude; if (d < bd) { bd = d; best = r.GetComponent<Fish>(); } }
            if (best == null) { Debug.Log("Predator Debug: no bluefin tuna in the scene."); }
            else
            {
                best.transform.SetPositionAndRotation(pl.position + fwd * 10f, Quaternion.LookRotation(-fwd, Vector3.up));
                Debug.Log("Predator Debug: tuna placed 10 m in front of you.");
            }
        }
        if (k.digit5Key.wasPressedThisFrame)
            foreach (var p in FindObjectsByType<Predator>(FindObjectsSortMode.None)) p.DebugHunt(0.01f);
        if (k.digit6Key.wasPressedThisFrame)
            foreach (var p in FindObjectsByType<Predator>(FindObjectsSortMode.None))
                Debug.Log("Predator Debug: " + p.kind + " at " + p.transform.position + ", " + Vector3.Distance(p.transform.position, pl.position).ToString("0") + " m away" + (p.Hunting ? ", HUNTING" : ""), p);
    }

    static void Summon(Predator.Kind kind, Transform pl, Vector3 offset, bool hunt)
    {
        Predator best = null; float bd = float.MaxValue;
        foreach (var p in FindObjectsByType<Predator>(FindObjectsSortMode.None))
        {
            if (p.kind != kind) continue;
            float d = (p.transform.position - pl.position).sqrMagnitude;
            if (d < bd) { bd = d; best = p; }
        }
        if (best == null) { Debug.Log("Predator Debug: no " + kind + " in the scene (build and add the new fish first)."); return; }
        Vector3 pos = pl.position + offset;
        var sw = best.GetComponent<FishSwimmer>();
        if (sw != null) pos = sw.ClampPoint(pos);
        best.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(pl.position - pos, Vector3.up));
        if (hunt) best.DebugHunt(30f);
        Debug.Log("Predator Debug: " + kind + " placed " + offset.magnitude.ToString("0") + " m away" + (hunt ? " and hunting you." : "."), best);
    }
}
#endif
