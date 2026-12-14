using UnityEngine;

/// <summary>
/// The player's visible body (first person). The body hangs off the camera: the neck sits at the camera, the head is
/// hidden so you never see the inside of it, and the arms and legs are posed in code (no animation clips needed).
/// While swimming the body lies along your view direction (face down when you look level, like a real swimmer) with a
/// flutter kick that gets faster the faster you swim. On foot it stands upright with the arms at the sides.
/// Limbs are aimed in world space, so this works with any humanoid skeleton regardless of its bone axes.
/// </summary>
[DefaultExecutionOrder(100)]
public class DiverBody : MonoBehaviour
{
    [Header("References (filled in by Spearfish/Player/Add Diver Body)")]
    public Transform cameraTransform;
    public PlayerMovement movement;

    [Header("Placement")]
    [Tooltip("Where the camera sits relative to the neck bone, in body space (x sideways, y up the head, z forward out of the face).")]
    public Vector3 eyeOffset = new Vector3(0f, 0.10f, 0.10f);
    [HideInInspector] public int eyeVersion;
    [Tooltip("Only if your body mesh still has a head: shrinks it to nothing (leaves a small blob). The setup menu already removes the head from the mesh, so leave this off.")]
    public bool hideHead = false;

    [Header("Holding a weapon (set by the WeaponHolder)")]
    public Transform rightHandTarget;
    public Transform leftHandTarget;
    [Tooltip("0..1: how much the hand follows its target instead of its normal swim / walk motion (used by bare-hand attacks).")]
    [Range(0f, 1f)] public float rightHandWeight = 1f;
    [Range(0f, 1f)] public float leftHandWeight = 1f;
    public Transform RightHand => handR;
    public Transform LeftHand => handL;
    [Tooltip("Where the elbows bend toward while holding something: x outward, y down, z back (relative to where you face).")]
    public Vector3 elbowPole = new Vector3(0.8f, -1f, -0.25f);
    [Tooltip("How far the fingers close around the grip (1 = full grip, 0 = open hand). Set per weapon by the WeaponHolder.")]
    [Range(0f, 1.3f)] public float gripCurl = 1f;
    [Tooltip("Set per weapon by the WeaponHolder: the held weapon is placed into the right hand after the arm has moved (it always sits in the grip and turns with the wrist).")]
    public bool fitWeaponToHand;
    [Tooltip("Hand-led weapons (the knife): the wrist pose on land and in the water, as (forearm roll, wrist bend, wrist tilt) in degrees. Set by the WeaponHolder.")]
    public Vector3 wristLand, wristSwim;
    /// <summary>Added to the wrist pose by attacks (forearm roll, bend, tilt). Not saved.</summary>
    [System.NonSerialized] public Vector3 wristOffset;
    /// <summary>0..1: how far a hand-fitted weapon turns inside the fist to point along WeaponPivotDirection (the knife stab). Not saved.</summary>
    [System.NonSerialized] public float weaponPivot;
    [System.NonSerialized] public Vector3 weaponPivotDirection;
    [Tooltip("How far (meters) the weapon slides forward in the fist while it is turned to point ahead (keeps the knife's butt inside the hand).")]
    public float weaponPivotSlide = 0.05f;
    [Tooltip("Distance from the grip's centre line to the middle of the palm, in meters (thicker handle = bigger).")]
    public float palmGap = 0.025f;
    [Tooltip("The arm never bends tighter than this share of its full length (shoulder to wrist). Stops the arm folding into itself.")]
    [Range(0.4f, 0.95f)] public float minArmReach = 0.62f;
    /// <summary>Set by attacks (e.g. cocking the spear arm) to let the elbow bend further than usual. Not saved.</summary>
    [System.NonSerialized] public float minReachScale = 1f;
    [Tooltip("The arm never stretches further than this share of its full length: a weapon placed out of reach is brought back to the hand.")]
    [Range(0.6f, 1f)] public float maxArmReach = 0.97f;
    [Tooltip("How far (degrees) the hand may turn around a handle while looking for the most natural wrist.")]
    [Range(0f, 180f)] public float maxGripTwist = 180f;
    [Tooltip("Held weapons are kept at least this far (meters) in front of the chest, so they never go into the body when you look down.")]
    public float bodyClearance = 0.04f;
    [Tooltip("How far (degrees) the collarbone may turn to bring the shoulder forward when a hand reaches past the arm's length (thrusts, punches).")]
    [Range(0f, 45f)] public float maxShoulderReach = 30f;
    const float torsoFront = 0.125f;   // chest surface in front of the spine, model meters

    [Header("Standing on the ground")]
    [Tooltip("When standing, sizes the body so the feet touch the ground while the eyes stay at the camera (the head is never moved). Turn off to use the model's own size.")]
    public bool groundFeet = true;
    [Tooltip("Fine-tune in meters: positive makes the body a little taller (feet sink), negative shorter (feet lift).")]
    public float footAdjust = 0f;
    [Tooltip("Thickness of the foot under the ball-of-foot bone, in meters.")]
    public float soleOffset = 0.03f;

    [Header("Swim pose")]
    [Tooltip("Raise the swimming arm strokes so your hands pass through your view. Untick to go back to the old strokes.")]
    public bool handsInView = true;
    [Tooltip("How high the swimming arms reach toward your view (0 = the old stroke, 0.35 = level with your eyes, more = above).")]
    [Range(0f, 1f)] public float handsViewLift = 0.35f;
    [Tooltip("How far the head tilts back while swimming to look ahead (degrees). Puts the eyes above the shoulders, so the arms and weapons sit below your view.")]
    [Range(0f, 90f)] public float swimHeadTilt = 65f;
    [Tooltip("-1 = the body just follows your view (the original swim). Above 0, looking down tilts the body back toward upright so your legs hang below you where you can see them kick.")]
    [Range(-1f, 1f)] public float lookDownTilt = -1f;   // -1 = body simply follows your view (original behaviour)
    public float swimBlendTime = 0.3f;
    [Tooltip("Kick strokes per second when floating and at full sprint.")]
    public float kickRateSlow = 0.8f, kickRateFast = 2.6f;
    [Tooltip("Size of the leg kick (0 = none).")]
    public float kickAmount = 0.45f;
    [Tooltip("Share of each arm cycle spent reaching forward (slowly). The rest is the fast pull back. 0.65 = slow forward, quick pull.")]
    [Range(0.4f, 0.85f)] public float recoverShare = 0.65f;
    public enum ArmStyle { Original, Stroke }
    [Tooltip("Original = the first gentle arm swim. Stroke = bigger alternating pull-and-recover stroke.")]
    public ArmStyle armStyle = ArmStyle.Stroke;
    [Tooltip("How far the arms sweep while stroking (0 = hold still).")]
    public float armStroke = 0.35f;
    [Tooltip("Arm strokes per second when floating and at full sprint.")]
    public float armRateSlow = 0.45f, armRateFast = 1.1f;
    [Tooltip("Tick if the arm stroke looks like it runs backwards.")]
    public bool reverseStroke = false;
    [Tooltip("Tick if the leg kick looks like it runs backwards.")]
    public bool reverseKick = false;

