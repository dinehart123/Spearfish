using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerLook : MonoBehaviour
{
    public Transform playerCamera;
    public float sensitivity = 0.001f;
    public float x_sensitivity = 4.25f;

    public float y_sensitivity = 4.25f;

    /// <summary>Extra multiplier on mouse look, set by other systems (e.g. 0.75 while aiming the speargun). Not saved.</summary>
    [System.NonSerialized] public float sensitivityMultiplier = 1f;

    [Header("Free Look (hold Alt)")]
    [Tooltip("While Alt is held your body keeps swimming the way it was going, and you can look this many degrees around from where you were facing when you pressed it. 250 = 125 to the left and 125 to the right.")]
    public float freeLookRange = 250f;
    [Tooltip("How long (seconds) the view takes to swing back to straight ahead after you let go of Alt. It starts and ends gently. Higher = slower.")]
    public float recenterTime = 0.45f;
    [Tooltip("The last this many degrees before the limit slow your turning down gradually, instead of stopping at a wall. Higher = a longer, gentler slow-down.")]
    public float limitSoftZone = 50f;

    private float verticalRotation;
    private float freeYaw;
    private float freeYawVelocity;

    /// <summary>True while Alt is held: the camera is free and movement is locked to what it was.</summary>
    public bool IsFreeLooking { get; private set; }

    private void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Update()
    {
        if (Mouse.current == null)
            return;

        if (Keyboard.current.escapeKey.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        if (Cursor.lockState != CursorLockMode.Locked)
        {
            IsFreeLooking = false;
            return;
        }

        IsFreeLooking = Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed;

        Vector2 mouseInput = Mouse.current.delta.ReadValue();

        float mouseX = mouseInput.x * sensitivity * x_sensitivity * sensitivityMultiplier;
        float mouseY = mouseInput.y * sensitivity * y_sensitivity * sensitivityMultiplier;

        if (IsFreeLooking)
        {
            // The body does not turn; only the camera does, within the allowed range.
            float half = Mathf.Max(0f, freeLookRange) * 0.5f;

            // Turning toward the limit gets slower and slower as you get close to it.
            bool towardLimit = (mouseX > 0f && freeYaw > 0f) || (mouseX < 0f && freeYaw < 0f);
            if (towardLimit)
            {
                float remaining = Mathf.Max(0f, half - Mathf.Abs(freeYaw));
                float t = Mathf.Clamp01(remaining / Mathf.Max(1f, limitSoftZone));
                mouseX *= Mathf.SmoothStep(0.05f, 1f, t);
            }

            freeYaw = Mathf.Clamp(freeYaw + mouseX, -half, half);
            freeYawVelocity = 0f;
        }
        else
        {
            transform.Rotate(Vector3.up * mouseX);

            // Swing the camera back to straight ahead, easing in and out.
            freeYaw = Mathf.SmoothDamp(freeYaw, 0f, ref freeYawVelocity, Mathf.Max(0.01f, recenterTime));
            if (Mathf.Abs(freeYaw) < 0.02f)
            {
                freeYaw = 0f;
                freeYawVelocity = 0f;
            }
        }

        verticalRotation -= mouseY;
        verticalRotation = Mathf.Clamp(verticalRotation, -89f, 89f);

        playerCamera.localRotation =
            Quaternion.Euler(verticalRotation, freeYaw, 0f);
    }
}
