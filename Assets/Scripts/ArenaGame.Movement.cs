using System;
using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using PhysicMaterial = UnityEngine.PhysicsMaterial;
using PhysicMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#endif

public partial class ArenaGame
{
    const float RunSpeed = 5.8f;
    float SurfaceSpeed => state.arenaId==SnowId ? RunSpeed*.8f : RunSpeed;
    const float BallRadius = .23f;
    readonly Vector3[] groundVelocity = new Vector3[4];
    readonly Vector3[] stepVelocity = new Vector3[4];
    readonly bool[] usedSlideTouch = new bool[4], usedHeader = new bool[4];
    MeshCollider pitchSurface;
    PhysicMaterial courtContact, sandContact, wetContact, snowContact;
    int contactSurface = -1;
    float dribbleCooldown;

    void ResetMovement()
    {
        Array.Clear(groundVelocity, 0, groundVelocity.Length);
        Array.Clear(stepVelocity, 0, stepVelocity.Length);
        Array.Clear(usedSlideTouch, 0, usedSlideTouch.Length);
        Array.Clear(usedHeader, 0, usedHeader.Length);
        Array.Clear(slideCooldown, 0, slideCooldown.Length);
        dribbleCooldown = 0;
        SetPitchContact(state.arenaId);
    }

    void SetPitchContact(int arena)
    {
        if (contactSurface == arena) return;
        // With the football's 0.65 restitution, Minimum makes the pitch
        // determine the rebound. The goal frames and boards keep their own response.
        if (!courtContact)
        {
            courtContact = new PhysicMaterial("Hard court") {
                bounciness = .58f, bounceCombine = PhysicMaterialCombine.Minimum,
                dynamicFriction = .44f, staticFriction = .55f
            };
            snowContact = new PhysicMaterial("Packed snow") {
                bounciness = .28f, bounceCombine = PhysicMaterialCombine.Minimum,
                dynamicFriction = .55f, staticFriction = .61f
            };
            wetContact = new PhysicMaterial("Wet court") {
                bounciness = .46f, bounceCombine = PhysicMaterialCombine.Minimum,
                dynamicFriction = .21f, staticFriction = .27f
            };
            sandContact = new PhysicMaterial("Packed sand") {
                bounciness = .30f, bounceCombine = PhysicMaterialCombine.Minimum,
                dynamicFriction = .68f, staticFriction = .72f
            };
        }
        pitchSurface.sharedMaterial = arena == SnowId ? snowContact : arena == RainId ? wetContact : arena == 1 ? sandContact : courtContact;
        contactSurface = arena;
    }

    static Vector3 NextRunVelocity(Vector3 velocity, Vector3 target, bool grounded, float dt)
    {
        if (!grounded)
        {
            // Keep the takeoff momentum. An airborne player has very little
            // steering authority and cannot brake by simply releasing the keys.
            if (target.sqrMagnitude < .001f) return velocity;
            return Vector3.MoveTowards(velocity, target, 4f * dt);
        }
        if (velocity.sqrMagnitude < .001f)
            return Vector3.MoveTowards(velocity, target, 23f * dt);

        // Brake along the current path and plant the outside foot before
        // accelerating across it. Cap the resultant change on a sharp cut.
        var along = velocity.normalized;
        float requested = Vector3.Dot(target, along);
        var across = target - along * requested;
        float rate = requested < velocity.magnitude ? 34f : 23f;
        float forwardDelta = Mathf.MoveTowards(velocity.magnitude, Mathf.Max(0, requested), rate * dt) - velocity.magnitude;
        float sideRate = Mathf.Lerp(23f, 16f, velocity.magnitude / RunSpeed);
        var change = along * forwardDelta + Vector3.ClampMagnitude(across, sideRate * dt);
        return Vector3.ClampMagnitude(velocity + Vector3.ClampMagnitude(change, rate * dt), RunSpeed);
    }

    static void SetControllerPose(CharacterController controller, bool low)
    {
        float height = low ? .68f : 1.85f;
        if (controller.height == height) return;
        controller.height = height;
        controller.center = Vector3.up * (low ? .35f : .94f);
    }

