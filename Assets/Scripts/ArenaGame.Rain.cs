using UnityEngine;

public partial class ArenaGame
{
    const int RainId = 2;
    ArenaRain rain;
    Material originalCourt;
    readonly System.Random traction = new System.Random();
    readonly float[] nextRisk = new float[4], safeUntil = new float[4];
    readonly bool[] inWater = new bool[4], skid = new bool[4];
    readonly Vector3[] splashFrom = new Vector3[5];
    readonly float[] nextSpray = new float[5];
    readonly bool[] wasFalling = new bool[4];

    void ResetRainFootwork()
    {
        for(int i=0;i<4;i++) {
            nextRisk[i]=Time.time+.8f;
            inWater[i]=skid[i]=wasFalling[i]=false;
        }
    }

    // A single host roll per hard plant or puddle entry, never per render frame.
    static float LossOfGrip(Vector3 velocity,Vector3 wish,bool water,bool entered)
    {
        if(velocity.sqrMagnitude<4.65f*4.65f || wish.sqrMagnitude<.36f) return 0;
        float dot=Vector3.Dot(velocity.normalized,wish.normalized);
        if(dot<.27f) {
            float cut=Mathf.InverseLerp(.27f,-1,dot);
            if(water && dot<-.85f) return 1;
            return water ? .34f+.30f*cut : .055f+.085f*cut;
        }
        return entered ? .09f : 0;
    }

    bool WetFooting(int slot,ArenaInput input,Vector3 wish,float dt)
    {
        bool water=ArenaRain.WaterAt(avatars[slot].position);
        bool entered=water&&!inWater[slot];
        inWater[slot]=water;
        if(!host || state.holding || state.phase!=1 || Time.time<nextRisk[slot] ||
           Time.time<safeUntil[slot] || Time.time<protectedUntil[slot] || input.shot ||
           Time.time<shotCooldown[slot] || Time.time<slideCooldown[slot]) return false;
        var speed=groundVelocity[slot];
        float risk=LossOfGrip(speed,wish,water,entered);
        if(risk<=0)return false;
        // Puddle entry is edge-triggered. Do not mask a later sharp change of direction.
        if(Vector3.Dot(speed.normalized,wish.normalized)<.27f)nextRisk[slot]=Time.time+.72f;
        if(traction.NextDouble()>=risk)return false;
        safeUntil[slot]=Time.time+8;
        skid[slot]=true;
        knockDirection[slot]=speed.normalized;
        downUntil[slot]=Time.time+FallDuration;
        protectedUntil[slot]=downUntil[slot]+.75f;
        state.fallProgress[slot]=0;
        ClearRemoteControls(input);
        if(slot==localSlot)CancelCharge();
        else if (!practice) ResetRemoteInput(slot);
        SetControllerPose(controllers[slot],true);
        MoveOnPitch(slot,speed+Vector3.down*2,dt);
        EmitContact(MatchSound.SlideHard,slot,avatars[slot].position,.68f);
        EmitContact(MatchSound.Hurt,slot,avatars[slot].position+Vector3.up*1.3f,.63f);
        return true;
    }

    void WetSpray()
    {
        if(shownArena!=RainId || !rain || !state.hasMotion&&!host || menu ||
           state.phase!=1 || state.holding) return;
        for(int i=0;i<5;i++) {
            bool football=i==4;
            if(!football && (!state.present[i] || state.lives[i]<=0))continue;
            Vector3 point=football?ball.position:avatars[i].position;
            float y=point.y;
            point.y=.04f;
            bool falling=!football && RenderFallProgress(i)>=.17f;
            bool impact=falling&&!wasFalling[i];
            if(!football)wasFalling[i]=falling;
            float dist=(point-splashFrom[i]).sqrMagnitude;
            if (y>(football?.31f:.12f) || !impact&&(Time.time<nextSpray[i]||dist<(football?.28f:.51f)))continue;
            splashFrom[i]=point;
            nextSpray[i]=Time.time+(football?.055f:.13f);
            if(dist>9&&!impact)continue;
            rain.Splash(point,impact?1: ArenaRain.WaterAt(point)?.65f:football?.2f:.32f);
        }
    }
}
