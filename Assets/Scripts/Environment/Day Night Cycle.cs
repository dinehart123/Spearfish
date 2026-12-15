using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Day/night cycle. Put it on the scene's Directional Light.
///
/// One light plays both parts: it is the sun during the day and the moon at night. After sunset the light stays
/// the sun while it sinks below the horizon (twilight), so the sky and the Shaped Clouds draw a real dusk glow on
/// the correct side. It only becomes the moon once the sky is dark, and the moon then fades in, so the switch can't
/// be seen. Sunrise is the same in reverse. Keeping a single main light means the ocean, the clouds, shadows and
/// UnderwaterEffectRealistic all keep working at night.
///
/// Night is darker but stays playable: moonlight, a floor of blue ambient light, and underwater water that gets
/// dimmer rather than black. Tune the "Moon" and "Underwater" settings if nights are too dark or too bright.
///
/// Day Percent / Night Percent set how much of the day is full daylight and full night (the rest is dusk and dawn).
/// Underwater Night Visibility sets how far you can see underwater at the peak of the night.
///
/// To test: in Play mode, drag Time Of Day, or use the component's ⋮ menu (Jump To Noon / Sunset / Midnight / Sunrise).
/// Other scripts can read DayNightCycle.Instance.IsNight (for night-only fish, predators and so on).
/// </summary>
[DefaultExecutionOrder(-100)]
[RequireComponent(typeof(Light))]
public class DayNightCycle : MonoBehaviour
{
    public static DayNightCycle Instance { get; private set; }

    [Header("Time")]
    [Tooltip("Hour of the day, 0 to 24. 12 = noon, 0 = midnight. Sunrise and sunset fall at about 5:15 and 18:45 with the default Day / Night Percent.")]
    [Range(0f, 24f)] public float timeOfDay = 8f;
    [Tooltip("Real minutes for one full day and night")]
    public float dayLengthMinutes = 12f;
    [Tooltip("Share of the day (percent) that is full daylight. The rest of the day is dusk, dawn and night.")]
    [Range(10f, 80f)] public float dayPercent = 46f;
    [Tooltip("Share of the day (percent) that is full night. Whatever is left over (100 - Day - Night) is split between dusk and dawn.")]
    [Range(10f, 80f)] public float nightPercent = 36f;
    [Tooltip("Stop the clock (the current time of day is kept)")]
    public bool paused = false;
    [Tooltip("Compass direction (degrees) the sun travels along. Taken from the light's rotation when the component is added.")]
    public float sunAzimuth = -30f;
    [Tooltip("How far the moon's path is turned away from the sun's")]
    public float moonAzimuthOffset = 25f;

    [Header("Sun")]
    public float sunIntensity = 1f;
    public Color sunColor = new Color(1f, 0.957f, 0.839f, 1f);
    [Tooltip("Sun color when it's low in the sky")]
    public Color sunsetColor = new Color(1f, 0.55f, 0.3f, 1f);

    [Header("Twilight (dusk and dawn)")]
    [Tooltip("How far (degrees) the sun sinks below the horizon before it is fully night. Bigger = longer dusk and dawn.")]
    [Range(4f, 30f)] public float twilightDepth = 14f;
    [Tooltip("Brightness of the warm light when the sun touches the horizon, as a fraction of Sun Intensity. It fades to nothing as twilight ends.")]
    [Range(0f, 1f)] public float horizonLightAmount = 0.25f;
    [Tooltip("Color the last light turns as the sun sinks below the horizon")]
    public Color twilightLightColor = new Color(0.85f, 0.42f, 0.45f, 1f);
    [Tooltip("Ambient light at the height of twilight: blue-purple overhead, warm toward the horizon")]
    public Color twilightSky = new Color(0.30f, 0.28f, 0.45f, 1f);
    public Color twilightHorizon = new Color(0.50f, 0.34f, 0.30f, 1f);
    public Color twilightGround = new Color(0.12f, 0.10f, 0.12f, 1f);

    [Header("Moon (night visibility)")]
    [Tooltip("Brightness of the moonlight. Raise it if nights are too dark to play.")]
    public float moonIntensity = 0.5f;
    public Color moonColor = new Color(0.62f, 0.72f, 1f, 1f);
    [Range(0f, 1f)] public float moonShadowStrength = 0.6f;