    void StepPlayer(int slot, ArenaInput input, float dt)
    {
        var controller = controllers[slot];
        controller.enabled = true;
        bool grounded = controller.isGrounded;
        bool sliding = Time.time < slideUntil[slot];
        var facing = Quaternion.Euler(0, input.yaw, 0);
        var wish = facing * Vector3.ClampMagnitude(new Vector3(input.x, 0, input.z), 1f);

        if (grounded)
        {
            vertical[slot] = input.jump && !sliding ? 7f : -2f;
            usedHeader[slot] = false;
        }
        else vertical[slot] -= 20f * dt;

        if (input.slide && grounded && vertical[slot] <= 0 && Time.time > slideCooldown[slot])
        {
            slideUntil[slot] = Time.time + SlideDuration;
            slideCooldown[slot] = Time.time + 1.5f;
            slideDirection[slot] = facing * Vector3.forward;
            slideHits[slot] = 0;
            usedSlideTouch[slot] = false;
            sliding = true;
            PlaySlideSound(slot);
        }
        avatars[slot].rotation = sliding ? Quaternion.LookRotation(slideDirection[slot]) : facing;
        SetControllerPose(controller, sliding);
        if (sliding)
        {
            float remaining = Mathf.Clamp01((slideUntil[slot] - Time.time) / SlideDuration);
            float slideSpeed = SurfaceSpeed * Mathf.Lerp(.65f, 1.9f, remaining);
            // Contact takes momentum out of the slide as the tackler braces.
            if (slideHits[slot] != 0) slideSpeed = Mathf.Min(slideSpeed, 1.65f * remaining);
            groundVelocity[slot] = slideDirection[slot] * slideSpeed;
        }
        else
        {
            float tractionStep=state.arenaId==SnowId && grounded ? dt*.74f : dt;
            if (state.arenaId==RainId && grounded && vertical[slot]<=0) {
                if(WetFooting(slot,input,wish,dt))return;
                tractionStep *= inWater[slot] ? .61f : .77f;
            }
            groundVelocity[slot] = NextRunVelocity(groundVelocity[slot], wish * SurfaceSpeed, grounded, tractionStep);
        }

        if (grounded && !sliding && vertical[slot] <= 0 && !input.shot && !ball.isKinematic)
            TouchRunningBall(slot, groundVelocity[slot], wish * SurfaceSpeed, dt);
        Vector3 before = avatars[slot].position;
        MoveOnPitch(slot, groundVelocity[slot] + Vector3.up * vertical[slot], dt);
        if (sliding) CheckSlideHits(slot, before, avatars[slot].position);
        if (!ball.isKinematic && resetAt <= Time.time) PlayBall(slot, input, sliding);
    }

    void MoveOnPitch(int slot, Vector3 velocity, float dt)
    {
        var avatar = avatars[slot];
        var controller = controllers[slot];
        Vector3 before = avatar.position;
        var target = before + velocity * dt;
        target.x = Mathf.Clamp(target.x, -13.4f, 13.4f);
        target.z = Mathf.Clamp(target.z, -13.4f, 13.4f);
        float diagonal = Mathf.Abs(target.x) + Mathf.Abs(target.z);
        if (diagonal > 23f)
        {
            target.x *= 23f / diagonal;
            target.z *= 23f / diagonal;
        }
        var flags = controller.Move(target - before);
        if ((flags & CollisionFlags.Above) != 0 && vertical[slot] > 0f) vertical[slot] = 0f;
        stepVelocity[slot] = (avatar.position - before) / dt;
        groundVelocity[slot] = Vector3.ProjectOnPlane(stepVelocity[slot], Vector3.up);
        if (avatar.position.y >= -.5f) return;
        controller.enabled = false;
        avatar.position = Spawn(slot);
        controller.enabled = true;
        groundVelocity[slot] = stepVelocity[slot] = Vector3.zero;
        vertical[slot] = 0;
    }

