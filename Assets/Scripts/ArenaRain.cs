using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Rıhtım is scenery only. All football collisions use ArenaGame's shared pitch.
public sealed partial class ArenaRain : MonoBehaviour {
    static readonly Vector2[] pools={new Vector2(5,3),new Vector2(-3,5),new Vector2(-5,-3),new Vector2(3,-5),
        new Vector2(10,-2),new Vector2(2,10),new Vector2(-10,2),new Vector2(-2,-10)};
    public static bool WaterAt(Vector3 p) {
        for(int n=0;n<pools.Length;n++) {
            float x=p.x-pools[n].x,z=p.z-pools[n].y;
            if(Mathf.Abs(x)>2.35f || Mathf.Abs(z)>2.35f)continue;
            float u=(n%2==0?x:z),v=(n%2==0?z:-x);
            float a=u+.24f*v,b=v-.24f*u;
            float r=a*a*.257f+b*b*.68f;
            if(r<.73f || r<1.26f && r<1+.14f*Mathf.Sin(a*5+b*2)+.11f*Mathf.Cos(b*8-a))return true;
        }
        return false;
    }

    Renderer court,baseDeck;
    Camera view;
    Light sun;
    readonly List<GameObject> oldObjects=new List<GameObject>();
    readonly List<UnityEngine.Object> resources=new List<UnityEngine.Object>();
    readonly Dictionary<Material,List<CombineInstance>> batch=new Dictionary<Material,List<CombineInstance>>();
    readonly System.Random random=new System.Random(203);
    Color ambient,fog,sunColor,background;
    Quaternion sunRotation;
    float density,brightness;
    CameraClearFlags flags;
    Mesh box,sphere;
    Material steel,wall,iron,teal,orange,gold,ivory,ice,glass,turf,water,deck,navy,blue;
    AudioSource patter;
    float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
    T Own<T>(T resource) where T:UnityEngine.Object {resources.Add(resource);return resource;}
    static Color Hex(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    Material Paint(int rgb,float light=0,float shine=.12f) {
        var m=Own(new Material(Shader.Find("Standard")));
        m.color=Hex(rgb);m.SetFloat("_Glossiness",shine);
        if(light>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Hex(rgb)*light);}
        return m;
    }
    Mesh Primitive(PrimitiveType kind){
        var obj=GameObject.CreatePrimitive(kind);obj.SetActive(false);
        var mesh=obj.GetComponent<MeshFilter>().sharedMesh;Destroy(obj);return mesh;
    }
    void Add(Mesh mesh,Vector3 p,Vector3 size,Quaternion rot,Material mat){
        if(!batch.TryGetValue(mat,out var group))batch[mat]=group=new List<CombineInstance>();
        group.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(p,rot,size)});
    }
    void Box(Vector3 p,float x,float y,float z,Material mat,float yaw=0,float tilt=0)=>
        Add(box,p,new Vector3(x,y,z),Quaternion.Euler(tilt,yaw,0),mat);
    void Beam(Vector3 a,Vector3 b,float width,Material mat) {
        var d=b-a;
        Add(box,(a+b)/2,new Vector3(width,width,d.magnitude),Quaternion.LookRotation(d,Mathf.Abs(d.normalized.y)>.99f?Vector3.right:Vector3.up),mat);
    }
    MeshRenderer Part(string label,Mesh mesh,Material mat) {
        var obj=new GameObject(label);obj.transform.SetParent(transform,false);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
        return renderer;
    }
    void Sign(string text,Vector3 position,float size,float yaw,Color tint){
        var obj=new GameObject("Harbour sign");obj.transform.SetParent(transform,false);
        obj.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
        var type=obj.AddComponent<TextMesh>();type.text=text;type.fontSize=90;type.fontStyle=FontStyle.Bold;
        type.anchor=TextAnchor.MiddleCenter;type.characterSize=size;type.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        type.color=tint;obj.GetComponent<Renderer>().sharedMaterial=type.font.material;
    }
    public void Build(Renderer field,Renderer foundation,Camera camera){
        court=field;baseDeck=foundation;view=camera;
        sun=GameObject.Find("Warm evening light").GetComponent<Light>();
        foreach(var obj in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if(obj.name=="Floodlight mast"||obj.name=="Floodlight"||obj.name=="KAOS  /  ARENA")oldObjects.Add(obj.gameObject);
        box=Primitive(PrimitiveType.Cube);sphere=Primitive(PrimitiveType.Sphere);
        steel=Paint(0x334867);wall=Paint(0x192c43);iron=Paint(0x10192b);navy=Paint(0x08152a);
        teal=Paint(0x16c9d0,.68f);orange=Paint(0xff5232,.69f);gold=Paint(0xffab37,.76f);
        ivory=Paint(0xe8faff,.65f);ice=Paint(0x82ddff,.52f);glass=Paint(0x41608a,.46f);
        blue=Paint(0x174398,.12f);deck=Paint(0x132237,.05f,.52f);
        water=Paint(0x031128,.04f,.22f);turf=WetTurf();
        Box(new Vector3(0,-1.27f,0),220,.1f,220,water);
        Harbour();
        Terrace(-1);Terrace(1);
        LightsAndBoards();
        foreach(var pair in batch){
            var mesh=Own(new Mesh{name="Harbour batch",indexFormat=IndexFormat.UInt32});
            mesh.CombineMeshes(pair.Value.ToArray(),true,true);
            Part("Rıhtım",mesh,pair.Key);
        }
        batch.Clear();
        BuildWeather();
    }
    public void Enter(){
        gameObject.SetActive(true);
        foreach(var obj in oldObjects)obj.SetActive(false);
        ambient=RenderSettings.ambientLight;fog=RenderSettings.fogColor;density=RenderSettings.fogDensity;
        sunRotation=sun.transform.rotation;sunColor=sun.color;brightness=sun.intensity;
        background=view.backgroundColor;flags=view.clearFlags;
        view.backgroundColor=Hex(0x172848);view.clearFlags=CameraClearFlags.SolidColor;
        RenderSettings.ambientLight=Hex(0x7086a3);RenderSettings.fogColor=Hex(0x172848);RenderSettings.fogDensity=.014f;
        sun.color=Hex(0xc1e0ff);sun.intensity=.83f;sun.transform.rotation=Quaternion.Euler(62,31,0);
        baseDeck.sharedMaterial=deck;baseDeck.transform.localScale=new Vector3(46,.7f,33);
        court.sharedMaterial=turf;
        if(patter&&patter.clip)patter.Play();
    }
    public void Leave(){
        if(patter)patter.Stop();
        foreach(var obj in oldObjects)obj.SetActive(true);
        RenderSettings.ambientLight=ambient;RenderSettings.fogColor=fog;RenderSettings.fogDensity=density;
        sun.intensity=brightness;sun.color=sunColor;sun.transform.rotation=sunRotation;
        view.clearFlags=flags;view.backgroundColor=background;
        gameObject.SetActive(false);
    }
    void OnDestroy(){foreach(var res in resources)if(res)Destroy(res);}
    void Harbour(){
        // Red suspension bridge across the channel, behind the northern goal pair.
        Box(new Vector3(0,4.5f,42),164,.62f,3,steel);
        Box(new Vector3(0,4.86f,40.45f),164,.09f,.1f,gold);
        for(int j=-1;j<=1;j+=2){
            for(int n=0;n<2;n++){
                Vector3 foot=new Vector3(22*j,-1,41+n*2.3f);
                Box(foot+Vector3.up*9.6f,1,19.4f,1,wall);
                Box(foot+new Vector3(0,11,-.53f),.32f,14,.12f,orange);
                Box(foot+Vector3.up*19.6f,.42f,.6f,.46f,orange);
            }
            for(int k=0;k<4;k++)Box(new Vector3(22*j,7+3*k,42),.78f,.55f,2.8f,orange);
        }
        Vector3 Cable(int x)=>new Vector3(x,Mathf.Abs(x)<=22 ? 7+10.8f*x*x/484 : 5+12.8f*Mathf.Pow((48-Mathf.Abs(x))/26f,2),40.7f);
        for(int x=-48;x<=48;x++){
            if(x<48)Beam(Cable(x),Cable(x+1),.117f,orange);
            if(x%2==0)Beam(Cable(x),new Vector3(x,4.7f,40.7f),.043f,ice);
            Box(new Vector3(x,5.16f,40.65f),.32f,.11f,.13f,x%6==0?orange:ivory);
        }
        for(int i=0;i<104;i++){
            float angle=i*2*Mathf.PI/104;
            float h=R(5,21)*(i%5==0?1.42f:1)*(Mathf.Cos(angle)>.72f?.66f:1),r=R(61,86);
            Vector3 center=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*r;
            float yaw=Mathf.Rad2Deg*angle;
            Box(center+Vector3.up*(h/2-1),6,h,6,i%3==0?wall:navy,yaw);
            if(i%3==0){Box(center+Vector3.up*h,2,2,2,wall);Box(center+Vector3.up*(h+1.3f),.35f,.35f,.35f,orange);}
            for(int row=1;row<h-2;row+=2)for(int k=-1;k<=1;k++){
                if(random.Next(3)==0)continue;
                var offset=Quaternion.Euler(0,yaw,0)*new Vector3(k*1.66f,row,-3.04f);
                Box(center+offset,1.13f,.63f,.09f,random.Next(5)==0?gold:glass,yaw);
            }
        }
        // Dockside cranes and suspended hooks to the south.
        for(int i=-1;i<=1;i+=2) {
            Vector3 At(float x,float y)=>new Vector3(i*(14+x),y,-32);
            for(int k=-1;k<=1;k+=2){
                Beam(At(3*k,-1),At(k,11),.67f,steel);
                Beam(At(3*k,-1),At(k,11),.34f,gold);
                Beam(At(k,11),At(0,15),.22f,gold);
                Beam(At(0,15),At(9*k,11),.11f,steel);
            }
            for(int n=0;n<5;n++)Beam(At((n%2*2-1)*2,2*n),At((1-n%2*2)*2,2*n+2),.22f,gold);
            Box(At(-2,11),24,.64f,1.1f,gold);
            Box(At(6,10),4,2,2,steel);Box(At(-3,10),2,1.6f,2,orange);
            Beam(At(-9,11),At(-9,6),.09f,iron);Box(At(-9,6),.56f,.73f,.6f,gold);
            Box(At(0,15.3f),.45f,.42f,.45f,orange);
        }
        for(int i=0;i<2240;i++){
            float x=R(-46,46),z=R(17,40)*(i%2==0?1:-1);
            bool warm=Mathf.Abs(Mathf.Abs(x)-15)<3;
            Box(new Vector3(x,-1.19f,z),R(.1f,1.32f),.025f,.085f,warm?orange:glass);
        }
        for(int end=-1;end<=1;end+=2){
            for(int i=-8;i<=8;i++)Box(new Vector3(i*2,1,end*16.22f),.09f,2.2f,.09f,iron);
            for(int i=0;i<3;i++)Box(new Vector3(0,.35f+i*.85f,end*16.22f),32,.055f,.055f,i==2?teal:steel);
        }
    }
    void LightsAndBoards(){
        for(int side=0;side<4;side++){
            var q=Quaternion.Euler(0,side*90,0);
            var accent=side%2==0?teal:orange;
            Vector3 P(float x,float y,float z)=>q*new Vector3(x,y,z);
            Box(P(0,.55f,13.84f),19.8f,1.04f,.04f,navy,side*90);
            Box(P(0,1,13.80f),19.8f,.055f,.04f,accent,side*90);
            for(int n=-1;n<=1;n+=2){
                for(int i=0;i<7;i++){
                    float x=n*(4.2f+i*.72f);
                    Beam(P(x,.24f,13.78f),P(x+n*.34f,.54f,13.78f),.105f,accent);
                    Beam(P(x+n*.34f,.54f,13.78f),P(x,.84f,13.78f),.105f,accent);
                }
                if(side%2!=0)continue;
                Vector3 lamp=P(n*9.4f,8.35f,15.9f);
                Beam(lamp, P(n*9.4f,0,15.9f),.22f,steel);
                Box(lamp,3.85f,1.57f,.32f,wall,side*90,0);
                for(int u=-3;u<=3;u++)for(int j=-1;j<=1;j++)
                    Box(lamp+P(u*.52f,j*.48f,-.19f),.435f,.39f,.1f,ivory,side*90);
                var light=new GameObject("Rain floodlight").AddComponent<Light>();
                light.transform.SetParent(transform,false);light.transform.position=P(n*7,7,9);
                light.type=LightType.Point;light.range=19;light.color=Hex(0xa2dfff);light.intensity=1.4f;
                halos.Add(lamp+P(0,0,-.34f));
            }
            // In-world club stripes are depth tested, even with a player in front.
            for(int i=-2;i<=2;i++){
                var colour=i==0?ivory:accent;
                Beam(P(i*.57f-.13f,.25f,13.76f),P(i*.57f+.13f,.84f,13.76f),.22f,colour);
            }
            for(int i=-1;i<=1;i+=2) Box(P(i*2.77f,.55f,13.77f),1.95f,.065f,.06f,accent,side*90);
        }
    }
}