    [Header("Camera")]
    [Tooltip("The head, eyes and eyebrows live on this layer so you can see them in the Scene view (and in other cameras) but your own camera does not draw them.")]
    public string hiddenFromPlayerLayer = "PlayerHead";
    [Tooltip("The camera's near clip is set to this so your own chest and arms are not cut off when they are close to your eyes.")]
    public float cameraNearClip = 0.03f;

    [Header("Walking (on the boat)")]
    public float stepsPerSecond = 1.8f;
    [Tooltip("How far the legs swing forward and back while walking.")]
    public float legSwing = 0.55f;
    public float kneeBend = 0.6f;
    [Tooltip("How far the arms swing while walking.")]
    public float armSwing = 0.45f;

    /// <summary>0 = on foot, 1 = swimming (smoothed).</summary>
    public float SwimAmount => Mathf.SmoothStep(0f, 1f, swimBlend);
    /// <summary>0..1 how fast the player is walking on foot.</summary>
    public float WalkAmount => walkSpeed01;
    /// <summary>0..1 how fast the player is moving (1 = full sprint).</summary>
    public float SpeedAmount => speed01;
    public float WalkPhase => walkPhase;
    public float KickPhase => kickPhase;

    class HandRig
    {
        public bool ok;
        public Quaternion basisInv;            // hand-local frame (index direction, back of hand) -> identity
        public Vector3 palmLocal;              // middle of the palm, in hand-local space (unscaled)
        public Transform[][] chains;           // index, middle, ring, pinky: 3 joints + tip each
        public Transform[] thumb;              // 3 joints + tip
        public Quaternion[][] rest;
        public Quaternion[] thumbRest;
        public Quaternion restRel;             // hand relative to forearm in the model's rest pose
        public Vector3 forearmLocal;           // forearm direction, in forearm-local space
        public Vector3 fingLocal;              // wrist -> knuckles, in hand-local space
        public float theta; public bool hasTheta; public Transform lastGrip;   // chosen turn around the handle (smoothed)
    }
    HandRig rigR, rigL;

    Transform root, head, neck;
    Vector3 neckLocal;
    Transform clavicleL, clavicleR, upperArmL, upperArmR, lowerArmL, lowerArmR, handL, handR;
    Transform thighL, thighR, calfL, calfR, footL, footR, ballL, ballR;
    Transform[] all; Quaternion[] rest;
    Vector3 eyeLocal;
    Quaternion fix = Quaternion.identity;   // turns the model so its chest faces body-space +Z
    Quaternion curR = Quaternion.identity;
    Quaternion armR = Quaternion.identity;   // frame the swimming arms use: always follows your view
    float walkBlend, walkPhase, walkSpeed01, armPhase;
    float sideL = 1f;           // which side (+1/-1 along body X) the left arm is on
    float swimBlend, kickPhase, speed01;
    Vector3 lastPos; bool hasLast;

    static Transform Find(Transform r, string n)
    {
        foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    void Awake()
    {
        root = transform;
        var an = GetComponentInChildren<Animator>(true);
        if (an != null) an.enabled = false;   // the pose is done here

        head = Find(root, "Head");
        neck = Find(root, "neck_01");
        clavicleL = Find(root, "clavicle_l"); clavicleR = Find(root, "clavicle_r");
        upperArmL = Find(root, "upperarm_l"); upperArmR = Find(root, "upperarm_r");
        lowerArmL = Find(root, "lowerarm_l"); lowerArmR = Find(root, "lowerarm_r");
        handL = Find(root, "hand_l"); handR = Find(root, "hand_r");
        thighL = Find(root, "thigh_l"); thighR = Find(root, "thigh_r");
        calfL = Find(root, "calf_l"); calfR = Find(root, "calf_r");
        footL = Find(root, "foot_l"); footR = Find(root, "foot_r");
        ballL = Find(root, "ball_l"); ballR = Find(root, "ball_r");

        if (head == null || upperArmL == null || thighL == null)
        {
            Debug.LogError("DiverBody: could not find the skeleton bones (expected Universal Base Characters names).", this);
            enabled = false; return;
        }

        all = new[] { clavicleL, clavicleR, upperArmL, upperArmR, lowerArmL, lowerArmR, handL, handR, thighL, thighR, calfL, calfR, footL, footR, head, neck };
        rest = new Quaternion[all.Length];
        for (int i = 0; i < all.Length; i++) rest[i] = all[i] != null ? all[i].localRotation : Quaternion.identity;

        // Which way does this model face? The toes point forward, whatever the export convention was.
        Vector3 face = root.InverseTransformDirection((ballL.position - footL.position) + (ballR.position - footR.position));
        face.y = 0f;
        if (face.sqrMagnitude > 1e-6f) fix = Quaternion.FromToRotation(face.normalized, Vector3.forward);

        sideL = Mathf.Sign((fix * root.InverseTransformPoint(upperArmL.position)).x);
        if (sideL == 0f) sideL = 1f;
        eyeLocal = fix * root.InverseTransformPoint(head.position) + eyeOffset;
        neckLocal = neck != null ? fix * root.InverseTransformPoint(neck.position) : eyeLocal;
        rigR = BuildRig(handR, "_r");
        rigL = BuildRig(handL, "_l");
        if (cameraTransform == null && Camera.main != null) cameraTransform = Camera.main.transform;
        var cam = cameraTransform != null ? cameraTransform.GetComponent<Camera>() : null;
        int hl = LayerMask.NameToLayer(hiddenFromPlayerLayer);
        if (cam != null && hl >= 0) cam.cullingMask &= ~(1 << hl);
        if (cam != null && cameraNearClip > 0f) cam.nearClipPlane = Mathf.Min(cam.nearClipPlane, cameraNearClip);
        if (movement == null) movement = GetComponentInParent<PlayerMovement>();
    }

    void LateUpdate()
    {
        if (cameraTransform == null) return;

        // How fast the player is moving (0..1 of sprint speed).
        Transform player = movement != null ? movement.transform : cameraTransform.root;
        if (hasLast)
        {
            Vector3 d = player.position - lastPos;
            float v = d.magnitude / Mathf.Max(0.0001f, Time.deltaTime);
            float vh = new Vector3(d.x, 0f, d.z).magnitude / Mathf.Max(0.0001f, Time.deltaTime);
            float top = movement != null ? movement.sprintSpeed : 7f;
            float wtop = movement != null ? movement.walkSpeed : 4f;
            speed01 = Mathf.Lerp(speed01, Mathf.Clamp01(v / top), Mathf.Clamp01(Time.deltaTime * 6f));
            walkSpeed01 = Mathf.Lerp(walkSpeed01, Mathf.Clamp01(vh / wtop), Mathf.Clamp01(Time.deltaTime * 8f));
        }
        lastPos = player.position; hasLast = true;

        bool swimming = movement != null && movement.IsSwimming;
        swimBlend = Mathf.MoveTowards(swimBlend, swimming ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, swimBlendTime));
        float sb = Mathf.SmoothStep(0f, 1f, swimBlend);
        kickPhase += Time.deltaTime * Mathf.Lerp(kickRateSlow, kickRateFast, speed01) * 6.2832f * (reverseKick ? -1f : 1f);
        walkPhase += Time.deltaTime * stepsPerSecond * Mathf.Lerp(0.6f, 1.3f, walkSpeed01) * 3.1416f;
        float w = (1f - sb) * walkSpeed01;

        // Body orientation: stand up on foot; lie along the view direction when swimming.
        float pitch = cameraTransform.localEulerAngles.x; if (pitch > 180f) pitch -= 360f;   // + = looking down
        float yaw = player.eulerAngles.y;
        // Body tilt: lies along the view when looking level or up; tilts back toward upright as you look down so the legs hang below.
        float beta = (pitch <= 0f || lookDownTilt < 0f) ? 90f + pitch : 90f - pitch * lookDownTilt;
        Quaternion R = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(Mathf.Lerp(0f, beta, sb), 0f, 0f);
        armR = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(pitch + 90f, 0f, 0f);

        // Reset the pose, then place the body so the neck sits at the camera.
        for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].localRotation = rest[i];
        ResetRig(rigR); ResetRig(rigL);
        // Standing: the body is sized to fit between the camera (the eyes) and the ground, so the eyes stay exactly at the camera
        // and the feet touch the floor. (Swimming uses the normal size.)
        if (!haveBase) { baseScale = root.localScale; haveBase = true; }
        root.localScale = baseScale * Mathf.Lerp(standScale, 1f, sb);
        float s = root.lossyScale.x;
        if (float.IsNaN(R.x) || float.IsNaN(cameraTransform.position.x)) return;
        curR = R;
        // Swimming: the head tilts back (as a diver does to look ahead), so the eyes sit above the shoulders, not below them.
        Vector3 eyeUse = eyeLocal;
        if (sb > 0f && neck != null && swimHeadTilt != 0f)
            eyeUse = Vector3.Lerp(eyeLocal, neckLocal + Quaternion.AngleAxis(-swimHeadTilt, Vector3.right) * (eyeLocal - neckLocal), sb);
        root.SetPositionAndRotation(cameraTransform.position - R * (eyeUse * s), R * fix);
        if (sb > 0f && neck != null && swimHeadTilt != 0f)
            neck.rotation = Quaternion.AngleAxis(-swimHeadTilt * sb, R * Vector3.right) * neck.rotation;