    static bool WithinBootReach(Vector3 localBall, bool sliding)
    {
        // The ankle can sweep outward a little, but it cannot reach behind the
        // runner or strike a ball at shoulder height. A raised foot can volley.
        float maxHeight = sliding ? .65f : 1.06f;
        if (localBall.z < -.035f || localBall.y < -.08f || localBall.y > maxHeight) return false;
        float side = localBall.x / (sliding ? .61f : .81f);
        float reach = localBall.z / (sliding ? 1.16f : 1.39f);
        float raised = Mathf.Max(0, localBall.y - BallRadius) * .68f;
        return side * side + reach * reach + raised * raised <= 1;
    }

    void StrikeBall(int slot, ArenaInput input, Vector3 localBall)
    {
        Transform striker = avatars[slot];
        Vector3 heading = striker.forward;
        Vector3 incoming = BallVelocity;
        float power = Mathf.Clamp01(input.power);
        float lift = Mathf.Clamp01(input.lift);
        float approach = Mathf.Clamp(Vector3.Dot(groundVelocity[slot], heading), -RunSpeed, RunSpeed);
        float runUp = approach * Mathf.Lerp(.14f, .31f, power);
        float rebound = Mathf.Clamp(-Vector3.Dot(incoming, heading) * .09f, -.65f, 1.55f);
        float offCentre = Mathf.Clamp(localBall.x / .70f, -1, 1);
        Vector3 strike = ShotVelocity(heading, power, lift);
        // A square contact transfers more energy than glancing the side of the
        // ball. Preserve the requested loft and a little of a crossing pass.
        float speed = (strike.magnitude + runUp + rebound) * (1f - .095f * offCentre * offCentre);
        float carry = Mathf.Clamp(Vector3.Dot(incoming, striker.right) * .075f, -.6f, .6f);
        BallVelocity = strike.normalized * speed + striker.right * carry;
        float forwardSpin = Mathf.Lerp(speed * .47f / BallRadius, -Mathf.Lerp(8f, 24f, power),
            Mathf.SmoothStep(0, 1, Mathf.Clamp01(lift / .47f)));
        float sideSpin = offCentre * Mathf.Lerp(7f, 24f, power);
        ball.angularVelocity = striker.right * forwardSpin + Vector3.up * sideSpin;
        shotCooldown[slot] = Time.time + KickDuration;
        dribbleCooldown = .18f;
        RegisterBallTouch(slot, MatchSound.Kick, Mathf.Clamp01(speed / 27f));
    }

    void PlayBall(int slot, ArenaInput input, bool sliding)
    {
        Transform player = avatars[slot];
        Vector3 localBall = player.InverseTransformPoint(ball.position);
        if (!sliding && input.shot && Time.time > shotCooldown[slot] && WithinBootReach(localBall, false))
        {
            StrikeBall(slot, input, localBall);
            return;
        }
        if (sliding)
        {
            if (!usedSlideTouch[slot] && WithinBootReach(localBall, true))
            {
                float pace = Mathf.Clamp(6f + .65f * groundVelocity[slot].magnitude, 7f, 13.2f);
                BallVelocity = player.forward * pace + Vector3.up * 1.2f;
                ball.angularVelocity = player.right * (pace * .52f / BallRadius);
                usedSlideTouch[slot] = true;
                RegisterBallTouch(slot, MatchSound.SlideBall, pace / 13.2f);
            }
            return;
        }
        if (!controllers[slot].isGrounded && vertical[slot] > -1.8f && !usedHeader[slot] &&
            (localBall - Vector3.up * 1.8f).sqrMagnitude < .65f * .65f)
        {
            float pace = 11f + Mathf.Clamp(-Vector3.Dot(BallVelocity, player.forward) * .17f, -.8f, 3.5f);
            BallVelocity = player.forward * pace + Vector3.up * (1.6f + .12f * vertical[slot]);
            ball.angularVelocity = ball.angularVelocity * .3f + player.right * 6f;
            usedHeader[slot] = true;
            RegisterBallTouch(slot, MatchSound.Header, pace / 14.5f);
            return;
        }
    }

