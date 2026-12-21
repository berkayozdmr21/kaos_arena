using UnityEngine;

public partial class ArenaGame
{
    // All poses affect visual pivots only. Movement, contact checks and player dimensions
    // stay on the shared CharacterController, regardless of the chosen footballer.
    sealed class PoseRig
    {
        public Transform chest, head;
        public Transform mouth, jaw, lowerLip;
        public Vector3 closedMouth, closedJaw, closedLip;
        public readonly Transform[] ankles = new Transform[2];
        public readonly float[] thighs = new float[2], shins = new float[2];
        public readonly Vector3[] bootContact = new Vector3[2];
        public readonly bool[] planted = new bool[2];
        public Vector3 lastPosition, velocity, acceleration, supportFoot;
        public float phase, airborne, compression, lastYaw, plantedYaw;
        public bool sampled, grounded, supportingShot;
        public int restart;
    }

    // Keep the sole's horizontal contact in world space during the load-bearing
    // part of a stride. Changing speed used to resize an already planted step.
    Vector3 StabilizeStep(int i, int side, float phase, float strength, Vector3 offset)
    {
        var rig = poseRigs[i];
        float stance = Mathf.Lerp(.58f, .36f, strength);
        if (phase >= stance || strength < .045f || rig.airborne > .02f)
        {
            rig.planted[side] = false;
            return offset;
        }
        var thigh = side == 0 ? leftLeg[i] : rightLeg[i];
        Transform hips = bodies[i];
        Vector3 target = thigh.localPosition + offset;
        if (!rig.planted[side])
        {
            rig.bootContact[side] = hips.TransformPoint(target);
            rig.planted[side] = true;
        }
        Vector3 correction = hips.InverseTransformPoint(rig.bootContact[side]) - target;
        correction.y = 0;
        // Release the heel before toe-off and never pull a planted leg across
        // the other leg after abrupt direction changes.
        float load = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.65f, 1, phase / stance));
        return offset + Vector3.ClampMagnitude(correction, .095f) * load * Mathf.InverseLerp(.045f, .16f, strength);
    }

    readonly PoseRig[] poseRigs = new PoseRig[4];

    void BindPoseRig(int slot, Transform model)
    {
        var rig = new PoseRig();
        poseRigs[slot] = rig;
        var hips = bodies[slot];
        rig.chest = new GameObject("Torso animation pivot").transform;
        rig.chest.SetParent(hips, false);
        rig.chest.position = (leftLeg[slot].position + rightLeg[slot].position) * .5f;
        model.SetParent(rig.chest, true);
        leftArm[slot].SetParent(rig.chest, true);
        rightArm[slot].SetParent(rig.chest, true);
        rig.head = ArenaRoster.Wrap(ArenaRoster.Find(model, "Head_Pivot"), rig.chest);
        rig.mouth = ArenaRoster.Wrap(ArenaRoster.Find(rig.head, "Mouth"), rig.head);
        rig.jaw = ArenaRoster.Wrap(ArenaRoster.Find(rig.head, "Jaw"), rig.head);
        rig.closedMouth = rig.mouth.localPosition;
        rig.closedJaw = rig.jaw.localPosition;
        Transform lip = rig.head.GetChild(0).Find("LowerLip");
        if (lip) {
            rig.lowerLip = ArenaRoster.Wrap(lip, rig.head);
            rig.closedLip = rig.lowerLip.localPosition;
        }

        for (int side = 0; side < 2; side++)
        {
            var knee = side == 0 ? leftKnee[slot] : rightKnee[slot];
            var thigh = side == 0 ? leftLeg[slot] : rightLeg[slot];
            rig.thighs[side] = Vector3.Distance(thigh.position, knee.position);
            // All fifteen meshes use the same shin construction, including block heels.
            rig.shins[side] = rig.thighs[side] * (.31f / .34f);
            var ankle = new GameObject(side == 0 ? "Left ankle" : "Right ankle").transform;
            ankle.SetParent(knee, false);
            ankle.localPosition = Vector3.down * rig.shins[side];
            rig.ankles[side] = ankle;
            foreach (var part in knee.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = part.name;
                if (name.StartsWith("Boot_") || name.StartsWith("Sole_") || name.StartsWith("Lace_")
                    || name.StartsWith("HeelShoeUpper_") || name.StartsWith("ToeSole_")
                    || name.StartsWith("BlockHeel_") || name.StartsWith("AnkleStrap_"))
                    part.transform.SetParent(ankle, true);
            }
        }
    }

    // Ankle trajectory relative to its neutral position. While the boot carries weight,
    // backwards travel equals the distance the root moves over the stance portion.
    static Vector3 StepOffset(float phase, float strength, Vector3 direction, float strideLength, out float pitch)
    {
        float stance = Mathf.Lerp(.58f, .36f, strength);
        // Ease away from the idle pose through the first 8% of running speed.
        float reach = .5f * strideLength * stance * Mathf.SmoothStep(0, 1, strength / .08f);
        if (phase < stance)
        {
            float t = phase / stance;
            pitch = Mathf.Lerp(-8, 18, Mathf.SmoothStep(0, 1, t)) * strength * direction.z;
            return direction * Mathf.Lerp(reach, -reach, t)
                + Vector3.up * (Mathf.Max(0, Mathf.Sin(pitch * Mathf.Deg2Rad)) * .21f);
        }
        float swing = (phase - stance) / (1 - stance);
        float lift = Mathf.Sin(Mathf.PI * swing);
        pitch = Mathf.Lerp(18, -8, swing) * strength * direction.z;
        return direction * Mathf.Lerp(-reach, reach, Mathf.SmoothStep(0, 1, swing))
            + Vector3.up * (lift * (.09f + .11f * strength) * strength
                + Mathf.Max(0, Mathf.Sin(pitch * Mathf.Deg2Rad)) * .21f);
    }

    // Bend the knee forward, allowing the planted foot to stay level independently
    // of the shin. Lengths are measured from each FBX after its import conversion.
    void PlaceFoot(int i, int side, Vector3 offset, float pelvisY, float footPitch)
    {
        var rig = poseRigs[i];
        float a = rig.thighs[side], b = rig.shins[side];
        float down = Mathf.Max(.1f, a + b + pelvisY - offset.y);
        float roll = Mathf.Atan2(offset.x, down) * Mathf.Rad2Deg;
        float depth = Mathf.Sqrt(down * down + offset.x * offset.x);
        float aim = -Mathf.Atan2(offset.z, depth) * Mathf.Rad2Deg;
        float d = Mathf.Clamp(Mathf.Sqrt(depth * depth + offset.z * offset.z), Mathf.Abs(a - b) + .001f, a + b - .0001f);
        float thighBend = Mathf.Acos(Mathf.Clamp((a*a + d*d - b*b) / (2*a*d), -1, 1)) * Mathf.Rad2Deg;
        float kneeBend = 180 - Mathf.Acos(Mathf.Clamp((a*a + b*b - d*d) / (2*a*b), -1, 1)) * Mathf.Rad2Deg;
        var thigh = side == 0 ? leftLeg[i] : rightLeg[i];
        var knee = side == 0 ? leftKnee[i] : rightKnee[i];
        thigh.localRotation = Quaternion.AngleAxis(roll, Vector3.forward) * Quaternion.Euler(aim - thighBend, 0, 0);
        knee.localRotation = Quaternion.Euler(kneeBend, 0, 0);
        rig.ankles[side].localRotation = Quaternion.Inverse(thigh.localRotation * knee.localRotation)
            * Quaternion.Euler(footPitch, 0, 0);
    }

    void AnimateFootballer(int i, float dt)
    {
        var rig = poseRigs[i];
        var player = avatars[i];
        Vector3 displacement = player.position - rig.lastPosition;
        float heading = player.eulerAngles.y;
        float yawStep = Mathf.DeltaAngle(rig.lastYaw, heading);
        bool live = state.phase == 1 && !state.holding && state.lives[i] > 0;
        bool grounded = !live || RenderGrounded(i);
        bool reset = !rig.sampled || rig.restart != state.restartId || !live || dt <= 0
            || dt > .18f || displacement.sqrMagnitude > 1.8f * 1.8f;
        rig.lastPosition = player.position;
        rig.lastYaw = heading;
        rig.restart = state.restartId;
        rig.sampled = true;
        if (reset)
        {
            rig.velocity = rig.acceleration = Vector3.zero;
            rig.grounded = grounded;
            rig.phase = .25f;
            rig.airborne = rig.compression = rig.plantedYaw = 0;
            rig.planted[0] = rig.planted[1] = rig.supportingShot = false;
        }
        else
        {
            Vector3 measured = host ? stepVelocity[i] : displacement / dt;
            float previousVertical = rig.velocity.y;
            Vector3 previous = rig.velocity;
            rig.velocity = Vector3.Lerp(previous, Vector3.ClampMagnitude(measured, 18), 1 - Mathf.Exp(-18 * dt));
            Vector3 acceleration = Vector3.ClampMagnitude((rig.velocity - previous) / dt, 35);
            rig.acceleration = Vector3.Lerp(rig.acceleration, acceleration, 1 - Mathf.Exp(-12 * dt));
            rig.compression *= Mathf.Exp(-12 * dt);
            if (!rig.grounded && grounded && previousVertical < -.8f)
                rig.compression = Mathf.Clamp01(-previousVertical / 6);
            rig.grounded = grounded;
            rig.airborne = Mathf.MoveTowards(rig.airborne, grounded ? 0 : 1, dt * 12);
        }

        Vector3 local = player.InverseTransformDirection(rig.velocity);
        var horizontal = new Vector3(local.x, 0, local.z);
        float speed = horizontal.magnitude;
        float strength = Mathf.Clamp01(speed / RunSpeed);
        float strideLength = Mathf.Lerp(.8f, 2.15f, strength) * Mathf.Sqrt(strength);
        float slide = live ? Mathf.Clamp01(RenderSlidePose(i)) : 0;
        float fall = live ? RenderFallProgress(i) : -1;
        float kick = live ? RenderKickProgress(i) : -1;
        if (!reset && grounded && slide <= 0 && fall < 0 && kick < 0)
        {
            float plant = Mathf.Clamp01(1 - strength * 2);
            rig.plantedYaw = Mathf.Clamp(rig.plantedYaw - yawStep * plant, -38, 38)
                * Mathf.Exp(-10 * dt);
        }
        else rig.plantedYaw = 0;
        if (grounded && fall < 0 && slide < .02f && strideLength > .001f)
            rig.phase = Mathf.Repeat(rig.phase + dt * speed / strideLength, 1);
        Vector3 direction = speed > .01f ? horizontal / speed : Vector3.zero;
        Vector3 forces = player.InverseTransformDirection(rig.acceleration);
        ApplyRunningPose(i, strength, direction, strideLength, forces);
        if (live)
        {
            if (slide > 0 || fall >= 0)
                rig.planted[0] = rig.planted[1] = rig.supportingShot = false;
            else
                ApplyShotPose(i, RenderShotCharge(i), kick, kick >= 0 ? ImpactPower(i) : 0);
            if (slide > 0) ApplyBodyPose(i, slide);
            if (fall >= 0) ApplyFallPose(i, fall);
        }
        ApplyVocalPose(i);
    }

    void ApplyVocalPose(int slot)
    {
        var rig = poseRigs[slot];
        float duration = voiceDuration[slot];
        float t = duration > 0 ? (Time.time - voiceStarted[slot]) / duration : 1;
        float open = Mathf.SmoothStep(0, 1, t / .12f) *
            (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.53f, .90f, t)));
        open *= .93f + .07f * Mathf.Sin(31 * t);
        rig.mouth.localScale = new Vector3(1 - .23f * open, 1 + 4.1f * open, 1);
        rig.mouth.localPosition = rig.closedMouth + new Vector3(0, -.025f, .026f) * open;
        rig.jaw.localPosition = rig.closedJaw - Vector3.up * (.024f * open);
        if (rig.lowerLip) rig.lowerLip.localPosition = rig.closedLip - Vector3.up * (.05f * open);
        if (!cheering[slot] || t >= 1 || (!state.holding && state.phase != 2)) return;
        float raise = Mathf.SmoothStep(0, 1, t / .23f) *
            (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.60f, 1, t)));
        MixJoint(rig.head, -12, 8, 0, raise);
        MixJoint(rig.chest, -8, -9, 4, raise);
        MixJoint(rightArm[slot], -14, 6, 137, raise);
        MixJoint(rightElbow[slot], -38, 0, 0, raise);
        MixJoint(leftArm[slot], 8, 0, -72, raise);
    }

    void ApplyRunningPose(int i, float strength, Vector3 direction, float strideLength, Vector3 forces)
    {
        var rig = poseRigs[i];
        float wave = Mathf.Cos(rig.phase * 2 * Mathf.PI);
        float breathing = Mathf.Sin(Time.time * 2 + i);
        float leftPitch, rightPitch;
        Vector3 l = StepOffset(rig.phase, strength, direction, strideLength, out leftPitch);
        Vector3 r = StepOffset(Mathf.Repeat(rig.phase + .5f, 1), strength, direction, strideLength, out rightPitch);
        // Recover some of the crouch mid-step with each transfer of weight.
        float pelvisY = -.012f - strength * (.062f + .044f * wave * wave) - .085f * rig.compression;
        float air = rig.airborne;
        float rise = Mathf.InverseLerp(-5, 5, rig.velocity.y);
        l = Vector3.Lerp(l, new Vector3(-.025f, .09f + .075f * rise, .07f), air);
        r = Vector3.Lerp(r, new Vector3(.025f, .07f + .1f * rise, -.09f), air);
        bodies[i].localRotation = Quaternion.Euler(0, rig.plantedYaw, 0);
        bodies[i].localPosition = Vector3.up * pelvisY;
        l = StabilizeStep(i, 0, rig.phase, strength, l);
        r = StabilizeStep(i, 1, Mathf.Repeat(rig.phase + .5f, 1), strength, r);
        PlaceFoot(i, 0, l, pelvisY, Mathf.Lerp(leftPitch, 13, air));
        PlaceFoot(i, 1, r, pelvisY, Mathf.Lerp(rightPitch, 20, air));

        float weightShift = wave * strength * (1 - air);
        float lean = strength * direction.z * 8 + Mathf.Clamp(forces.z * .28f, -8, 8);
        float bank = -Mathf.Clamp(forces.x * .32f, -9, 9) - direction.x * strength * 4;
        rig.chest.localRotation = Quaternion.Euler(lean + 12 * rig.compression + 3 * air + breathing * .55f,
            -weightShift * 7 - rig.plantedYaw * .43f, bank - weightShift * 2);
        rig.head.localRotation = Quaternion.Euler(-lean * .6f, weightShift * 4 - rig.plantedYaw * .52f,
            -bank * .6f + weightShift * 1.5f);
        float pump = 32 * weightShift * direction.z;
        float spread = 7 + 14 * Mathf.Abs(direction.x) * strength + 24 * air;
        leftArm[i].localRotation = Quaternion.Euler(pump - 12 * air, 0, -spread);
        rightArm[i].localRotation = Quaternion.Euler(-pump + 8 * air, 0, spread);
        leftElbow[i].localRotation = Quaternion.Euler(-14 - 42 * strength - 9 * weightShift, 0, 0);
        rightElbow[i].localRotation = Quaternion.Euler(-14 - 42 * strength + 9 * weightShift, 0, 0);
    }

    static void MixJoint(Transform joint, float x, float y, float z, float weight)
    {
        joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(x, y, z), weight);
    }

    void SupportShot(int i, float weight, float compression)
    {
        var rig = poseRigs[i];
        var hips = bodies[i];
        var thigh = leftLeg[i];
        var knee = leftKnee[i];
        var boot = rig.ankles[0];
        Vector3 neutral = thigh.localPosition - Vector3.up * (rig.thighs[0] + rig.shins[0]);
        if (!rig.supportingShot)
        {
            // Aim the supporting foot just ahead of the hip. A runner steps
            // farther forward so the body can pass over that foot at contact.
            float lead = Mathf.Lerp(.055f, .2f, Mathf.Clamp01(Vector3.Dot(rig.velocity, avatars[i].forward) / RunSpeed));
            rig.supportFoot = avatars[i].TransformPoint(neutral + Vector3.forward * lead);
            rig.supportingShot = true;
        }
        Vector3 target = hips.InverseTransformPoint(rig.supportFoot) - neutral;
        float reach = new Vector2(target.x, target.z).magnitude;
        weight *= 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.25f, .48f, reach));
        float shift = Mathf.Sign(thigh.localPosition.x) * .055f;
        hips.localPosition = Vector3.Lerp(hips.localPosition, new Vector3(shift, -.07f - compression, .028f), weight);
        target = hips.InverseTransformPoint(rig.supportFoot) - neutral;
        target.y = 0;
        var hipRotation = thigh.localRotation;
        var kneeRotation = knee.localRotation;
        var bootRotation = boot.localRotation;
        PlaceFoot(i, 0, target, hips.localPosition.y, 0);
        thigh.localRotation = Quaternion.Slerp(hipRotation, thigh.localRotation, weight);
        knee.localRotation = Quaternion.Slerp(kneeRotation, knee.localRotation, weight);
        boot.localRotation = Quaternion.Slerp(bootRotation, boot.localRotation, weight);
    }

    void ApplyShotPose(int i, float chargeLevel, float kickProgress, float strength)
    {
        var rig = poseRigs[i];
        float running = Mathf.Clamp01(Vector3.ProjectOnPlane(rig.velocity, Vector3.up).magnitude / RunSpeed);
        float planted = 1 - rig.airborne;
        if (kickProgress >= 0)
        {
            // Physics marks the instant of contact. First drive the instep
            // through the ball, then let the shoulders and elbows catch up.
            float recover = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.29f, 1, kickProgress));
            float follow = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .29f, kickProgress));
            float twist = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .48f, kickProgress));
            float weight = 1 - recover;
            float extension = Mathf.Lerp(8, 35, strength) * follow;
            SupportShot(i, weight * planted, .036f * (1 - follow));
            MixJoint(rightLeg[i], -45 - extension, -4 - 10 * twist, 5 - 10 * twist, weight);
            MixJoint(rightKnee[i], 19 - 13 * follow + 23 * recover, 0, 0, weight);
            MixJoint(rig.ankles[1], 35 - 16 * follow, -7, 0, weight);
            MixJoint(rig.chest, 10 + 8 * strength, -4 - (10 + 13 * strength) * twist, 8, weight);
            MixJoint(rig.head, -9, 6 + 12 * twist, -5, weight);
            MixJoint(leftArm[i], -18 + 36 * twist, 0, -43 - 9 * strength, weight);
            MixJoint(rightArm[i], 23 - 38 * twist, 0, 24, weight);
            MixJoint(leftElbow[i], -28, 0, 0, weight);
            MixJoint(rightElbow[i], -30 - 22 * twist, 0, 0, weight);
        }
        else if (chargeLevel > 0)
        {
            float load = Mathf.SmoothStep(0, 1, Mathf.Sqrt(Mathf.Clamp01(chargeLevel)));
            float preparation = load * Mathf.Lerp(1, .45f, running);
            if (running < .22f) SupportShot(i, load * planted * (1 - running / .22f), 0);
            else rig.supportingShot = false;
            MixJoint(rightLeg[i], 24, 5, 8, preparation);
            MixJoint(rightKnee[i], 62, 0, 0, preparation);
            MixJoint(rig.ankles[1], -18, 0, 0, preparation);
            MixJoint(rig.chest, 7, 21, 9, load);
            MixJoint(rig.head, -1, -16, -7, load);
            MixJoint(leftArm[i], -25, 0, -40, load);
            MixJoint(rightArm[i], 29, 0, 19, load);
            MixJoint(leftElbow[i], -27, 0, 0, load);
        }
        else rig.supportingShot = false;
    }

    // Rotate about the pelvis and lower the contact point toward the ground.
    void GroundPose(int i, Quaternion targetRotation, float hipHeight, float weight)
    {
        Vector3 pivot = Vector3.up * .8f;
        var body = bodies[i];
        var hips = body.localPosition + body.localRotation * pivot;
        body.localRotation = Quaternion.Slerp(body.localRotation, targetRotation, weight);
        body.localPosition = Vector3.Lerp(hips, Vector3.up * hipHeight, weight) - body.localRotation * pivot;
    }

    void ApplyBodyPose(int i, float amount)
    {
        if (amount <= 0)
        {
            bodies[i].localRotation = Quaternion.identity;
            bodies[i].localPosition = Vector3.zero;
            return;
        }
        var rig = poseRigs[i];
        GroundPose(i, Quaternion.Euler(-78, 0, -8), .32f, amount);
        MixJoint(rig.chest, 11, -8, 0, amount);
        MixJoint(rig.head, 25, 6, 2, amount);
        MixJoint(rightLeg[i], -7, 0, 7, amount);
        MixJoint(rightKnee[i], 8, 0, 0, amount);
        MixJoint(leftLeg[i], -40, 0, -15, amount);
        MixJoint(leftKnee[i], 82, 0, 0, amount);
        MixJoint(rig.ankles[0], -18, 0, 0, amount);
        MixJoint(rig.ankles[1], 10, 0, 0, amount);
        MixJoint(leftArm[i], 28, 10, -27, amount);
        MixJoint(rightArm[i], -22, 0, 40, amount);
        MixJoint(leftElbow[i], -12, 0, 0, amount);
        MixJoint(rightElbow[i], -33, 0, 0, amount);
    }

    void ApplyFallPose(int i, float progress)
    {
        Vector3 direction = knockDirection[i];
        if (!host)
        {
            var frame = renderFrame.first;
            var directions = frame != null && frame.fallProgress[i] >= 0 ? frame.fallDirections : state.fallDirections;
            if (directions != null && directions.Length == 4) direction = directions[i];
        }
        PoseTackleReaction(i, progress, avatars[i].InverseTransformDirection(direction));
    }

    void PoseTackleReaction(int i, float progress, Vector3 shove)
    {
        var rig = poseRigs[i];
        // Roll onto the hit side. A frontal challenge sweeps the feet forward,
        // a hit from behind sends the shoulders forward first.
        bool ontoLeft = shove.x <= 0;
        float side = ontoLeft ? 1 : -1;
        float pitch = Mathf.Clamp(shove.z, -1, 1) * 42;
        var fallRotation = Quaternion.AngleAxis(pitch * side, Vector3.up)
            * Quaternion.AngleAxis(88 * side, Vector3.forward);
        float drop = Mathf.SmoothStep(0, 1, progress / .235f);
        float stand = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.58f, 1, progress));
        float weight = drop * (1 - stand);
        float brace = Mathf.Sin(Mathf.PI * Mathf.Clamp01(progress / .27f));
        float push = Mathf.Sin(Mathf.PI * stand);
        float bounce = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.235f, .39f, progress));
        var pivot = Quaternion.AngleAxis(-7 * side * bounce, Vector3.forward) * fallRotation;
        GroundPose(i, pivot, .365f + .044f * bounce, weight);
        // A bent supporting knee and an early arm reach precede impact. On
        // recovery the hand pushes first, then the torso follows the hips up.
        float reach = Mathf.Clamp01(weight + .8f * brace + .7f * push);
        MixJoint(rig.chest, 12 + 24 * push, -side * 15, -side * 4, reach);
        MixJoint(rig.head, 9 + 4 * bounce, 9 * side, -11 * side, reach);
        var lowerLeg = ontoLeft ? leftLeg[i] : rightLeg[i];
        var upperLeg = ontoLeft ? rightLeg[i] : leftLeg[i];
        var lowerKnee = ontoLeft ? leftKnee[i] : rightKnee[i];
        var upperKnee = ontoLeft ? rightKnee[i] : leftKnee[i];
        MixJoint(lowerLeg, -22 - 32 * push, 0, 6 * side, reach);
        MixJoint(upperLeg, -43 - 12 * bounce, 0, 11 * side, reach);
        MixJoint(lowerKnee, 42 + 46 * push, 0, 0, reach);
        MixJoint(upperKnee, 70 + 15 * brace, 0, 0, reach);
        MixJoint(rig.ankles[0], -12, 0, 0, reach);
        MixJoint(rig.ankles[1], 8, 0, 0, reach);
        var lowerArm = ontoLeft ? leftArm[i] : rightArm[i];
        var upperArm = ontoLeft ? rightArm[i] : leftArm[i];
        var lowerElbow = ontoLeft ? leftElbow[i] : rightElbow[i];
        var upperElbow = ontoLeft ? rightElbow[i] : leftElbow[i];
        MixJoint(lowerArm, -62 + 22 * push, 0, side * (14 - 35 * brace), reach);
        MixJoint(upperArm, -33 + 10 * bounce, 0, side * (25 + 34 * brace), reach);
        MixJoint(lowerElbow, -52 + 38 * push, 0, 0, reach);
        MixJoint(upperElbow, -52 - 15 * push, 0, 0, reach);
    }

    void CheckAnimationPoses()
    {
        float solePitch;
        Require(StepOffset(.1f, 0, Vector3.forward, 1, out solePitch) == Vector3.zero &&
            StepOffset(.1f, .001f, Vector3.forward, 1, out solePitch).magnitude < .001f,
            "First step leaves idle without a foot-position jump");
        int restoreCharacter = shownCharacter[0], restoreKit = shownKit[0];
        for (int character = 0; character < ArenaRosterRules.Count; character++)
        {
            RebuildCharacter(0, character, character);
            var built = poseRigs[0];
            Require(leftArm[0].localPosition.x < 0 && rightArm[0].localPosition.x > 0 &&
                built.mouth && built.jaw && (character < 10 || built.lowerLip),
                "Facial expression and outward arm orientation: " + ArenaRoster.Get(character).name);
            Require(built.ankles[0].childCount > 0 && built.ankles[1].childCount > 0
                && built.thighs[0] > .15f && built.shins[0] > .15f,
                "Shared running rig binds both shoes and legs: " + ArenaRoster.Get(character).name);
        }
        RebuildCharacter(0, restoreCharacter, restoreKit);
        var rig = poseRigs[0];
        Vector3 root = avatars[0].position;
        Vector3 hips = bodies[0].localPosition;
        bodies[0].localPosition = Vector3.down * .09f;
        var requested = new Vector3(.12f, .02f, .15f);
        PlaceFoot(0, 0, requested, -.09f, 0);
        Vector3 endpoint = avatars[0].InverseTransformPoint(rig.ankles[0].position);
        Vector3 neutral = leftLeg[0].localPosition - Vector3.up * (rig.thighs[0] + rig.shins[0]);
        Require(Vector3.Distance(endpoint, neutral + requested) < .008f, "Stance solver reaches planted ankle in forward and lateral axes");
        Require(Vector3.Dot(rig.ankles[0].up, avatars[0].up) > .998f, "Support boot stays level through knee bend");
        ApplyShotPose(0, 1, -1, 0);
        Quaternion windup = rightLeg[0].localRotation;
        Vector3 contactBoot = rig.ankles[0].position;
        ApplyShotPose(0, 0, .2f, 1);
        Require(Quaternion.Angle(windup, rightLeg[0].localRotation) > 65, "Shot moves from backswing through the ball");
        Require(Vector3.Distance(contactBoot, rig.ankles[0].position) < .005f, "Support foot stays planted through a stationary strike");
        Quaternion hardKick = rightLeg[0].localRotation;
        ApplyShotPose(0, 0, .2f, 0);
        Require(Quaternion.Angle(hardKick, rightLeg[0].localRotation) > 15, "Driven shot extends farther than a soft tap");
        ApplyRunningPose(0, 0, Vector3.zero, 0, Vector3.zero);
        PoseTackleReaction(0, .42f, Vector3.right);
        Require(Vector3.Dot(bodies[0].up, avatars[0].right) > .9f, "A rightward tackle rolls onto the right side");
        PoseTackleReaction(0, .42f, Vector3.left);
        Require(Vector3.Dot(bodies[0].up, avatars[0].right) < -.9f, "A leftward tackle rolls onto the left side");
        ApplyRunningPose(0, 0, Vector3.zero, 0, Vector3.zero);
        ApplyBodyPose(0, 1);
        Require(Quaternion.Angle(leftKnee[0].localRotation, rightKnee[0].localRotation) > 50,
            "Slide extends one leg and folds the other");
        Require((avatars[0].position - root).sqrMagnitude < .000001f, "Changing pose leaves collision root fixed");
        rig.sampled = false;
        ApplyRunningPose(0, 0, Vector3.zero, 1.1f, Vector3.zero);
        bodies[0].localPosition = hips;
    }
}
