using UnityEngine;
using System.Collections.Generic;

// The moving background gives the platform lift without translating the simulation.
public sealed partial class ArenaSky : ArenaScenery {
    public int Passengers {get;private set;}
    public int Balloons {get;private set;}
    public int Cables {get;private set;}
    public bool Ready => windAudio&&windAudio.clip&&Balloons==4&&Passengers==32;
    Mesh rounded;
    Material brass,timber,walnut,cream,navy,lead,rope,turf,wicker,silk,fire,flame;
    Material[] jackets,faces,hues,alternate;
    Material oldFloor;
    bool deckWasVisible;
    float originalShadow,enteredAt;
    AudioSource windAudio;
    readonly List<Transform> torches=new List<Transform>();
    readonly List<Transform> pennants=new List<Transform>();
    readonly List<Transform> scarves=new List<Transform>();
    readonly List<Transform> cloudBanks=new List<Transform>();
    readonly List<Vector3> cloudOrigin=new List<Vector3>();
    Transform panorama;
    public static Vector3 WindAt(float seconds){
        // Smooth shifts from one side to the other every few seconds. Units are m/s².
        float a=seconds*.71f+.67f+.24f*Mathf.Sin(seconds*.36f);
        float speed=.72f+.11f*Mathf.Sin(seconds*1.1f);
        return new Vector3(Mathf.Sin(a),0,Mathf.Cos(a))*speed;
    }
    public static Vector3 Crosswind(Vector3 wind,Vector3 velocity,float height){
        // Ground passes and vertical kickoffs stay true. Only cross-track drift is applied.
        float exposure=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.38f,1.95f,height));
        if(exposure<=0)return Vector3.zero;
        velocity.y=0;
        float move=Mathf.InverseLerp(.6f,3,velocity.magnitude);
        if(move==0)return Vector3.zero;
        Vector3 axis=velocity.normalized;
        return (wind-axis*Vector3.Dot(wind,axis))*(exposure*move);
    }
    public void Build(Renderer pitch,Renderer foundation,Camera camera){
        Init(pitch,foundation,camera);
        rounded=Round(10,false);
        brass=Paint(0xf5a435,.39f,.39f);timber=Paint(0xbf6b38,.14f);walnut=Paint(0x5c2b23,.14f);
        navy=Paint(0x112747,.2f);lead=Paint(0x273853,.1f,.45f);cream=Paint(0xffedca,.22f);
        rope=Paint(0x6b402d,.2f);wicker=Paint(0xe69645,.21f);silk=Paint(0xffeabe,.27f);
        fire=Own(new Material(Shader.Find("Sprites/Default")));fire.color=Hex(0xff7b1a);
        flame=Own(new Material(Shader.Find("Sprites/Default")));flame.color=Hex(0xffed69);
        hues=new[]{Paint(0x00a696,.27f),Paint(0xe73935,.28f),Paint(0xff8c0c,.25f),Paint(0x603ace,.31f)};
        alternate=new[]{Paint(0x035077,.22f),Paint(0x9e1241,.18f),Paint(0xdd3923,.23f),Paint(0xa62289,.27f)};
        jackets=new[]{hues[0],hues[1],hues[2],hues[3],brass,Paint(0x2278db,.25f),Paint(0xfb477e,.3f),Paint(0x1f9a52,.24f)};
        faces=new[]{Paint(0xffc891,.23f),Paint(0xd68552,.23f),Paint(0x8b4c31,.3f)};
        turf=PlayingSurface();
        Deck();
        for(int i=0;i<4;i++) {
            var outward=new Vector3(i==0||i==3?-1:1,0,i<2?-1:1).normalized;
            BuildBalloon(i,outward);
        }
        Combine("Uçuş");
        Landscape();
        WindSound();
    }
    public void Enter(){
        Show();enteredAt=Time.time;
        originalShadow=sun.shadowStrength;
        view.clearFlags=CameraClearFlags.SolidColor;view.backgroundColor=Hex(0xffd296);
        RenderSettings.fogDensity=0;RenderSettings.ambientLight=Hex(0xa5a1b8);
        sun.color=Hex(0xffe0aa);sun.intensity=.83f;sun.shadowStrength=.52f;
        sun.transform.rotation=Quaternion.Euler(32,-38,0);
        oldFloor=court.sharedMaterial;court.sharedMaterial=turf;
        deckWasVisible=baseDeck.enabled;baseDeck.enabled=false;
        windAudio.Play();Animate(Time.time,WindAt(Time.time));
    }
    public void Leave(){
        windAudio.Stop();baseDeck.enabled=deckWasVisible;court.sharedMaterial=oldFloor;
        sun.shadowStrength=originalShadow;Hide();
    }
    public void Animate(float time,Vector3 wind){
        for(int i=0;i<torches.Count;i++){
            float flicker=.7f+.32f*Mathf.Sin(time*2.1f+i*1.57f)+.062f*Mathf.Sin(26*time+i);
            torches[i].localScale=new Vector3(.92f+.12f*flicker,flicker,1);
        }
        for(int n=0;n<scarves.Count;n++){
            var t=scarves[n];
            t.localRotation=Quaternion.Euler(0,t.localEulerAngles.y,12*Mathf.Sin(time*3.8f+n*1.83f));
        }
        if(wind.sqrMagnitude>.001f)foreach(var flag in pennants)flag.rotation=Quaternion.LookRotation(wind)*Quaternion.Euler(7*Mathf.Sin(time*6+flag.position.z),0,0);
        float climb=9*Mathf.Pow(1-Mathf.Clamp01((time-enteredAt)/6),2);
        for(int i=0;i<cloudBanks.Count;i++){
            var p=cloudOrigin[i];
            p.y+=climb;
            p.y-=3.1f*Mathf.Sin(time*.19f+i*.32f);
            p.x+=Mathf.Sin(time*.045f+i)*8;
            cloudBanks[i].position=p;
        }
        if(panorama)panorama.localPosition=Vector3.down*(-climb+3.7f*Mathf.Sin(time*.19f));
    }
    Material PlayingSurface(){
        var m=Paint(0xffffff,0,.08f);
        if(SystemInfo.graphicsDeviceType==UnityEngine.Rendering.GraphicsDeviceType.Null)return m;
        var tex=Own(new Texture2D(1024,1024,TextureFormat.RGBA32,true));
        var data=new Color32[1024*1024];
        for(int i=0;i<data.Length;i++){
            float x=(i%1024)*.5f,y=(i/1024)*.5f;
            float a=x-256,b=y-256;
            float r=Mathf.Sqrt(a*a+b*b),angle=Mathf.Atan2(a,b);
            float band=.14f*(((int)y/32)%2)+.052f*(((int)x/32)%2);
            float noise=.1f*Mathf.PerlinNoise(x*.047f,y*.047f)+R(-.05f,.05f);
            Color c=Color.Lerp(Hex(0x086465),Hex(0x27ae88),.23f+band+noise);
            if(r<52){
                float edge=Mathf.Repeat(angle/(Mathf.PI*.25f)+.5f,1)-.5f;
                float arm=(Mathf.RoundToInt(angle/(Mathf.PI*.25f))&1)==0?48:32;
                float d=Mathf.Lerp(arm,8,Mathf.Sqrt(Mathf.Abs(edge)*2));
                if(r<d)c=Color.Lerp(c,Hex(edge<0?0xffd059:0xfff2c4),.83f);
                if(Mathf.Abs(r-40)<.84f||r<5)c=Hex(0xf4d175);
            }
            data[i]=c;
        }
        tex.SetPixels32(data);tex.Apply(true,true);m.mainTexture=tex;return m;
    }
    void Oval(Vector3 p,float w,float h,float d,Material m)=>Add(rounded,p,new Vector3(w,h,d),Quaternion.identity,m);
    void Deck(){
        // Use the same chamfered silhouette as the playing mesh.
        var pts=new[]{new Vector3(-10,0,-14),new Vector3(10,0,-14),new Vector3(14,0,-10),new Vector3(14,0,10),
            new Vector3(10,0,14),new Vector3(-10,0,14),new Vector3(-14,0,10),new Vector3(-14,0,-10)};
        var face=court.GetComponent<MeshFilter>().sharedMesh;
        Add(face,Vector3.down*.055f,new Vector3(1.085f,1,1.085f),Quaternion.identity,timber);
        Add(face,Vector3.down*1.32f,new Vector3(1.06f,1,1.06f),Quaternion.Euler(180,0,0),navy);
        for(int n=0;n<8;n++){
            var a=pts[n]*1.08f;var b=pts[(n+1)%8]*1.08f;
            var q=Quaternion.LookRotation(b-a);
            float length=Vector3.Distance(a,b);
            void Rim(float h,float thick,float width,Material m)=>Add(box,(a+b)*.5f+Vector3.up*h,new Vector3(width,thick,length+.16f),q,m);
            Rim(-.7f,1.25f,.28f,navy);Rim(-.1f,.19f,.38f,brass);Rim(-1.3f,.18f,.44f,timber);
            int count=(n%2==0)?14:4;
            for(int j=0;j<count;j++){
                var v=Vector3.Lerp(a,b,(float)j/count);
                Beam(v+Vector3.down*.21f,v+Vector3.down*1.16f,.36f,timber);
                Oval(v-Vector3.up*.65f,.51f,.37f,.51f,brass);
            }
            if(n%2!=0)continue;
            Vector3 dir=(b-a).normalized;
            Vector3 outward=(a+b).normalized;
            for(int k=-4;k<=4;k++){
                Vector3 c=outward*13.847f+dir*(k*2.17f)+Vector3.up*.57f;
                Add(box,c,new Vector3(.075f,1.03f,2.132f),q,navy);
                for(int j=0;j<2;j++){
                    var u=c+dir*((j-.5f)*.83f)-outward*.065f;
                    Beam(u-dir*.31f-Vector3.up*.135f,u+Vector3.up*.165f,.073f,j==0?cream:brass);
                    Beam(u+dir*.31f-Vector3.up*.135f,u+Vector3.up*.165f,.073f,j==0?cream:brass);
                }
            }
            foreach(int side in new[]{-1,1}){
                Vector3 root=outward*14.71f+dir*side*7.6f;
                Box(root+Vector3.up*1.56f,.102f,3.32f,.102f,navy);
                Oval(root+Vector3.up*3.23f,.19f,.2f,.19f,brass);
                Pennant(root+Vector3.up*2.96f);
            }
        }
    }
    void Pennant(Vector3 pos){
        var mast=new GameObject("Wind vane").transform;
        mast.SetParent(transform,false);mast.position=pos;pennants.Add(mast);
        for(int i=0;i<7;i++){
            var t=Part("Flight pennant",box,i<2||i>3?hues[1]:cream).transform;
            t.SetParent(mast,false);t.localPosition=new Vector3(0,0,.11f+.193f*i);
            t.localScale=new Vector3(.045f,.51f-.049f*i,.2f);
        }
    }
    void WindSound(){
        const int rate=24000,n=rate*12;
        float[] buffer=new float[n];float wind=0,low=0,rumble=0;
        for(int i=0;i<n;i++){
            float t=6.283185f*i/n;
            float sample=R(-1,1);
            wind+=.07f*(sample-wind);low+=.022f*(sample-low);rumble+=.005f*(low-rumble);
            float gust=.54f+.2f*Mathf.Cos(2*t)+.14f*Mathf.Sin(t*5)+.043f*Mathf.Sin(t*11);
            buffer[i]=(.084f*wind+.43f*low-.39f*rumble)*gust*Mathf.Min(1,Mathf.Min(i/240f,(n-i-1)/240f));
        }
        windAudio=gameObject.AddComponent<AudioSource>();windAudio.loop=true;windAudio.playOnAwake=false;
        windAudio.spatialBlend=0;windAudio.volume=.59f;
        windAudio.clip=Own(AudioClip.Create("Breeze above the clouds",n,1,rate,false));windAudio.clip.SetData(buffer,0);
    }
}
