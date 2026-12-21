using System;
using System.Collections.Generic;
using UnityEngine;
#if UNITY_6000_0_OR_NEWER
using PhysicMaterial = UnityEngine.PhysicsMaterial;
using PhysicMaterialCombine = UnityEngine.PhysicsMaterialCombine;
#endif

[Serializable] public class ArenaInput { public string kind = "input-beach-v1"; public float x, z, yaw, power, lift, shotCharge; public int restartId, characterId, inputGeneration; public bool jump, slide, shot, ready; public string name; }
[Serializable] public class ArenaState {
    public string kind = "state-beach-v1"; public int you, phase, arenaId; public string notice;
    public Vector3 breeze;
    public Vector3 ball; public Vector3[] positions = new Vector3[4]; public float[] angles = new float[4];
    public int[] lives = new int[4]; public string[] names = new string[4]; public bool[] ready = new bool[4]; public bool[] present = new bool[4];
    public int restartId; public float restartCountdown;
    public int[] characters = new int[4], kits = new int[4];
    public bool holding; public float[] slidePose = new float[4]; public bool[] kicking = new bool[4];
    public float[] fallProgress = {-1,-1,-1,-1};
    public bool hasMotion;
    public double physicsTime;
    public Quaternion ballRotation;
    public Vector3 ballAngularVelocity;
    public float[] shotCharge = new float[4], kickProgress = new float[4];
    public bool[] grounded = new bool[4];
    public Vector3[] fallDirections = new Vector3[4];
    public float[] kickStrength = new float[4];
    public int[] inputGeneration = {1,1,1,1};
}

public partial class ArenaGame : MonoBehaviour {
    // Keep both supported editor versions on the same physics code path.
#if UNITY_6000_0_OR_NEWER
    Vector3 BallVelocity { get => ball.linearVelocity; set => ball.linearVelocity=value; }
#else
    Vector3 BallVelocity { get => ball.velocity; set => ball.velocity=value; }
#endif
    const int Port = 7777;
    const float Extent = 14f, Corner = 12f, GoalWidth = 2.8f, GoalHeight = 2.2f, GoalDepth = 1.8f;
    const float SlideDuration = .72f, ChargeSeconds = 1.25f;
    const float FallDuration = 1.4f;
    readonly float[] downUntil = new float[4], protectedUntil = new float[4];
    readonly Vector3[] knockDirection = new Vector3[4];
    readonly int[] slideHits = new int[4];
    readonly Color[] colors = {new Color(.1f,.82f,.76f),new Color(1f,.38f,.27f),new Color(.98f,.77f,.23f),new Color(.48f,.43f,.95f)};
    readonly Vector3[] corners = {new Vector3(-Corner,0,-Corner),new Vector3(Corner,0,-Corner),new Vector3(Corner,0,Corner),new Vector3(-Corner,0,Corner)};
    readonly Dictionary<int,int> slots = new Dictionary<int,int>();
    readonly ArenaInput[] inputs = {new ArenaInput(),new ArenaInput(),new ArenaInput(),new ArenaInput()};
    readonly Transform[] avatars = new Transform[4], leftLeg = new Transform[4], rightLeg = new Transform[4], leftArm = new Transform[4], rightArm = new Transform[4];
    readonly Transform[] bodies = new Transform[4];
    readonly Transform[] leftKnee=new Transform[4],rightKnee=new Transform[4],leftElbow=new Transform[4],rightElbow=new Transform[4];
    readonly int[] shownCharacter={-1,-1,-1,-1},shownKit={-1,-1,-1,-1};
    int selectedCharacter,previewCharacter=-1,previewKit=-1;string kitSignature="";
    GameObject previewModel;Camera previewCamera;RenderTexture previewTexture;Quaternion previewBaseRotation;
    readonly Vector3[] slideDirection = new Vector3[4];
    readonly CharacterController[] controllers = new CharacterController[4];
    readonly GameObject[] shutters = new GameObject[4];
    readonly TextMesh[] labels = new TextMesh[4];
    readonly float[] vertical = new float[4], slideUntil = new float[4], slideCooldown = new float[4], shotCooldown = new float[4];
    ArenaState state = new ArenaState(); ArenaWire wire; Rigidbody ball; Camera cam; Material white, dark, concrete;
    bool host, practice, menu = true, paused, charging; int localSlot = -1, watched; float yaw, pitch = 24, nextSend, charge, shotLift, resetAt, matchTime;
    string playerName = "Oyuncu", status = "Ilk saha / Windows test surumu";
    GUIStyle titleStyle, bodyStyle, buttonStyle;

