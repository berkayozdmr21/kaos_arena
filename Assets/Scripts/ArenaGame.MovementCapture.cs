#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;

public partial class ArenaGame
{
    IEnumerator RunMovementCapture(string directory, bool atBeach)
    {
        const int fps = 25, width = 960, height = 540, frames = 214;
        // Only the explicit command-line capture uses the fixed presentation clock.
        if (string.IsNullOrEmpty(directory) || !Path.IsPathRooted(directory) || GraphicsDeviceUnavailable())
        {
            Debug.LogError("MOVEMENT_CAPTURE_FAIL: pass an absolute output directory and enable graphics");
            Application.Quit(1);
            yield break;
        }
        Directory.CreateDirectory(directory);
        if (Directory.GetFiles(directory, "frame-*.png").Length > 0)
        {
            Debug.LogError("MOVEMENT_CAPTURE_FAIL: output folder already contains capture frames");
            Application.Quit(1);
            yield break;
        }
        Time.captureFramerate = fps;
        selectedArena = atBeach ? 1 : 0;
        selectedCharacter = 10;
        Open(true, true);
        // Populate the usual training match, then drive both players through host input
        // slots. No keyboard, network peer or bot overwrites the staged actions.
        practice = false;
        localSlot = -1;
        StartMatch();
        state.holding = false;
        resetAt = 0;
        state.present[2] = state.present[3] = false;
        for (int i = 0; i < 4; i++) labels[i].gameObject.SetActive(false);
        PlaceCapturePlayer(0, new Vector3(-2.8f, .05f, 0), 90);
        PlaceCapturePlayer(1, new Vector3(3, .05f, 6), -90);
        PlaceCaptureBall(avatars[0].position + Vector3.right * 1.04f);
        var videoCamera = new GameObject("Movement replay camera").AddComponent<Camera>();
        videoCamera.CopyFrom(cam);
        videoCamera.enabled = false;
        cam.GetComponent<AudioListener>().enabled = false;
        videoCamera.gameObject.AddComponent<AudioListener>();
        videoCamera.fieldOfView = 37;
        var image = new RenderTexture(width, height, 24);
        image.Create();
        var pixels = new Texture2D(width, height, TextureFormat.RGB24, false);
        videoCamera.targetTexture = image;
        var endOfFrame = new WaitForEndOfFrame();
        bool shotSeen = false, fallSeen = false;
        bool recording = AudioRenderer.Start();
        using var pcm = new BinaryWriter(File.Create(Path.Combine(directory, "arena.f32")));
        Debug.Log($"CAPTURE_AUDIO recording={recording} rate={AudioSettings.outputSampleRate} mode={AudioSettings.speakerMode}");
        try
        {
            for (int frame = 0; frame < frames; frame++)
            {
                var runner = inputs[0];
                if (frame < 42)
                {
                    runner.z = frame >= 4 ? 1 : 0;
                }
                else if (frame == 42)
                {
                    // Cut to a stationary shot from a new camera position.
                    ResetMovement();
                    PlaceCapturePlayer(0, new Vector3(-.6f, .04f, 0), 90);
                    PlaceCaptureBall(avatars[0].position + Vector3.right * .97f);
                }
                else if (frame < 71)
                {
                    runner.shotCharge = Mathf.InverseLerp(44, 69, frame) * .83f;
                }
                else if (frame == 71)
                {
                    runner.shotCharge = 0;
                    runner.shot = true;
                    runner.power = .83f;
                    runner.lift = .32f;
                }
                else if (frame == 84)
                {
                    ResetMovement();
                    PlaceCapturePlayer(0, new Vector3(-1.8f, .05f, 0), 90);
                    PlaceCapturePlayer(1, new Vector3(.4f, .05f, .12f), -90);
                    PlaceCaptureBall(new Vector3(.5f, 0, .95f));
                }
                else if (frame == 90) runner.slide = true;
                else if (frame == 137) {
                    ResetPlayers();
                    Vector3 forward = corners[1].normalized;
                    PlaceCapturePlayer(0, corners[1] - forward * 5.85f + Vector3.up * .045f, 135);
                    PlaceCapturePlayer(1, new Vector3(-2, .04f, -2), 0);
                    PlaceCaptureBall(avatars[0].position + forward * .94f);
                }
                else if (frame > 137 && frame < 157) runner.shotCharge = (frame - 137) * .04f;
                else if (frame == 157) {
                    runner.shotCharge = 0;
                    runner.shot = true;
                    runner.power = .81f;
                    runner.lift = .09f;
                }
                // FixedUpdate consumes momentary buttons on the following physics tick.
                yield return null;
                yield return endOfFrame;
                shotSeen |= RenderKickProgress(0) >= 0;
                fallSeen |= FallProgress(1) >= 0;
                Vector3 target = frame < 84 ? avatars[0].position : (avatars[0].position + avatars[1].position) * .5f;
                target.y = frame < 84 ? .96f : .73f;
                if (frame >= 71 && frame < 84) target.x += .65f;
                Vector3 offset = frame < 42 ? new Vector3(1.7f, 1.05f, -4.7f)
                    : frame < 84 ? new Vector3(2.5f, 1.1f, -4.7f) : new Vector3(.75f, 1.35f, -5.2f);
                if (frame >= 137) {
                    target = corners[1] - corners[1].normalized * 3.4f + Vector3.up * 1.06f;
                    offset = new Vector3(-6.1f, 2.25f, -.65f);
                    if (sounds.PlayCount(MatchSound.Goal) > 0) {
                        target = avatars[0].position + Vector3.up * 1.18f;
                        offset = avatars[0].forward * 4 + avatars[0].right * 1.25f + Vector3.up * .23f;
                    }
                }
                videoCamera.transform.position = target + offset;
                videoCamera.transform.LookAt(target);
                videoCamera.Render();
                if (recording) {
                    int samples = AudioRenderer.GetSampleCountForCaptureFrame() * 2;
                    using var block = new NativeArray<float>(samples, Allocator.Temp);
                    if (!AudioRenderer.Render(block)) throw new InvalidOperationException("Unity audio rendering failed");
                    for (int index = 0; index < samples; index++) pcm.Write(block[index]);
                }
                var previousTarget = RenderTexture.active;
                RenderTexture.active = image;
                pixels.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                pixels.Apply(false);
                RenderTexture.active = previousTarget;
                File.WriteAllBytes(Path.Combine(directory, "frame-" + frame.ToString("D3") + ".png"), pixels.EncodeToPNG());
            }
        }
        finally
        {
            if (recording) AudioRenderer.Stop();
            Time.captureFramerate = 0;
            videoCamera.targetTexture = null;
            image.Release();
            Destroy(image);
            Destroy(pixels);
            Destroy(videoCamera.gameObject);
        }
        bool passed = shotSeen && fallSeen && sounds.LastScorer == 0 && sounds.LastVictim == 1;
        if (passed) Debug.Log($"MOVEMENT_CAPTURE_PASS: {frames} frames at {fps} fps, kick, tackle, goal and two reactions");
        else Debug.LogError($"MOVEMENT_CAPTURE_FAIL: kick={shotSeen} fall={fallSeen} scorer={sounds.LastScorer} victim={sounds.LastVictim}");
        Application.Quit(passed ? 0 : 1);
    }

    static bool GraphicsDeviceUnavailable()
    {
        return SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null;
    }

    void PlaceCapturePlayer(int slot, Vector3 position, float angle)
    {
        controllers[slot].enabled = false;
        avatars[slot].SetPositionAndRotation(position, Quaternion.Euler(0, angle, 0));
        avatars[slot].gameObject.SetActive(true);
        controllers[slot].enabled = true;
        vertical[slot] = 0;
        poseRigs[slot].sampled = false;
        inputs[slot] = new ArenaInput { yaw = angle, restartId = state.restartId };
    }

    void PlaceCaptureBall(Vector3 horizontal)
    {
        ball.isKinematic = false;
        ball.position = new Vector3(horizontal.x, BallRadius + .015f, horizontal.z);
        BallVelocity = ball.angularVelocity = Vector3.zero;
        ball.WakeUp();
    }
}
#endif
