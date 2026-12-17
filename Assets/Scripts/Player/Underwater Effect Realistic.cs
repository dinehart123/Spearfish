using UnityEngine;
using UnityEngine.UI;
using HardArtcore.ShoreLine;

/// <summary>
/// A second underwater look, kept separate from UnderwaterEffect so you can switch between them
/// (Spearfish menu > Underwater Effect). Only one of the two should be enabled at a time.
///
/// What it does differently:
///  - The fog color and the background are the same color, so there is no dark seam at the horizon.
///  - The water color gets darker and bluer with depth (like light being absorbed), not just denser fog.
///  - Visibility distance is a number in meters: shallow water is clear, deeper water is murkier.
///  - The background is a gradient: brighter water looking up toward the light, darker looking down.
///  - Sunlight gets dimmer and bluer with depth, and the ambient light follows the water color.
/// </summary>
public class UnderwaterEffectRealistic : MonoBehaviour
{
    [Header("References")]
    public Transform playerCamera;
    [Tooltip("Optional. A full-screen UI image used as a very light color wash.")]
    public Image underwaterOverlay;
    public WaterSurface water;
    public float waterSurfaceY = 0f;
    [Tooltip("Optional. Found automatically (the scene's sun) if empty.")]
    public Light sunLight;

    [Header("Transition")]
    [Tooltip("The effect starts this many meters before the camera is really under the waves, so wave peaks don't pop")]
    public float waveSafetyMargin = 1.5f;
    public float transitionSpeed = 2f;

    [Header("Water Color")]
    [Tooltip("Color of the water in the distance when you are near the surface")]
    public Color shallowColor = new Color(0.06f, 0.42f, 0.50f, 1f);
    [Tooltip("Color of the water in the distance when you are deep. Don't make it pure black or the game gets unreadable.")]
    public Color deepColor = new Color(0.01f, 0.08f, 0.17f, 1f);
    [Tooltip("Depth (meters) where the water has gone about two thirds of the way from shallow to deep color")]
    public float colorFadeDepth = 60f;

    [Header("Visibility")]
    [Tooltip("How far (meters) you can see near the surface before things fade into the water color")]
    public float shallowVisibility = 80f;
    [Tooltip("How far you can see when deep")]
    public float deepVisibility = 35f;
    [Tooltip("Depth (meters) where visibility has gone about two thirds of the way from shallow to deep")]
    public float visibilityFadeDepth = 80f;

    [Header("Light From Above")]
    [Tooltip("Water looking up is this much brighter than the horizon (1 = same)")]
    public float lookingUpBrightness = 1.8f;
    [Tooltip("Water looking down is this much of the horizon brightness (1 = same)")]
    [Range(0.1f, 1f)] public float lookingDownBrightness = 0.5f;
    [Range(0.1f, 1f)] public float gradientSoftness = 0.7f;

    [Header("Sunlight And Ambient")]
    public bool adjustLighting = true;
    [Tooltip("Depth (meters) where the sun has faded about two thirds of the way")]
    public float sunFadeDepth = 45f;
    [Range(0f, 1f)] public float minimumSunFraction = 0.15f;
    public Color deepSunColor = new Color(0.25f, 0.55f, 1f, 1f);
    [Tooltip("Depth (meters) where the sun's color is about two thirds of the way to the deep color (red light dies first)")]
    public float sunColorShiftDepth = 25f;
    [Tooltip("Brightness of the flat ambient light, as a fraction of the water color")]
    [Range(0f, 2f)] public float ambientStrength = 0.8f;

    [Header("Overlay")]
    [Tooltip("Strength of the color wash over the screen. Keep it low; fog does most of the work.")]
    [Range(0f, 1f)] public float overlayOpacity = 0.12f;

    Camera cam;
    Skybox cameraSkybox;
    Material skyMaterial;
    float blend;
    float waterLight = 1f; // 1 by day, lower at night (from DayNightCycle)
    float waterVisibility = 1f; // 1 by day, lower at night (from DayNightCycle)
    bool skyActive;

    // Saved so everything can be put back exactly
    Material origSkybox;
    bool origCameraSkyboxEnabled;
    Material origCameraSkyboxMaterial;
    CameraClearFlags origClearFlags;
    Color origBackground;
    bool origFog;
    Color origFogColor;
    FogMode origFogMode;
    float origFogDensity, origFogStart, origFogEnd;
    UnityEngine.Rendering.AmbientMode origAmbientMode;
    Color origAmbientLight;
    float origSunIntensity;
    Color origSunColor;
    bool savedState;