    void TouchRunningBall(int slot, Vector3 travel, Vector3 targetVelocity, float dt)
    {
        // Contact is resolved before the capsule moves. This keeps the bottom
        // hemisphere from riding onto the ball while both bodies are advancing.
        if (dribbleCooldown > 0) return;
        float speed = travel.magnitude;
        Vector3 offset = ball.position - avatars[slot].position;
        if (speed < .45f || offset.y > .48f || offset.y < .04f || Mathf.Abs(BallVelocity.y) > 1.5f) return;
        offset.y = 0;
        var direction = travel / speed;
        var ballTravel = Vector3.ProjectOnPlane(BallVelocity, Vector3.up);
        var relative = travel - ballTravel;
        float advance = Vector3.Dot(relative, offset.normalized);
        float lateral = Vector3.Cross(direction, offset).magnitude;
        if (advance < .12f || Vector3.Dot(offset, direction) <= .05f || lateral > .54f ||
            offset.magnitude - advance * dt > .92f ||
            Vector3.Dot(avatars[slot].forward, offset.normalized) < .15f || ballTravel.magnitude > speed + .3f) return;

        // A runner accelerating toward the next stride knocks the ball ahead.
        // Give it matching rolling spin so contact friction does not instantly
        // take away the speed needed to stay in front of the support foot.
        float strideSpeed = Mathf.Min(speed + 23f * .11f, Mathf.Max(speed, Vector3.Dot(targetVelocity, direction)));
        float push = Mathf.Clamp(strideSpeed + .95f - Vector3.Dot(ballTravel, direction), .35f, RunSpeed + 1.2f);
        BallVelocity += push * direction;
        var rollingAxis = Vector3.Cross(Vector3.up, direction);
        float rollingSpin = Vector3.Dot(BallVelocity, direction) / BallRadius;
        ball.angularVelocity += rollingAxis * (rollingSpin - Vector3.Dot(ball.angularVelocity, rollingAxis));
        dribbleCooldown = .13f;
        RegisterBallTouch(slot, MatchSound.Dribble, Mathf.Clamp01(push / (RunSpeed + 1.2f)));
    }

    void ApplyBallResistance(float dt)
    {
        dribbleCooldown = Mathf.Max(0, dribbleCooldown - dt);
        if (ball.IsSleeping()) return;
        Vector3 velocity = BallVelocity;
        // Quadratic drag remains gentle at passing speed and increases on a hard shot.
        velocity /= 1f + (state.arenaId==SnowId ? .017f : .012f) * velocity.magnitude * dt;
        var surfaceRay = new Ray(ball.position, Vector3.down);
        if (Mathf.Abs(velocity.y) < .55f && pitchSurface.Raycast(surfaceRay, out var surfaceHit, BallRadius + .025f))
        {
            if (surfaceHit.distance <= BallRadius + Physics.defaultContactOffset && velocity.sqrMagnitude < .0025f &&
                ball.angularVelocity.sqrMagnitude < .045f)
            {
                ball.Sleep();
                return;
            }
            float resistance = state.arenaId == SnowId ? 2.40f : state.arenaId == RainId ? (ArenaRain.WaterAt(ball.position) ? 2.2f : .60f)
                : state.arenaId == 1 ? 1.55f : .85f;
            Vector3 planar = Vector3.ProjectOnPlane(velocity, Vector3.up);
            var rollingVelocity = Vector3.MoveTowards(planar, Vector3.zero, resistance * dt);
            velocity += rollingVelocity - planar;
            // Rolling friction also removes spin, otherwise contact friction drives
            // the ball forward again after its linear velocity reaches zero.
            ball.angularVelocity = Vector3.MoveTowards(ball.angularVelocity, Vector3.zero, resistance / BallRadius * dt);
        }
        else
        {
            // A spinning ball can alter its course but cannot gain energy
            // through the Magnus force. Rotate the direction at constant speed.
            var spinLift = Vector3.Cross(ball.angularVelocity, velocity) * .004f;
            velocity = (velocity + Vector3.ClampMagnitude(spinLift, 2.1f) * dt).normalized * velocity.magnitude;
        }
        if(state.arenaId==SkyId)
            velocity+=ArenaSky.Crosswind(state.breeze,velocity,ball.position.y)*dt;
        BallVelocity = velocity;
    }

