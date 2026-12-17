using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class PlayerMovement : MonoBehaviour
{
    public Transform playerCamera;

    [Header("Water")]
    public float waterSurfaceY = 0f;

    [Header("Swimming")]
    public float swimSpeed = 4f;
    public float sprintSpeed = 7f;
    public float verticalSpeed = 3f;
    public float acceleration = 10f;
    public float swimAboveWaterHeight = 1f;

    // Extra buffer prevents switching to walking at the peak.
    public float swimExitBuffer = 0.35f;

    [Header("Surface Gravity")]
    public float surfaceSlowdownDistance = 0.5f;
    public float surfaceGravity = 5f;

    [Header("Walking")]
    public float walkSpeed = 4f;
    public float gravity = -20f;
    public float jumpHeight = 1.5f;

    private CharacterController controller;
    private Vector3 currentVelocity;
    private float verticalVelocity;
    private bool swimming;

    private PlayerLook look;
    private bool wasFreeLooking;
    private Vector3 lastSwimVelocity;       // what you were asking for last frame
    private Vector3 lockedSwimVelocity;     // what you were asking for when Alt was pressed
    private Vector3 lastWalkDirection;
    private Vector3 lockedWalkDirection;

    private bool FreeLooking => look != null && look.IsFreeLooking;

    public bool IsSwimming => swimming;

    // Set every frame by CarryWeight (the fish you carry). Not saved, not shown in the Inspector.
    [System.NonSerialized] public float loadSpeedMultiplier = 1f;
    [System.NonSerialized] public float loadAscentMultiplier = 1f;
    [System.NonSerialized] public float loadSinkSpeed = 0f;

    // Set every frame by PlayerStats (gear, skills): 1 = normal.
    [System.NonSerialized] public float statSwimMultiplier = 1f;
    [System.NonSerialized] public float statSprintMultiplier = 1f;
    /// <summary>Set by TowControl: no sprinting while you tow a big fish.</summary>
    [System.NonSerialized] public bool sprintBlocked;
    [System.NonSerialized] public float statDescendMultiplier = 1f;

    /// <summary>Asking to swim somewhere this frame (used for oxygen use).</summary>
    public bool IsMoving { get; private set; }
    /// <summary>Sprint swimming this frame (used for oxygen use).</summary>
    public bool IsSprinting { get; private set; }
    private bool sprintHeld;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();

        if (playerCamera == null && Camera.main != null)
            playerCamera = Camera.main.transform;

        look = GetComponent<PlayerLook>();
        if (look == null)
            look = FindAnyObjectByType<PlayerLook>();

        if (playerCamera != null)
        {
            swimming =
                playerCamera.position.y < waterSurfaceY;
        }
    }

    private void Update()
    {
        if (Keyboard.current == null ||
            playerCamera == null)
        {
            return;
        }

        UpdateSwimmingState();
        IsMoving = false;
        IsSprinting = false;

        // Alt just pressed: remember how you were moving so it can carry on while you look around.
        bool free = FreeLooking;
        if (free && !wasFreeLooking)
        {
            lockedSwimVelocity = lastSwimVelocity;
            lockedWalkDirection = lastWalkDirection;
        }
        wasFreeLooking = free;

        if (swimming)
            Swim();
        else
            Walk();
    }

    private void UpdateSwimmingState()
    {
        float cameraY = playerCamera.position.y;

        if (!swimming &&
            cameraY < waterSurfaceY)
        {
            swimming = true;
            verticalVelocity = 0f;
        }

        float swimmingExitHeight =
            waterSurfaceY +
            swimAboveWaterHeight +
            swimExitBuffer;

        if (swimming &&
            cameraY > swimmingExitHeight)
        {
            swimming = false;

            // Preserve motion instead of abruptly stopping it.
            verticalVelocity = currentVelocity.y;
            currentVelocity = Vector3.zero;
        }
    }

    private void Swim()
    {
        Vector3 desiredVelocity;

        if (FreeLooking)
        {
            // Keep going exactly the way you were going (sprint included).
            desiredVelocity = lockedSwimVelocity;
        }
        else
        {
            float horizontal =
                Keyboard.current.aKey.isPressed ? -1f :
                Keyboard.current.dKey.isPressed ? 1f : 0f;

            float forward =
                Keyboard.current.wKey.isPressed ? 1f :
                Keyboard.current.sKey.isPressed ? -1f : 0f;

            bool sprinting = Keyboard.current.leftShiftKey.isPressed && !sprintBlocked;
            sprintHeld = sprinting;

            // W and S (sprinting or not) swim wherever you look, including up and down.
            // A and D strafe sideways along the ground plane.
            Vector3 direction =
                transform.right * horizontal +
                playerCamera.forward * forward;

            direction = Vector3.ClampMagnitude(
                direction,
                1f
            );

            float speed = sprinting
                ? sprintSpeed * statSprintMultiplier
                : swimSpeed * statSwimMultiplier;

            desiredVelocity =
                direction * speed;

            // Space swims up and Ctrl swims down (Alt is free look).
            bool movingUp =
                Keyboard.current.spaceKey.isPressed;

            bool movingDown =
                Keyboard.current.leftCtrlKey.isPressed;

            if (movingUp)
                desiredVelocity.y = Mathf.Max(desiredVelocity.y, verticalSpeed * statSwimMultiplier);
            else if (movingDown)
                desiredVelocity.y = Mathf.Min(desiredVelocity.y, -verticalSpeed);

            lastSwimVelocity = desiredVelocity;
        }

        // Going down is faster with diving weights (stats), however you swim down.
        if (desiredVelocity.y < 0f) desiredVelocity.y *= statDescendMultiplier;

        // Asking to swim somewhere (not just being pushed back down at the surface): this is what costs oxygen.
        IsMoving = desiredVelocity.sqrMagnitude > 0.04f;
        IsSprinting = IsMoving && sprintHeld;

        // Carrying fish: slower overall, much slower going up, and a slow sink unless you swim up.
        desiredVelocity.x *= loadSpeedMultiplier;
        desiredVelocity.z *= loadSpeedMultiplier;
        desiredVelocity.y *= desiredVelocity.y > 0f ? loadAscentMultiplier : loadSpeedMultiplier;
        if (!Keyboard.current.spaceKey.isPressed)
            desiredVelocity.y -= loadSinkSpeed;

        float maximumCameraY =
            waterSurfaceY + swimAboveWaterHeight;

        float distanceToMaximum =
            maximumCameraY - playerCamera.position.y;

        // Near the surface, swimming upward (by Space or by looking up while swimming) is slowed and pushed back.
        if (desiredVelocity.y > 0f &&
            distanceToMaximum < surfaceSlowdownDistance)
        {
            float closeness =
                1f - Mathf.Clamp01(
                    distanceToMaximum /
                    surfaceSlowdownDistance
                );

            desiredVelocity.y -=
                closeness * surfaceGravity;
        }

        if (distanceToMaximum < 0f)
        {
            desiredVelocity.y = -surfaceGravity;
        }

        currentVelocity = Vector3.MoveTowards(
            currentVelocity,
            desiredVelocity,
            acceleration * Time.deltaTime
        );

        controller.Move(
            currentVelocity * Time.deltaTime
        );
    }

    private void Walk()
    {
        float horizontal =
            Keyboard.current.aKey.isPressed ? -1f :
            Keyboard.current.dKey.isPressed ? 1f : 0f;

        float forward =
            Keyboard.current.wKey.isPressed ? 1f :
            Keyboard.current.sKey.isPressed ? -1f : 0f;

        Vector3 direction =
            transform.right * horizontal +
            transform.forward * forward;

        direction = Vector3.ClampMagnitude(
            direction,
            1f
        );

        // Free look (Alt): keep walking the way you were going.
        if (FreeLooking)
            direction = lockedWalkDirection;
        else
            lastWalkDirection = direction;

        Vector3 movement =
            direction * walkSpeed;

        if (controller.isGrounded)
        {
            if (verticalVelocity < 0f)
                verticalVelocity = -2f;

            if (Keyboard.current.spaceKey.wasPressedThisFrame)
            {
                verticalVelocity = Mathf.Sqrt(
                    jumpHeight * -2f * gravity
                );
            }
        }

        verticalVelocity +=
            gravity * Time.deltaTime;

        movement.y = verticalVelocity;

        controller.Move(
            movement * Time.deltaTime
        );
    }
}