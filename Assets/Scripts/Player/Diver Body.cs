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
    public Vector3 eyeOffset = new Vector3(0f, 0.08f, 0.2f);
    [Tooltip("Only if your body mesh still has a head: shrinks it to nothing (leaves a small blob). The setup menu already removes the head from the mesh, so leave this off.")]
    public bool hideHead = false;

    [Header("Holding a weapon (set by the WeaponHolder)")]
    public Transform rightHandTarget;
    public Transform leftHandTarget;
    [Tooltip("Where the elbows bend toward while holding something: x outward, y down, z back (relative to where you face).")]
    public Vector3 elbowPole = new Vector3(0.6f, -1f, -0.4f);

    [Header("Standing on the ground")]
    [Tooltip("When standing, lowers the body so the feet touch the ground instead of hovering. Turn off to place the body purely from the camera.")]
    public bool groundFeet = true;
    [Tooltip("Fine-tune in meters: positive lifts the feet, negative sinks them into the ground.")]
    public float footAdjust = 0f;
    [Tooltip("Thickness of the foot under the ball-of-foot bone, in meters.")]
    public float soleOffset = 0.03f;

    [Header("Swim pose")]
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

    Transform root, head;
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

        all = new[] { clavicleL, clavicleR, upperArmL, upperArmR, lowerArmL, lowerArmR, handL, handR, thighL, thighR, calfL, calfR, footL, footR, head };
        rest = new Quaternion[all.Length];
        for (int i = 0; i < all.Length; i++) rest[i] = all[i] != null ? all[i].localRotation : Quaternion.identity;

        // Which way does this model face? The toes point forward, whatever the export convention was.
        Vector3 face = root.InverseTransformDirection((ballL.position - footL.position) + (ballR.position - footR.position));
        face.y = 0f;
        if (face.sqrMagnitude > 1e-6f) fix = Quaternion.FromToRotation(face.normalized, Vector3.forward);

        sideL = Mathf.Sign((fix * root.InverseTransformPoint(upperArmL.position)).x);
        if (sideL == 0f) sideL = 1f;
        eyeLocal = fix * root.InverseTransformPoint(head.position) + eyeOffset;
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
        float s = root.lossyScale.x;
        if (float.IsNaN(R.x) || float.IsNaN(cameraTransform.position.x)) return;
        curR = R;
        root.SetPositionAndRotation(cameraTransform.position - R * (eyeLocal * s), R * fix);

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

        // Standing: lower the body so the soles touch the ground (the collider's bottom), not float above it.
        if (groundFeet && ballL != null && ballR != null)
        {
            if (cc == null && movement != null) cc = movement.GetComponent<CharacterController>();
            if (cc != null && swimBlend <= 0.001f && walkSpeed01 < 0.05f)
            {
                float lowest = Mathf.Min(Mathf.Min(footL.position.y, footR.position.y), Mathf.Min(ballL.position.y, ballR.position.y)) - soleOffset * s;
                Transform pt = cc.transform;
                float ccBottom = pt.position.y + (cc.center.y - cc.height * 0.5f) * pt.lossyScale.y - cc.skinWidth * 0.5f;
                float want = Mathf.Clamp(ccBottom - lowest + footAdjust, -0.6f, 0.6f);
                standShift = haveStand ? Mathf.Lerp(standShift, want, Mathf.Clamp01(Time.deltaTime * 8f)) : want;
                haveStand = true;
            }
            if (haveStand) root.position += Vector3.up * (standShift * (1f - Mathf.SmoothStep(0f, 1f, swimBlend)));
        }

        // Holding a weapon: the arm reaches for the grip (two-bone reach; the elbow bends outward and down).
        if (rightHandTarget != null) HoldWithArm(upperArmR, lowerArmR, handR, rightHandTarget, 1f, yaw);
        if (leftHandTarget != null) HoldWithArm(upperArmL, lowerArmL, handL, leftHandTarget, -1f, yaw);

        if (hideHead && head != null) head.localScale = Vector3.zero;
        if (logReport && !reported && Time.frameCount > 5) Report();

        // Safety net: if a bad number ever got into the pose, drop back to the rest pose instead of making the body vanish.
        bool bad = float.IsNaN(head.position.x + head.position.y + head.position.z) || float.IsNaN(handL.position.x + handR.position.x + footL.position.x + footR.position.x);
        if (bad)
        {
            for (int i = 0; i < all.Length; i++) if (all[i] != null) all[i].localRotation = rest[i];
            if (!warnedNaN) { warnedNaN = true; Debug.LogError("DiverBody: the pose produced an invalid number and was reset. Please report this.", this); }
        }
    }
    bool warnedNaN;
    CharacterController cc;
    float standShift; bool haveStand;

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
        const float reach = 25f, back = 140f, mid = 82.5f;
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

    // Arm reaches a point: the upper arm and forearm are turned so the hand ends on the target (as far as the arm can reach).
    void HoldWithArm(Transform upper, Transform lower, Transform hand, Transform target, float side, float yaw)
    {
        if (upper == null || lower == null || hand == null || target == null) return;
        Vector3 sh = upper.position, el = lower.position, wr = hand.position;
        float l1 = (el - sh).magnitude, l2 = (wr - el).magnitude;
        Vector3 to = target.position - sh;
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
