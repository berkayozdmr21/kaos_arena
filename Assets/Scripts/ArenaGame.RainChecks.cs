using UnityEngine;
public partial class ArenaGame {
    void RainTestTurn(int slot) {
        var cc=controllers[slot];
        cc.enabled=false;
        avatars[slot].SetPositionAndRotation(new Vector3(5,.04f,3),Quaternion.identity);
        cc.enabled=true;
        cc.Move(Vector3.down*.2f);
        groundVelocity[slot]=Vector3.forward*RunSpeed;
        var input=new ArenaInput {z=-1,yaw=0,shotCharge=.5f};
        StepPlayer(slot,input,.02f);
    }
    void CheckRain(){
        Require(rain&&rain.Fans>75&&rain.HasSound,"Two stands and rain audio loaded");
        Require(rain.GetComponentsInChildren<Collider>().Length==0,"No scenery in gameplay collision");
        Require(ArenaRain.WaterAt(new Vector3(5,0,3))&&!ArenaRain.WaterAt(Vector3.zero),"Painted puddles and centre have different traction");
        Require(LossOfGrip(Vector3.forward*RunSpeed,Vector3.forward,false,false)==0 &&
                LossOfGrip(Vector3.forward*4,Vector3.back,true,true)==0,"Straight running and slow cuts are safe");
        Require(LossOfGrip(Vector3.forward*RunSpeed,Vector3.back,true,false)==1,"A maximum-speed reversal in a puddle loses grip");
        var savedBall=ball.position;var prior=BallVelocity;
        float Pass(Vector3 p) {
            ball.position=p+Vector3.up*BallRadius;
            BallVelocity=Vector3.forward*5;ball.angularVelocity=Vector3.zero;
            ApplyBallResistance(.02f);
            return BallVelocity.z;
        }
        float wet=Pass(Vector3.zero),pool=Pass(new Vector3(-5,0,-3));
        Require(wet>pool+.02f,"Standing water slows the ball more than the wet court");
        ball.position=savedBall;BallVelocity=prior;
        float Stops(float grip) {
            float d=0;Vector3 v=Vector3.forward*RunSpeed;
            for(int i=0;i<25;i++){v=NextRunVelocity(v,Vector3.zero,true,.02f*grip);d+=v.z*.02f;}
            return d;
        }
        Debug.Log($"RAIN_STATS dry={Stops(1):F2} wet={Stops(.77f):F2} pool={Stops(.61f):F2} fans={rain.Fans} ball={wet:F3}/{pool:F3}");
        Require(Stops(.61f)>Stops(.77f)&&Stops(.77f)>Stops(1),"Braking distance increases as grip decreases");
        for(int i=0;i<4;i++) {
            nextRisk[i]=safeUntil[i]=0;
            RainTestTurn(i);
            Require(skid[i]&&FallProgress(i)>=0&&state.lives[i]==3&&knockDirection[i].z>.95f,"Equal slip response and no life lost for "+i);
            Require(safeUntil[i]>Time.time+7.9f,"Cooldown prevents repeat fall");
            ResetPlayers();
            Require(FallProgress(i)<0&&!skid[i]&&safeUntil[i]>Time.time,"Restarts clear falls while preserving grace period");
        }
        ApplyArena(0);
        Require(!rain.gameObject.activeSelf&&contactSurface==0&&GameObject.Find("Floodlight")!=null,"Dry court restored");
        ApplyArena(1);
        Require(!rain.gameObject.activeSelf&&beach.gameObject.activeSelf&&contactSurface==1,"Beach restored");
        ApplyArena(RainId);
        Require(rain.gameObject.activeSelf&&!beach.gameObject.activeSelf&&contactSurface==RainId,"Rain restored after switching arenas");
    }
}