        float amp = Mathf.Lerp(0.25f, 1f, speed01) * sb;
        float sinK = Mathf.Sin(kickPhase), sinKl = Mathf.Sin(kickPhase + Mathf.PI);
        armPhase += Time.deltaTime * Mathf.Lerp(armRateSlow, armRateFast, speed01) * 6.2832f * (reverseStroke ? -1f : 1f);
        float strokeAmt = Mathf.Max(armStroke, 0.01f) / 0.35f * Mathf.Lerp(0.4f, 1f, speed01);
        float stroke = Mathf.Sin(kickPhase * 0.5f * (reverseStroke ? -1f : 1f));
        float phL = armPhase, phR = armPhase + Mathf.PI;

        // Walking cycle (on foot): legs swing, knees bend as the leg comes forward, arms swing the other way.
        float aL = Mathf.Sin(walkPhase), aR = -aL;
        float cL = Mathf.Cos(walkPhase), cR = -cL;

        LimbWorld(upperArmL, lowerArmL, ArmWorld(ArmUpperIdle(sideL) + new Vector3(0f, 0f, -armSwing * aL * w), ArmUpperSwim(sideL, phL, strokeAmt, stroke, amp), sb));
        LimbWorld(upperArmR, lowerArmR, ArmWorld(ArmUpperIdle(-sideL) + new Vector3(0f, 0f, -armSwing * aR * w), ArmUpperSwim(-sideL, phR, strokeAmt, -stroke, amp), sb));
        LimbWorld(lowerArmL, handL, ArmWorld(ArmLowerIdle(sideL) + new Vector3(0f, 0f, 0.25f * w * (1f - aL * 0.5f)), ArmLowerSwim(sideL, phL, strokeAmt, stroke, amp), sb));
        LimbWorld(lowerArmR, handR, ArmWorld(ArmLowerIdle(-sideL) + new Vector3(0f, 0f, 0.25f * w * (1f - aR * 0.5f)), ArmLowerSwim(-sideL, phR, strokeAmt, -stroke, amp), sb));

        float k = kickAmount * amp;
        Limb(thighL, calfL, Leg(sideL, sb, sinK * k) + new Vector3(0f, 0f, legSwing * aL * w));
        Limb(thighR, calfR, Leg(-sideL, sb, sinKl * k) + new Vector3(0f, 0f, legSwing * aR * w));
        Limb(calfL, footL, Calf(sb, Mathf.Sin(kickPhase - 0.9f) * k * 1.3f) + new Vector3(0f, 0f, -kneeBend * Mathf.Max(0f, cL) * w));
        Limb(calfR, footR, Calf(sb, Mathf.Sin(kickPhase + Mathf.PI - 0.9f) * k * 1.3f) + new Vector3(0f, 0f, -kneeBend * Mathf.Max(0f, cR) * w));
        // Toes pointed while swimming.
        Limb(footL, ballL, Vector3.Lerp(FootRest(footL, ballL), new Vector3(0f, -0.75f, -0.35f).normalized, sb));
        Limb(footR, ballR, Vector3.Lerp(FootRest(footR, ballR), new Vector3(0f, -0.75f, -0.35f).normalized, sb));

        // Standing still: work out what size makes the soles reach the ground while the eyes stay at the camera.
        if (groundFeet && ballL != null && ballR != null)
        {
            if (cc == null && movement != null) cc = movement.GetComponent<CharacterController>();
            if (cc != null && swimBlend <= 0.001f && walkSpeed01 < 0.05f)
            {
                float lowest = Mathf.Min(Mathf.Min(footL.position.y, footR.position.y), Mathf.Min(ballL.position.y, ballR.position.y)) - soleOffset * s;
                Transform pt = cc.transform;
                float ground = pt.position.y + (cc.center.y - cc.height * 0.5f) * pt.lossyScale.y - cc.skinWidth * 0.5f;
                float eyeToSole = cameraTransform.position.y - lowest;
                float eyeToGround = cameraTransform.position.y - ground + footAdjust;
                if (eyeToSole > 0.3f && eyeToGround > 0.3f)
                {
                    float target = Mathf.Clamp(standScale * eyeToGround / eyeToSole, 0.8f, 1.3f);
                    standScale = haveStand ? Mathf.Lerp(standScale, target, Mathf.Clamp01(Time.deltaTime * 5f)) : target;
                    haveStand = true;
                }
            }
        }