    void OnEnable()
    {
        if (playerCamera == null && Camera.main != null) playerCamera = Camera.main.transform;
        if (water == null) water = FindFirstObjectByType<WaterSurface>();
        if (playerCamera != null)
        {
            cam = playerCamera.GetComponent<Camera>();
            cameraSkybox = playerCamera.GetComponent<Skybox>();
        }
        if (sunLight == null) sunLight = RenderSettings.sun != null ? RenderSettings.sun : FindDirectionalLight();

        SaveState();

        var shader = Shader.Find("Spearfish/Underwater Gradient Sky");
        if (shader != null) skyMaterial = new Material(shader) { name = "Underwater Gradient Sky (runtime)" };
        else Debug.LogWarning("UnderwaterEffectRealistic: shader 'Spearfish/Underwater Gradient Sky' not found, so the background will be a flat color.");

        SetOverlayAlpha(0f);
    }

    void OnDisable()
    {
        RestoreEverything();
        SetOverlayAlpha(0f);
        if (skyMaterial != null) Destroy(skyMaterial);
        skyMaterial = null;
        blend = 0f;
        savedState = false;
    }

    void Update()
    {
        if (playerCamera == null) return;

        float surfaceY = water != null ? water.SampleHeight(playerCamera.position) : waterSurfaceY;
        float actualDepth = surfaceY - playerCamera.position.y;
        float fogDepth = actualDepth + waveSafetyMargin;

        float target = fogDepth > 0f ? Mathf.SmoothStep(0f, 1f, Mathf.Lerp(0.15f, 1f, Mathf.Clamp01(fogDepth / 40f))) : 0f;
        blend = Mathf.MoveTowards(blend, target, transitionSpeed * Time.deltaTime);

        float depth = Mathf.Max(0f, actualDepth);
        float colorT = 1f - Mathf.Exp(-depth / Mathf.Max(1f, colorFadeDepth));
        float visT = 1f - Mathf.Exp(-depth / Mathf.Max(1f, visibilityFadeDepth));

        Color horizon = Color.Lerp(shallowColor, deepColor, colorT);

        // With a day/night cycle, the light above water changes every frame: fade from it and return to it,
        // and make the water darker (not black) at night.
        var dayNight = DayNightCycle.Instance;
        if (dayNight != null)
        {
            origSunIntensity = dayNight.SurfaceLightIntensity;
            origSunColor = dayNight.SurfaceLightColor;
            origAmbientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            origAmbientLight = dayNight.SurfaceAmbientSky;
            waterLight = dayNight.UnderwaterBrightness;
            waterVisibility = dayNight.UnderwaterVisibility;
        }
        else { waterLight = 1f; waterVisibility = 1f; }

        // Goggles and masks (and the skill tree) let you see farther; a head lamp wins back part of what the night takes away.
        var stats = PlayerStats.Instance;
        if (stats != null)
        {
            waterVisibility += (1f - waterVisibility) * Mathf.Clamp01(stats.NightLampRestore);
            waterVisibility *= stats.VisibilityMultiplier;
        }
        horizon *= waterLight;
        horizon.a = 1f;

        if (blend > 0.01f)
        {
            ApplyFog(horizon, Mathf.Lerp(shallowVisibility, deepVisibility, visT) * waterVisibility);
            if (adjustLighting) ApplyLighting(horizon, depth);
        }
        else
        {
            RestoreFogAndLighting();
        }

        UpdateSky(actualDepth, horizon);
        UpdateOverlay(horizon);
    }

    void ApplyFog(Color color, float visibility)
    {
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogColor = color;
        // Exponential fog keeps exp(-density * distance) of a thing's own color. At 'visibility' meters only ~2% is left.
        float target = 3.912f / Mathf.Max(1f, visibility);
        RenderSettings.fogDensity = Mathf.Lerp(origFogDensity, target, blend);
    }

    void ApplyLighting(Color water, float depth)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        Color ambient = water * ambientStrength;
        ambient.a = 1f;
        RenderSettings.ambientLight = Color.Lerp(origAmbientLight, ambient, blend);

