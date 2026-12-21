#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using UnityEngine;

public partial class ArenaGame
{
    // End-to-end check: one actual player hosts and three actual players join
    // its invite. Only the source of controls and the goal fixture are scripted.
    bool matchTestActive, testJumpSent, testSlideSent, testShotSent;
    float firstLiveTime = -1;

    void ApplyMatchTestInput(ArenaInput input, bool playing)
    {
        if (!playing || state.restartId != 1) return;
        if (firstLiveTime < 0) firstLiveTime = Time.time;
        float elapsed = Time.time - firstLiveTime;
        input.yaw = Quaternion.LookRotation(-corners[localSlot]).eulerAngles.y;
        input.z = elapsed < 1.2f ? 1 : 0;
        if (localSlot == 0 && !testJumpSent && elapsed > .4f) {
            input.jump = true;
            testJumpSent = true;
        }
        if (localSlot == 1 && !testSlideSent && elapsed > .35f) {
            input.slide = true;
            testSlideSent = true;
        }
        if (localSlot == 2 && !testShotSent) {
            input.shotCharge = Mathf.Clamp01(elapsed);
            if (elapsed > 2.6f) {
                input.shot = true;
                input.power = .72f;
                input.lift = .8f;
                input.shotCharge = 0;
                testShotSent = true;
            }
        }
    }

