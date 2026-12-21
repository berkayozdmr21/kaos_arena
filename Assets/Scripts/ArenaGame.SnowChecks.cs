using UnityEngine;
public partial class ArenaGame {
    void CheckSnow(){
        Require(snow && snow.Fans==94 && snow.HasWind,"Four balconies and two lodges loaded");
        Require(snow.GetComponentsInChildren<Collider>().Length==0,"Scenery does not block the snowy court");
        Require(snow.Playing && RenderSettings.fogDensity>.02f,"Reduced visibility during play");
        var saved=ball.position;var velocity=BallVelocity;var spin=ball.angularVelocity;
        var pos=Vector3.up*BallRadius;
        float Pass(int id){
            state.arenaId=id;ball.position=pos;BallVelocity=Vector3.forward*8;ball.angularVelocity=Vector3.zero;
            for(int i=0;i<50;i++)ApplyBallResistance(.02f);
            return BallVelocity.z;
        }
        float dry=Pass(0),winter=Pass(SnowId);
        Require(winter+1<dry && Mathf.Abs(SurfaceSpeed-4.64f)<.001f,"Lower speed and heavier rolling resistance in snow");
        ball.position=saved;BallVelocity=velocity;ball.angularVelocity=spin;
        for(int i=0;i<4;i++){
            Require(snow.PerPlayer(i)>0 && poseRigs[i].mouth, "Breath from mouth for player "+i);
            Require(!skid[i],"Rain-only slip disabled "+i);
        }
        Debug.Log($"SNOW_STATS run={SurfaceSpeed:F2} dryPass={dry:F2} snowPass={winter:F2} breath={snow.BreathCount} density={RenderSettings.fogDensity:F3}");
        var winterBall=ball.GetComponent<Renderer>().sharedMaterial;
        ApplyArena(0);
        Require(!snow.gameObject.activeSelf&&RenderSettings.fogDensity<.01f&&ball.GetComponent<Renderer>().sharedMaterial!=winterBall,"Normal ball and dry visibility restored");
        ApplyArena(1);Require(beach.gameObject.activeSelf&&!snow.gameObject.activeSelf,"Snow to beach");
        ApplyArena(RainId);Require(rain.gameObject.activeSelf&&!beach.gameObject.activeSelf,"Beach to rain");
        ApplyArena(SnowId);
        Require(!rain.gameObject.activeSelf&&snow.gameObject.activeSelf&&ball.GetComponent<Renderer>().sharedMaterial==winterBall,"Back to snow");
    }
}