    [Header("Ambient Light (fills in the shadows)")]
    public Color daySky = new Color(0.60f, 0.68f, 0.78f, 1f);
    public Color dayHorizon = new Color(0.42f, 0.47f, 0.52f, 1f);
    public Color dayGround = new Color(0.22f, 0.22f, 0.20f, 1f);
    [Tooltip("Raise these if shadows at night are too black")]
    public Color nightSky = new Color(0.10f, 0.13f, 0.22f, 1f);
    public Color nightHorizon = new Color(0.07f, 0.09f, 0.15f, 1f);
    public Color nightGround = new Color(0.04f, 0.045f, 0.06f, 1f);

    [Header("Underwater")]
    [Tooltip("How bright the water is at night compared to the day. UnderwaterEffectRealistic multiplies its water colors by this. Too low and night dives become unplayable.")]
    [Range(0.05f, 1f)] public float underwaterNightBrightness = 0.55f;
    [Tooltip("How far you can see underwater at the darkest part of the night, compared to the day (0.4 = 40%). It fades in and out through dusk and dawn. UnderwaterEffectRealistic multiplies its visibility by this.")]
    [Range(0.1f, 1f)] public float underwaterNightVisibility = 0.4f;

    [Header("Sky")]
    [Tooltip("Brightness of the sky at night (the daytime value comes from the skybox material)")]
    public float nightSkyExposure = 0.08f;
    public Color nightSkyTint = new Color(0.15f, 0.22f, 0.45f, 1f);
    [Tooltip("Seconds between refreshes of the sky reflection that the ocean mirrors. 0 = never.")]
    public float reflectionUpdateInterval = 2f;

    /// <summary>True between sunset and sunrise.</summary>
    public bool IsNight { get; private set; }
    /// <summary>0 at night, 1 in full daylight, in between during twilight.</summary>
    public float DaylightAmount { get; private set; } = 1f;
    /// <summary>Multiplier for underwater colors: 1 by day, underwaterNightBrightness at night.</summary>
    public float UnderwaterBrightness => Mathf.Lerp(underwaterNightBrightness, 1f, DaylightAmount);
    /// <summary>Multiplier for underwater visibility distance: 1 by day, underwaterNightVisibility at the peak of the night.</summary>
    public float UnderwaterVisibility => Mathf.Lerp(underwaterNightVisibility, 1f, DaylightAmount);

    // What this script set above water this frame. Underwater effects fade from these and return to them.
    public float SurfaceLightIntensity { get; private set; }
    public Color SurfaceLightColor { get; private set; }
    public Color SurfaceAmbientSky { get; private set; }

    // How far (in sun height) the moon takes to fade in after the switch, about 9 degrees.
    const float MoonFadeIn = 0.15f;

    static readonly int ExposureId = Shader.PropertyToID("_Exposure");
    static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");

    Light lightSource;
    Material skyInstance, originalSky;
    float daySkyExposure;
    Color daySkyTint;
    float nextReflectionUpdate;

    // Saved so everything goes back to how it was when the component is turned off.
    Quaternion origRotation;
    float origIntensity, origShadowStrength;
    Color origColor;
    AmbientMode origAmbientMode;
    Color origAmbientSky, origAmbientEquator, origAmbientGround;
    Light origSun;

    void Reset()
    {
        var l = GetComponent<Light>();
        sunAzimuth = transform.eulerAngles.y;
        if (l != null) { sunColor = l.color; sunIntensity = l.intensity; }
    }

    void OnEnable()
    {
        Instance = this;
        lightSource = GetComponent<Light>();

        origRotation = transform.rotation;
        origIntensity = lightSource.intensity;
        origColor = lightSource.color;
        origShadowStrength = lightSource.shadowStrength;
        origAmbientMode = RenderSettings.ambientMode;
        origAmbientSky = RenderSettings.ambientSkyColor;
        origAmbientEquator = RenderSettings.ambientEquatorColor;
        origAmbientGround = RenderSettings.ambientGroundColor;
        origSun = RenderSettings.sun;

        RenderSettings.sun = lightSource;

        // Work on a copy of the sky material so the real asset (and git) is never changed.
        originalSky = RenderSettings.skybox;
        if (originalSky != null)
        {
            skyInstance = new Material(originalSky) { name = originalSky.name + " (day/night)" };
            RenderSettings.skybox = skyInstance;
            daySkyExposure = skyInstance.HasProperty(ExposureId) ? skyInstance.GetFloat(ExposureId) : 1f;
            daySkyTint = skyInstance.HasProperty(SkyTintId) ? skyInstance.GetColor(SkyTintId) : Color.white;
        }

        nextReflectionUpdate = 0f;
        Apply();
    }