    IEnumerator RunMatchTest(string[] args)
    {
        int index = Array.IndexOf(args, "-arenaMatchTest") + 1;
        if (index >= args.Length) { Application.Quit(2); yield break; }
        bool server = args[index] == "host";
        matchTestActive = true;
        selectedCharacter = 10;
        selectedArena = Array.IndexOf(args,"-sky")>=0 ? SkyId : Array.IndexOf(args,"-snow")>=0 ? SnowId : Array.IndexOf(args,"-rain")>=0 ? RainId : 1;
        if (server) hostAddress = "127.0.0.1";
        else joinCode = args[index];
        Open(server);
        if (server && !menu) Debug.Log("MATCH_TEST_INVITE " + roomCode);
        float deadline = Time.realtimeSinceStartup + 85f;
        bool sawMovement = false, sawJump = false, sawSlide = false, sawCharge = false;
        bool sawGoal = false, uniqueKits = false, setShotFixture = false, sawFlight = false, sawKick = false;
        bool skySeen=false, winterSeen = false, placedDefender = false, sharedSlip=false, skidFixture=false;
        float goalTime = -1;
        while (Time.realtimeSinceStartup < deadline) {
            yield return null;
            if (menu) {
                if (!server && status.Contains("Mac iptal edildi") && sawGoal && sawMovement && sawJump && sawSlide && sawCharge && uniqueKits && sawFlight && sawKick && (selectedArena!=SkyId||skySeen) && (selectedArena!=SnowId||winterSeen) && CheckMatchAudio(sharedSlip)) {
                    Debug.Log("MATCH_PLAYER_PASS client motion, actions, shared airborne shot, identical characters, goal restart and host exit");
                    Application.Quit(0);
                } else {
                    Debug.LogError("MATCH_PLAYER_FAIL early exit " + status + " checks " + sawMovement + "/" + sawJump + "/" + sawSlide + "/" + sawCharge + "/" + sawGoal + "/" + uniqueKits + "/" + sawKick + "/" + sawFlight);
                    Application.Quit(1);
                }
                yield break;
            }
            if (localSlot < 0) continue;
            if (state.phase == 0) {
                inputs[localSlot].ready = true;
                if (server) state.ready[0] = true;
                if (server && Array.TrueForAll(state.ready, r => r)) StartMatch();
                continue;
            }
            if(selectedArena==SkyId && !skySeen && shownArena==SkyId && state.arenaId==SkyId && sky && sky.gameObject.activeSelf && state.breeze.sqrMagnitude>.1f && state.phase==1) {
                Debug.Log($"SKY_MATCH host wind received {state.breeze} passengers={sky.Passengers}");
                skySeen=true;
            }
            if(selectedArena==SnowId && shownArena==SnowId && state.arenaId==SnowId && snow && snow.gameObject.activeSelf && snow.BreathCount>=4) {
                if(!winterSeen) Debug.Log("SNOW_MATCH winter pitch and breath visible");
                winterSeen=true;
            }
            uniqueKits |= Array.TrueForAll(state.characters, id => id == 10)
                && new System.Collections.Generic.HashSet<int>(state.kits).Count == 4;
            if (state.restartId == 1 && !state.holding) {
                if (server && !placedDefender && firstLiveTime >= 0 && Time.time - firstLiveTime > .22f) {
                    controllers[3].enabled = false;
                    avatars[3].position = avatars[1].position + avatars[1].forward * 3.5f;
                    controllers[3].enabled = true;
                    placedDefender = true;
                }
                sawMovement |= Vector3.Distance(avatars[3].position, Spawn(3)) > 1;
                sawJump |= avatars[0].position.y > .55f;
                sawSlide |= RenderSlidePose(1) > .5f;
                sawCharge |= RenderShotCharge(2) > .25f;
                if (server && !setShotFixture && firstLiveTime >= 0 && Time.time - firstLiveTime > 1.95f) {
                    ball.position = avatars[2].position + avatars[2].forward * .94f + Vector3.up * .27f;
                    BallVelocity = ball.angularVelocity = Vector3.zero;
                    setShotFixture = true;
                }
                sawKick |= RenderKickProgress(2) >= 0;
                if (sawKick) sawFlight |= ball.position.y > 1.5f;
                if (server && firstLiveTime >= 0 && Time.time - firstLiveTime > 3.45f) {
                    // Cross the actual goal trigger in the normal fixed-step physics loop.
                    Vector3 inward = -corners[0].normalized;
                    ball.position = corners[0] + inward * .5f + Vector3.up * .55f;
                    BallVelocity = -inward * 8;
                    firstLiveTime = Time.time;
                }
            }
            if (state.restartId == 2 && state.holding && state.lives[0] == 2) {
                bool cornersReset = true;
                for (int i = 0; i < 4; i++) cornersReset &= Vector3.Distance(avatars[i].position, Spawn(i)) < .05f;
                sawGoal |= cornersReset && Vector3.Distance(ball.position, GoalRestart(0)) < .08f;
                if (goalTime < 0) goalTime = Time.time;
            }
            if (selectedArena==RainId && goalTime>=0 && !state.holding) {
                if(server && !skidFixture && Time.time-goalTime>1.65f) {
                    RainTestTurn(3);
                    skidFixture=true;
                }
                sharedSlip |= RenderFallProgress(3)>.12f && state.arenaId==RainId && shownArena==RainId;
            }
            if (server && goalTime >= 0 && Time.time - goalTime > 2.5f) {
                bool passed = uniqueKits && sawMovement && sawJump && sawSlide && sawCharge && sawGoal && sawKick && sawFlight && (selectedArena!=SkyId||skySeen) && (selectedArena!=SnowId||winterSeen) && CheckMatchAudio(sharedSlip);
                Close();
                if (passed) Debug.Log("MATCH_PLAYER_PASS host received three player inputs, applied client lofted shot and scored on goal trigger");
                else Debug.LogError("MATCH_PLAYER_FAIL host checks " + sawMovement + "/" + sawJump + "/" + sawSlide + "/" + sawCharge + "/" + sawGoal + "/" + uniqueKits + "/" + sawKick + "/" + sawFlight);
                Application.Quit(passed ? 0 : 1);
                yield break;
            }
        }
        Debug.LogError("MATCH_PLAYER_FAIL timeout phase " + state.phase + " slot " + localSlot + " restart " + state.restartId + " " + status);
        Application.Quit(1);
    }

    bool CheckMatchAudio(bool sharedSlip)
    {
        int goals = sounds.PlayCount(MatchSound.Goal), hurts = sounds.PlayCount(MatchSound.Hurt);
        int kicks = sounds.PlayCount(MatchSound.Kick), hits = sounds.PlayCount(MatchSound.Tackle);
        bool wet=selectedArena==RainId;
        int nets = sounds.PlayCount(MatchSound.Net), slides = sounds.PlayCount(wet||selectedArena==SkyId?MatchSound.SlideHard:MatchSound.SlideSand);
        if(wet)Debug.Log($"RAIN_MATCH slip={sharedSlip}");
        Debug.Log($"MATCH_AUDIO scorer={sounds.LastScorer} victim={sounds.LastVictim} goals={goals} cries={hurts} kicks={kicks} impacts={hits} nets={nets} slides={slides}");
        return sounds.LastScorer == 2 && sounds.LastVictim == 3 && goals == 1 && hurts == (wet?2:1) && (!wet||sharedSlip) &&
            kicks == 1 && hits == 1 && nets == 1 && slides == (wet?2:1);
    }
}
#endif
