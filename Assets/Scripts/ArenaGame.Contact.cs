using System;
using System.Collections.Generic;
using UnityEngine;

public partial class ArenaGame
{
    const string SoundPrefix = "SFX1 ";
    MatchAudio sounds;
    int lastTouch = -1, soundSequence, lastReceivedSound;
    double lastTouchTime;
    float cameraImpact;
    readonly float[] voiceStarted = new float[4], voiceDuration = new float[4];
    readonly bool[] cheering = new bool[4];
    readonly Queue<SoundEvent> pendingSounds = new Queue<SoundEvent>();
    readonly Dictionary<MatchSound, double> lastCollision = new Dictionary<MatchSound, double>();

    void SetupMatchAudio()
    {
        sounds = new MatchAudio(transform);
        ball.gameObject.AddComponent<ArenaBallContact>().owner = this;
    }

    void ResetTouches()
    {
        lastTouch = -1;
        lastTouchTime = 0;
        lastCollision.Clear();
        Array.Clear(state.kickStrength, 0, 4);
        Array.Clear(knockDirection, 0, 4);
    }

    void ResetMatchAudio()
    {
        pendingSounds.Clear();
        soundSequence = lastReceivedSound = 0;
        cameraImpact = 0;
        Array.Clear(voiceDuration, 0, 4);
        lastTouch = -1;
        sounds?.Stop();
    }

    float ImpactPower(int slot)
    {
        ArenaState pose = host ? state : renderFrame.second;
        return pose != null && Four(pose.kickStrength) && pose.kickStrength[slot] > 0
            ? Mathf.Clamp01(pose.kickStrength[slot]) : .58f;
    }

    void RegisterBallTouch(int slot, MatchSound sound, float strength)
    {
        if (!host || state.phase != 1 || state.holding) return;
        lastTouch = slot;
        lastTouchTime = Time.fixedTimeAsDouble;
        if (sound == MatchSound.Kick) state.kickStrength[slot] = strength;
        EmitContact(sound, slot, ball.position, strength);
    }

    void PlaySlideSound(int slot)
    {
        EmitContact((state.arenaId == 1 || state.arenaId == SnowId) ? MatchSound.SlideSand : MatchSound.SlideHard,
            slot, avatars[slot].position, .86f);
    }

    void CelebrateGoal(int owner)
    {
        EmitContact(MatchSound.Net, -1, corners[owner] + Vector3.up, 1);
        // Boards, posts and involuntary deflections don't steal a striker's goal.
        if (lastTouch < 0 || lastTouch == owner || !state.present[lastTouch] || state.lives[lastTouch] <= 0) return;
        EmitContact(MatchSound.Goal, lastTouch, avatars[lastTouch].position + Vector3.up * 1.65f, 1);
    }

    public void BallImpact(Collision impact)
    {
        if (!host || state.phase != 1 || state.holding || impact.contactCount == 0) return;
        ContactPoint point = impact.GetContact(0);
        float velocity = Mathf.Abs(Vector3.Dot(impact.relativeVelocity, point.normal));
        if (velocity < 1.25f) return;
        MatchSound kind;
        int slot = -1;
        var surface = impact.collider;
        if (surface == pitchSurface)
            kind = (state.arenaId == 1 || state.arenaId == SnowId) ? MatchSound.BounceSand : MatchSound.BounceHard;
        else if (surface is CharacterController player) {
            slot = Array.IndexOf(controllers, player);
            if (slot < 0 || (lastTouch == slot && Time.fixedTimeAsDouble - lastTouchTime < .12)) return;
            kind = MatchSound.Body;
        } else if (surface.name == "Crossbar" || surface.name == "Left post" || surface.name == "Right post")
            kind = MatchSound.Post;
        else if (surface.name == "Rebound barrier" || surface.name == "Elimination shutter")
            kind = MatchSound.Barrier;
        else return;
        // Adjacent board colliders can report the same impact on consecutive ticks.
        double now = Time.fixedTimeAsDouble;
        if (lastCollision.TryGetValue(kind, out double previous) && now - previous < .065) return;
        lastCollision[kind] = now;
        float full = surface == pitchSurface ? 8 : 18;
        EmitContact(kind, slot, point.point, Mathf.InverseLerp(1, full, velocity));
    }

    void EmitContact(MatchSound sound, int slot, Vector3 position, float strength)
    {
        if (!host || state.holding || state.phase != 1) return;
        var hit = new SoundEvent {
            sound = sound, sequence = ++soundSequence, slot = slot, position = position,
            strength = Mathf.Clamp01(strength), time = Time.fixedTimeAsDouble,
            restart = state.restartId, character = slot < 0 ? 0 : state.characters[slot]
        };
        PlayContact(hit);
        // Unlike a replaceable state snapshot, each one-shot stays in the ordered queue.
        if (slots.Count == 0) return;
        string message = SoundPrefix + JsonUtility.ToJson(hit);
        foreach (var peer in slots.Keys) wire.Send(peer, message);
    }