    void OnDisable()
    {
        transform.rotation = origRotation;
        lightSource.intensity = origIntensity;
        lightSource.color = origColor;
        lightSource.shadowStrength = origShadowStrength;
        RenderSettings.ambientMode = origAmbientMode;
        RenderSettings.ambientSkyColor = origAmbientSky;
        RenderSettings.ambientEquatorColor = origAmbientEquator;
        RenderSettings.ambientGroundColor = origAmbientGround;
        RenderSettings.sun = origSun;
        if (RenderSettings.skybox == skyInstance) RenderSettings.skybox = originalSky;
        if (skyInstance != null) Destroy(skyInstance);
        skyInstance = null;
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!paused && dayLengthMinutes > 0f)
        {
            timeOfDay += 24f * Time.deltaTime / (dayLengthMinutes * 60f);
            timeOfDay = Mathf.Repeat(timeOfDay, 24f);
        }
        Apply();
    }

    void Apply()
    {
        // 6:00 -> 0 degrees (horizon), 12:00 -> 90 (overhead), 18:00 -> 180, 0:00 -> -90 (below the ground).
        float elevation = ClockToSunHour(timeOfDay) / 24f * 360f - 90f;
        float h = Mathf.Sin(elevation * Mathf.Deg2Rad);              // sun height: 1 overhead, 0 on the horizon, -1 below
        float twilightEnd = -Mathf.Sin(twilightDepth * Mathf.Deg2Rad); // sun height where twilight is over

        // Three weights that always add up to 1. Twilight peaks when the sun is on the horizon.
        float day = Smooth(0f, 0.3f, h);
        float night = 1f - Smooth(twilightEnd, 0f, h);
        float twilight = 1f - day - night;

        IsNight = h < 0f;
        DaylightAmount = Mathf.Clamp01(day + 0.5f * twilight);

        Color lightColor;
        float lightIntensity;
        if (h >= twilightEnd)
        {
            // Sun, including while it is below the horizon during twilight, so the sky and clouds glow on the right side.
            transform.rotation = Quaternion.Euler(elevation, sunAzimuth, 0f);
            if (h >= 0f)
            {
                float lowSun = 1f - Smooth(0.05f, 0.4f, h);
                lightColor = Color.Lerp(sunColor, sunsetColor, lowSun);
                lightIntensity = sunIntensity * Mathf.Lerp(horizonLightAmount, 1f, day);
            }
            else
            {
                float sink = Smooth(0f, twilightEnd, h);   // 0 on the horizon, 1 at the end of twilight
                lightColor = Color.Lerp(sunsetColor, twilightLightColor, sink);
                lightIntensity = sunIntensity * horizonLightAmount * (1f - sink);
            }
            // No shadows once the light comes from below the horizon.
            lightSource.shadowStrength = origShadowStrength * Smooth(-0.03f, 0.02f, h);
        }
        else
        {
            // Moon: opposite the sun, overhead at midnight. It starts at zero where the sun's light ended, then fades in.
            transform.rotation = Quaternion.Euler(elevation + 180f, sunAzimuth + moonAzimuthOffset, 0f);
            lightColor = moonColor;
            lightIntensity = moonIntensity * Smooth(twilightEnd, twilightEnd - MoonFadeIn, h);
            lightSource.shadowStrength = moonShadowStrength;
        }
        lightSource.color = lightColor;
        lightSource.intensity = lightIntensity;

        Color ambientSky = daySky * day + twilightSky * twilight + nightSky * night;
        ambientSky.a = 1f;
        Color ambientHorizon = dayHorizon * day + twilightHorizon * twilight + nightHorizon * night;
        ambientHorizon.a = 1f;
        Color ambientGround = dayGround * day + twilightGround * twilight + nightGround * night;
        ambientGround.a = 1f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambientSky;
        RenderSettings.ambientEquatorColor = ambientHorizon;
        RenderSettings.ambientGroundColor = ambientGround;

        SurfaceLightIntensity = lightIntensity;
        SurfaceLightColor = lightColor;
        SurfaceAmbientSky = ambientSky;

        if (skyInstance != null)
        {
            float exposure;
            if (h >= twilightEnd)
            {
                // The sky shader darkens itself as the sun sinks; this just brings it down to the night level by the end of twilight.
                exposure = Mathf.Lerp(daySkyExposure, nightSkyExposure, night);
            }
            else
            {
                // Right after the switch the shader treats the moon as a low sun, so start from black and fade in with the moon.
                exposure = nightSkyExposure * Smooth(twilightEnd, twilightEnd - MoonFadeIn, h);
            }
            if (skyInstance.HasProperty(ExposureId)) skyInstance.SetFloat(ExposureId, exposure);
            if (skyInstance.HasProperty(SkyTintId)) skyInstance.SetColor(SkyTintId, Color.Lerp(daySkyTint, nightSkyTint, night));
        }

        if (Application.isPlaying && reflectionUpdateInterval > 0f && Time.time >= nextReflectionUpdate)
        {
            DynamicGI.UpdateEnvironment();
            nextReflectionUpdate = Time.time + reflectionUpdateInterval;
        }
    }

    // The sun moves at an even pace on its own clock ("sun hour"). The game clock (timeOfDay) is stretched against it so that
    // full daylight takes Day Percent of the day and full night takes Night Percent. With dayPercent and nightPercent at the
    // natural values this is a straight line (the old behaviour).
    //   game clock anchors: night ends / day starts / day ends / night starts
    //   sun-hour anchors:   same four moments on the sun's even clock
    void ClockAnchors(float[] game, float[] sun)
    {
        float dayH = Mathf.Clamp(dayPercent, 5f, 90f) / 100f * 24f;
        float nightH = Mathf.Clamp(nightPercent, 5f, 90f) / 100f * 24f;
        float maxTotal = 24f - 0.5f;                    // always leave a little room for dusk and dawn
        float total = dayH + nightH;
        if (total > maxTotal) { dayH *= maxTotal / total; nightH *= maxTotal / total; }

        game[0] = 0f;
        game[1] = nightH * 0.5f;                        // full night ends
        game[2] = 12f - dayH * 0.5f;                    // full day starts
        game[3] = 12f + dayH * 0.5f;                    // full day ends
        game[4] = 24f - nightH * 0.5f;                  // full night starts
        game[5] = 24f;

        float nightEnd = (90f - twilightDepth) / 15f;                              // sun height reaches -sin(twilightDepth)
        float dayStart = (Mathf.Asin(0.3f) * Mathf.Rad2Deg + 90f) / 15f;           // sun height reaches 0.3
        sun[0] = 0f; sun[1] = nightEnd; sun[2] = dayStart;
        sun[3] = 24f - dayStart; sun[4] = 24f - nightEnd; sun[5] = 24f;
    }

    static float MapPiecewise(float x, float[] from, float[] to)
    {
        for (int i = 0; i < from.Length - 1; i++)
        {
            if (x <= from[i + 1] || i == from.Length - 2)
            {
                float span = from[i + 1] - from[i];
                float t = span > 0.0001f ? Mathf.Clamp01((x - from[i]) / span) : 0f;
                return Mathf.Lerp(to[i], to[i + 1], t);
            }
        }
        return x;
    }

    float ClockToSunHour(float clock)
    {
        var game = new float[6]; var sun = new float[6];
        ClockAnchors(game, sun);
        return MapPiecewise(Mathf.Repeat(clock, 24f), game, sun);
    }

    float SunHourToClock(float sunHour)
    {
        var game = new float[6]; var sun = new float[6];
        ClockAnchors(game, sun);
        return MapPiecewise(sunHour, sun, game);
    }

    static float Smooth(float from, float to, float x) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, x));

    [ContextMenu("Jump To Sunrise")] void JumpToSunrise() { timeOfDay = SunHourToClock(5.2f); }
    [ContextMenu("Jump To Noon")] void JumpToNoon() { timeOfDay = 12f; }
    [ContextMenu("Jump To Sunset")] void JumpToSunset() { timeOfDay = SunHourToClock(17.6f); }
    [ContextMenu("Jump To Midnight")] void JumpToMidnight() { timeOfDay = 0f; }
}
