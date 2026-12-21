using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

public sealed partial class ArenaRain {
    readonly List<Vector3> halos=new List<Vector3>();
    const int Drops=3550, Ripples=135, Spray=260;
    readonly Vector3[] start=new Vector3[Drops];
    readonly Vector3[] drops=new Vector3[Spray], speed=new Vector3[Spray];
    readonly float[] age=new float[Spray];
    int head;
    Mesh streaks;
    Vector3[] positions;
    Color32[] tints;
    readonly List<Transform> glows=new List<Transform>();
    public bool HasSound => patter && patter.clip;
    Material WetTurf(){
        var mat=Paint(0xffffff,0,.73f);
        if(SystemInfo.graphicsDeviceType==GraphicsDeviceType.Null)return mat;
        const int size=512;
        var surface=Own(new Texture2D(size,size,TextureFormat.RGBA32,true));
        var pixels=new Color32[size*size];
        for(int z=0;z<size;z++)for(int x=0;x<size;x++){
            float a=(x+.5f)/size*28-14,b=(z+.5f)/size*28-14;
            bool pool=WaterAt(new Vector3(a,0,b));
            float ripple=Mathf.PerlinNoise(x*.08f,z*.7f);
            float spot=Mathf.PerlinNoise(x*.023f,z*.035f);
            Color tone=pool?Color.Lerp(Hex(0x153952),Hex(0x507390),ripple*.86f):
                Color.Lerp(Hex(0x0a3846),Hex(0x155e54),spot*.65f+.12f*((z/40)%2));
            float dx=(Mathf.Abs(a)-8.3f)/1.35f;
            float reflected=Mathf.Exp(-dx*dx)*Mathf.Clamp01((Mathf.Abs(b)-1)/9)*Mathf.Pow(ripple,2);
            tone+=new Color(.29f,.46f,.56f)*reflected;
            if(pool && ripple>.76f)tone=Hex(0x8ab6cd);
            pixels[z*size+x]=tone*(.91f+R(0,.17f));
        }
        surface.SetPixels32(pixels);surface.Apply(true,true);
        mat.mainTexture=surface;
        return mat;
    }
    Material Transparent(){
        var mat=Own(new Material(Shader.Find("Sprites/Default")));
        mat.renderQueue=3030;
        return mat;
    }
    void BuildWeather(){
        if(SystemInfo.graphicsDeviceType!=GraphicsDeviceType.Null) {
            var glow=Transparent();
            var glowMap=Own(new Texture2D(128,128,TextureFormat.RGBA32,false));
            Color[] data=new Color[128*128];
            for(int i=0;i<data.Length;i++){
                float x=i%128/64f-1,y=i/128/64f-1;
                data[i]=new Color(.45f,.82f,1,Mathf.Pow(Mathf.Max(0,1-Mathf.Sqrt(x*x+y*y)),3)*.86f);
            }
            glowMap.SetPixels(data);glowMap.Apply(false,true);glow.mainTexture=glowMap;
            var quad=Primitive(PrimitiveType.Quad);
            foreach(var p in halos){
                var t=Part("Light mist",quad,glow).transform;t.position=p;t.localScale=new Vector3(12,7,1);glows.Add(t);
            }
            streaks=Own(new Mesh{name="Rain, spray and ripples"});streaks.MarkDynamic();
            int count=Drops+Ripples*9+Spray;
            positions=new Vector3[count*4];tints=new Color32[count*4];
            int[] triangles=new int[count*6];
            for(int i=0;i<count;i++){
                int a=i*4,b=i*6;
                triangles[b]=a;triangles[b+1]=a+1;triangles[b+2]=a+2;
                triangles[b+3]=a;triangles[b+4]=a+2;triangles[b+5]=a+3;
            }
            streaks.vertices=positions;streaks.triangles=triangles;
            streaks.bounds=new Bounds(Vector3.up*10,new Vector3(58,38,58));
            Part("Weather",streaks,Transparent());
            for(int i=0;i<Drops;i++)start[i]=new Vector3(R(-22,22),R(0,17),R(-22,22));
        }
        patter=gameObject.AddComponent<AudioSource>();
        patter.loop=true;patter.playOnAwake=false;patter.spatialBlend=0;patter.volume=.32f;
        patter.clip=Own(RainLoop());
    }
    AudioClip RainLoop(){
        // Circular noise bed and a scatter of individually damped, pitched drops.
        const int rate=24000, n=rate*7;
        float[] buffer=new float[n];
        float wind=0,low=0;
        for(int i=0;i<n;i++){
            float sample=R(-1,1);
            low+=.31f*(sample-low);wind+=.012f*(low-wind);
            buffer[i]=(.072f*sample+.115f*low+.38f*wind)*(1+.14f*Mathf.Sin(2*Mathf.PI*i/n));
        }
        for(int j=0;j<2180;j++){
            int onset=random.Next(n);float hz=R(640,5600),gain=R(.018f,.22f);
            for(int i=0;i<440;i++){
                float t=i/(float)rate;
                buffer[(onset+i)%n]+=gain*Mathf.Sin(t*6.283f*hz*(.88f+14*t))*Mathf.Exp(-t*360);
            }
        }
        for(int i=0;i<120;i++){buffer[i]*=i/120f;buffer[n-1-i]*=i/120f;}
        var clip=AudioClip.Create("Rain on the stands",n,1,rate,false);clip.SetData(buffer,0);return clip;
    }
    public void Splash(Vector3 origin,float strength){
        if(!streaks)return;
        int count=Mathf.RoundToInt(55*strength);
        for(int i=0;i<count;i++){
            head=(head+1)%Spray;drops[head]=origin;
            speed[head]=new Vector3(R(-3,3),R(1,4.2f),R(-3,3))*Mathf.Sqrt(strength);
            age[head]=.5f;
        }
    }
    void Strip(int index,Vector3 a,Vector3 b,Vector3 w,Color32 c,Color32 end){
        int k=index*4;
        positions[k]=a-w;positions[k+1]=a+w;positions[k+2]=b+w;positions[k+3]=b-w;
        tints[k]=tints[k+1]=c;tints[k+2]=tints[k+3]=end;
    }
    void LateUpdate(){
        if(streaks)Animate(view,Time.time,Time.deltaTime);
    }
    public void Animate(Camera camera,float t,float dt){
        if(!streaks)return;
        foreach(var g in glows)g.rotation=camera.transform.rotation;
        for(int i=0;i<fans.Count;i++){
            fans[i].localRotation=Quaternion.Euler(13*Mathf.Sin(i+t*3.5f),0,0);
        }
        var right=camera.transform.right;
        var eye=camera.transform.position;
        for(int i=0;i<Drops;i++){
            float travel=t*(13+i%7);
            Vector3 p=start[i];
            p.y=Mathf.Repeat(p.y-travel,17);
            p.x=Mathf.Repeat(p.x+22+travel*.15f,44)-22;
            float distance=(p-eye).magnitude;
            float opacity=Mathf.Clamp01((distance-1.4f)*.43f);
            float length=Mathf.Min(.24f+.055f*(i%6),17-p.y);
            var a=new Color32(170,221,255,(byte)((104+11*(i%5))*opacity));
            Strip(i,p,p+new Vector3(-.15f,1,0)*length,right*Mathf.Clamp(.00105f*distance,.006f,.027f),a,new Color32(177,219,255,6));
        }
        for(int i=0;i<Ripples;i++){
            float f=Mathf.Repeat(t*2.4f+i*.618f,1);
            int seed=(i*71+Mathf.FloorToInt(t*2.4f+i*.618f)*173)%Drops;
            var p=start[seed];p.y=.019f;p.x*=.6f;p.z*=.56f;
            var c=new Color32(148,219,250,(byte)(190*(1-f)));
            float radius=.03f+.167f*f;
            Vector3 a=Vector3.right;
            for(int k=0;k<9;k++){
                float theta=(k+1)*Mathf.PI*2/9;
                var b=new Vector3(Mathf.Cos(theta),0,Mathf.Sin(theta));
                Strip(Drops+i*9+k,p+a*radius,p+b*radius,(a+b)*.005f,c,c);
                a=b;
            }
        }
        for(int i=0;i<Spray;i++){
            if(age[i]>0){
                speed[i].y-=17*dt;drops[i]+=speed[i]*dt;age[i]-=dt;
                if(drops[i].y<.01f)age[i]=0;
            }
            var c=new Color32(172,232,255,age[i]>0?(byte)214:(byte)0);
            Strip(Drops+Ripples*9+i,drops[i],drops[i]+speed[i]*.019f,right*.024f,c,c);
        }
        streaks.vertices=positions;streaks.colors32=tints;
    }
}