    // Called by the existing player smoke test after kickoff on both arenas.
    void ValidateMovementPhysics()
    {
        const int slot = 0;
        const float dt = .02f;
        var controller = controllers[slot];
        var player = avatars[slot];
        var contact = new ArenaInput();
        Vector3 savedBall = ball.position, savedVelocity = BallVelocity, savedSpin = ball.angularVelocity;
        int arena = state.arenaId;
        try
        {
            ValidateBotChoices();
            ValidateFootwork();
            ResetMovement();
            controller.enabled = false;
            player.position = new Vector3(-4f, .08f, 0);
            controller.enabled = true;
            Physics.SyncTransforms();
            vertical[slot] = 0;
            ball.position = Vector3.up * 4f;
            for (int n = 0; n < 16; n++) StepPlayer(slot, contact, dt);
            Require(controller.isGrounded, "Contact with the pitch persists across simulation ticks");
            contact.z = 1;
            StepPlayer(slot, contact, dt);
            Require(stepVelocity[slot].z > .05f && stepVelocity[slot].z < SurfaceSpeed * .3f, "Standing start gains speed gradually");
            for (int n = 0; n < 18; n++) StepPlayer(slot, contact, dt);
            Require(Mathf.Abs(stepVelocity[slot].z - SurfaceSpeed) < .12f, "All players use the shared running speed");
            ValidateStrike(slot);

            ball.position = player.position + new Vector3(0, .23f, -.6f);
            BallVelocity = Vector3.zero;
            TouchRunningBall(slot, stepVelocity[slot], Vector3.forward * SurfaceSpeed, dt);
            Require(BallVelocity.sqrMagnitude < .001f, "A ball behind the runner stays free");
            ball.position = player.position + new Vector3(0, .23f, .68f);
            TouchRunningBall(slot, stepVelocity[slot], Vector3.forward * SurfaceSpeed, dt);
            Vector3 firstTouch = BallVelocity;
            Require(firstTouch.z > SurfaceSpeed && firstTouch.z < SurfaceSpeed + 1.3f, "A running boot nudges the ball ahead of the next stride");
            TouchRunningBall(slot, stepVelocity[slot], Vector3.forward * SurfaceSpeed, dt);
            Require(BallVelocity == firstTouch, "A single dribble contact does not stack impulses");

            ball.position = Vector3.up * 4f;
            contact.z = 0;
            StepPlayer(slot, contact, dt);
            Require(stepVelocity[slot].z > 0 && stepVelocity[slot].z < SurfaceSpeed, "Releasing run brakes over several steps");
            for (int n = 0; n < 14; n++) StepPlayer(slot, contact, dt);
            Require(stepVelocity[slot].sqrMagnitude < .02f, "Braking comes to rest");
            contact.jump = true;
            float takeoff = player.position.y;
            StepPlayer(slot, contact, dt);
            Require(player.position.y > takeoff + .07f && !controller.isGrounded, "A grounded jump leaves the pitch");
            contact.jump = false;
            ball.position = player.position + Vector3.up * 1.8f;
            PlayBall(slot, contact, false);
            Require(usedHeader[slot] && BallVelocity.z > 10f, "A jumping player can head the ball");
            BallVelocity = Vector3.right;
            PlayBall(slot, contact, false);
            Require(BallVelocity == Vector3.right, "A header applies only once per jump");
            ball.position = Vector3.up * 4f;
            float apex = player.position.y;
            for (int n = 0; n < 48; n++)
            {
                StepPlayer(slot, contact, dt);
                apex = Mathf.Max(apex, player.position.y);
            }
            Require(controller.isGrounded && apex > takeoff + .9f && apex < takeoff + 1.5f, "Jump follows an arc and lands");

            contact.slide = true;
            ball.position = player.position + new Vector3(0, .25f, .85f);
            StepPlayer(slot, contact, dt);
            Require(usedSlideTouch[slot] && BallVelocity.z > 10f, "Grounded slide reaches the ball");
            BallVelocity = Vector3.left;
            PlayBall(slot, contact, true);
            Require(BallVelocity == Vector3.left, "A slide contacts the ball once");

            ball.position = new Vector3(2f, BallRadius, 3f);
            state.arenaId = 0;
            BallVelocity = Vector3.forward * 5f;
            ApplyBallResistance(dt);
            float hardCourtSpeed = BallVelocity.z;
            state.arenaId = 1;
            BallVelocity = Vector3.forward * 5f;
            ApplyBallResistance(dt);
            Require(BallVelocity.z < hardCourtSpeed - .005f && hardCourtSpeed < 5f, "A sand ground pass loses speed faster than a hard-court pass");
            state.arenaId = arena;
            ValidateRunningDribble();
            ValidatePitchRebound();
        }
        finally
        {
            state.arenaId = arena;
            ResetPlayers();
            ball.position = savedBall;
            BallVelocity = savedVelocity;
            ball.angularVelocity = savedSpin;
        }
    }

