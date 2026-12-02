using UnityEngine;

/// <summary>Gently pulsing glow for an anglerfish lure (put on a child with a Light). Each fish pulses at its own pace.</summary>
[RequireComponent(typeof(Light))]
public class FishLure : MonoBehaviour
{
    public float baseIntensity = 4f;
    [Range(0f, 1f)] public float pulseAmount = 0.35f;
    public float pulseSpeed = 1.2f;
    [Tooltip("Occasional quick flicker, like the angler is luring something.")]
    [Range(0f, 1f)] public float flicker = 0.15f;

    Light lightSource;
    float seed;

    void Awake()
    {
        lightSource = GetComponent<Light>();
        seed = Random.value * 100f;
    }

    void Update()
    {
        float t = Time.time * pulseSpeed + seed;
        float k = 1f - pulseAmount * (0.5f + 0.5f * Mathf.Sin(t));
        k *= 1f - flicker * Mathf.Clamp01(Mathf.PerlinNoise(seed, Time.time * 6f) * 2f - 0.9f) * 4f;
        lightSource.intensity = baseIntensity * Mathf.Clamp01(k);
    }
}
