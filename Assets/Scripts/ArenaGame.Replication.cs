using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ArenaGame
{
    const float KickDuration = .25f;
    readonly SnapshotPlayback playback = new SnapshotPlayback();
    RenderFrame renderFrame;
    const double InputTimeout = .4;
    readonly double[] lastRemoteInput = new double[4];

    // Older clients omit the generation (zero). Updated clients echo it to
    // distinguish commands buffered by TCP before a stall from new commands.
    static int SnapshotInputGeneration(ArenaState snapshot, int slot) =>
        Four(snapshot.inputGeneration) ? snapshot.inputGeneration[slot] : 0;

    static void ClearRemoteControls(ArenaInput input)
    {
        input.x = input.z = input.power = input.lift = input.shotCharge = 0;
        input.jump = input.slide = input.shot = false;
    }

    void ResetRemoteInput(int slot)
    {
        ClearRemoteControls(inputs[slot]);
        lastRemoteInput[slot] = 0;
        int generation = state.inputGeneration[slot];
        state.inputGeneration[slot] = generation == int.MaxValue ? 1 : generation + 1;
    }

    void ExpireRemoteInput(int slot, double now)
    {
        if (lastRemoteInput[slot] > 0 && now - lastRemoteInput[slot] >= InputTimeout)
            ResetRemoteInput(slot);
    }

    void AcceptRemoteInput(int slot, ArenaInput input, double arrived, double now)
    {
        ExpireRemoteInput(slot, now);
        if (state.holding || (state.arenaId==RainId && Time.time < downUntil[slot]) || state.lives[slot] <= 0 || input.restartId != state.restartId ||
            now - arrived >= InputTimeout ||
            (input.inputGeneration != 0 && input.inputGeneration != state.inputGeneration[slot])) return;
        var previous = inputs[slot];
        if (previous.shot && !input.shot) {
            input.power = previous.power;
            input.lift = previous.lift;
        }
        input.shot |= previous.shot;
        input.jump |= previous.jump;
        input.slide |= previous.slide;
        inputs[slot] = input;
        lastRemoteInput[slot] = arrived;
    }

    // Gameplay and input gates always use the latest host state. Only the
    // visible player, ball and joint transforms run on the buffered timeline.
    sealed class SnapshotPlayback
    {
        const double BufferSeconds = .09;
        const double LegacyInterval = .06;
        readonly List<ArenaState> frames = new List<ArenaState>(12);
        double cursor;

        public void Clear() { frames.Clear(); }

        public bool Push(ArenaState next)
        {
            ArenaState previous = frames.Count > 0 ? frames[frames.Count - 1] : null;
            if (!next.hasMotion)
                next.physicsTime = previous == null ? 0 : previous.physicsTime + LegacyInterval;

            bool discontinuity = previous == null || previous.restartId != next.restartId ||
                previous.phase != next.phase || previous.holding != next.holding ||
                previous.arenaId != next.arenaId || previous.hasMotion != next.hasMotion;
            if (!discontinuity && next.physicsTime <= previous.physicsTime)
                return false;

            if (discontinuity || next.physicsTime - previous.physicsTime > .4)
            {
                frames.Clear();
                cursor = next.physicsTime - BufferSeconds;
            }
            if (frames.Count == 12) frames.RemoveAt(0);
            frames.Add(next);
            return true;
        }

        public RenderFrame Sample(float deltaTime)
        {
            if (frames.Count == 0) return default;
            double latest = frames[frames.Count - 1].physicsTime;
            double lead = latest - cursor;
            // When TCP batches arrive, shed excess latency gradually. A long
            // stall can discard old poses; never project past the host.
            if (lead > .32) cursor = latest - BufferSeconds;
            double rate = lead > .15 ? 1.08 : lead < .04 ? .92 : 1;
            cursor = Math.Min(latest, cursor + Math.Max(0, deltaTime) * rate);
            while (frames.Count > 1 && frames[1].physicsTime <= cursor)
                frames.RemoveAt(0);
            return new RenderFrame(frames[0], frames.Count > 1 ? frames[1] : frames[0], cursor);
        }
    }

    readonly struct RenderFrame
    {
        public readonly ArenaState first, second;
        public readonly float fraction, duration;

        public RenderFrame(ArenaState first, ArenaState second, double time)
        {
            this.first = first;
            this.second = second;
            duration = (float)(second.physicsTime - first.physicsTime);
            fraction = duration > 0 ? Mathf.Clamp01((float)(time - first.physicsTime) / duration) : 0;
        }

        public Vector3 Position(int slot) =>
            Vector3.Lerp(first.positions[slot], second.positions[slot], fraction);

        public float Yaw(int slot) =>
            Mathf.LerpAngle(first.angles[slot], second.angles[slot], fraction);

        public float Action(float from, float to, float actionDuration)
        {
            if (fraction <= 0) return from;
            if (fraction >= 1) return to;
            if (from < 0 && to < 0) return -1;
            if (to >= 0 && (from < 0 || to < from))
            {
                float age = to - (1f - fraction) * duration / actionDuration;
                if (age >= 0) return age;
            }
            if (from < 0) return -1;
            if (to < from) {
                float age = from + fraction * duration / actionDuration;
                return age < 1 ? age : -1;
            }
            return Mathf.Lerp(from, to, fraction);
        }

        public Quaternion BallRotation()
        {
            // Shortest-arc rotation alone can make a fast rolling ball appear
            // to rotate backwards. Keep the host angular velocity's winding
            // and blend the endpoint correction if the spin exceeds half a turn.
            Vector3 spin = (first.ballAngularVelocity + second.ballAngularVelocity) * .5f;
            float angle = spin.magnitude * Mathf.Rad2Deg * duration;
            if (angle < 175f)
                return Quaternion.Slerp(first.ballRotation, second.ballRotation, fraction);
            Quaternion fullTurn = Quaternion.AngleAxis(angle, spin) * first.ballRotation;
            Quaternion correction = second.ballRotation * Quaternion.Inverse(fullTurn);
            return Quaternion.Slerp(Quaternion.identity, correction, fraction) *
                Quaternion.AngleAxis(angle * fraction, spin) * first.ballRotation;
        }
    }

    static bool Four(Array values) => values != null && values.Length == 4;
    bool FiniteVector(Vector3 v) => Finite(v.x) && Finite(v.y) && Finite(v.z);

    bool ValidSnapshot(ArenaState s)
    {
        if (s == null || s.arenaId < 0 || s.arenaId > SkyId || !FiniteVector(s.breeze) || s.breeze.sqrMagnitude>1.01f || s.kind != "state-beach-v1" || s.you < 0 || s.you > 3 ||
            !Four(s.positions) || !Four(s.angles) || !Four(s.slidePose) ||
            !Four(s.fallProgress) || !Four(s.kicking) || !Four(s.present) ||
            !Four(s.names) || !Four(s.kits) || !Four(s.characters) ||
            !Four(s.ready) || !Four(s.lives) || !FiniteVector(s.ball)) return false;
        if (s.hasMotion && (!Four(s.grounded) || !Four(s.shotCharge) || !Four(s.kickProgress) ||
            double.IsNaN(s.physicsTime) || double.IsInfinity(s.physicsTime) ||
            !FiniteVector(s.ballAngularVelocity) ||
            !(Mathf.Abs(Quaternion.Dot(s.ballRotation, s.ballRotation) - 1) < .02f))) return false;
        for (int i = 0; i < 4; i++)
        {
            if (!FiniteVector(s.positions[i]) || !Finite(s.angles[i]) || !Finite(s.slidePose[i]) ||
                !Finite(s.fallProgress[i]) ||
                (s.hasMotion && (!Finite(s.shotCharge[i]) || !Finite(s.kickProgress[i])))) return false;
        }
        return true;
    }

    void WriteMotionSnapshot()
    {
        state.hasMotion = true;
        state.physicsTime = Time.fixedTimeAsDouble;
        state.ballRotation = ball.rotation;
        state.ballAngularVelocity = ball.isKinematic ? Vector3.zero : ball.angularVelocity;
        for (int i = 0; i < 4; i++) {
            state.grounded[i] = RenderGrounded(i);
            state.fallDirections[i] = knockDirection[i];
            state.kickProgress[i] = RenderKickProgress(i);
            state.shotCharge[i] = RenderShotCharge(i);
        }
    }

    void PresentRemotePlayer(int slot)
    {
        if (renderFrame.first == null) return;
        controllers[slot].enabled = false;
        avatars[slot].SetPositionAndRotation(renderFrame.Position(slot),
            Quaternion.Euler(0, renderFrame.Yaw(slot), 0));
    }

    void PresentRemoteBall()
    {
        if (renderFrame.first == null) return;
        ball.position = Vector3.Lerp(renderFrame.first.ball, renderFrame.second.ball, renderFrame.fraction);
        if (renderFrame.first.hasMotion) ball.rotation = renderFrame.BallRotation();
    }

    float RenderSlidePose(int i) => host ? SlidePose(i) : renderFrame.first == null ? 0 :
        Mathf.Lerp(renderFrame.first.slidePose[i], renderFrame.second.slidePose[i], renderFrame.fraction);

    float RenderFallProgress(int i) => host ? FallProgress(i) : renderFrame.first == null ? -1 :
        renderFrame.Action(renderFrame.first.fallProgress[i], renderFrame.second.fallProgress[i], FallDuration);

    float RenderKickProgress(int i)
    {
        if (host) return shotCooldown[i] > Time.time ?
            Mathf.Clamp01(1 - (shotCooldown[i] - Time.time) / KickDuration) : -1;
        if (renderFrame.first == null) return -1;
        if (!renderFrame.first.hasMotion) return renderFrame.first.kicking[i] ? .45f : -1;
        return renderFrame.Action(renderFrame.first.kickProgress[i], renderFrame.second.kickProgress[i], KickDuration);
    }

    bool RenderGrounded(int i)
    {
        if (host) return state.phase != 1 || state.holding || !state.present[i] || state.lives[i] <= 0 ||
            !controllers[i].enabled || controllers[i].isGrounded;
        if (renderFrame.first == null) return true;
        return renderFrame.first.hasMotion ? renderFrame.first.grounded[i] : renderFrame.Position(i).y < .15f;
    }

    float RenderShotCharge(int i)
    {
        if (host) {
            if (state.phase != 1 || state.holding || !state.present[i] || state.lives[i] <= 0 ||
                Time.time < downUntil[i] || Time.time < slideUntil[i] || inputs[i].restartId != state.restartId) return 0;
            return inputs[i].shotCharge;
        }
        if (renderFrame.first == null || !renderFrame.first.hasMotion) return 0;
        return Mathf.Lerp(renderFrame.first.shotCharge[i], renderFrame.second.shotCharge[i], renderFrame.fraction);
    }

    void RunReplicationChecks()
    {
        CheckRemoteInputExpiry();
        var a = new ArenaState { hasMotion = true, physicsTime = 5, phase = 1, ballRotation = Quaternion.identity };
        var b = new ArenaState { hasMotion = true, physicsTime = 5.06, phase = 1, ballRotation = Quaternion.AngleAxis(240, Vector3.right) };
        b.positions[0] = Vector3.right * .3f;
        a.angles[0] = 350; b.angles[0] = 10;
        a.ballAngularVelocity = b.ballAngularVelocity = Vector3.right * (240 * Mathf.Deg2Rad / .06f);
        var mid = new RenderFrame(a, b, 5.03);
        Require(Mathf.Abs(mid.Position(0).x - .15f) < .001f && Mathf.Abs(Mathf.DeltaAngle(mid.Yaw(0),0)) < .01f,
            "Timestamp midpoint interpolates displacement and shortest player turn");
        Require(Quaternion.Angle(mid.BallRotation(), Quaternion.AngleAxis(120,Vector3.right)) < .1f,
            "Replicated fast ball spin preserves forward winding");
        Require(mid.Action(-1, .04f, KickDuration) < 0 && mid.Action(.94f, -1, KickDuration) < 0,
            "Presentation timing respects kick onset and recovery");
        b.shotCharge[0] = .64f; b.kickProgress[1] = .4f; b.grounded[2] = true;
        var copy = JsonUtility.FromJson<ArenaState>(JsonUtility.ToJson(b));
        Require(ValidSnapshot(copy) && copy.hasMotion && Math.Abs(copy.physicsTime - b.physicsTime) < .00001 &&
            Mathf.Abs(copy.shotCharge[0] - .64f) < .001f && copy.grounded[2] && Mathf.Abs(copy.kickProgress[1] - .4f) < .001f &&
            Quaternion.Angle(copy.ballRotation, b.ballRotation) < .1f, "Serialized motion snapshot preserves spin and action timing");
        var buffer = new SnapshotPlayback();
        buffer.Push(a);buffer.Push(b);
        Require(!buffer.Push(a), "Duplicate or stale snapshot cannot rewind movement");
        var goal = new ArenaState { hasMotion = true, restartId = 1, physicsTime = 5.12, phase = 1, holding = true };
        goal.positions[0] = Spawn(0);
        buffer.Push(goal);
        Require(buffer.Sample(0).Position(0) == Spawn(0), "Restart snaps directly to owner's corner");
        buffer.Clear();
        Require(buffer.Sample(.1f).first == null, "Closing a room drops all delayed frames");
        var old = new ArenaState();
        Require(buffer.Push(old) && buffer.Sample(0).first == old, "Legacy host snapshots use a fallback clock");
        buffer.Clear();

        // TCP can release several frames together after a late delivery. Feed
        // 60 ms host steps in alternating 20/100 ms arrival gaps at 100 Hz.
        int nextFrame = 0;
        float previousX = 0, latestX = 0;
        bool continuous = true;
        for (int tick = 0; tick <= 125; tick++) {
            while (nextFrame < 18 && nextFrame * 6 + (nextFrame % 2) * 4 <= tick) {
                var frame = new ArenaState { hasMotion = true, physicsTime = nextFrame * .06 };
                latestX = nextFrame * .3f;
                frame.positions[0] = Vector3.right * latestX;
                buffer.Push(frame);
                nextFrame++;
            }
            float x = buffer.Sample(.01f).Position(0).x;
            continuous &= x >= previousX - .0001f && x <= latestX + .0001f && x - previousX <= .056f;
            previousX = x;
        }
        Require(continuous && Mathf.Abs(previousX - latestX) < .001f,
            "Irregular snapshot arrivals preserve forward motion and stop at the last confirmed pose");
    }

    void CheckRemoteInputExpiry()
    {
        const int slot = 1;
        var savedState = state;
        var savedInput = inputs[slot];
        double savedArrival = lastRemoteInput[slot];
        try {
            state = new ArenaState { phase = 1, restartId = 3 };
            state.lives[slot] = 3;
            inputs[slot] = new ArenaInput();
            ResetRemoteInput(slot);
            int original = state.inputGeneration[slot];
            var run = new ArenaInput { restartId = 3, inputGeneration = original, z = 1, shotCharge = .8f, shot = true, jump = true, slide = true };
            AcceptRemoteInput(slot, run, 10, 10);
            ExpireRemoteInput(slot, 10.39);
            Require(inputs[slot].z == 1 && inputs[slot].shotCharge == .8f, "Short packet jitter preserves remote input");
            ExpireRemoteInput(slot, 10.41);
            var quiet = inputs[slot];
            Require(quiet.z == 0 && quiet.shotCharge == 0 && !quiet.shot && !quiet.jump && !quiet.slide,
                "Silent remote input releases run, charge and pending actions after 400 ms");
            var delayed = new ArenaInput { restartId = 3, inputGeneration = original, shot = true };
            AcceptRemoteInput(slot, delayed, 10.42, 10.42);
            Require(!inputs[slot].shot, "Delayed pre-timeout shot cannot fire after reconnection");
            var resumed = new ArenaInput { restartId = 3, inputGeneration = state.inputGeneration[slot], z = 1 };
            AcceptRemoteInput(slot, resumed, 10.45, 10.45);
            Require(inputs[slot].z == 1 && !inputs[slot].shot, "Fresh remote input resumes movement");
            ResetRemoteInput(slot);
            state.restartId++;
            AcceptRemoteInput(slot, delayed, 10.48, 10.48);
            Require(!inputs[slot].shot && inputs[slot].z == 0, "Restart invalidates cached and queued input");
        } finally {
            state = savedState;
            inputs[slot] = savedInput;
            lastRemoteInput[slot] = savedArrival;
        }
    }
}