        if (sunLight != null)
        {
            float fade = 1f - Mathf.Exp(-depth / Mathf.Max(1f, sunFadeDepth));
            float fraction = Mathf.Lerp(1f, minimumSunFraction, fade);
            float colorShift = 1f - Mathf.Exp(-depth / Mathf.Max(1f, sunColorShiftDepth));
            sunLight.intensity = Mathf.Lerp(origSunIntensity, origSunIntensity * fraction, blend);
            sunLight.color = Color.Lerp(origSunColor, Color.Lerp(origSunColor, deepSunColor, colorShift), blend);
        }
    }

    void UpdateSky(float actualDepth, Color horizon)
    {
        if (!skyActive && actualDepth > 0.05f)
        {
            skyActive = true;
            if (cam != null) cam.clearFlags = skyMaterial != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            if (skyMaterial != null)
            {
                RenderSettings.skybox = skyMaterial;
                if (cameraSkybox != null) { cameraSkybox.material = skyMaterial; cameraSkybox.enabled = true; }
            }
        }
        else if (skyActive && actualDepth < -0.05f)
        {
            skyActive = false;
            RestoreSky();
        }

        if (!skyActive) return;

        if (skyMaterial != null)
        {
            skyMaterial.SetColor("_HorizonColor", horizon);
            skyMaterial.SetColor("_TopColor", Brighten(horizon, lookingUpBrightness, shallowColor * waterLight));
            skyMaterial.SetColor("_BottomColor", horizon * lookingDownBrightness);
            skyMaterial.SetFloat("_Softness", gradientSoftness);
        }
        else if (cam != null)
        {
            cam.backgroundColor = horizon;
        }
    }

    // Looking up you see the lit water above you: brighter and a bit more like the shallow color.
    static Color Brighten(Color c, float factor, Color toward)
    {
        Color r = c * factor;
        r = Color.Lerp(r, new Color(toward.r * 1.2f, toward.g * 1.2f, toward.b * 1.2f), 0.15f);
        r.r = Mathf.Min(r.r, 1f); r.g = Mathf.Min(r.g, 1f); r.b = Mathf.Min(r.b, 1f);
        r.a = 1f;
        return r;
    }

    void UpdateOverlay(Color horizon)
    {
        if (underwaterOverlay == null) return;
        Color c = horizon;
        c.a = overlayOpacity * blend;
        underwaterOverlay.color = c;
    }

    void SetOverlayAlpha(float a)
    {
        if (underwaterOverlay == null) return;
        Color c = underwaterOverlay.color;
        c.a = a;
        underwaterOverlay.color = c;
    }

    // ---------- Save / restore ----------

    void SaveState()
    {
        origSkybox = RenderSettings.skybox;
        origFog = RenderSettings.fog;
        origFogColor = RenderSettings.fogColor;
        origFogMode = RenderSettings.fogMode;
        origFogDensity = RenderSettings.fogDensity;
        origFogStart = RenderSettings.fogStartDistance;
        origFogEnd = RenderSettings.fogEndDistance;
        origAmbientMode = RenderSettings.ambientMode;
        origAmbientLight = RenderSettings.ambientLight;
        if (cam != null) { origClearFlags = cam.clearFlags; origBackground = cam.backgroundColor; }
        if (cameraSkybox != null) { origCameraSkyboxEnabled = cameraSkybox.enabled; origCameraSkyboxMaterial = cameraSkybox.material; }
        if (sunLight != null) { origSunIntensity = sunLight.intensity; origSunColor = sunLight.color; }
        savedState = true;
    }

    void RestoreFogAndLighting()
    {
        if (!savedState) return;
        RenderSettings.fog = origFog;
        RenderSettings.fogColor = origFogColor;
        RenderSettings.fogMode = origFogMode;
        RenderSettings.fogDensity = origFogDensity;
        RenderSettings.fogStartDistance = origFogStart;
        RenderSettings.fogEndDistance = origFogEnd;
        RenderSettings.ambientMode = origAmbientMode;
        RenderSettings.ambientLight = origAmbientLight;
        if (sunLight != null) { sunLight.intensity = origSunIntensity; sunLight.color = origSunColor; }
    }

    void RestoreSky()
    {
        if (!savedState) return;
        RenderSettings.skybox = origSkybox;
        if (cameraSkybox != null) { cameraSkybox.material = origCameraSkyboxMaterial; cameraSkybox.enabled = origCameraSkyboxEnabled; }
        if (cam != null) { cam.clearFlags = origClearFlags; cam.backgroundColor = origBackground; }
    }

    void RestoreEverything()
    {
        RestoreFogAndLighting();
        skyActive = false;
        RestoreSky();
    }

    static Light FindDirectionalLight()
    {
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) return l;
        return null;
    }
}
