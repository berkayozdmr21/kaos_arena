using UnityEngine;
public partial class ArenaGame {
    void CheckSky(){
        Require(sky&&sky.Ready&&sky.Cables==16,"Four hot air balloons with 32 passengers and 16 tethers");
        Require(sky.GetComponentsInChildren<Collider>().Length==0,"Flying scenery adds no physical obstacles");
        Require(Mathf.Abs(SurfaceSpeed-RunSpeed)<.01f,"Unchanged movement speed aloft");
        Require(ArenaSky.Crosswind(Vector3.right,Vector3.up*6,3)==Vector3.zero,"No sideways impulse on centre drop");
        Require(ArenaSky.Crosswind(Vector3.right,Vector3.forward*10,.23f)==Vector3.zero,"Ground passes stay true");
        Require(ArenaSky.Crosswind(Vector3.forward,Vector3.forward*10,3)==Vector3.zero,"No tailwind boost");
        var old=ball.position;var oldVel=BallVelocity;var oldSpin=ball.angularVelocity;var breeze=state.breeze;
        var mode=Physics.simulationMode;
        try {
            Physics.simulationMode=SimulationMode.Script;
            float Flight(float sign) {
                ball.position=new Vector3(0,1,-6);BallVelocity=new Vector3(0,6.3f,9);ball.angularVelocity=Vector3.zero;
                ball.WakeUp();Physics.SyncTransforms();
                for(int n=0;n<50;n++){
                    state.breeze=ArenaSky.WindAt(1+n*.02f)*sign;
                    ApplyBallResistance(.02f);Physics.Simulate(.02f);
                }
                return ball.position.x;
            }
            float calm=Flight(0),left=Flight(-1),right=Flight(1);
            Debug.Log($"SKY_STATS left={left:F3} calm={calm:F3} right={right:F3} after 1s");
            Require(Mathf.Abs(calm)<.01f&&right>.14f&&right<.43f&&Mathf.Abs(right+left)<.02f,"Small reversible crosswind in the Unity flight test");
            bool east=false,west=false;
            for(int i=0;i<100;i++){
                var v=ArenaSky.WindAt(.2f*i);
                Require(v.y==0 && v.magnitude<.84f,"Horizontal bounded breeze");
                east|=v.x>.41f;west|=v.x<-.41f;
            }
            Require(east&&west,"Wind shifts both ways");
        }finally{
            Physics.simulationMode=mode;
            state.breeze=breeze;ball.position=old;BallVelocity=oldVel;ball.angularVelocity=oldSpin;
        }
        var deck=GameObject.Find("Neighborhood foundation").GetComponent<Renderer>();
        ApplyArena(0);Require(!sky.gameObject.activeSelf&&deck.enabled&&contactSurface==0,"Street floor returns");
        ApplyArena(1);Require(beach.gameObject.activeSelf&&deck.enabled,"Beach floor returns");
        ApplyArena(RainId);Require(rain.gameObject.activeSelf&&!beach.gameObject.activeSelf,"Rain floor returns");
        ApplyArena(SnowId);Require(snow.gameObject.activeSelf&&!rain.gameObject.activeSelf,"Winter floor returns");
        ApplyArena(SkyId);Require(sky.gameObject.activeSelf&&!snow.gameObject.activeSelf&&!deck.enabled,"Flying deck restored");
    }
}
