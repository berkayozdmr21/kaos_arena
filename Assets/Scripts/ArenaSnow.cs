using UnityEngine;
using System.Collections.Generic;

public sealed partial class ArenaSnow : ArenaScenery {
    Material powder,roof,wood,bark,pine,red,ink,amber,saffron,ice,field,orange,blue;
    Renderer football;
    Material normalBall;
    readonly List<Renderer> lines=new List<Renderer>();
    readonly List<Material> original=new List<Material>();
    readonly List<TextMesh> goalNumbers=new List<TextMesh>();
    readonly List<Transform> scarves=new List<Transform>();
    readonly List<Vector3> lamps=new List<Vector3>();
    Material[] skin;
    Mesh round,peak;
    FogMode fogMode;
    float shadow;
    public int Fans {get;private set;}
    public bool Playing {get;private set;}
    public void Build(Renderer pitch,Renderer foundation,Camera camera,Renderer ball){
        Init(pitch,foundation,camera);football=ball;normalBall=ball.sharedMaterial;
        round=Round(9,false);peak=Cone();
        powder=Paint(0xc6daef,.04f);roof=Paint(0x293652);
        wood=Paint(0x98502f,.16f);bark=Paint(0x452a30,.12f);pine=Paint(0x14424b);
        red=Paint(0xc12f36,.33f);ink=Paint(0x0f263b);amber=Paint(0xffaa40,1.8f);
        saffron=Paint(0xf68c2d,.48f);ice=Paint(0x81b2d5);orange=Paint(0xff4507,.37f);
        blue=Paint(0x18548c,.18f);
        foreach(var item in FindObjectsByType<Renderer>(FindObjectsSortMode.None)) {
            if(item.name=="Pitch stripe" && item.transform.position.y<.1f){
                lines.Add(item);original.Add(item.sharedMaterial);
            }
            if(item.name.Length==2 && item.name[0]=='0' && item.TryGetComponent<TextMesh>(out var t))goalNumbers.Add(t);
        }
        skin=new[]{Paint(0xffc393,.14f),Paint(0xce8b64,.16f),Paint(0x966042,.16f)};
        field=SnowField();
        for(int n=0;n<28;n++){
            float angle=360f*n/28;
            var p=Quaternion.Euler(0,angle,0)*Vector3.forward*R(39,57);
            float h=R(14,27),w=R(21,38);
            Add(peak,p,new Vector3(w,h,w),Quaternion.identity,blue);
            Add(peak,p+Vector3.up*(.52f*h),new Vector3(w*.51f,.49f*h,w*.51f),Quaternion.identity,powder);
        }
        for(int n=0;n<125;n++){
            float angle=360f*n/125;
            Pine(Quaternion.Euler(0,angle,0)*Vector3.forward*R(26,37),R(6,16));
        }
        for(int sign=-1;sign<=1;sign+=2){
            Lodge(sign);
            for(int i=-3;i<=3;i++){
                Pine(new Vector3(sign*R(18.9f,21),0,i*3.5f),R(5,10));
                if(Mathf.Abs(i)>1)Pine(new Vector3(i*3.55f,0,19*sign),R(5,8));
            }
            for(int n=-1;n<=1;n+=2){
                Balcony(new Vector3(n*15.75f,0,sign*15.75f),Quaternion.LookRotation(new Vector3(-n,0,-sign)));
                Pine(new Vector3(n*20,0,sign*14),9);
                Pine(new Vector3(n*14,0,sign*20),8);
            }
            for(int n=-2;n<=2;n++){
                Vector3 pos=new Vector3(sign*16.7f,0,n*4.75f);
                Lantern(pos);
                if(n<2)Garland(pos+Vector3.up*3.98f,pos+new Vector3(0,3.98f,4.75f),.52f);
            }
            for(int i=-9;i<=9;i++){
                Snowbank(new Vector3(i,0,sign*14.88f));
                Snowbank(new Vector3(sign*14.89f,0,i));
            }
            for(int axis=0;axis<2;axis++)for(int k=-1;k<=1;k++){
                var q=Quaternion.Euler(0,axis*90,0);
                var c=q*new Vector3(6.56f*k,.64f,sign*13.84f);
                Add(box,c,new Vector3(6.42f,.79f,.045f),q,k==0?red:blue);
                for(int j=-2;j<=2;j++){
                    var a=c+q*new Vector3(j*1.23f,0,-sign*.032f);
                    for(int t=0;t<3;t++)Add(box,a,new Vector3(.061f,.52f,.028f),q*Quaternion.Euler(0,0,t*60),powder);
                }
                Add(box,c+Vector3.up*.65f,new Vector3(6.57f,.13f,.36f),q,powder);
            }
        }
        Combine("Zirve");
        Weather();
    }
    void Oval(Vector3 p,float x,float y,float z,Material m)=>Add(round,p,new Vector3(x,y,z),Quaternion.identity,m);
    Mesh Cone(){
        var vertices=new List<Vector3>();
        for(int i=0;i<10;i++){
            float a=i*.628319f,b=(i+1)*.628319f;
            vertices.Add(new Vector3(Mathf.Cos(a)*.5f,0,Mathf.Sin(a)*.5f));
            vertices.Add(Vector3.up);
            vertices.Add(new Vector3(Mathf.Cos(b)*.5f,0,Mathf.Sin(b)*.5f));
        }
        int[] idx=new int[30];for(int j=0;j<30;j++)idx[j]=j;
        var mesh=Own(new Mesh());mesh.SetVertices(vertices);mesh.triangles=idx;mesh.RecalculateNormals();return mesh;
    }
    void Snowbank(Vector3 p)=>Oval(p,R(1.3f,2.2f),R(1.25f,2.64f),1.34f,powder);
    void Pine(Vector3 p,float h){
        Box(p+Vector3.up*h*.18f,.33f,h*.43f,.33f,bark);
        for(int i=0;i<4;i++){
            float width=h*(.54f-i*.084f);
            Vector3 b=p+Vector3.up*h*(.11f+.177f*i);
            Add(peak,b,new Vector3(width,h*.38f,width),Quaternion.identity,pine);
            Add(peak,b+Vector3.up*h*.062f,new Vector3(width*.95f,h*.334f,width*.95f),Quaternion.identity,powder);
        }
    }
    void Lodge(int s){
        Vector3 P(float x,float y,float z)=>new Vector3(x,y,s*z);
        Box(P(0,2.4f,21),12,5,5,wood);
        for(int i=-6;i<=6;i+=3)Box(P(i,2.45f,18.45f),.18f,5,.19f,bark);
        for(int i=0;i<8;i++)Box(P(0,4.98f+i*.39f,21),11.9f-1.48f*i,.41f,5,bark);
        for(int i=-1;i<=1;i+=2){
            var q=Quaternion.Euler(0,0,-i*28);
            Add(box,P(i*3.48f,6.22f,21),new Vector3(8,.34f,7),q,roof);
            Add(box,P(i*3.48f,6.57f,21),new Vector3(8,.49f,7),q,powder);
            for(int n=0;n<=13;n++)Oval(P(i*(n+.45f)*.49f,7.79f-.26f*n,17.42f),.15f,.19f,.15f,amber);
        }
        Box(P(-3.7f,7.25f,21),.99f,3.1f,1.1f,bark);
        Box(P(-3.7f,8.83f,21),1.32f,.25f,1.39f,powder);
        for(int y=0;y<=1;y++)for(int i=-2;i<2;i++){
            Vector3 w=P(1.5f+i*3,1.2f+y*2.24f,18.435f);
            Box(w,1.78f,1.42f,.17f,bark);
            Box(w-P(0,0,.105f),1.45f,1.17f,.12f,amber);
            Box(w-P(0,0,.2f),1.55f,.064f,.06f,bark);
            Box(w-P(0,0,.2f),.072f,1.21f,.06f,bark);
            Box(w-P(0,.725f,.03f),2,.105f,.51f,powder);
            lamps.Add(w-P(0,0,.34f));
        }
        Box(P(0,2.22f,17.71f),13,.33f,1.68f,bark);
        for(int i=-12;i<=12;i++)Box(P(i*.51f,2.76f,16.92f),.112f,1.12f,.11f,wood);
        Box(P(0,3.23f,16.88f),12.9f,.11f,.24f,powder);
        Garland(P(-5.9f,4.69f,17.6f),P(5.9f,4.69f,17.6f),.74f);
        for(int i=-5;i<=5;i++)Fan(P(i*1.04f,2.38f,17.5f),Quaternion.Euler(0,s==1?180:0,0),i);
        Oval(P(0,6.05f,18.42f),2.31f,2.31f,.21f,roof);
        Oval(P(0,6.05f,18.33f),2,2,.17f,amber);
        Beam(P(0,6.05f,18.2f),P(.51f,6.49f,18.2f),.086f,ink);
        Beam(P(0,6.05f,18.2f),P(-.36f,6.17f,18.2f),.11f,ink);
    }
    void Balcony(Vector3 p,Quaternion q){
        Vector3 P(float x,float y,float z)=>p+q*new Vector3(x,y,z);
        for(int row=0;row<2;row++){
            float h=2.24f+row*.93f,z=-row*1.15f;
            Add(box,P(0,h*.5f,z),new Vector3(8.84f,h,1.22f),q,wood);
            Add(box,P(0,h,z),new Vector3(8.88f,.2f,1.25f),q,powder);
            for(int i=-4;i<=4;i++)Fan(P(i*.96f,h+.085f,z),q,i+row);
        }
        for(int i=-4;i<=4;i++)Add(box,P(i,1.49f,.62f),new Vector3(.15f,3,.21f),q,bark);
        Add(box,P(0,2.9f,.7f),new Vector3(9,.16f,.28f),q,powder);
        for(int i=-1;i<=1;i+=2)Lantern(P(i*4.65f,.88f,0));
    }
    void Fan(Vector3 p,Quaternion q,int n){
        Fans++;
        var coat=new[]{red,saffron,blue,pine,ice}[random.Next(5)];
        float h=R(.93f,1.12f);
        Vector3 P(float x,float y,float z)=>p+q*new Vector3(x,y*h,z);
        Oval(P(0,.68f,0),.69f,.8f,.66f,coat);
        Oval(P(0,1.2f,0),.52f,.54f,.51f,skin[(n+8)%3]);
        Oval(P(0,1.41f,0),.58f,.36f,.58f,coat);
        Oval(P(0,1.62f,0),.17f,.17f,.17f,powder);
        Oval(P(0,1,0),.65f,.2f,.58f,powder);
        for(int i=-1;i<=1;i+=2){
            Beam(P(i*.129f,0,0),P(i*.129f,.44f,0),.2f,ink);
            Oval(P(i*.094f,1.22f,.228f),.055f,.073f,.06f,ink);
            Beam(P(i*.225f,.82f,0),P(i*.395f,n%3==0?1.7f:R(.57f,1.48f),.13f),.15f,coat);
        }
        if(n%3==0){
            var t=Part("Winter scarf",box,n%2==0?red:blue).transform;
            t.position=P(0,1.79f,.11f);t.rotation=q;t.localScale=new Vector3(.93f,.175f,.06f);
            scarves.Add(t);
        }
    }
    void Lantern(Vector3 p){
        Box(p+Vector3.up*2,.19f,4,.19f,bark);
        Box(p+Vector3.up*4.2f,.42f,.61f,.42f,amber);
        Box(p+Vector3.up*4.55f,.7f,.12f,.7f,ink);
        Add(peak,p+Vector3.up*4.6f,Vector3.one*.81f,Quaternion.identity,powder);
        lamps.Add(p+Vector3.up*4.22f);
    }
    void Garland(Vector3 a,Vector3 b,float sag){
        int count=Mathf.CeilToInt((b-a).magnitude/.47f);
        Vector3 prev=a;
        for(int i=1;i<=count;i++){
            float t=i/(float)count;
            Vector3 p=Vector3.Lerp(a,b,t)-Vector3.up*(sag*4*t*(1-t));
            Beam(prev,p,.018f,ink);
            Oval(p-Vector3.up*.085f,.13f,.18f,.13f,i%4==0?red:amber);prev=p;
        }
    }
    public void Enter(){
        Show();fogMode=RenderSettings.fogMode;shadow=sun.shadowStrength;
        view.clearFlags=CameraClearFlags.SolidColor;
        RenderSettings.fogMode=FogMode.ExponentialSquared;
        RenderSettings.fogColor=view.backgroundColor=Hex(0x9bbbd6);
        RenderSettings.ambientLight=Hex(0x859eba);
        sun.color=Hex(0xffe3c7);sun.intensity=.61f;sun.shadowStrength=.47f;
        sun.transform.rotation=Quaternion.Euler(41,-37,0);
        court.sharedMaterial=field;baseDeck.sharedMaterial=powder;
        football.sharedMaterial=orange;
        foreach(var l in lines)l.sharedMaterial=blue;
        ResetWeather();SetVisibility(false);wind.Play();
    }
    public void SetVisibility(bool playing){
        Playing=playing;
        RenderSettings.fogDensity=playing?.024f:.012f;
    }
    public void Leave(){
        wind.Stop();
        for(int i=0;i<lines.Count;i++)lines[i].sharedMaterial=original[i];
        foreach(var t in goalNumbers)t.GetComponent<Renderer>().enabled=true;
        football.sharedMaterial=normalBall;
        RenderSettings.fogMode=fogMode;sun.shadowStrength=shadow;
        Hide();
    }
}