    void ValidateFootwork()
    {
        Vector3 run = Vector3.forward * RunSpeed;
        Vector3 cut = NextRunVelocity(run, Vector3.right * RunSpeed, true, .02f);
        Require(cut.z > 4.9f && cut.x > 0 && cut.magnitude < RunSpeed,
            "A planted foot sheds speed before changing direction");
        Require(NextRunVelocity(run, Vector3.zero, false, .02f) == run &&
            NextRunVelocity(run, -run, false, .02f).z > RunSpeed - .1f,
            "Jump momentum survives key release and an attempted mid-air reversal");
        Require(!WithinBootReach(new Vector3(0, 1.4f, .4f), false) &&
            !WithinBootReach(new Vector3(0, BallRadius, -.65f), false) &&
            !WithinBootReach(new Vector3(.95f, BallRadius, .2f), false) &&
            !WithinBootReach(new Vector3(0, .9f, .7f), true),
            "A foot cannot kick through a player's back, reach chest height or tackle a high ball");
        Require(WithinBootReach(new Vector3(0, .88f, .8f), false) &&
            WithinBootReach(new Vector3(0, .23f, 1.25f), false),
            "The boot can meet a dropping volley and the runner's next touch");
    }

    void ValidateStrike(int slot)
    {
        var input = new ArenaInput { shot = true, power = .8f, lift = .45f };
        var striker = avatars[slot];
        Vector3 savedVelocity = groundVelocity[slot];
        Vector3 localBall = new Vector3(0, .25f, .85f);
        ball.position = striker.TransformPoint(localBall);
        BallVelocity = ball.angularVelocity = Vector3.zero;
        groundVelocity[slot] = Vector3.zero;
        PlayBall(slot, input, false);
        float standing = BallVelocity.magnitude;
        Require(standing > 22 && Vector3.Dot(ball.angularVelocity, striker.right) < 0,
            "A lofted instep strike produces backspin");
        groundVelocity[slot] = savedVelocity;
        shotCooldown[slot] = 0;
        BallVelocity = Vector3.zero;
        PlayBall(slot, input, false);
        Require(BallVelocity.magnitude > standing + .8f && BallVelocity.magnitude < standing + 2f,
            "A forward run-up adds measured momentum to the same charged shot");
        shotCooldown[slot] = 0;
        BallVelocity = Vector3.zero;
        ball.position = striker.TransformPoint(localBall + Vector3.right * .4f);
        PlayBall(slot, input, false);
        float rightSpin = ball.angularVelocity.y;
        ball.position = striker.position + Vector3.up * 2.5f;
        float beforeFlight = BallVelocity.magnitude;
        ApplyBallResistance(.02f);
        Require(rightSpin > 5 && Vector3.Dot(striker.right, BallVelocity) > .005f && BallVelocity.magnitude < beforeFlight,
            "Glancing contact produces a curling flight without adding energy");
        shotCooldown[slot] = 0;
        BallVelocity = Vector3.zero;
        ball.position = striker.TransformPoint(localBall - Vector3.right * .4f);
        PlayBall(slot, input, false);
        Require(Mathf.Abs(ball.angularVelocity.y + rightSpin) < .01f,
            "Symmetric off-centre strikes bend in opposite directions");
        shotCooldown[slot] = 0;
        dribbleCooldown = 0;
        ball.angularVelocity = Vector3.zero;
    }

