using UnityEngine;
using HardArtcore.ShoreLine;

[RequireComponent(typeof(AudioSource))]
public class OceanAmbience : MonoBehaviour
{
    public Transform playerCamera;
    public WaterSurface water;

    [Header("Fallback Water Height")]
    public float waterSurfaceY = 0f;

    [Header("Volume")]
    [Range(0f, 1f)]
    public float surfaceVolume = 0.6f;

    [Range(0f, 1f)]
    public float underwaterVolume = 0f;

    public float fadeDepth = 2f;
    public float fadeSpeed = 1.5f;

    private AudioSource audioSource;
    private float currentVolume;
    private bool followMainCamera;

    private void Start()
    {
        // Follow whichever camera is active, since the menu
        // camera is active first and the player camera after.
        followMainCamera = playerCamera == null;
        UpdatePlayerCamera();

        if (water == null)
            water = FindObjectOfType<WaterSurface>();

        audioSource = GetComponent<AudioSource>();
        audioSource.loop = true;
        audioSource.spatialBlend = 0f;

        currentVolume = GetTargetVolume();
        audioSource.volume = currentVolume;

        if (!audioSource.isPlaying)
            audioSource.Play();
    }

    private void Update()
    {
        UpdatePlayerCamera();

        if (playerCamera == null)
            return;

        currentVolume = Mathf.MoveTowards(
            currentVolume,
            GetTargetVolume(),
            fadeSpeed * Time.deltaTime
        );

        audioSource.volume = currentVolume;
    }

    private void UpdatePlayerCamera()
    {
        if (!followMainCamera)
            return;

        Camera mainCamera = Camera.main;

        if (mainCamera != null)
            playerCamera = mainCamera.transform;
    }

    private float GetTargetVolume()
    {
        if (playerCamera == null)
            return surfaceVolume;

        // Depth below the wave. Negative while above the water.
        float depth =
            GetWaveHeight() -
            playerCamera.position.y;

        float depth01 =
            Mathf.Clamp01(
                depth / fadeDepth
            );

        return Mathf.Lerp(
            surfaceVolume,
            underwaterVolume,
            depth01
        );
    }

    private float GetWaveHeight()
    {
        if (water != null)
        {
            return water.SampleHeight(
                playerCamera.position
            );
        }

        return waterSurfaceY;
    }
}
