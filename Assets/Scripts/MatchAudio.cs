using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public enum MatchSound
{
    Kick, Dribble, Header, SlideBall, BounceHard, BounceSand, Barrier, Post,
    Tackle, SlideHard, SlideSand, Net, Body, Goal, Hurt
}

[Serializable]
public sealed class SoundEvent
{
    public int sequence, slot, character, restart;
    public MatchSound sound;
    public Vector3 position;
    public float strength;
    public double time;
}

// The voices have dedicated channels, so a cluster of small bounces or touches
// can never steal the goal call. No audio data is transmitted during a match.
public sealed class MatchAudio
{
    readonly Dictionary<MatchSound, AudioClip[]> clips = new Dictionary<MatchSound, AudioClip[]>();
    readonly Dictionary<MatchSound, int> counts = new Dictionary<MatchSound, int>();
    readonly AudioSource[] effects = new AudioSource[12], voices = new AudioSource[4];
    int nextEffect;
    public int LastScorer { get; private set; } = -1;
    public int LastVictim { get; private set; } = -1;
    public int PlayCount(MatchSound sound) => counts.TryGetValue(sound, out int count) ? count : 0;
    public int Loaded { get; private set; }

    public MatchAudio(Transform parent)
    {
        var root = new GameObject("Pitch sound sources").transform;
        root.SetParent(parent, false);
        for (int i = 0; i < effects.Length; i++) effects[i] = Source(root, false);
        for (int i = 0; i < voices.Length; i++) voices[i] = Source(root, true);
        foreach (MatchSound kind in Enum.GetValues(typeof(MatchSound))) {
            var bank = clips[kind] = new AudioClip[IsVoice(kind) ? 4 : 2];
            for (int i = 0; i < bank.Length; i++) {
                string name = kind.ToString() + i;
                try {
                    bank[i] = LoadPcm(name);
                    Loaded++;
                } catch (Exception e) {
                    Debug.LogWarning("Unable to load match audio " + name + ": " + e.Message);
                }
            }
        }
    }

    static AudioSource Source(Transform parent, bool voice)
    {
        var child = new GameObject(voice ? "Player voice" : "Ball and impact");
        child.transform.SetParent(parent, false);
        var source = child.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.dopplerLevel = 0;
        source.spatialBlend = voice ? .48f : .78f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 6;
        source.maxDistance = 41;
        source.priority = voice ? 45 : 110;
        return source;
    }

    // All shipped effects are mono PCM16 at 24 kHz with a canonical WAV header.
    // Read once when the arena is created. Playback needs no decoding or disk access.
    internal static AudioClip LoadPcm(string name, string folder = "MatchAudio")
    {
        var file = Path.Combine(Application.streamingAssetsPath, folder, name + ".wav");
        using var reader = new BinaryReader(File.OpenRead(file));
        if (reader.ReadUInt32() != 0x46464952 || reader.ReadUInt32() != reader.BaseStream.Length - 8 ||
            reader.ReadUInt32() != 0x45564157 || reader.ReadUInt32() != 0x20746D66 ||
            reader.ReadInt32() != 16 || reader.ReadInt16() != 1 || reader.ReadInt16() != 1 ||
            reader.ReadInt32() != 24000 || reader.ReadInt32() != 48000 || reader.ReadInt16() != 2 ||
            reader.ReadInt16() != 16 || reader.ReadUInt32() != 0x61746164)
            throw new InvalidDataException("Expected mono 24 kHz PCM16 WAV");
        int size = reader.ReadInt32();
        int maxSeconds = folder == "Intro" ? 5 : 3;
        if (size < 2 || size > 24000 * 2 * maxSeconds || size % 2 != 0 || size != reader.BaseStream.Length - 44)
            throw new InvalidDataException("Invalid sample length");
        var samples = new float[size / 2];
        for (int i = 0; i < samples.Length; i++) samples[i] = reader.ReadInt16() / 32768f;
        AudioClip clip = AudioClip.Create(name, samples.Length, 1, 24000, false);
        if (!clip.SetData(samples, 0)) throw new InvalidDataException("PCM upload failed");
        return clip;
    }

    public static bool IsVoice(MatchSound sound) => sound == MatchSound.Goal || sound == MatchSound.Hurt;

    static float Gain(MatchSound kind) => kind switch {
        MatchSound.Kick => .88f, MatchSound.Dribble => .35f, MatchSound.Header => .57f,
        MatchSound.SlideBall => .6f, MatchSound.BounceHard => .54f, MatchSound.BounceSand => .46f,
        MatchSound.Barrier => .65f, MatchSound.Post => .65f, MatchSound.Tackle => .63f,
        MatchSound.SlideHard => .37f, MatchSound.SlideSand => .42f, MatchSound.Net => .53f,
        MatchSound.Goal => .79f, MatchSound.Hurt => .65f, _ => .48f
    };

    public float Play(SoundEvent hit)
    {
        MatchSound kind = hit.sound;
        bool voice = IsVoice(kind);
        var bank = clips[kind];
        int variant = (hit.sequence + hit.character) & 1;
        if (voice && hit.character >= 10) variant += 2;
        AudioClip clip = bank[variant] ? bank[variant] : bank[variant ^ 1];
        if (!clip) return 0;
        var source = voice ? voices[hit.slot] : effects[nextEffect++ % effects.Length];
        source.transform.position = hit.position;
        source.clip = clip;
        float color = ((hit.character * 7 + 3) % 11 - 5) * .013f;
        source.pitch = voice ? 1 + color : .945f + .075f * hit.strength + (hit.sequence % 5) * .015f;
        source.volume = Gain(kind) * Mathf.Lerp(.26f, 1, Mathf.Sqrt(hit.strength));
        source.Play();
        counts[kind] = PlayCount(kind) + 1;
        if (kind == MatchSound.Goal) LastScorer = hit.slot;
        if (kind == MatchSound.Hurt) LastVictim = hit.slot;
        return clip.length / source.pitch;
    }

    public void MoveVoice(int slot, Vector3 head)
    {
        voices[slot].transform.position = head;
    }

    public void Stop()
    {
        foreach (var voice in voices) if (voice) voice.Stop();
        foreach (var effect in effects) if (effect) effect.Stop();
    }

    public void Release()
    {
        Stop();
        foreach (var bank in clips.Values)
            foreach (var clip in bank)
                if (clip) UnityEngine.Object.Destroy(clip);
    }
}