    void ValidatePitchRebound()
    {
        var mode = Physics.simulationMode;
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            int beforeBounce=state.arenaId;
            float court = MeasureBounce(0);
            float sand = MeasureBounce(1);
            if(beforeBounce==SnowId) {
                float winter=MeasureBounce(SnowId);
                Require(winter>BallRadius+.055f && winter<sand-.035f && winter<court-.22f,"Packed snow cushions the rebound");
            }
            if(beforeBounce==RainId) {
                float wet=MeasureBounce(RainId);
                Require(wet>sand+.06f && wet<court-.06f,"Wet ground restitution lies between hard court and packed sand");
            }
            Require(court > sand + .20f && sand > BallRadius + .06f,
                "The same falling ball rebounds lower on packed sand than on the hard court");
        }
        finally
        {
            SetPitchContact(state.arenaId);
            Physics.simulationMode = mode;
        }
    }

    float MeasureBounce(int arena)
    {
        int oldArena=state.arenaId;
        state.arenaId=arena;
        SetPitchContact(arena);
        ball.position = new Vector3(2.7f, 2.3f, 2.4f);
        BallVelocity = ball.angularVelocity = Vector3.zero;
        ball.WakeUp();
        Physics.SyncTransforms();
        float peak = 0;
        for (int tick = 0; tick < 64; tick++)
        {
            ApplyBallResistance(.02f);
            Physics.Simulate(.02f);
            if (BallVelocity.y > 0) peak = Mathf.Max(peak, ball.position.y);
        }
        Debug.Log($"ARENA_BOUNCE arena={arena} peak={peak:F3}");
        state.arenaId=oldArena;
        return peak;
    }

    void ValidateRunningDribble()
    {
        var mode = Physics.simulationMode;
        const float dt = .02f;
        const int slot = 0;
        var controller = controllers[slot];
        var player = avatars[slot];
        try
        {
            Physics.simulationMode = SimulationMode.Script;
            ResetPlayers();
            var start = new Vector3(-7, .05f, .5f);
            controller.enabled = false;
            player.position = start;
            controller.enabled = true;
            ball.position = new Vector3(start.x + 1.04f, BallRadius + .015f, start.z);
            BallVelocity = ball.angularVelocity = Vector3.zero;
            ball.WakeUp();
            Physics.SyncTransforms();
            var run = new ArenaInput { yaw = 90f };
            for (int n = 0; n < 12; n++)
            {
                ApplyBallResistance(dt);
                StepPlayer(slot, run, dt);
                Physics.Simulate(dt);
            }
            float surface = player.position.y, highest = surface, minLead = float.MaxValue, largestLead = 0;
            float lastLead = ball.position.x - player.position.x;
            run.z = 1;
            for (int n = 0; n < 120; n++)
            {
                ApplyBallResistance(dt);
                StepPlayer(slot, run, dt);
                Physics.Simulate(dt);
                highest = Mathf.Max(highest, player.position.y);
                lastLead = ball.position.x - player.position.x;
                minLead = Mathf.Min(minLead, lastLead);
                largestLead = Mathf.Max(largestLead, lastLead);
            }
            Debug.Log(string.Format("DRIBBLE_TRACE arena={0} runner={1:F2}m rise={2:F3}m lead={3:F2}..{4:F2}m",
                state.arenaId, player.position.x - start.x, highest - surface, minLead, largestLead));
            Require(player.position.x > start.x + 12*(SurfaceSpeed/RunSpeed) && ball.position.x > start.x + 12.5f*(SurfaceSpeed/RunSpeed), "Actual physics advances the free ball and runner for 120 ticks");
            Require(highest - surface < .065f, "Running against a slow ball keeps both feet at pitch level");
            Require(minLead > .51f && largestLead < 2.7f && lastLead < 2.4f, "A running player keeps the free ball within playing distance without overtaking it");
        }
        finally { Physics.simulationMode = mode; }
    }
}
