using UnityEngine;
using UnityEngine.Rendering;

public sealed partial class ArenaSnow {
    const int Flakes=4650, Vapour=220, Marks=380;
    struct Puff {public Vector3 p,v;public float birth,size,life;}
    struct Print {public Vector3 point,dir;public float birth,width,length;}
    readonly Vector3[] flake=new Vector3[Flakes];
    readonly Puff[] steam=new Puff[Vapour];
    readonly Print[] tracks=new Print[Marks];
    readonly Vector3[] last=new Vector3[5];
    readonly float[] cycle=new float[4],nextPuff=new float[4];
    readonly bool[] left=new bool[4];
    readonly int[] count=new int[4];
    public int BreathCount {get;private set;}
    public int PerPlayer(int i)=>count[i];
    public bool HasWind=>wind && wind.clip;
    int mark,breath;
    AudioSource wind;
    Vector3[] vertices;
    Color32[] colors;
    Mesh weather;
    Material SnowField(){
        var snow=Paint(0xffffff,0,.064f);
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return snow;
        var map=Own(new Texture2D(512,512,TextureFormat.RGBA32,true));
        var pixels=new Color32[512*512];
        for(int i=0;i<pixels.Length;i++){
            float x=i%512,y=i/512;
            float r=Mathf.Sqrt((x-256)*(x-256)+(y-256)*(y-256));
            float patch=Mathf.PerlinNoise(x*.024f,y*.03f);
            float piste=Mathf.PerlinNoise(x*.175f,y*.017f);
            float grain=.074f*R(-1,1)+.083f*Mathf.Sin(x*1.6f)*piste;
            float swept=.45f*Mathf.Clamp01((r-196)/65);
            float light=.25f+.4f*patch+.19f*piste+grain+swept;
            pixels[i]=Color.Lerp(Hex(0x769abe),Hex(0xf2f9ff),light);
        }
        map.SetPixels32(pixels);map.Apply(true,true);snow.mainTexture=map;
        return snow;
    }
    void Weather(){
        wind=gameObject.AddComponent<AudioSource>();wind.spatialBlend=0;wind.loop=true;wind.playOnAwake=false;wind.volume=.5f;
        int rate=24000,n=rate*12;
        float[] samples=new float[n];float low=0,mid=0,deep=0;
        for(int i=0;i<n;i++){
            float t=i*6.283185f/n;
            float white=R(-1,1);low+=.018f*(white-low);mid+=.15f*(white-mid);deep+=.004f*(low-deep);
            samples[i]=(.61f*low+.09f*mid-.52f*deep)*(.62f+.18f*Mathf.Sin(2*t)+.11f*Mathf.Cos(5*t)+.045f*Mathf.Sin(13*t))*Mathf.Min(1,Mathf.Min(i/400f,(n-1-i)/400f));
        }
        wind.clip=Own(AudioClip.Create("Wind through mountain pines",n,1,rate,false));wind.clip.SetData(samples,0);
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return;
        BuildMist();
        var mat=Own(new Material(Shader.Find("Sprites/Default")));mat.renderQueue=3040;
        var atlas=Own(new Texture2D(256,64,TextureFormat.RGBA32,false));
        atlas.wrapMode=TextureWrapMode.Clamp;
        Color32[] tex=new Color32[256*64];
        for(int i=0;i<tex.Length;i++){
            float x=(i%64-31.5f)/31,y=(i/256-31.5f)/31;
            float r=Mathf.Sqrt(x*x+y*y);
            float a;
            switch(i%256/64){
                case 0:a=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,.36f,r));break;
                case 1:
                    float noise=.66f*Mathf.PerlinNoise(x*3+9,y*3+11)+.34f*Mathf.PerlinNoise(31+x*8,31+y*8);
                    a=Mathf.Pow(Mathf.Max(0,1-r*r),2)*(.28f+1.16f*noise);break;
                case 2:a=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1,.63f,r))*(.84f+.16f*Mathf.Sin(y*23));break;
                default:a=Mathf.Pow(Mathf.Max(0,1-r),2.65f);break;
            }
            tex[i]=new Color(1,1,1,a);
        }
        atlas.SetPixels32(tex);atlas.Apply(false,true);mat.mainTexture=atlas;
        int total=Flakes+Vapour+Marks+lamps.Count;
        vertices=new Vector3[4*total];colors=new Color32[4*total];
        var uv=new Vector2[vertices.Length];var idx=new int[6*total];
        for(int i=0;i<total;i++){
            int j=i*4,k=i*6;
            float u=(i<Flakes?0:i<Flakes+Vapour?1:i<Flakes+Vapour+Marks?2:3)*.25f;
            uv[j]=new Vector2(u,0);uv[j+1]=new Vector2(u+.25f,0);uv[j+2]=new Vector2(u+.25f,1);uv[j+3]=new Vector2(u,1);
            idx[k]=j;idx[k+1]=j+1;idx[k+2]=j+2;idx[k+3]=j;idx[k+4]=j+2;idx[k+5]=j+3;
        }
        weather=Own(new Mesh{name="Snowflakes, breath and powder tracks"});weather.MarkDynamic();
        weather.vertices=vertices;weather.uv=uv;weather.triangles=idx;
        weather.bounds=new Bounds(Vector3.up*8,new Vector3(70,35,70));Part("Blowing snow",weather,mat);
        for(int i=0;i<Flakes;i++)flake[i]=new Vector3(R(-21,21),R(0,14),R(-21,21));
    }
    void ResetWeather(){
        mark=breath=BreathCount=0;
        System.Array.Clear(steam,0,Vapour);System.Array.Clear(tracks,0,Marks);
        System.Array.Clear(last,0,5);
        for(int i=0;i<4;i++){cycle[i]=i*.217f;nextPuff[i]=0;count[i]=0;}
    }
    void PrintTrack(int i,Vector3 p,float stride){
        Vector3 delta=p-last[i];delta.y=0;
        if(delta.sqrMagnitude<stride*stride)return;
        last[i]=p;
        if(delta.sqrMagnitude>3||p.y>(i==4?.3f:.12f))return;
        bool boot=i<4;
        var dir=delta.normalized;
        if(boot){
            left[i]=!left[i];p+=Vector3.Cross(Vector3.up,dir)*(left[i]?.139f:-.139f);
        }
        p.y=.012f;
        tracks[mark++%Marks]=new Print{point=p,dir=dir,birth=Time.time,width=boot?.128f:.084f,length=boot?.216f:.166f};
    }
    public void Roll(Vector3 p)=>PrintTrack(4,p,.125f);
    public void Breathe(int slot,Transform mouth,Vector3 facing,Vector3 velocity,Vector3 feet,float dt){
        PrintTrack(slot,feet,.71f);
        float exertion=Mathf.Clamp01(velocity.magnitude/4.64f);
        cycle[slot]=Mathf.Repeat(cycle[slot]+dt*Mathf.Lerp(.54f,1.14f,exertion),1);
        if(cycle[slot]>.37f||Time.time<nextPuff[slot])return;
        nextPuff[slot]=Time.time+.042f;
        // Release in world space at the animated lips so old clouds drift behind the runner.
        var mouthPoint=mouth.position+facing*.025f;
        Vector3 v=Vector3.ClampMagnitude(velocity,5)*.91f+facing*R(1.26f,1.83f)+new Vector3(R(-.16f,.16f),R(.06f,.23f),R(-.13f,.13f));
        steam[breath++%Vapour]=new Puff{p=mouthPoint,v=v,birth=Time.time,size=R(.26f,.37f),life=R(.67f,.97f)};
        BreathCount++;count[slot]++;
    }
    void Quad(int n,Vector3 p,Vector3 x,Vector3 y,Color32 color){
        int j=4*n;vertices[j]=p-x-y;vertices[j+1]=p+x-y;vertices[j+2]=p+x+y;vertices[j+3]=p-x+y;
        colors[j]=colors[j+1]=colors[j+2]=colors[j+3]=color;
    }
    public void UpdateView(){
        for(int i=0;i<scarves.Count;i++){
            var s=scarves[i];var a=s.localEulerAngles;
            s.localRotation=Quaternion.Euler(0,a.y,11*Mathf.Sin(Time.time*4+i*1.7f));
        }
        if(weather)RenderWeather(view,Time.time);
    }
    public void RenderWeather(Camera lens,float time){
        DrawMist(lens,time);
        var eye=lens.transform.position;var x=lens.transform.right;var y=lens.transform.up;
        foreach(var goal in goalNumbers)goal.GetComponent<Renderer>().enabled=!Playing||(goal.transform.position-eye).sqrMagnitude<22*22;
        float gust=1.9f*time+1.2f*Mathf.Sin(.68f*time);
        for(int i=0;i<Flakes;i++){
            var p=flake[i];
            p.x=Mathf.Repeat(p.x+21+gust+.36f*Mathf.Sin(time*2+p.z),42)-21;
            p.y=Mathf.Repeat(p.y-time*(1.32f+i%7*.237f),14);
            p.z+=.46f*Mathf.Sin(p.x+.73f*time);
            float dist=(p-eye).sqrMagnitude;
            float size=.016f+.0048f*(i%8);
            float alpha=Mathf.Clamp01((dist-1.44f)*.32f)*Mathf.Clamp01((884-dist)/590)*Mathf.Min(1,p.y*4);
            Quad(i,p,x*size,(y-x*.27f)*size*1.22f,new Color32(255,255,255,(byte)(alpha*(166+i%87))));
        }
        for(int i=0;i<Vapour;i++){
            var v=steam[i];float a=time-v.birth;
            int id=Flakes+i;
            if(a>=v.life){colors[id*4]=colors[id*4+1]=colors[id*4+2]=colors[id*4+3]=default;continue;}
            float u=a/v.life;
            Vector3 pos=v.p+v.v*((1-Mathf.Exp(-2.65f*a))/2.65f)+new Vector3(.33f*a*a,.39f*a*a,.05f*a*a);
            float r=.049f+v.size*u;
            float fade=(1-u*u)*Mathf.Clamp01(1.12f-u*v.v.magnitude*.179f)*Mathf.Clamp01((420-(pos-eye).sqrMagnitude)/270);
            Quad(id,pos,x*(r*1.14f),y*r,new Color32(247,254,255,(byte)(fade*162)));
        }
        for(int i=0;i<Marks;i++){
            var m=tracks[i];float t=(time-m.birth)/9;
            float fade=Mathf.Clamp01((1-t)*2)*Mathf.Clamp01((380-(m.point-eye).sqrMagnitude)/275);
            Quad(Flakes+Vapour+i,m.point,Vector3.Cross(Vector3.up,m.dir)*m.width,m.dir*m.length,new Color32(57,92,141,(byte)(fade*98)));
        }
        for(int i=0;i<lamps.Count;i++){
            var p=lamps[i];float fade=Mathf.Clamp01(1-(p-eye).sqrMagnitude/(Playing?1040:2200));
            Quad(Flakes+Vapour+Marks+i,p,x*2.21f,y*2.21f,new Color32(255,167,56,(byte)(fade*157)));
        }
        weather.vertices=vertices;weather.colors32=colors;
    }
}