        // Holding a weapon: the arm reaches for the grip (two-bone reach; the elbow bends outward and down).
        ReachWithShoulder(clavicleR, upperArmR, lowerArmR, handR, rigR, rightHandTarget, rightHandTarget != null ? rightHandWeight : 0f);
        ReachWithShoulder(clavicleL, upperArmL, lowerArmL, handL, rigL, leftHandTarget, leftHandTarget != null ? leftHandWeight : 0f);
        FitWeaponToArms();
        if (rightHandTarget != null) BlendedHold(upperArmR, lowerArmR, handR, rigR, rightHandTarget, 1f, yaw, rightHandWeight);
        if (leftHandTarget != null) BlendedHold(upperArmL, lowerArmL, handL, rigL, leftHandTarget, -1f, yaw, leftHandWeight);

        if (hideHead && head != null) head.localScale = Vector3.zero;
        if (logReport && !reported && Time.frameCount > 5) Report();

        // Safety net: if a bad number ever got into the pose, drop back to the rest pose instead of making the body vanish.
        bool bad = float.IsNaN(head.position.x + head.position.y + head.position.z) || float.IsNaN(handL.position.x + handR.position.x + footL.position.x + footR.position.x);
        if (bad)
        {
            for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].localRotation = rest[i];
            ResetRig(rigR); ResetRig(rigL);
            if (!warnedNaN) { warnedNaN = true; Debug.LogError("DiverBody: the pose produced an invalid number and was reset. Please report this.", this); }
        }
    }
    bool warnedNaN;
    CharacterController cc;
    float standScale = 1f; bool haveStand, haveBase; Vector3 baseScale = Vector3.one;

    [Header("Debug")]
    [Tooltip("Prints a short report to the Console once when Play starts (what renders, where the body is). Turn off when everything works.")]
    public bool logReport = true;
    bool reported;

    void Report()
    {
        reported = true;
        var sb = new System.Text.StringBuilder("DiverBody report:\n");
        sb.AppendLine("  root pos " + root.position + "  scale " + root.lossyScale + "  active " + gameObject.activeInHierarchy);
        sb.AppendLine("  camera pos " + cameraTransform.position + "  player pos " + (movement != null ? movement.transform.position.ToString() : "none") + "  swimming " + (movement != null && movement.IsSwimming));
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            string mats = ""; foreach (var m in r.sharedMaterials) mats += (m != null ? m.name + "(" + (m.shader != null ? m.shader.name : "no shader") + ") " : "NULL ");
            sb.AppendLine("  '" + r.name + "' enabled " + r.enabled + " layer " + r.gameObject.layer + " shadows " + r.shadowCastingMode + " mesh " + (r.sharedMesh != null ? r.sharedMesh.name + " v" + r.sharedMesh.vertexCount : "NONE")
                + " bounds center " + r.bounds.center + " size " + r.bounds.size + " mats " + mats);
        }
        var cam = cameraTransform.GetComponent<Camera>();
        if (cam != null) sb.AppendLine("  camera cullingMask " + cam.cullingMask + " near " + cam.nearClipPlane);
        sb.AppendLine("  head pos " + head.position + "  handL " + handL.position + "  footL " + footL.position);
        Debug.Log(sb.ToString(), this);
    }

    // Body-space directions. Body space: +Y toward the head, +Z out of the chest, X sideways (side = +1 or -1 outward).
    // While swimming +Y points where you look and +Z points down.
    Vector3 ArmUpperIdle(float side) => new Vector3(0.12f * side, -1f, 0.05f);
    Vector3 ArmLowerIdle(float side) => new Vector3(0.05f * side, -1f, 0.35f);
    // Swimming arms are given relative to your view (+Y = where you look, +Z = down from your view), so they stay in sight.
    Vector3 ArmUpperSwim(float side, float ph, float a, float stroke, float amp)
    {
        if (armStyle == ArmStyle.Original)   // the very first swim: arms forward, a gentle bob (the model's chest axis was flipped back then, so this is how it looked)
            return new Vector3(0.45f * side, 0.75f + 0.3f * armStroke * stroke * amp, -0.5f + 0.2f * armStroke * stroke * amp);
        StrokeAngles(ph, a, out float al, out float be, out float sp);
        float r = al * Mathf.Deg2Rad;
        return new Vector3(0.3f * side, Mathf.Cos(r), Mathf.Sin(r));
    }

    Vector3 ArmLowerSwim(float side, float ph, float a, float stroke, float amp)
    {
        if (armStyle == ArmStyle.Original)
            return new Vector3(0.2f * side, 0.9f + 0.2f * armStroke * stroke * amp, -0.45f);
        StrokeAngles(ph, a, out float al, out float be, out float sp);
        float r = (al - be) * Mathf.Deg2Rad;
        return new Vector3(sp * 0.6f * side, Mathf.Cos(r), Mathf.Sin(r));
    }

    // Crawl-like arm cycle, in your view frame (+Y forward, +Z down). The arm swings in the vertical plane:
    //   reach (angle ~25 deg, pointing forward) -> pull back under the body (angle ~140 deg).
    // The reach is slow and eased with the elbow bent (hand stays close in); the pull is straight and accelerates.
    // 'a' scales the sweep (smaller when floating, full at speed).
    void StrokeAngles(float phase, float a, out float angle, out float flex, out float splay)
    {
        // With 'Hands In View' the reach ends level with your eyes (instead of 25 degrees below), so each hand passes through your view.
        float reach = handsInView ? 25f - 85f * handsViewLift : 25f;
        const float back = 140f;
        float mid = (reach + back) * 0.5f;
        float t = phase / 6.2832f; t -= Mathf.Floor(t);
        float rs = Mathf.Clamp(recoverShare, 0.4f, 0.85f);
        if (t < rs)
        {
            float u = t / rs;
            float e = u * u * (3f - 2f * u);               // slow start and end
            angle = Mathf.Lerp(back, reach, e);
            flex = 75f * Mathf.Sin(u * 3.1416f);           // elbow bends mid-reach, straight at the ends
            splay = 0.38f;
        }
        else
        {
            float u = (t - rs) / (1f - rs);
            angle = Mathf.Lerp(reach, back, u * u);        // accelerates through the pull
            flex = 10f;
            splay = 0.2f;
        }
        angle = mid + (angle - mid) * Mathf.Clamp01(a);
        flex *= Mathf.Clamp01(a);
    }

    Vector3 ArmWorld(Vector3 idleBody, Vector3 swimView, float sb)
    {
        Vector3 a = (curR * idleBody).normalized, b = (armR * swimView).normalized;
        Vector3 d = Vector3.Lerp(a, b, sb);          // plain blend: never undefined, even for opposite directions
        return d.sqrMagnitude > 1e-6f ? d.normalized : b;
    }

    Vector3 Leg(float side, float sb, float kick)
    {
        Vector3 idle = new Vector3(0.06f * side, -1f, 0f);
        Vector3 swim = new Vector3(0.05f * side, -1f, kick);
        return Vector3.Slerp(idle.normalized, swim.normalized, sb);
    }

    Vector3 Calf(float sb, float kick)
    {
        Vector3 idle = new Vector3(0f, -1f, -0.08f);
        Vector3 swim = new Vector3(0f, -1f, kick - 0.1f);
        return Vector3.Slerp(idle.normalized, swim.normalized, sb);
    }

    // The foot's own resting direction (so it stays flat on the ground when standing).
    Vector3 FootRest(Transform foot, Transform ball)
    {
        if (foot == null || ball == null) return Vector3.forward;
        return Quaternion.Inverse(curR) * (ball.position - foot.position).normalized;
    }

    void LimbWorld(Transform bone, Transform child, Vector3 worldDir)
    {
        if (bone == null || child == null) return;
        Vector3 cur = child.position - bone.position;
        if (cur.sqrMagnitude < 1e-8f || worldDir.sqrMagnitude < 1e-8f || float.IsNaN(worldDir.x + worldDir.y + worldDir.z)) return;
        bone.rotation = Quaternion.FromToRotation(cur, worldDir.normalized) * bone.rotation;
    }

    // ---------- holding a weapon ----------
    // A grip point on a weapon is a small transform: its forward (blue) = the direction the index finger side points
    // along the handle, its up (green) = the side the back of the hand is on. The hand is turned to match it, the palm is
    // put against the handle, the arm reaches there, and the fingers and thumb close around the handle.

    HandRig BuildRig(Transform hand, string s)
    {
        var r = new HandRig();
        if (hand == null) return r;
        string[] names = { "index", "middle", "ring", "pinky" };
        r.chains = new Transform[4][]; r.rest = new Quaternion[4][];
        for (int f = 0; f < 4; f++)
        {
            r.chains[f] = new[] { Find(hand, names[f] + "_01" + s), Find(hand, names[f] + "_02" + s), Find(hand, names[f] + "_03" + s), Find(hand, names[f] + "_04_leaf" + s) };
            r.rest[f] = new Quaternion[3];
            for (int j = 0; j < 3; j++) if (r.chains[f][j] != null) r.rest[f][j] = r.chains[f][j].localRotation;
        }
        r.thumb = new[] { Find(hand, "thumb_01" + s), Find(hand, "thumb_02" + s), Find(hand, "thumb_03" + s), Find(hand, "thumb_04_leaf" + s) };
        r.thumbRest = new Quaternion[3];
        for (int j = 0; j < 3; j++) if (r.thumb[j] != null) r.thumbRest[j] = r.thumb[j].localRotation;

        Transform index = r.chains[0][0], middle = r.chains[1][0], pinky = r.chains[3][0], thumbTip = r.thumb[3] != null ? r.thumb[3] : r.thumb[2];
        if (index == null || middle == null || pinky == null || thumbTip == null) { Debug.LogWarning("DiverBody: finger bones not found on " + hand.name + "; the hand will not close around weapons.", this); return r; }

        // Measured on the model itself, in the hand's own space, so it works for either hand and any export.
        Vector3 fing = hand.InverseTransformDirection(middle.position - hand.position).normalized;
        Vector3 across = hand.InverseTransformDirection(index.position - pinky.position).normalized;   // pinky -> index
        Vector3 palm = Vector3.Cross(fing, across).normalized;
        if (Vector3.Dot(hand.InverseTransformDirection(thumbTip.position - hand.position), palm) < 0f) palm = -palm;   // the thumb sits on the palm side
        r.basisInv = Quaternion.Inverse(Quaternion.LookRotation(across, -palm));
        r.fingLocal = fing;
        if (hand.parent != null)
        {
            r.restRel = Quaternion.Inverse(hand.parent.rotation) * hand.rotation;
            r.forearmLocal = hand.parent.InverseTransformDirection(hand.position - hand.parent.position).normalized;
        }
        // Middle of the palm, in hand-local directions, in meters of the model at its natural size (scale-proof).
        Vector3 p = Vector3.Lerp(hand.position, middle.position, 0.8f);
        float arm = hand.parent != null && hand.parent.parent != null
            ? (hand.parent.position - hand.parent.parent.position).magnitude + (hand.position - hand.parent.position).magnitude : 0f;
        float toModel = arm > 1e-5f ? ModelArmLength / arm : 1f;
        r.palmLocal = hand.InverseTransformDirection(p - hand.position) * toModel;
        r.ok = true;
        return r;
    }

    void ResetRig(HandRig r)
    {
        if (r == null || !r.ok) return;
        for (int f = 0; f < 4; f++) for (int j = 0; j < 3; j++) if (r.chains[f][j] != null) r.chains[f][j].localRotation = r.rest[f][j];
        for (int j = 0; j < 3; j++) if (r.thumb[j] != null) r.thumb[j].localRotation = r.thumbRest[j];
    }

    const float ModelArmLength = 0.4865f;   // shoulder to wrist of the base character, in meters
    static readonly float[] curlAngles = { 62f, 88f, 62f };
    // Where the thumb joints aim, in the grip's frame (x = across, y = back of hand; meters at normal size).
    static readonly Vector2[] thumbPath = { new Vector2(0.034f, -0.012f), new Vector2(0.016f, -0.028f), new Vector2(-0.004f, -0.032f) };

    // Where the wrist must be for the palm to sit on this grip.
    Vector3 WristFor(Transform upper, Transform lower, Transform hand, HandRig rig, Transform grip, out float armLen)
    {
        armLen = (lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude;
        if (rig == null || !rig.ok) return grip.position;
        float sc = armLen / ModelArmLength;
        Quaternion want = grip.rotation * rig.basisInv;
        return grip.position + grip.up * (palmGap * sc) - want * (rig.palmLocal * sc);
    }

    // How far the weapon has to move so this arm is neither folded into itself nor stretched past its length.
    Vector3 ReachCorrection(Transform upper, Transform lower, Transform hand, HandRig rig, Transform grip)
    {
        if (upper == null || lower == null || hand == null || grip == null) return Vector3.zero;
        Vector3 w = WristFor(upper, lower, hand, rig, grip, out float len);
        Vector3 d = w - upper.position;
        float dist = d.magnitude;
        if (dist < 1e-5f || len < 1e-5f) return Vector3.zero;
        float lo = len * minArmReach * Mathf.Clamp(minReachScale, 0.3f, 1f), hi = len * maxArmReach;
        if (dist < lo) return d / dist * (lo - dist);       // too close: push out
        if (dist > hi) return d / dist * (hi - dist);       // out of reach: pull in
        return Vector3.zero;
    }

    // Moves the held weapon (both hands together) until every hand on it can reach its grip comfortably.
    // The object held in front of the camera that a grip belongs to (a weapon, or a bare-hand attack target).
    static Transform HeldRoot(Transform grip)
    {
        if (grip == null) return null;
        Transform w = grip;
        while (w.parent != null && w.parent.name != "WeaponMount") w = w.parent;
        return w.parent != null ? w : null;   // not held in front of the camera: never move anything else
    }

    readonly System.Collections.Generic.Dictionary<Transform, Transform[]> probeCache = new System.Collections.Generic.Dictionary<Transform, Transform[]>();
    Transform[] ProbesOf(Transform root)
    {
        if (probeCache.TryGetValue(root, out var p) && p != null) return p;
        if (probeCache.Count > 16) probeCache.Clear();
        var list = new System.Collections.Generic.List<Transform>();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == "GripR" || t.name == "GripL" || t.name == "Rear" || t.name == "HandleBottom") list.Add(t);
        p = list.ToArray(); probeCache[root] = p; return p;
    }

    // Moves what the hands hold until every hand on it can reach its grip comfortably and nothing is inside the chest.
    // A two-handed weapon moves as one; two separate targets (a two-handed grab) are fitted each on their own.
    void FitWeaponToArms()
    {
        Transform rootR = HeldRoot(rightHandTarget), rootL = HeldRoot(leftHandTarget);
        if (rootR != null && rootR == rootL) { FitOne(rootR, true, true); return; }
        if (rootR != null) FitOne(rootR, true, false);
        if (rootL != null) FitOne(rootL, false, true);
    }

    void FitOne(Transform weapon, bool useR, bool useL)
    {
        var pr = ProbesOf(weapon);
        for (int it = 0; it < 4; it++)
        {
            weapon.position += TorsoPush(pr);
            Vector3 r = useR ? ReachCorrection(upperArmR, lowerArmR, handR, rigR, rightHandTarget) : Vector3.zero;
            Vector3 l = useL ? ReachCorrection(upperArmL, lowerArmL, handL, rigL, leftHandTarget) : Vector3.zero;
            Vector3 move = (useR && useL) ? (r + l) * 0.5f : r + l;
            if (move.sqrMagnitude < 1e-8f || float.IsNaN(move.x + move.y + move.z)) break;
            weapon.position += move;
        }
        weapon.position += TorsoPush(pr);   // the body always wins: never inside the chest
    }

    // Reaching further than the arm alone allows: the shoulder comes forward (the collarbone turns toward the target),
    // as it does in a real thrust or punch.
    void ReachWithShoulder(Transform clavicle, Transform upper, Transform lower, Transform hand, HandRig rig, Transform grip, float weight)
    {
        if (clavicle == null || upper == null || grip == null || weight <= 0f || maxShoulderReach <= 0f) return;
        Vector3 w = WristFor(upper, lower, hand, rig, grip, out float len);
        float excess = (w - upper.position).magnitude - len * maxArmReach;
        if (excess <= 0f) return;
        Vector3 cl = upper.position - clavicle.position;
        float clLen = cl.magnitude;
        Vector3 toT = w - clavicle.position;
        Vector3 axis = Vector3.Cross(cl, toT);
        if (clLen < 1e-4f || axis.sqrMagnitude < 1e-10f) return;
        float ang = Mathf.Min(maxShoulderReach, Mathf.Asin(Mathf.Clamp01(excess / clLen)) * Mathf.Rad2Deg) * Mathf.Clamp01(weight);
        clavicle.rotation = Quaternion.AngleAxis(ang, axis.normalized) * clavicle.rotation;
    }

    Vector3 TorsoPush(Transform[] probes)
    {
        if (root == null || probes == null || probes.Length == 0) return Vector3.zero;
        float s = root.lossyScale.x;
        if (s < 1e-5f) return Vector3.zero;
        float need = 0f;
        foreach (var p in probes)
        {
            if (p == null) continue;
            Vector3 b = fix * root.InverseTransformPoint(p.position);    // body space, model meters
            bool isGrip = p.name.StartsWith("Grip");
            float front = torsoFront + bodyClearance + (isGrip ? 0.04f : 0f);   // a hand on a grip is thick too
            if (b.y > 0.88f && b.y < 1.56f && Mathf.Abs(b.x) < 0.24f && b.z > -0.2f && b.z < front)
                need = Mathf.Max(need, front - b.z);
        }
        return need > 0f ? (curR * Vector3.forward) * (need * s) : Vector3.zero;
    }

    // Holds the grip, blended with whatever pose the arm had before (weight 1 = fully on the grip).
    readonly System.Collections.Generic.List<Transform> blendBones = new System.Collections.Generic.List<Transform>();
    readonly System.Collections.Generic.List<Quaternion> blendRots = new System.Collections.Generic.List<Quaternion>();
    void BlendedHold(Transform upper, Transform lower, Transform hand, HandRig rig, Transform grip, float side, float yaw, float weight)
    {
        if (weight <= 0.001f) return;
        if (weight >= 0.999f) { NeutralArm(upper, lower, hand); HoldGrip(upper, lower, hand, rig, grip, side, yaw); return; }
        blendBones.Clear(); blendRots.Clear();
        void Add(Transform t) { if (t != null) { blendBones.Add(t); blendRots.Add(t.localRotation); } }
        Add(upper); Add(lower); Add(hand);
        if (rig != null && rig.ok)
        {
            foreach (var ch in rig.chains) for (int j = 0; j < 3; j++) Add(ch[j]);
            for (int j = 0; j < 3; j++) Add(rig.thumb[j]);
        }
        NeutralArm(upper, lower, hand);
        HoldGrip(upper, lower, hand, rig, grip, side, yaw);
        for (int i = 0; i < blendBones.Count; i++)
            blendBones[i].localRotation = Quaternion.Slerp(blendRots[i], blendBones[i].localRotation, weight);
    }

    // Puts a holding arm in the same relaxed starting pose every frame before it reaches for the grip. Otherwise the
    // reach starts from the animated swim / walk arm, whose roll changes all the time, and the hand twists with it.
    void NeutralArm(Transform upper, Transform lower, Transform hand)
    {
        for (int i = 0; i < all.Length; i++)
            if (all[i] == upper || all[i] == lower || all[i] == hand) all[i].localRotation = rest[i];
        float sd = upper == upperArmL ? sideL : -sideL;
        LimbWorld(upper, lower, curR * ArmUpperIdle(sd));
        LimbWorld(lower, hand, curR * ArmLowerIdle(sd));
    }

    void HoldGrip(Transform upper, Transform lower, Transform hand, HandRig rig, Transform grip, float side, float yaw)
    {
        if (upper == null || lower == null || hand == null || grip == null) return;
        if (rig == null || !rig.ok) { ReachArm(upper, lower, hand, grip.position, side, yaw); return; }

        // The hand may turn around the handle (as a real hand does) so the wrist stays in line with the forearm
        // instead of bending sharply. The grip gives the handle's direction; the twist round it is chosen here.
        float armNow = (lower.position - upper.position).magnitude + (hand.position - lower.position).magnitude;
        float sc = armNow / ModelArmLength;
        Transform handleT = grip.childCount > 0 ? grip.Find("Handle") : null;   // optional: the handle's own direction
        Vector3 axisA = handleT != null ? handleT.forward : grip.forward;
        Vector3 wo0 = grip.up * (palmGap * sc) - (grip.rotation * rig.basisInv) * (rig.palmLocal * sc);   // grip -> wrist
        // Choose how far the hand turns around the handle: the turn that keeps the wrist least bent AND least twisted
        // against the forearm (a real wrist can't twist much: the forearm does that), close to last frame's choice.
        if (rig.lastGrip != grip) { rig.hasTheta = false; rig.lastGrip = grip; }   // new weapon: choose afresh
        float prev = rig.hasTheta ? rig.theta : 0f;
        ReachArm(upper, lower, hand, grip.position + Quaternion.AngleAxis(prev, axisA) * wo0, side, yaw);
        Vector3 elbow = lower.position; Quaternion lowerRot = lower.rotation;
        float lim = Mathf.Clamp(maxGripTwist, 0f, 180f);
        float best = prev, bestCost = float.MaxValue;
        for (int pass = 0; pass < 2; pass++)
        {
            // First frame with this grip: look all the way round. After that only near the current turn, so the hand
            // never flips to another solution while you move.
            float from, to, step;
            if (pass == 0) { if (rig.hasTheta) { from = prev - 40f; to = prev + 40f; step = 5f; } else { from = -lim; to = lim; step = 10f; } }
            else { from = best - 6f; to = best + 6f; step = 1.5f; }
            for (float th0 = from; th0 <= to + 0.01f; th0 += step)
            {
                float t = lim >= 179.9f ? Mathf.DeltaAngle(0f, th0) : Mathf.Clamp(th0, -lim, lim);
                float cost = GripCost(rig, grip, axisA, wo0, t, elbow, lowerRot) + 0.02f * Mathf.DeltaAngle(t, prev) * Mathf.DeltaAngle(t, prev);
                if (cost < bestCost) { bestCost = cost; best = t; }
            }
        }
        rig.theta = rig.hasTheta ? Mathf.MoveTowardsAngle(prev, best, 200f * Time.deltaTime) : best;
        rig.hasTheta = true;
        Quaternion twist = Quaternion.AngleAxis(rig.theta, axisA);
        Vector3 wristTarget = grip.position + twist * wo0;

        // The chosen turn moves the wrist a little: check the reach again, and move the held object (not the hand)
        // so the hand really closes on the handle instead of stopping short of it.
        bool firstHand = upper == upperArmR || rightHandTarget == null || HeldRoot(rightHandTarget) != HeldRoot(grip);
        Transform heldRoot = firstHand ? HeldRoot(grip) : null;
        if (heldRoot != null)
        {
            Vector3 dd = wristTarget - upper.position;
            float dist = dd.magnitude, hi = armNow * maxArmReach, lo = armNow * minArmReach * Mathf.Clamp(minReachScale, 0.3f, 1f);
            Vector3 shift = Vector3.zero;
            if (dist > hi && dist > 1e-5f) shift = -dd / dist * (dist - hi);
            else if (dist < lo && dist > 1e-5f) shift = dd / dist * (lo - dist);
            if (shift != Vector3.zero) { heldRoot.position += shift; wristTarget += shift; }
        }
        ReachArm(upper, lower, hand, wristTarget, side, yaw);
        Quaternion gripRot = twist * grip.rotation;
        Quaternion want = gripRot * rig.basisInv;
        if (fitWeaponToHand && upper == upperArmR)
        {
            // Hand-led (the knife): the hand stays in line with the forearm. The forearm rolls (as a real forearm turns
            // the hand over) and the wrist bends / tilts a little; the weapon then follows the hand.
            Vector3 wp = Vector3.Lerp(wristLand, wristSwim, SwimAmount) + wristOffset;
            Vector3 fa = hand.position - lower.position;
            if (fa.sqrMagnitude > 1e-8f) lower.rotation = Quaternion.AngleAxis(wp.x, fa.normalized) * lower.rotation;
            Quaternion hn = lower.rotation * rig.restRel;
            Quaternion b0 = Quaternion.Inverse(rig.basisInv);
            Vector3 acrossW = hn * (b0 * Vector3.forward), backW = hn * (b0 * Vector3.up);
            want = Quaternion.AngleAxis(wp.z, backW) * Quaternion.AngleAxis(wp.y, acrossW) * hn;
            gripRot = want * b0;
        }
        if (float.IsNaN(want.x + want.y + want.z + want.w)) return;
        hand.rotation = want;

        Vector3 thumbShift = Vector3.zero;   // the grip point moved away from the palm (knife slid forward in the fist)
        // Weapon fitted to the hand (the knife): put it exactly where the hand really ended up, so it always sits in the
        // grip and turns with the wrist, even when the arm could not match the animation exactly.
        if (fitWeaponToHand && upper == upperArmR && (leftHandTarget == null || HeldRoot(leftHandTarget) != HeldRoot(grip)))
        {
            Transform w = HeldRoot(grip);
            if (w != null)
            {
                Vector3 palmPos = hand.position + want * (rig.palmLocal * sc);
                Vector3 gripPos = palmPos - (gripRot * Vector3.up) * (palmGap * sc);
                w.rotation = (gripRot * Quaternion.Inverse(grip.rotation)) * w.rotation;
                w.position += gripPos - grip.position;
                gripRot = grip.rotation;   // now identical to where the hand holds it

                // Stab: the weapon turns inside the fist (around the grip) so its point leads straight ahead.
                if (weaponPivot > 0.001f && weaponPivotDirection.sqrMagnitude > 1e-6f)
                {
                    Vector3 blade = w.rotation * Vector3.forward;
                    Quaternion turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(blade, weaponPivotDirection.normalized), Mathf.Clamp01(weaponPivot));
                    Vector3 pivot = grip.position;
                    w.rotation = turn * w.rotation;
                    w.position = pivot + turn * (w.position - pivot);
                    // Slide it forward along itself so the butt ends up inside the fist instead of poking out behind it...
                    Vector3 slideVec = (w.rotation * Vector3.forward) * (weaponPivotSlide * Mathf.Clamp01(weaponPivot) * (lower.position - upper.position).magnitude / 0.243f);
                    w.position += slideVec;
                    thumbShift = slideVec;
                    // ...and the hand goes forward with it, so hand and knife move as one.
                    Vector3 before = hand.position;
                    ReachArm(upper, lower, hand, hand.position + slideVec, side, yaw);
                    hand.rotation = want;
                    w.position += hand.position - before;
                }
            }
        }
        Vector3 gUp = gripRot * Vector3.up, gRight = gripRot * Vector3.right, gFwd = gripRot * Vector3.forward;

        // Close the fingers toward the palm (around the handle), then the thumb over them.
        Vector3 palmDir = -gUp;
        float c = Mathf.Max(0f, gripCurl);
        for (int f = 0; f < 4; f++)
        {
            var ch = rig.chains[f];
            if (ch[0] == null || ch[1] == null) continue;
            Vector3 seg = ch[1].position - ch[0].position;
            Vector3 axis = Vector3.Cross(seg, palmDir);
            if (axis.sqrMagnitude < 1e-10f) continue;
            axis.Normalize();
            float extra = f * 4f;   // outer fingers close a little more, like a real fist
            for (int j = 0; j < 3; j++)
                if (ch[j] != null) ch[j].rotation = Quaternion.AngleAxis((curlAngles[j] + (j == 0 ? extra : 0f)) * c, axis) * ch[j].rotation;
        }
        // Thumb: wraps round the other side of the handle and rests over the index finger (aimed joint by joint).
        var th = rig.thumb;
        if (c > 0.05f && th[0] != null && th[1] != null && th[2] != null && th[3] != null && rig.chains[0][0] != null)
        {
            Vector3 o = grip.position - thumbShift, gx = gRight, gy = gUp, gz = gFwd;
            float sx = Mathf.Sign(Vector3.Dot(th[0].position - o, gx)); if (sx == 0f) sx = 1f;   // which side the thumb is on
            float zi = Vector3.Dot(rig.chains[0][0].position - o, gz);
            float k = Mathf.Clamp01(c);
            for (int j = 0; j < 3; j++)
            {
                Vector3 q = o + gx * (sx * thumbPath[j].x * sc) + gy * (thumbPath[j].y * sc) + gz * (zi - (0.004f + 0.004f * j) * sc);
                Vector3 seg = th[j + 1].position - th[j].position;
                Vector3 to = q - th[j].position;
                if (seg.sqrMagnitude < 1e-10f || to.sqrMagnitude < 1e-10f) continue;
                Quaternion full = Quaternion.FromToRotation(seg, to);
                th[j].rotation = Quaternion.Slerp(Quaternion.identity, full, k) * th[j].rotation;
            }
        }
    }

    // How unnatural the wrist is for one turn of the hand around the handle: bend squared plus twist squared (degrees).
    float GripCost(HandRig rig, Transform grip, Vector3 axisA, Vector3 wo0, float theta, Vector3 elbow, Quaternion lowerRot)
    {
        Quaternion q = Quaternion.AngleAxis(theta, axisA);
        Vector3 wrist = grip.position + q * wo0;
        Quaternion handRot = q * grip.rotation * rig.basisInv;
        Vector3 forearm = wrist - elbow;
        if (forearm.sqrMagnitude < 1e-8f) return 0f;
        float bend = Vector3.Angle(forearm, handRot * rig.fingLocal);
        Quaternion lr = Quaternion.FromToRotation(lowerRot * rig.forearmLocal, forearm) * lowerRot;   // forearm re-aimed at this wrist
        Quaternion d = Quaternion.Inverse(lr) * handRot * Quaternion.Inverse(rig.restRel);
        float tw = 2f * Mathf.Atan2(Vector3.Dot(new Vector3(d.x, d.y, d.z), rig.forearmLocal), d.w) * Mathf.Rad2Deg;
        tw = Mathf.DeltaAngle(0f, tw);
        return bend * bend + tw * tw;
    }

    // Two-bone reach: the upper arm and forearm are turned so the wrist ends on the target (as far as the arm can reach).
    void ReachArm(Transform upper, Transform lower, Transform hand, Vector3 target, float side, float yaw)
    {
        Vector3 sh = upper.position, el = lower.position, wr = hand.position;
        float l1 = (el - sh).magnitude, l2 = (wr - el).magnitude;
        Vector3 to = target - sh;
        float dist = to.magnitude;
        if (l1 < 1e-4f || l2 < 1e-4f || dist < 1e-4f || float.IsNaN(dist)) return;
        Vector3 u = to / dist;
        float d = Mathf.Clamp(dist, Mathf.Abs(l1 - l2) + 0.01f, l1 + l2 - 0.002f);
        float a = (l1 * l1 - l2 * l2 + d * d) / (2f * d);
        float h = Mathf.Sqrt(Mathf.Max(0f, l1 * l1 - a * a));
        Vector3 pole = Quaternion.Euler(0f, yaw, 0f) * new Vector3(side * elbowPole.x, elbowPole.y, elbowPole.z);
        pole -= u * Vector3.Dot(pole, u);
        pole = pole.sqrMagnitude < 1e-6f ? Vector3.down : pole.normalized;
        Vector3 elbow = sh + u * a + pole * h;
        Vector3 wrist = sh + u * d;
        LimbWorld(upper, lower, elbow - sh);
        LimbWorld(lower, hand, wrist - lower.position);
    }

#if UNITY_EDITOR
    void OnValidate()
    {
        // Version 2: the camera sits at the eyes (measured from the eye mesh) instead of 10 cm in front of the face.
        if (eyeVersion < 2)
        {
            eyeOffset = new Vector3(0f, 0.10f, 0.10f); eyeVersion = 2;
            // Mark it changed so the scene (or the prefab) actually saves it.
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this == null || Application.isPlaying) return;
                if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this)) UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
                UnityEditor.EditorUtility.SetDirty(this);
                if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            };
        }
    }
#endif

    // Turn 'bone' so the line from it to 'child' points along 'bodyDir' (given in body space).
    void Limb(Transform bone, Transform child, Vector3 bodyDir)
    {
        if (bone == null || child == null) return;
        Vector3 cur = child.position - bone.position;
        Vector3 want = curR * bodyDir.normalized;   // body space -> world
        if (cur.sqrMagnitude < 1e-8f || float.IsNaN(want.x + want.y + want.z)) return;
        bone.rotation = Quaternion.FromToRotation(cur, want) * bone.rotation;
    }
}