    void QueueRemoteSound(string message)
    {
        SoundEvent hit = JsonUtility.FromJson<SoundEvent>(message.Substring(SoundPrefix.Length));
        if (hit == null || hit.sequence <= lastReceivedSound || !FiniteVector(hit.position) ||
            !Finite(hit.strength) || hit.strength < 0 || hit.strength > 1 ||
            double.IsNaN(hit.time) || double.IsInfinity(hit.time) ||
            hit.sound < MatchSound.Kick || hit.sound > MatchSound.Hurt ||
            hit.slot < -1 || hit.slot > 3 || (MatchAudio.IsVoice(hit.sound) && hit.slot < 0) ||
            hit.character < 0 || hit.character >= ArenaRosterRules.Count) return;
        lastReceivedSound = hit.sequence;
        if (pendingSounds.Count == 48) pendingSounds.Dequeue();
        pendingSounds.Enqueue(hit);
    }

    void PlayRemoteSounds()
    {
        if (renderFrame.first == null) return;
        double shown = renderFrame.first.physicsTime + renderFrame.duration * renderFrame.fraction;
        while (pendingSounds.Count != 0) {
            SoundEvent hit = pendingSounds.Peek();
            if (hit.time > shown + .007) break;
            pendingSounds.Dequeue();
            bool score = hit.sound == MatchSound.Net || hit.sound == MatchSound.Goal;
            if (state.phase == 0 || shown - hit.time > (score ? 1.25 : .38)) continue;
            if (hit.restart != state.restartId && !(score && hit.restart == state.restartId - 1)) continue;
            PlayContact(hit);
        }
    }

    void PlayContact(SoundEvent hit)
    {
        float duration = sounds.Play(hit);
        if (MatchAudio.IsVoice(hit.sound)) {
            voiceStarted[hit.slot] = Time.time;
            voiceDuration[hit.slot] = duration;
            cheering[hit.slot] = hit.sound == MatchSound.Goal;
        }
        if (hit.slot != localSlot || localSlot < 0) return;
        if (hit.sound == MatchSound.Kick) cameraImpact = .32f + hit.strength * .86f;
        if (hit.sound == MatchSound.Hurt) cameraImpact = -.64f;
    }

    void UpdateImpactCamera()
    {
        for (int slot = 0; slot < 4; slot++)
            if (Time.time - voiceStarted[slot] < voiceDuration[slot])
                sounds.MoveVoice(slot, poseRigs[slot].head.position);
        // A short lens pulse on real contact, independent of aim and mouse input.
        cam.fieldOfView = 65 + cameraImpact;
        cameraImpact = Mathf.MoveTowards(cameraImpact, 0, Time.deltaTime * 9);
    }

    void CheckContactAudio()
    {
        Require(sounds.Loaded == 34, "All 26 pitch effects and eight character calls loaded");
        Require(sounds.PlayCount(MatchSound.Kick) >= 4 && sounds.PlayCount(MatchSound.Header) > 0 &&
            sounds.PlayCount(MatchSound.Dribble) > 0 && sounds.PlayCount(MatchSound.SlideBall) > 0,
            "Charged kick, header, dribble and sliding clearance produce contact audio");
        var bounce = (state.arenaId == 1 || state.arenaId == SnowId) ? MatchSound.BounceSand : MatchSound.BounceHard;
        Require(sounds.PlayCount(bounce) > 0, "A physical pitch bounce produces the selected surface sound");
        int old = sounds.PlayCount(MatchSound.Kick);
        PlayBall(0, new ArenaInput { shot = true }, false);
        Require(sounds.PlayCount(MatchSound.Kick) == old && lastTouch < 0, "A missed kick is silent and earns no goal");
        var mode = Physics.simulationMode;
        Vector3 savedBall = ball.position, savedVelocity = BallVelocity, savedSpin = ball.angularVelocity;
        try {
            Physics.simulationMode = SimulationMode.Script;
            Physics.SyncTransforms();
            int boards = sounds.PlayCount(MatchSound.Barrier), posts = sounds.PlayCount(MatchSound.Post);
            ball.position = new Vector3(0, .53f, 13);
            BallVelocity = Vector3.forward * 12;
            ball.angularVelocity = Vector3.zero;
            for (int n = 0; n < 6; n++) Physics.Simulate(.02f);
            Require(sounds.PlayCount(MatchSound.Barrier) == boards + 1, "A board rebound sounds once");
            Vector3 inward = -corners[1].normalized;
            ball.position = corners[1] + inward * 1.18f + Vector3.up * GoalHeight;
            BallVelocity = -inward * 11;
            for (int n = 0; n < 8; n++) Physics.Simulate(.02f);
            Require(sounds.PlayCount(MatchSound.Post) == posts + 1, "Crossbar contact rings once");
        } finally {
            Physics.simulationMode = mode;
            ball.position = savedBall;
            BallVelocity = savedVelocity;
            ball.angularVelocity = savedSpin;
        }
    }
}