    const int SnowId=3, SkyId=4;
    ArenaSky sky;
    ArenaSnow snow;
    int selectedArena,shownArena=-1; ArenaBeach beach; readonly List<GameObject> neighborhood=new List<GameObject>();
    void ApplyArena(int id){
        id=Mathf.Clamp(id,0,SkyId);
        if(shownArena==id)return;
        if(shownArena==1 && beach){beach.RestoreAtmosphere();beach.gameObject.SetActive(false);}
        if(shownArena==RainId && rain)rain.Leave();
        if(shownArena==SnowId && snow)snow.Leave();
        if(shownArena==SkyId && sky)sky.Leave();
        shownArena=id;
        foreach(var o in neighborhood)if(o)o.SetActive(id==0);
        var court=pitchSurface.GetComponent<Renderer>();
        if(!originalCourt)originalCourt=court.sharedMaterial;
        court.sharedMaterial=originalCourt;
        var f=GameObject.Find("Neighborhood foundation");
        f.transform.localScale=new Vector3(80,.7f,80);
        f.GetComponent<Renderer>().sharedMaterial=concrete;
        if(id==1){
            if(!beach){beach=new GameObject("Beach scenery").AddComponent<ArenaBeach>();beach.Build();}
            beach.gameObject.SetActive(true);beach.ApplySurface();
        }
        if(id==RainId){
            if(!rain){
                rain=new GameObject("Rihtim / Night downpour").AddComponent<ArenaRain>();
                rain.Build(court,f.GetComponent<Renderer>(),cam);
            }
            rain.Enter();
        }
        if(id==SnowId){
            if(!snow){
                snow=new GameObject("Zirve / Alpine village").AddComponent<ArenaSnow>();
                snow.Build(court,f.GetComponent<Renderer>(),cam,ball.GetComponent<Renderer>());
            }
            snow.Enter();
        }
        if(id==SkyId){
            if(!sky){
                sky=new GameObject("Uçuş / Sky stadium").AddComponent<ArenaSky>();
                sky.Build(court,f.GetComponent<Renderer>(),cam);
            }
            sky.Enter();
        }
        SetPitchContact(id);
    }
    ArenaGateway gateway;string roomCode="",roomKey="",roomStatus="",joinCode="",hostAddress="";bool advancedConnection;Vector2 connectionScroll;
    void Awake() {
        Application.runInBackground = true; Application.targetFrameRate = 90; Time.fixedDeltaTime = .02f;
        white = Mat(new Color(.88f,.92f,.86f)); dark = Mat(new Color(.055f,.085f,.12f)); concrete = Mat(new Color(.23f,.27f,.3f));
        BuildArena(); BuildPlayers(); BuildBall(); ApplyArena(0);
        cam = new GameObject("Match Camera").AddComponent<Camera>(); cam.cullingMask=~(1<<30);cam.fieldOfView = 65; cam.farClipPlane = 180;
        cam.gameObject.AddComponent<AudioListener>();
        SetupMatchAudio();
        state.notice = "KAOS ARENA";
    }
    System.Collections.IEnumerator Start() {
        var args=Environment.GetCommandLineArgs();
        ConfigureDisplay(args);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
        int skyIndex=Array.IndexOf(args,"-arenaSkyCapture");
        if(skyIndex>=0&&skyIndex+1<args.Length){yield return SkyCapture(args[skyIndex+1]);yield break;}
        int snowIndex=Array.IndexOf(args,"-arenaSnowCapture");
        if(snowIndex>=0&&snowIndex+1<args.Length){yield return SnowCapture(args[snowIndex+1]);yield break;}
        int rainIndex=Array.IndexOf(args,"-arenaRainCapture");
        if(rainIndex>=0){yield return RainCapture(args[rainIndex+1]);yield break;}
        int introIndex = Array.IndexOf(args, "-arenaIntroCapture");
        if (introIndex >= 0) {
            yield return CaptureIntro(introIndex + 1 < args.Length ? args[introIndex + 1] : "");
            yield break;
        }
        if (Array.IndexOf(args, "-arenaDisplayTest") >= 0) {
            yield return RunDisplayTest();
            yield break;
        }
        int captureIndex = Array.IndexOf(args, "-arenaMovementCapture");
        if (captureIndex >= 0) {
            string directory = captureIndex + 1 < args.Length ? args[captureIndex + 1] : "";
            yield return RunMovementCapture(directory, Array.IndexOf(args, "-beach") >= 0);
            yield break;
        }
        if (Array.IndexOf(args, "-arenaMatchTest") >= 0) {
            yield return RunMatchTest(args);
            yield break;
        }
#endif
        if(Array.IndexOf(args,"-arenaCapture")>=0){
            selectedArena=Array.IndexOf(args,"-sky")>=0?SkyId:Array.IndexOf(args,"-snow")>=0?SnowId:Array.IndexOf(args,"-rain")>=0?RainId:Array.IndexOf(args,"-beach")>=0?1:0;Open(true,true);StartMatch();yield return null;
            CaptureView("arena-preview.png",new Vector3(21,23,-25),Vector3.zero);
            if(beach){beach.Animate(4);beach.Burst();yield return new WaitForSeconds(.65f);CaptureView("beach-sea-preview.png",new Vector3(-17,8,-17),new Vector3(17,0,3));}
            CaptureView("goal-preview.png",corners[0]-corners[0].normalized*6+Vector3.up*3,corners[0]+Vector3.up);
            ApplyBodyPose(0,1);CaptureView("slide-preview.png",Spawn(0)+new Vector3(3,1.5f,-1),Spawn(0)+Vector3.up*.6f);
            ApplyFallPose(0,.38f);CaptureView("fall-preview.png",Spawn(0)+new Vector3(3,1.7f,-1),Spawn(0)+Vector3.up*.5f);
            Application.Quit();yield break;
        }
        if(Array.IndexOf(args,"-arenaSmoke")<0) {
            if (!Application.isBatchMode) BeginIntro();
            yield break;
        }
        yield return null;
        try {
            for(int id=0;id<ArenaRosterRules.Count;id++){
                var test=ArenaRoster.Create(id,null,id);var renderers=test.GetComponentsInChildren<Renderer>();
                var bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
                Require(Mathf.Abs(bounds.size.y-1.95f)<.025f,"Equal visual height: "+ArenaRoster.Get(id).name);
                Require(test.GetComponentsInChildren<Collider>().Length==0,"Cosmetic model has no gameplay hitbox: "+id);
                ArenaRoster.Find(test.transform,"Knee_Left");ArenaRoster.Find(test.transform,"Elbow_Right");test.SetActive(false);ArenaRoster.DisposeVisual(test);
            }
            for(int i=0;i<4;i++)Require(Mathf.Approximately(controllers[i].height,1.85f)&&Mathf.Approximately(controllers[i].radius,.32f),"Shared controller dimensions: "+i);
            var same=new[]{0,0,0,0};var active=new[]{true,true,true,true};var kits=ArenaRosterRules.AssignKits(same,active,null,3);
            Require(new System.Collections.Generic.HashSet<int>(kits).Count==4,"Four copies receive four kit colors");
            RunReplicationChecks();
            CheckAnimationPoses();
        }catch(Exception e){Debug.LogError("ARENA_SMOKE_FAIL: "+e);Application.Quit(1);yield break;}
        selectedArena=Array.IndexOf(args,"-sky")>=0?SkyId:Array.IndexOf(args,"-snow")>=0?SnowId:Array.IndexOf(args,"-rain")>=0?RainId:Array.IndexOf(args,"-beach")>=0?1:0;Open(true,true);StartMatch();
        inputs[0].x=1;inputs[0].jump=inputs[0].slide=inputs[0].shot=true;
        yield return new WaitForFixedUpdate();
        Require(state.holding&&ball.isKinematic,"Kickoff held before release");
        Require(Vector3.Distance(avatars[0].position,Spawn(0))<.01f,"Movement locked before release");
        yield return new WaitForSeconds(2.4f);
        try {
            if(selectedArena==1){Require(beach&&beach.GetComponentsInChildren<Collider>().Length==0,"Sea scenery has no gameplay collision");Require(GameObject.Find("Octagonal corner-goal pitch").GetComponent<MeshCollider>()!=null,"Sand retains shared floor collision");}
            Require(ball.position.y<2.5f,"Ball falls under gravity");
            for(int i=0;i<4;i++)Require(avatars[i].position.y>-.2f,"Player stays above floor "+i);
            ValidateMovementPhysics();
            CheckContactAudio();
            if(selectedArena==RainId)CheckRain();
            if(selectedArena==SnowId)CheckSnow();
            if(selectedArena==SkyId)CheckSky();
            // Exercise the authoritative tackle path, including protection against repeated hits.
            controllers[0].enabled=false;avatars[0].position=new Vector3(0,.08f,0);controllers[0].enabled=true;
            controllers[1].enabled=false;avatars[1].position=new Vector3(0,.08f,.7f);controllers[1].enabled=true;
            slideUntil[0]=Time.time+SlideDuration;slideDirection[0]=Vector3.forward;slideHits[0]=0;
            int previousCries = sounds.PlayCount(MatchSound.Hurt);
            CheckSlideHits(0,avatars[0].position,avatars[0].position+Vector3.forward*.1f);
            Require(FallProgress(1)>=0,"Sliding contact knocks opponent down");
            Require(state.lives[1]==3,"Tackle does not cost a life");
            float firstEnd=downUntil[1];CheckSlideHits(0,avatars[0].position,avatars[0].position+Vector3.forward*.1f);
            Require(downUntil[1]==firstEnd,"Same slide cannot repeatedly stun victim");
            Require(sounds.PlayCount(MatchSound.Hurt) == previousCries + 1 && sounds.LastVictim == 1,
                "Only the tackled player cries out, once per hit");
            ApplyFallPose(1,.4f);Require(Mathf.Abs(Vector3.Dot(bodies[1].up,Vector3.up))<.3f,"Fall pose lies sideways on ground");
            var replicated=JsonUtility.FromJson<ArenaState>(JsonUtility.ToJson(state));Require(replicated.fallProgress[1]>=0,"Fall state survives network serialization");
            downUntil[1]=Time.time-.01f;Require(FallProgress(1)<0,"Fall control lock expires");
            ApplyBodyPose(1,0);Require(Vector3.Dot(bodies[1].up,Vector3.up)>.99f,"Player can return upright");
            ResetPlayers();Require(state.fallProgress[1]<0&&protectedUntil[1]==0,"Restart clears fall and protection");
            state.holding=false;
            RegisterBallTouch(3, MatchSound.Header, .7f);
            RegisterBallTouch(2, MatchSound.Kick, .8f);
            int previousCheers = sounds.PlayCount(MatchSound.Goal);
            Goal(0);Require(state.lives[0]==2,"Goal costs owner one life");
            Require(sounds.LastScorer == 2 && sounds.PlayCount(MatchSound.Goal) == previousCheers + 1,
                "Last attacking touch earns the goal voice before the reset");
            Require(Vector3.Distance(ball.position,GoalRestart(0))<.01f,"Normal goal restarts with conceding player");
            for(int i=0;i<4;i++)Require(Vector3.Distance(avatars[i].position,Spawn(i))<.01f,"Goal returns player to corner "+i);
            Goal(0);Require(state.lives[0]==2,"Duplicate goal blocked during restart");
            state.holding=false;RegisterBallTouch(0, MatchSound.SlideBall, .7f);Goal(0);
            state.holding=false;Goal(0);Require(state.lives[0]==0,"Three goals eliminate owner");
            Require(sounds.PlayCount(MatchSound.Goal) == previousCheers + 1,
                "No false celebration for duplicate, own or unclaimed goal");
            Require(Vector3.Distance(ball.position,new Vector3(0,3,0))<.01f,"Elimination restarts at centre");
            state.holding=false;Goal(0);Require(state.lives[0]==0,"Eliminated goal cannot lose lives");
            Require(state.lives[1]==3,"Other player lives survive elimination");
            Require(ShotVelocity(Vector3.forward,1,0).magnitude>ShotVelocity(Vector3.forward,0,0).magnitude,"Charge increases speed");
            Require(ShotVelocity(Vector3.forward,1,1).y>ShotVelocity(Vector3.forward,1,0).y+15,"Mouse pull increases loft");
            Require(ShotVelocity(Vector3.forward,1,1).y>ShotVelocity(Vector3.forward,.2f,1).y,"Power increases lob height");
            ApplyBodyPose(1,1);Require(Vector3.Dot(bodies[1].up,Vector3.up)<.3f,"Sliding body reclines near horizontal");
            foreach(var renderer in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))if(renderer.gameObject.name=="Window")Require(renderer.bounds.size.x<1.2f&&renderer.bounds.size.y<1,"Facade windows stay correctly scaled");
            for(int i=1;i<3;i++)for(int n=0;n<3;n++){state.holding=false;Goal(i);}
            Require(state.phase==2&&state.lives[3]==3,"Last survivor wins");
            Debug.Log("ARENA_SMOKE_PASS");Application.Quit(0);
        }catch(Exception e){Debug.LogError("ARENA_SMOKE_FAIL: "+e);Application.Quit(1);}
    }
    void CaptureView(string name,Vector3 from,Vector3 target){
        cam.transform.position=from;cam.transform.LookAt(target);
        if(shownArena==SnowId && snow)snow.UpdateView();
        var rt=new RenderTexture(1280,720,24);var previous=RenderTexture.active;
        cam.targetTexture=rt;cam.Render();RenderTexture.active=rt;
        var texture=new Texture2D(1280,720,TextureFormat.RGB24,false);texture.ReadPixels(new Rect(0,0,1280,720),0,0);texture.Apply();
        System.IO.File.WriteAllBytes(System.IO.Path.Combine(Application.dataPath,"..",name),texture.EncodeToPNG());
        cam.targetTexture=null;RenderTexture.active=previous;rt.Release();Destroy(rt);Destroy(texture);
    }
    void Require(bool ok,string message){if(!ok)throw new Exception(message);Debug.Log("ARENA_CHECK: "+message);}
    Material Mat(Color c) { var m = new Material(Shader.Find("Standard")); m.color = c; m.SetFloat("_Glossiness", .12f); return m; }
    GameObject Shape(string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat, Transform parent = null, bool solid = true) {
        var go = GameObject.CreatePrimitive(type); go.name = name; go.transform.SetParent(parent, false);
        go.transform.localPosition = pos; go.transform.localScale = scale; go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!solid) Destroy(go.GetComponent<Collider>()); return go;
    }
    void Text(string value, Vector3 pos, float size, Color color, Transform parent = null) {
        var obj = new GameObject(value); obj.transform.SetParent(parent,false); obj.transform.localPosition = pos;
        var t = obj.AddComponent<TextMesh>(); t.text = value; t.fontSize = 64; t.characterSize = size; t.color = color; t.anchor = TextAnchor.MiddleCenter;
        t.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");obj.GetComponent<MeshRenderer>().sharedMaterial=t.font.material;
    }
    void BuildArena() {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.65f,.7f,.76f); RenderSettings.fog = true; RenderSettings.fogColor = new Color(.44f,.56f,.65f); RenderSettings.fogDensity = .005f;
        var sun = new GameObject("Warm evening light").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.15f; sun.color = new Color(1,.94f,.84f); sun.transform.rotation = Quaternion.Euler(62,-32,0); sun.shadows = LightShadows.Soft; sun.shadowStrength=.65f;
        Shape("Neighborhood foundation",PrimitiveType.Cube,new Vector3(0,-.45f,0),new Vector3(80,.7f,80),concrete);
        // A chamfer at each corner holds a diagonal goal, facing the centre.
        var vertices = new List<Vector3> {Vector3.zero};
        vertices.AddRange(new [] {new Vector3(-10,0,-14),new Vector3(10,0,-14),new Vector3(14,0,-10),new Vector3(14,0,10),new Vector3(10,0,14),new Vector3(-10,0,14),new Vector3(-14,0,10),new Vector3(-14,0,-10)});
        var tris = new List<int>(); for(int i=0;i<8;i++) {tris.Add(0);tris.Add(1+(i+1)%8);tris.Add(1+i);}
        var mesh = new Mesh {vertices=vertices.ToArray(),triangles=tris.ToArray()}; mesh.RecalculateNormals();var uv=new Vector2[vertices.Count];for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(vertices[i].x/28+.5f,vertices[i].z/28+.5f);mesh.uv=uv;
        var ground = new GameObject("Octagonal corner-goal pitch"); ground.AddComponent<MeshFilter>().sharedMesh=mesh; ground.AddComponent<MeshRenderer>().sharedMaterial=Mat(new Color(.12f,.32f,.33f)); ground.AddComponent<MeshCollider>().sharedMesh=mesh;
        var bounce = new PhysicMaterial("Angle-based wall rebound") {bounciness=.72f,dynamicFriction=.2f,staticFriction=.2f,bounceCombine=PhysicMaterialCombine.Maximum};
        for(int i=0;i<4;i++) {
            Vector3 a = vertices[1+i*2], b = vertices[2+i*2]; Wall(a,b,bounce);
            Vector3 c = vertices[2+i*2], d = vertices[1+(i*2+2)%8], mid=(c+d)*.5f, axis=(d-c).normalized;
            Wall(c,mid-axis*GoalWidth*.5f,bounce); Wall(mid+axis*GoalWidth*.5f,d,bounce);
        }
        for(int i=0;i<4;i++) {
            var goal = new GameObject("Goal "+(i+1)); goal.transform.position=corners[i]; goal.transform.rotation=Quaternion.LookRotation(-corners[i].normalized);
            var color = Mat(colors[i]);
            Shape("Left post",PrimitiveType.Cube,new Vector3(-GoalWidth/2,GoalHeight/2,0),new Vector3(.13f,GoalHeight,.13f),color,goal.transform);
            Shape("Right post",PrimitiveType.Cube,new Vector3(GoalWidth/2,GoalHeight/2,0),new Vector3(.13f,GoalHeight,.13f),color,goal.transform);
            Shape("Crossbar",PrimitiveType.Cube,new Vector3(0,GoalHeight,0),new Vector3(GoalWidth+.13f,.13f,.13f),color,goal.transform);
            BuildGoalNet(goal.transform,color);
            var trigger=Shape("Goal volume",PrimitiveType.Cube,new Vector3(0,GoalHeight/2,-.8f),new Vector3(GoalWidth-.13f,GoalHeight,.6f),white,goal.transform);
            trigger.GetComponent<Renderer>().enabled=false; trigger.GetComponent<BoxCollider>().isTrigger=true; var sensor=trigger.AddComponent<ArenaGoal>(); sensor.game=this;sensor.slot=i;
            shutters[i]=Shape("Elimination shutter",PrimitiveType.Cube,new Vector3(0,GoalHeight/2,0),new Vector3(GoalWidth,GoalHeight,.2f),dark,goal.transform);shutters[i].SetActive(false);
            Text("0"+(i+1),new Vector3(0,2.85f,0),.11f,colors[i],goal.transform);
            goal.transform.Find("0"+(i+1)).localRotation=Quaternion.Euler(0,180,0);
            var marker=Shape("Goal area",PrimitiveType.Cylinder,corners[i]*.77f+Vector3.up*.012f,new Vector3(3.4f,.008f,3.4f),color,null,false);
        }
        for(int i=0;i<64;i++) {float a=i*Mathf.PI*2/64,b=(i+1)*Mathf.PI*2/64;Line(new Vector3(Mathf.Sin(a)*3,.025f,Mathf.Cos(a)*3),new Vector3(Mathf.Sin(b)*3,.025f,Mathf.Cos(b)*3),.045f,white);}
        Line(new Vector3(-13.7f,.025f,0),new Vector3(13.7f,.025f,0),.045f,white);
        var rand=new System.Random(44);
        for(int i=0;i<20;i++) {
            float a=i*Mathf.PI*2/20, h=5+(float)rand.NextDouble()*10; Vector3 p=new Vector3(Mathf.Sin(a)*29,h/2,Mathf.Cos(a)*29);
            // Keep the parent unscaled: facade dimensions must not inherit the building mesh scale.
            var building=new GameObject("Neighborhood building");building.transform.position=p;
            neighborhood.Add(building);building.transform.rotation=Quaternion.LookRotation(p.normalized);
            Shape("Building shell",PrimitiveType.Cube,Vector3.zero,new Vector3(6,h,6),Mat(Color.Lerp(new Color(.22f,.32f,.4f),new Color(.72f,.46f,.32f),(float)rand.NextDouble())),building.transform);
            var glass=Mat(new Color(.64f,.79f,.84f));
            for(int y=0;y<(int)h/2;y++) for(int x=-1;x<=1;x++) Shape("Window",PrimitiveType.Cube,new Vector3(x*1.3f,y*1.8f-h/2+1.2f,-3.025f),new Vector3(.7f,.8f,.035f),glass,building.transform,false);
        }
        for(int i=0;i<4;i++) {
            Vector3 p = Quaternion.Euler(0,i*90,0)*new Vector3(0,0,18);
            Shape("Floodlight mast",PrimitiveType.Cube,p+Vector3.up*4,new Vector3(.16f,8,.16f),dark);
            var light=new GameObject("Floodlight").AddComponent<Light>();light.type=LightType.Point;light.range=22;light.intensity=1.5f;light.transform.position=p+Vector3.up*7;
        }
        Text("KAOS  /  ARENA",new Vector3(0,4,19),.23f,Color.white);
    }
    void BuildGoalNet(Transform goal,Material frame) {
        // Three-dimensional back, side and roof grids; the mouth remains completely open.
        for(int side=-1;side<=1;side+=2){
            NetLine(new Vector3(side*GoalWidth/2,.06f,0),new Vector3(side*GoalWidth/2,.06f,-GoalDepth),.065f,frame,goal);
            NetLine(new Vector3(side*GoalWidth/2,GoalHeight,0),new Vector3(side*GoalWidth/2,GoalHeight,-GoalDepth),.055f,frame,goal);
            NetLine(new Vector3(side*GoalWidth/2,0,-GoalDepth),new Vector3(side*GoalWidth/2,GoalHeight,-GoalDepth),.055f,frame,goal);
            for(int n=0;n<=8;n++){float z=-GoalDepth*n/8;NetLine(new Vector3(side*GoalWidth/2,.05f,z),new Vector3(side*GoalWidth/2,GoalHeight,z),.018f,white,goal);}
            for(int n=0;n<=10;n++){float y=GoalHeight*n/10;NetLine(new Vector3(side*GoalWidth/2,y,0),new Vector3(side*GoalWidth/2,y,-GoalDepth),.018f,white,goal);}
        }
        for(int n=0;n<=14;n++){float x=-GoalWidth/2+GoalWidth*n/14;
            NetLine(new Vector3(x,0,-GoalDepth),new Vector3(x,GoalHeight,-GoalDepth),.018f,white,goal);
            NetLine(new Vector3(x,GoalHeight,0),new Vector3(x,GoalHeight,-GoalDepth),.018f,white,goal);}
        for(int n=0;n<=10;n++){float y=GoalHeight*n/10;NetLine(new Vector3(-GoalWidth/2,y,-GoalDepth),new Vector3(GoalWidth/2,y,-GoalDepth),.018f,white,goal);}
        for(int n=0;n<=8;n++){float z=-GoalDepth*n/8;NetLine(new Vector3(-GoalWidth/2,GoalHeight,z),new Vector3(GoalWidth/2,GoalHeight,z),.018f,white,goal);}
    }
    void NetLine(Vector3 a,Vector3 b,float width,Material mat,Transform parent){
        var line=Shape("Goal net / frame",PrimitiveType.Cube,(a+b)*.5f,new Vector3(width,width,Vector3.Distance(a,b)),mat,parent,false);
        line.transform.localRotation=Quaternion.LookRotation(b-a);
    }
    void Line(Vector3 a,Vector3 b,float width,Material mat) {var obj=Shape("Pitch stripe",PrimitiveType.Cube,(a+b)/2,new Vector3(width,width,Vector3.Distance(a,b)),mat,null,false);obj.transform.rotation=Quaternion.LookRotation(b-a);}
    void Wall(Vector3 a,Vector3 b,PhysicMaterial physics) {
        var wall=Shape("Rebound barrier",PrimitiveType.Cube,(a+b)/2+Vector3.up*GoalHeight/4,new Vector3(.25f,GoalHeight/2,Vector3.Distance(a,b)+.08f),concrete);
        wall.transform.rotation=Quaternion.LookRotation(b-a);wall.GetComponent<Collider>().material=physics;
        Line(a+Vector3.up*GoalHeight/2,b+Vector3.up*GoalHeight/2,.065f,white);
    }
    void BuildPlayers() {
        for(int i=0;i<4;i++) {
            var obj=new GameObject("Player "+(i+1));avatars[i]=obj.transform;obj.transform.position=Spawn(i);
            var cc=obj.AddComponent<CharacterController>();cc.height=1.85f;cc.radius=.32f;cc.center=new Vector3(0,.94f,0);cc.stepOffset=0;controllers[i]=cc;
            var label=new GameObject("Player name");label.transform.SetParent(obj.transform,false);label.transform.localPosition=new Vector3(0,2.2f,0);
            labels[i]=label.AddComponent<TextMesh>();labels[i].anchor=TextAnchor.MiddleCenter;labels[i].fontSize=48;labels[i].characterSize=.045f;labels[i].color=colors[i];
            labels[i].font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.GetComponent<MeshRenderer>().sharedMaterial=labels[i].font.material;
            RebuildCharacter(i,i,i);obj.SetActive(false);
        }
    }
    void RebuildCharacter(int slot,int character,int kit){
        if(bodies[slot]){bodies[slot].gameObject.SetActive(false);ArenaRoster.DisposeVisual(bodies[slot].gameObject);}
        bodies[slot]=new GameObject("Body pose").transform;bodies[slot].SetParent(avatars[slot],false);
        var model=ArenaRoster.Create(character,bodies[slot],kit).transform;
        leftLeg[slot]=ArenaRoster.Wrap(ArenaRoster.Find(model,"Leg_Left"),bodies[slot]);
        rightLeg[slot]=ArenaRoster.Wrap(ArenaRoster.Find(model,"Leg_Right"),bodies[slot]);
        leftArm[slot]=ArenaRoster.Wrap(ArenaRoster.Find(model,"Arm_Left"),bodies[slot]);
        rightArm[slot]=ArenaRoster.Wrap(ArenaRoster.Find(model,"Arm_Right"),bodies[slot]);
        leftKnee[slot]=ArenaRoster.Wrap(ArenaRoster.Find(leftLeg[slot],"Knee_Left"),leftLeg[slot]);
        rightKnee[slot]=ArenaRoster.Wrap(ArenaRoster.Find(rightLeg[slot],"Knee_Right"),rightLeg[slot]);
        leftElbow[slot]=ArenaRoster.Wrap(ArenaRoster.Find(leftArm[slot],"Elbow_Left"),leftArm[slot]);
        rightElbow[slot]=ArenaRoster.Wrap(ArenaRoster.Find(rightArm[slot],"Elbow_Right"),rightArm[slot]);
        // FBX conversion can mirror the model's X axis. Resolve paired animation
        // pivots by their actual position before assigning any lateral rotation.
        if (leftArm[slot].localPosition.x > rightArm[slot].localPosition.x) {
            (leftArm[slot], rightArm[slot]) = (rightArm[slot], leftArm[slot]);
            (leftElbow[slot], rightElbow[slot]) = (rightElbow[slot], leftElbow[slot]);
        }
        if (leftLeg[slot].localPosition.x > rightLeg[slot].localPosition.x) {
            (leftLeg[slot], rightLeg[slot]) = (rightLeg[slot], leftLeg[slot]);
            (leftKnee[slot], rightKnee[slot]) = (rightKnee[slot], leftKnee[slot]);
        }
        BindPoseRig(slot,model);
        shownCharacter[slot]=character;shownKit[slot]=kit;
    }
    void ResolveKits(){
        string signature="";for(int i=0;i<4;i++)signature+=state.present[i]+":"+state.characters[i]+";";
        if(signature==kitSignature)return;kitSignature=signature;
        state.kits=ArenaRosterRules.AssignKits(state.characters,state.present,state.kits,UnityEngine.Random.Range(0,int.MaxValue));
    }
    void UpdateRosterPreview(){
        bool show=!menu&&state.phase==0&&localSlot>=0;
        if(previewCamera)previewCamera.enabled=show;
        if(!show)return;
        if(!previewCamera){
            previewTexture=new RenderTexture(512,512,24);previewTexture.name="Character selection";
            previewCamera=new GameObject("Roster preview camera").AddComponent<Camera>();previewCamera.cullingMask=1<<30;
            previewCamera.targetTexture=previewTexture;previewCamera.clearFlags=CameraClearFlags.SolidColor;previewCamera.backgroundColor=new Color(.055f,.09f,.13f);
            previewCamera.transform.position=new Vector3(100,1.12f,3.8f);previewCamera.transform.LookAt(new Vector3(100,1.02f,0));previewCamera.fieldOfView=34;
        }
        int kit=state.characters[localSlot]==selectedCharacter?state.kits[localSlot]:selectedCharacter;
        if(previewCharacter!=selectedCharacter||previewKit!=kit){
            if(previewModel){previewModel.SetActive(false);ArenaRoster.DisposeVisual(previewModel);}
            previewModel=ArenaRoster.Create(selectedCharacter,null,kit);previewModel.transform.position=new Vector3(100,0,0);previewBaseRotation=previewModel.transform.rotation;
            foreach(var child in previewModel.GetComponentsInChildren<Transform>(true))child.gameObject.layer=30;
            previewCharacter=selectedCharacter;previewKit=kit;
        }
        previewModel.transform.rotation=Quaternion.Euler(0,Mathf.Sin(Time.unscaledTime*.55f)*22,0)*previewBaseRotation;
    }
    void DrawRosterPicker(){
        if(localSlot<0)return;
        Panel(new Rect(550,110,685,560));
        GUI.Label(new Rect(575,120,640,42),"KARAKTERINI SEC  /  "+ArenaRoster.Get(selectedCharacter).name,new GUIStyle(titleStyle){fontSize=30});
        if(previewTexture)GUI.DrawTexture(new Rect(725,162,310,310),previewTexture,ScaleMode.ScaleToFit,false);
        for(int id=0;id<ArenaRosterRules.Count;id++){
            GUI.backgroundColor=selectedCharacter==id?ArenaRoster.KitColor(id):Color.white;
            if(GUI.Button(new Rect(575+(id%5)*128,472+(id/5)*42,120,36),ArenaRoster.Get(id).name)){
                selectedCharacter=id;inputs[localSlot].characterId=id;inputs[localSlot].ready=false;
                if(host){state.characters[localSlot]=id;state.ready[localSlot]=false;ResolveKits();}
            }
        }GUI.backgroundColor=Color.white;
        GUI.Label(new Rect(575,585,640,65),"15 karakter / Ayni boy, hiz ve fizik.\nAyni karakter secilirse forma rengi otomatik ayrilir.",bodyStyle);
    }
    void BuildBall() {
        var obj=Shape("Ball",PrimitiveType.Sphere,new Vector3(0,3,0),Vector3.one*.46f,white);
        ball=obj.AddComponent<Rigidbody>();ball.mass=.43f;
#if UNITY_6000_0_OR_NEWER
        ball.linearDamping=0;ball.angularDamping=.16f;
#else
        ball.drag=0;ball.angularDrag=.16f;
#endif
        ball.maxAngularVelocity=125f;ball.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;ball.interpolation=RigidbodyInterpolation.Interpolate;ball.isKinematic=true;
        pitchSurface=GameObject.Find("Octagonal corner-goal pitch").GetComponent<MeshCollider>();
        obj.GetComponent<Collider>().material=new PhysicMaterial("Football") {bounciness=.65f,dynamicFriction=.45f,staticFriction=.45f};
        for(int i=0;i<6;i++){Vector3 dir=Quaternion.Euler(i*61,i*137,0)*Vector3.forward;Shape("Ball panel",PrimitiveType.Sphere,dir*.46f,Vector3.one*.25f,dark,obj.transform,false);}
    }
    Vector3 Spawn(int i) {return corners[i]*.71f+Vector3.up*.08f;}
    void Open(bool asHost,bool bots=false) {
        ArenaRoomCode.Invite invite=default(ArenaRoomCode.Invite);
        if(!asHost&&!bots&&!ArenaRoomCode.TryParse(joinCode,out invite)){status="Oda kodu gecersiz. Hosttan guncel kodu kopyalayin.";return;}
        Close();host=asHost;practice=bots;menu=false;state=new ArenaState();state.arenaId=asHost?selectedArena:0;ApplyArena(state.arenaId);state.notice="Oyuncular bekleniyor";kitSignature="";
        ball.interpolation=host?RigidbodyInterpolation.Interpolate:RigidbodyInterpolation.None;
        for(int i=0;i<4;i++){inputs[i]=new ArenaInput();vertical[i]=slideUntil[i]=slideCooldown[i]=shotCooldown[i]=0;}
        if(asHost) {localSlot=0;state.present[0]=true;state.names[0]=SafeName(playerName);state.lives[0]=3;state.characters[0]=selectedCharacter;inputs[0].characterId=selectedCharacter;
            for(int i=0;i<4;i++) {state.positions[i]=Spawn(i);state.angles[i]=Quaternion.LookRotation(-corners[i]).eulerAngles.y;}
            if(bots){for(int i=1;i<4;i++){state.present[i]=true;state.ready[i]=true;state.names[i]="Bot "+i;state.lives[i]=3;state.characters[i]=i;}}
        }
        if(!bots) {
            wire=new ArenaWire();try{
                if(asHost){
                    string local=ArenaRoomCode.LocalAddress();string endpoint=string.IsNullOrWhiteSpace(hostAddress)?local:hostAddress.Trim();
                    roomKey=ArenaRoomCode.NewKey();roomCode=ArenaRoomCode.Create(endpoint,Port,roomKey);wire.Host(Port,roomKey);
                    roomStatus="Ayni ag kodu hazir. Internet baglantisi araniyor...";
                    if(string.IsNullOrWhiteSpace(hostAddress)){gateway=new ArenaGateway();gateway.Begin(local,Port);}else roomStatus="Elle girilen adres. Dis agdan baglanti testi gerekli.";
                }else wire.Join(invite.address,invite.port,invite.key);
            }catch(Exception e){status=e.Message;Close();return;}
        }
        yaw=asHost?state.angles[0]:0;status=asHost?"Lobi acik / TCP 7777":"Baglaniliyor...";
    }
    void Close() {ResetMatchAudio();playback.Clear();renderFrame=default;nextSend=0;CancelCharge();gateway?.Dispose();gateway=null;roomCode=roomKey=roomStatus="";wire?.Dispose();wire=null;slots.Clear();localSlot=-1;menu=true;host=false;practice=false;paused=false;Cursor.lockState=CursorLockMode.None;Cursor.visible=true;if(ball)ball.isKinematic=true;}
    string SafeName(string s) {if(string.IsNullOrWhiteSpace(s))return "Oyuncu";s=s.Replace("\n","").Replace("\r","").Replace("<","").Replace(">","");return s.Substring(0,Math.Min(10,s.Length));}
    void Receive() {
        if(wire==null)return;
        int count=0;while(count++<256 && wire.events.TryDequeue(out var ev)) {
            if(ev.data.StartsWith("!error")){status=ev.data;Close();break;}
            if(ev.data=="!connected") {
                if(host){int slot=-1;for(int i=1;i<4;i++)if(!state.present[i]){slot=i;break;}
                    if(slot<0||state.phase!=0){wire.Send(ev.peer,"!rejected");wire.Disconnect(ev.peer);continue;}
                    ResetRemoteInput(slot);
                    slots[ev.peer]=slot;state.present[slot]=true;state.lives[slot]=3;state.names[slot]="Oyuncu "+(slot+1);
                }continue;
            }
            if(ev.data=="!rejected"){status="Lobi dolu veya mac baslamis.";Close();break;}
            if(ev.data=="!disconnected") {
                if(!host){status="Host baglantisi kapandi. Mac iptal edildi.";Close();break;}
                if(slots.TryGetValue(ev.peer,out int s)){slots.Remove(ev.peer);state.present[s]=false;state.ready[s]=false;state.lives[s]=0;
                    ResetRemoteInput(s);
                    if(state.phase==1){state.notice=state.names[s]+" ayrildi";CheckWinner();}}
                continue;
            }
            try {
                if(host && slots.TryGetValue(ev.peer,out int s)) {
                    var input=JsonUtility.FromJson<ArenaInput>(ev.data);if(input==null||input.kind!="input-beach-v1")continue;
                    if(!Finite(input.x)||!Finite(input.z)||!Finite(input.yaw)||!Finite(input.power)||!Finite(input.lift)||!Finite(input.shotCharge))continue;
                    input.shotCharge=Mathf.Clamp01(input.shotCharge);
                    if(input.characterId<0||input.characterId>=ArenaRosterRules.Count)continue;
                    input.x=Mathf.Clamp(input.x,-1,1);input.z=Mathf.Clamp(input.z,-1,1);input.power=Mathf.Clamp01(input.power);input.lift=Mathf.Clamp01(input.lift);
                    if(state.phase==1)AcceptRemoteInput(s,input,ev.arrivedAt,ArenaWire.MonotonicTime);
                    else inputs[s]=input;
                    if(state.phase==0){bool changed=state.characters[s]!=input.characterId;state.characters[s]=input.characterId;state.ready[s]=input.ready&&!changed;state.names[s]=SafeName(input.name);ResolveKits();}
                } else if(!host) {
                    if (ev.data.StartsWith(SoundPrefix, StringComparison.Ordinal)) {
                        QueueRemoteSound(ev.data);
                        continue;
                    }
                    var update=JsonUtility.FromJson<ArenaState>(ev.data);
                    if(!ValidSnapshot(update)||!playback.Push(update))continue;
                    bool fresh=localSlot<0||state.restartId!=update.restartId;
                    bool renewed=localSlot>=0&&SnapshotInputGeneration(state,localSlot)!=SnapshotInputGeneration(update,update.you);
                    state=update;localSlot=state.you;
                    if(fresh)yaw=state.angles[localSlot];
                    if(fresh||renewed){ClearRemoteControls(inputs[localSlot]);CancelCharge();}
                }
            } catch(Exception){status="Gecersiz ag mesaji atlandi";}
        }
    }
    bool Finite(float f) {return !float.IsNaN(f)&&!float.IsInfinity(f);}
    void Update() {
        UpdateDisplay();
        if (TickIntro()) return;
        Receive();
        if(!host&&!menu&&localSlot>=0)renderFrame=playback.Sample(Time.unscaledDeltaTime);
        if (!host && !menu) PlayRemoteSounds();
        if(gateway!=null)while(gateway.results.TryDequeue(out var connection)){roomStatus=connection.message;if(!string.IsNullOrEmpty(connection.address))roomCode=ArenaRoomCode.Create(connection.address,connection.port,roomKey);}
        ApplyArena(menu?selectedArena:state.arenaId);
        if(host&&state.phase==0)ResolveKits();
        UpdateRosterPreview();
        if(!menu&&localSlot>=0) {
            if(Input.GetKeyDown(KeyCode.Escape)){paused=!paused;Cursor.lockState=paused?CursorLockMode.None:CursorLockMode.Locked;Cursor.visible=paused;}
            var input=inputs[localSlot];input.name=SafeName(playerName);input.characterId=selectedCharacter;
            bool playing=state.phase==1&&state.lives[localSlot]>0&&!paused&&!state.holding&&(host?Time.time>=downUntil[localSlot]:state.fallProgress[localSlot]<0);
            input.x=playing?Input.GetAxisRaw("Horizontal"):0;input.z=playing?Input.GetAxisRaw("Vertical"):0;
            if(playing){Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;yaw+=Input.GetAxis("Mouse X")*2.5f;
                float mouseY=Input.GetAxis("Mouse Y");
                input.jump|=Input.GetKeyDown(KeyCode.Space);input.slide|=Input.GetMouseButtonDown(1);
                if(Input.GetMouseButtonDown(0)){charging=true;charge=shotLift=0;}
                if(charging){shotLift=Mathf.Clamp01(shotLift-mouseY*.065f);if(Input.GetMouseButton(0))charge=Mathf.Min(charge+Time.deltaTime/ChargeSeconds,1);}
                else pitch=Mathf.Clamp(pitch-mouseY*1.8f,8,62);
                if(charging&&Input.GetMouseButtonUp(0)){input.shot=true;input.power=charge;input.lift=shotLift;CancelCharge();}
            }else{Cursor.lockState=CursorLockMode.None;Cursor.visible=true;CancelCharge();input.shot=input.jump=input.slide=false;}
            input.yaw=yaw;input.restartId=state.restartId;input.shotCharge=charging?charge:0;
            input.inputGeneration=SnapshotInputGeneration(state,localSlot);
#if DEVELOPMENT_BUILD || UNITY_EDITOR
            if (matchTestActive) ApplyMatchTestInput(input, playing);
#endif
            if(!host&&Time.unscaledTime>=nextSend){nextSend=Time.unscaledTime+.033f;wire?.Send(0,JsonUtility.ToJson(input));input.shot=input.slide=input.jump=false;}
            if(state.phase==1&&state.lives[localSlot]<=0&&Input.GetKeyDown(KeyCode.Tab))watched=(watched+1)%5;
        }
        for(int i=0;i<4;i++) {
            bool visible=!menu&&state.present[i]&&(state.phase!=1||state.lives[i]>0);avatars[i].gameObject.SetActive(visible);
            shutters[i].SetActive(!menu&&state.phase!=0&&state.lives[i]<=0);
            if(!visible)continue;
            if(shownCharacter[i]!=state.characters[i]||shownKit[i]!=state.kits[i])RebuildCharacter(i,state.characters[i],state.kits[i]);
            if(!host)PresentRemotePlayer(i);
            AnimateFootballer(i, Time.deltaTime);
            labels[i].text=state.names[i];
            labels[i].GetComponent<Renderer>().enabled=shownArena!=SnowId || Vector3.SqrMagnitude(cam.transform.position-avatars[i].position)<18*18;
            labels[i].transform.rotation=cam.transform.rotation;
        }
        if(!host&&!menu&&localSlot>=0)PresentRemoteBall();
        if(shownArena==SkyId)sky.Animate(Time.time,!menu && state.phase==1 ? state.breeze : ArenaSky.WindAt(Time.time));
        WetSpray();
        if(shownArena==SnowId) {
            snow.SetVisibility(!menu && state.phase==1 && localSlot>=0 && (state.lives[localSlot]>0 || watched!=4));
            for(int i=0;i<4;i++){
                var rig=poseRigs[i];
                if(!avatars[i].gameObject.activeSelf || rig==null || !rig.mouth)continue;
                snow.Breathe(i,rig.mouth,rig.head.forward,rig.velocity,avatars[i].position,Time.deltaTime);
            }
            if(!menu && state.phase==1)snow.Roll(ball.position);
        }
    }
    void CancelCharge(){charging=false;charge=shotLift=0;}
    float FallProgress(int i){return Time.time<downUntil[i]?Mathf.Clamp01(1-(downUntil[i]-Time.time)/FallDuration):-1;}
    void CheckSlideHits(int attacker,Vector3 from,Vector3 to){
        if(!host||state.holding||Time.time>=slideUntil[attacker]||Time.time<downUntil[attacker])return;
        Vector3 path=to-from;path.y=0;
        for(int victim=0;victim<4;victim++){
            if(victim==attacker||!state.present[victim]||state.lives[victim]<=0||(slideHits[attacker]&(1<<victim))!=0||Time.time<protectedUntil[victim])continue;
            Vector3 delta=avatars[victim].position-from;
            if(Mathf.Abs(delta.y)>.65f)continue;delta.y=0;
            float t=path.sqrMagnitude>.0001f?Mathf.Clamp01(Vector3.Dot(delta,path)/path.sqrMagnitude):0;
            if((delta-path*t).sqrMagnitude>.85f*.85f)continue;
            slideHits[attacker]|=1<<victim;
            skid[victim]=false;downUntil[victim]=Time.time+FallDuration;protectedUntil[victim]=downUntil[victim]+.65f;
            knockDirection[victim]=slideDirection[attacker];slideUntil[victim]=shotCooldown[victim]=0;
            inputs[victim].x=inputs[victim].z=0;inputs[victim].shot=inputs[victim].jump=inputs[victim].slide=false;
            state.fallProgress[victim]=0;if(victim==localSlot)CancelCharge();
            EmitContact(MatchSound.Tackle, victim, avatars[victim].position + Vector3.up * .45f, .95f);
            EmitContact(MatchSound.Hurt, victim, avatars[victim].position + Vector3.up * 1.35f, 1);
        }
    }
    float SlidePose(int i){float t=1-(slideUntil[i]-Time.time)/SlideDuration;if(t<0||t>=1)return 0;return Mathf.SmoothStep(0,1,Mathf.Min(t/.18f,(1-t)/.25f));}
    void FixedUpdate() {
        if(!host||menu)return;
        if(state.phase==1) {
            matchTime+=Time.fixedDeltaTime;
            if(state.arenaId==SkyId)state.breeze=ArenaSky.WindAt(matchTime);
            if(!practice) foreach(var slot in slots.Values) ExpireRemoteInput(slot,ArenaWire.MonotonicTime);
            // Unlock players and release the ball in the same authoritative physics tick.
            if(state.holding){state.restartCountdown=Mathf.Max(0,resetAt-Time.time);if(Time.time>=resetAt){state.holding=false;state.restartCountdown=0;resetAt=0;ball.isKinematic=false;}}
            if(!ball.isKinematic) ApplyBallResistance(Time.fixedDeltaTime);
            for(int i=0;i<4;i++)if(state.present[i]&&state.lives[i]>0) {
                if(state.holding){inputs[i].x=inputs[i].z=0;inputs[i].shot=inputs[i].jump=inputs[i].slide=false;continue;}
                if(Time.time<downUntil[i]){
                    var fallen=controllers[i];fallen.enabled=true;SetControllerPose(fallen,true);
                    float progress=FallProgress(i);
                    float shove=skid[i]?5.3f*Mathf.Pow(Mathf.Clamp01(1-progress/.38f),2):Mathf.Clamp01((.3f-progress)/.3f)*2;
                    groundVelocity[i]=Vector3.zero;
                    vertical[i]=fallen.isGrounded?-2f:Mathf.Min(0f,vertical[i])-20f*Time.fixedDeltaTime;
                    MoveOnPitch(i,knockDirection[i]*shove+Vector3.up*vertical[i],Time.fixedDeltaTime);
                    inputs[i].x=inputs[i].z=0;inputs[i].shot=inputs[i].jump=inputs[i].slide=false;continue;
                }
                if(practice&&i>0)Bot(i);
                var input=inputs[i];
                StepPlayer(i,input,Time.fixedDeltaTime);
                input.shot=input.jump=input.slide=false;
            }
            Vector3 b=ball.position;
            if(resetAt==0&&(Mathf.Abs(b.x)>15||Mathf.Abs(b.z)>15||Mathf.Abs(b.x)+Mathf.Abs(b.z)>25.5f||b.y<-.8f)){
                int near=-1;float dist=float.MaxValue;
                for(int i=0;i<4;i++)if(state.present[i]&&state.lives[i]>0){float d=Vector3.SqrMagnitude(new Vector3(b.x,0,b.z)-corners[i]);if(d<dist){dist=d;near=i;}}
                if(near>=0){ResetPlayers();ResetBall(GoalRestart(near),state.names[near]+" topuyla devam");}
            }
        }
        for(int i=0;i<4;i++){state.positions[i]=avatars[i].position;state.angles[i]=avatars[i].eulerAngles.y;state.slidePose[i]=SlidePose(i);state.kicking[i]=Time.time<shotCooldown[i];state.fallProgress[i]=FallProgress(i);}state.ball=ball.position;
        if(Time.unscaledTime>=nextSend){nextSend=Time.unscaledTime+.05f;WriteMotionSnapshot();foreach(var pair in slots){state.you=pair.Value;wire?.SendSnapshot(pair.Key,JsonUtility.ToJson(state));}}
    }
    void StartMatch() {
        ResolveKits();
        Array.Clear(safeUntil,0,4);state.phase=1;matchTime=0;for(int i=0;i<4;i++)state.lives[i]=3;
        ResetPlayers();ResetBall(new Vector3(0,3,0),"MAC BASLIYOR");
    }
    public static Vector3 ShotVelocity(Vector3 forward,float power,float lift){float speed=Mathf.Lerp(7,27,Mathf.Clamp01(power));float angle=Mathf.Lerp(1,68,Mathf.Clamp01(lift))*Mathf.Deg2Rad;return forward.normalized*(Mathf.Cos(angle)*speed)+Vector3.up*(Mathf.Sin(angle)*speed);}
    Vector3 GoalRestart(int i){return Spawn(i)-corners[i].normalized*1.05f+Vector3.up*.18f;}
    void ResetPlayers(){ResetTouches();ResetMovement();ResetRainFootwork();for(int i=0;i<4;i++){
        if(host&&!practice&&i!=localSlot)ResetRemoteInput(i);
        controllers[i].enabled=false;controllers[i].height=1.85f;controllers[i].center=Vector3.up*.94f;
        avatars[i].position=Spawn(i);avatars[i].rotation=Quaternion.LookRotation(-corners[i]);controllers[i].enabled=state.present[i]&&state.lives[i]>0;
        vertical[i]=slideUntil[i]=shotCooldown[i]=0;inputs[i].x=inputs[i].z=0;inputs[i].shot=inputs[i].jump=inputs[i].slide=false;inputs[i].yaw=avatars[i].eulerAngles.y;
        downUntil[i]=protectedUntil[i]=0;slideHits[i]=0;state.fallProgress[i]=-1;
        state.positions[i]=avatars[i].position;state.angles[i]=inputs[i].yaw;state.slidePose[i]=0;state.kicking[i]=false;
    }if(localSlot>=0)yaw=inputs[localSlot].yaw;CancelCharge();}
    void ResetBall(Vector3 position,string message) {ball.isKinematic=false;BallVelocity=Vector3.zero;ball.angularVelocity=Vector3.zero;ball.isKinematic=true;ball.position=position;resetAt=Time.time+1.5f;state.holding=true;state.restartCountdown=1.5f;state.restartId++;state.ball=position;state.notice=message;CancelCharge();}
    public void Goal(int i) {
        if(!host||state.phase!=1||state.lives[i]<=0||state.holding)return;
        CelebrateGoal(i);
        state.lives[i]--;ResetPlayers();CheckWinner();if(state.phase==2)return;
        bool eliminated=state.lives[i]==0;
        ResetBall(eliminated?new Vector3(0,3,0):GoalRestart(i),state.names[i]+(eliminated?" ELENDI / ORTADAN BASLANGIC":" gol yedi / TOP ONDA"));
    }
    void CheckWinner(){int alive=0,last=-1;for(int i=0;i<4;i++)if(state.present[i]&&state.lives[i]>0){alive++;last=i;}if(alive<=1){state.phase=2;state.notice=last>=0?state.names[last]+" KAZANDI":"MAC BITTI";ball.isKinematic=true;}}
    void LateUpdate() {
        UpdateImpactCamera();
        Vector3 target, desired;
        if(menu||state.phase==0||localSlot<0){target=Vector3.zero;desired=new Vector3(22,24,-26);if(shownArena==RainId){target=new Vector3(-4,1.6f,2);desired=new Vector3(3,11,-18);}else if(shownArena==SnowId){target=new Vector3(0,1.6f,0);desired=new Vector3(-8,10,-15);}else if(shownArena==SkyId){
                target=new Vector3(0,12f,0);desired=Quaternion.Euler(0,6*Mathf.Sin(Time.time*.125f),0)*new Vector3(0,34,-46);
            }}
        else {
            int slot=localSlot;bool spectator=state.lives[slot]<=0;
            if(spectator){slot=watched;if(slot<4&&state.lives[slot]<=0){for(int n=0;n<4;n++)if(state.lives[n]>0){slot=n;break;}}}
            if(spectator&&watched==4){target=Vector3.zero;desired=shownArena==SkyId?new Vector3(5,31,-33):shownArena==SnowId?new Vector3(16,19,-8):shownArena==RainId?new Vector3(-7,22,-17):new Vector3(0,22,-21);}
            else {target=avatars[slot].position+Vector3.up*1.4f;float angle=spectator?avatars[slot].eulerAngles.y:yaw;if(shownArena==SnowId) target+=Quaternion.Euler(0,angle,0)*Vector3.right*1.02f;
                if(shownArena==SkyId)target+=Quaternion.Euler(0,angle,0)*Vector3.right*1.03f;
                desired=shownArena==SkyId ? target+Quaternion.Euler(Mathf.Clamp(pitch+3,5,64),angle,0)*new Vector3(1.48f,0,-5.85f)
                    :shownArena==SnowId ? target+Quaternion.Euler(Mathf.Min(67,pitch+15),angle,0)*new Vector3(1.92f,0,-5.2f)
                    :shownArena==RainId ? target+Quaternion.Euler(Mathf.Min(66,pitch+4),angle,0)*new Vector3(0,0,-6.25f)
                    :target+Quaternion.Euler(pitch,angle,0)*new Vector3(0,0,-5.6f);
                if(Physics.Linecast(target,desired,out var hit)&&hit.collider.gameObject!=avatars[slot].gameObject)desired=hit.point+(target-hit.point).normalized*.2f;}
        }
        cam.transform.position=Vector3.Lerp(cam.transform.position,desired,1-Mathf.Exp(-8*Time.deltaTime));cam.transform.LookAt(target);
        if(shownArena==SnowId && snow)snow.UpdateView();
    }
    void OnGUI() {
        if (DrawIntro()) return;
        if(titleStyle==null){titleStyle=new GUIStyle(GUI.skin.label){fontSize=38,fontStyle=FontStyle.Bold};bodyStyle=new GUIStyle(GUI.skin.label){fontSize=17,wordWrap=true};buttonStyle=new GUIStyle(GUI.skin.button){fontSize=19,fixedHeight=44};}
        DrawDisplayHeader();
        if(menu){Panel(new Rect(45,125,470,545));GUILayout.BeginArea(new Rect(72,148,416,500));connectionScroll=GUILayout.BeginScrollView(connectionScroll);GUILayout.Label("DORT KALE. TEK KAZANAN.",bodyStyle);GUILayout.Space(20);GUILayout.Label("Oyuncu adi (10 karakter)",bodyStyle);playerName=GUILayout.TextField(playerName,10,GUILayout.Height(34));GUILayout.Space(12);
            GUILayout.Label("SAHA SEÇİMİ",bodyStyle);selectedArena=GUILayout.SelectionGrid(selectedArena,new[]{"MAHALLE","SAHİL / KUM","RIHTIM / YAĞMUR","ZİRVE / KAR","UÇUŞ / BALON"},3,GUILayout.Height(56));
            if(GUILayout.Button("LOBI OLUSTUR",buttonStyle))Open(true);
            GUILayout.Space(12);GUILayout.Label("ARKADASININ ODA KODU",bodyStyle);joinCode=GUILayout.TextField(joinCode,64,GUILayout.Height(30));
            if(GUILayout.Button("LOBIYE KATIL",buttonStyle))Open(false);
            GUILayout.Space(12);if(GUILayout.Button("ANTRENMAN  •  3 BOT",buttonStyle))Open(true,true);
            GUILayout.Space(12);GUILayout.Label(selectedArena==SkyId && status=="Ilk saha / Windows test surumu"?"Bayrakları izle. Rüzgâr havadaki topu hafifçe saptırır.":selectedArena==SnowId && status=="Ilk saha / Windows test surumu"?"Kar koşuyu ve topu yavaşlatır. Siste turuncu topu takip et.":selectedArena==RainId && status=="Ilk saha / Windows test surumu"?"Islak zeminde ani dönüşlere dikkat!":status,bodyStyle);advancedConnection=GUILayout.Toggle(advancedConnection,"Gelismis: host adresini elle gir");if(advancedConnection){GUILayout.Label("Genel IPv4 / TCP 7777 (istege bagli)",bodyStyle);hostAddress=GUILayout.TextField(hostAddress,45,GUILayout.Height(28));}
            GUILayout.Label("Sunucu oyunu kuranin bilgisayarinda calisir.",bodyStyle);GUILayout.EndScrollView();GUILayout.EndArea();
        }else if(state.phase==0){Panel(new Rect(45,125,470,545));GUILayout.BeginArea(new Rect(72,148,416,500));GUILayout.Label(localSlot<0?"BAGLANILIYOR":"MAC LOBISI",titleStyle);
            if(host&&!practice){GUILayout.Label("PAYLASILACAK ODA KODU",bodyStyle);GUILayout.TextField(roomCode,GUILayout.Height(28));if(GUILayout.Button("KODU KOPYALA",GUILayout.Height(26)))GUIUtility.systemCopyBuffer=roomCode;GUILayout.Label(roomStatus,bodyStyle);}
            int ready=0;for(int i=0;i<4;i++){GUI.color=colors[i];GUILayout.Label((i+1)+"  "+(state.present[i]?state.names[i]+" / "+ArenaRoster.Get(state.characters[i]).name+(state.ready[i]?"  / HAZIR":"  / BEKLIYOR"):"Bos yer"),bodyStyle);if(state.present[i]&&state.ready[i])ready++;}GUI.color=Color.white;
            GUILayout.Space(8);if(localSlot>=0&&GUILayout.Button(inputs[localSlot].ready?"HAZIR DEGILIM":"HAZIRIM",buttonStyle)){inputs[localSlot].ready=!inputs[localSlot].ready;if(host)state.ready[0]=inputs[0].ready;}
            if(host){GUI.enabled=ready==4;if(GUILayout.Button("MACI BASLAT",buttonStyle))StartMatch();GUI.enabled=true;}
            GUILayout.Space(8);GUILayout.Label("4 oyuncu hazir olunca host baslatir.\nWASD / Fare / Sol tik: sut / Sag tik: kay",bodyStyle);
            if(GUILayout.Button("ANA MENU",buttonStyle)){status="Lobiden ayrildin";Close();}GUILayout.EndArea();DrawRosterPicker();
        }else{
            for(int i=0;i<4;i++){GUI.color=colors[i];GUI.Box(new Rect(25+i*312,94,300,55),state.names[i]+"    "+(state.lives[i]>0?new string('|',state.lives[i]):"ELENDI"));}GUI.color=Color.white;
            GUI.Label(new Rect(32,654,1100,42),state.notice+"   |   WASD / Sol tik: sut / Sag tik: kay / Space: zipla / Esc: menu",bodyStyle);
            if(localSlot>=0&&state.lives[localSlot]<=0)GUI.Label(new Rect(420,164,600,35),"IZLEYICI MODU  /  TAB: kamera degistir",bodyStyle);
            if(state.holding)GUI.Label(new Rect(435,185,500,45),"BASLANGIC  /  "+Mathf.CeilToInt(state.restartCountdown),titleStyle);
            if(state.phase==2||paused){Panel(new Rect(420,230,440,300));GUILayout.BeginArea(new Rect(446,254,388,250));GUILayout.Label(state.phase==2?state.notice:"MAC MENUSU",bodyStyle);
                if(state.phase==2&&host&&GUILayout.Button("LOBIYE DON",buttonStyle)){state.phase=0;for(int i=0;i<4;i++){state.ready[i]=practice&&i>0;inputs[i].ready=state.ready[i];}}
                if(paused&&GUILayout.Button("DEVAM ET",buttonStyle))paused=false;
                if(GUILayout.Button(host?"CIK / MACI IPTAL ET":"CIK",buttonStyle)){status="Mactan ayrildin";Close();}GUILayout.EndArea();}
        }
    }
    void Panel(Rect r){GUI.color=new Color(.035f,.065f,.10f,.95f);GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;}
    void OnApplicationQuit(){gateway?.Dispose();wire?.Dispose();}
    void OnDestroy(){if(sky)Destroy(sky.gameObject);if(snow)Destroy(snow.gameObject);if(rain)Destroy(rain.gameObject);EndIntro();if(wordmark)Destroy(wordmark);sounds?.Release();gateway?.Dispose();wire?.Dispose();if(previewModel)ArenaRoster.DisposeVisual(previewModel);if(previewCamera)Destroy(previewCamera.gameObject);if(previewTexture){previewTexture.Release();Destroy(previewTexture);}}
}

public class ArenaGoal : MonoBehaviour {
    public ArenaGame game;public int slot;
    void OnTriggerEnter(Collider other){if(other.attachedRigidbody&&other.attachedRigidbody.gameObject.name=="Ball")game.Goal(slot);}
}
