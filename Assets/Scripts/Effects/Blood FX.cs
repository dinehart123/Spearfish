using System;
using UnityEngine;

/// <summary>
/// Underwater blood: a dark red cloud that bursts out where a blade or spear hits, drifts and spreads, then fades,
/// plus a few small droplets. A wounded fish can leak a thin trail for a few seconds.
/// Everything is made in code (no prefab or texture to set up).
///
/// Spilled fires for every spill with (where, how much) so predators can be drawn to blood later.
/// </summary>
public static class BloodFX
{
    /// <summary>(position, amount) — amount is roughly the damage dealt. For predators that smell blood.</summary>
    public static event Action<Vector3, float> Spilled;

    /// <summary>Turn blood off globally (e.g. a settings option).</summary>
    public static bool Enabled = true;

    static Material mat;
    static readonly Color Dark = new Color(0.32f, 0.02f, 0.02f, 1f);

    /// <summary>A burst where a blade / spear hit. amount ~ damage dealt. bleedOn: the fish, to leave a short trail behind it.</summary>
    public static void Spawn(Vector3 point, Vector3 direction, float amount, Transform bleedOn = null)
    {
        Spilled?.Invoke(point, amount);
        if (!Enabled) return;
        float k = Mathf.Clamp(amount / 20f, 0.4f, 2.5f);
        Cloud(point, direction, k);
        Droplets(point, direction, k);
        if (bleedOn != null) Trail(bleedOn, point, k);
    }

    // ---------- the pieces ----------
    static void Cloud(Vector3 p, Vector3 dir, float k)
    {
        var ps = Make("Blood Cloud", p, dir, 6f);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(3f, 5.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.15f * k, 0.55f * k);
        main.startSize = new ParticleSystem.MinMaxCurve(0.12f * Mathf.Sqrt(k), 0.35f * Mathf.Sqrt(k));
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(Dark.r, Dark.g, Dark.b, 0.55f), new Color(0.45f, 0.03f, 0.03f, 0.7f));
        main.gravityModifier = -0.004f;   // hangs in the water, rises a touch
        var em = ps.emission; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(10 * k), (short)Mathf.RoundToInt(16 * k)) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 35f; sh.radius = 0.04f;
        var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.limit = 0.05f; vel.dampen = 0.08f;   // water stops it quickly
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.4f), new Keyframe(0.25f, 1.3f), new Keyframe(1f, 3.2f)));
        var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.3f);
        Fade(ps, 0.75f);
        Noise(ps, 0.12f);
        ps.Play();
    }

    static void Droplets(Vector3 p, Vector3 dir, float k)
    {
        var ps = Make("Blood Droplets", p, dir, 2.5f);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f * k, 1.6f * k);
        main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.02f, 0.02f, 0.9f));
        main.gravityModifier = 0.02f;
        var em = ps.emission; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.RoundToInt(8 * k), (short)Mathf.RoundToInt(14 * k)) });
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 50f; sh.radius = 0.02f;
        var vel = ps.limitVelocityOverLifetime; vel.enabled = true; vel.limit = 0.1f; vel.dampen = 0.15f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 2.5f)));
        Fade(ps, 0.9f);
        ps.Play();
    }

    // A thin trail that follows the wounded fish for a few seconds.
    static void Trail(Transform fish, Vector3 point, float k)
    {
        var ps = Make("Blood Trail", point, Vector3.up, 9f);
        ps.transform.SetParent(fish, true);
        var main = ps.main;
        main.loop = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2f, 3.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(Dark.r, Dark.g, Dark.b, 0.45f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;   // the trail stays behind as the fish moves
        var em = ps.emission; em.rateOverTime = 7f * Mathf.Sqrt(k);
        var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = 0.03f;
        var size = ps.sizeOverLifetime; size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 2.6f)));
        Fade(ps, 0.7f);
        Noise(ps, 0.06f);
        ps.Play();
        var stop = ps.gameObject.AddComponent<StopAfter>(); stop.seconds = 5f;
    }

    // ---------- helpers ----------
    static ParticleSystem Make(string name, Vector3 p, Vector3 dir, float destroyAfter)
    {
        var go = new GameObject(name);
        go.transform.SetPositionAndRotation(p, Quaternion.LookRotation(dir.sqrMagnitude > 1e-6f ? -dir.normalized : Vector3.up));
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = false;
        main.duration = 0.2f;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = Mat();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingFudge = -5f;
        UnityEngine.Object.Destroy(go, destroyAfter + 6f);
        return ps;
    }

    static void Fade(ParticleSystem ps, float peak)
    {
        var col = ps.colorOverLifetime; col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.8f, 0.75f, 0.75f), 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(peak, 0.08f), new GradientAlphaKey(peak * 0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    static void Noise(ParticleSystem ps, float strength)
    {
        var n = ps.noise; n.enabled = true; n.strength = strength; n.frequency = 0.6f; n.scrollSpeed = 0.2f; n.damping = true;
    }

    // Soft round puff, transparent, unlit (URP particle shader), made once.
    static Material Mat()
    {
        if (mat != null) return mat;
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        mat = new Material(sh) { name = "Blood (runtime)" };
        const int N = 64;
        var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "Blood Puff" };
        var px = new Color32[N * N];
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // Soft edge with a little lumpiness so the cloud isn't a perfect disc.
                float lump = 0.85f + 0.15f * Mathf.Sin(Mathf.Atan2(dy, dx) * 5f + d * 7f);
                float a = Mathf.Clamp01(1f - d / lump);
                a = a * a * (3f - 2f * a);
                px[y * N + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px); tex.Apply();
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
        mat.mainTexture = tex;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        // Transparent, alpha blended, no depth writes.
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return mat;
    }
}

/// <summary>Stops a looping particle system after a while (it then fades out and is destroyed).</summary>
public class StopAfter : MonoBehaviour
{
    public float seconds = 5f;
    float t;
    void Update()
    {
        t += Time.deltaTime;
        if (t < seconds) return;
        var ps = GetComponent<ParticleSystem>();
        if (ps != null) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        transform.SetParent(null, true);   // the trail stays where it is if the fish is picked up
        enabled = false;
        Destroy(gameObject, 4f);
    }
}
