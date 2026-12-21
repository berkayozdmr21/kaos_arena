using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;

// Static decor is batched by material. Scenery never provides game collisions.
public abstract class ArenaScenery : MonoBehaviour {
    protected Renderer court,baseDeck;
    protected Camera view;
    protected Light sun;
    protected readonly List<GameObject> oldObjects=new List<GameObject>();
    protected readonly List<UnityEngine.Object> resources=new List<UnityEngine.Object>();
    protected readonly Dictionary<Material,List<CombineInstance>> batch=new Dictionary<Material,List<CombineInstance>>();
    protected readonly System.Random random=new System.Random(203);
    protected Color ambient,fog,sunColor,background;
    protected Quaternion sunRotation;
    protected float density,brightness;
    protected CameraClearFlags flags;
    protected Mesh box,sphere;
    protected float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)random.NextDouble());
    protected T Own<T>(T resource) where T:UnityEngine.Object {resources.Add(resource);return resource;}
    protected static Color Hex(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
    protected Material Paint(int rgb,float light=0,float shine=.12f) {
        var m=Own(new Material(Shader.Find("Standard")));
        m.color=Hex(rgb);m.SetFloat("_Glossiness",shine);
        if(light>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",Hex(rgb)*light);}
        return m;
    }
    protected Mesh Primitive(PrimitiveType kind){
        var obj=GameObject.CreatePrimitive(kind);obj.SetActive(false);
        var mesh=obj.GetComponent<MeshFilter>().sharedMesh;Destroy(obj);return mesh;
    }
    protected void Add(Mesh mesh,Vector3 p,Vector3 size,Quaternion rot,Material mat){
        if(!batch.TryGetValue(mat,out var group))batch[mat]=group=new List<CombineInstance>();
        group.Add(new CombineInstance{mesh=mesh,transform=Matrix4x4.TRS(p,rot,size)});
    }
    protected void Box(Vector3 p,float x,float y,float z,Material mat,float yaw=0,float tilt=0)=>
        Add(box,p,new Vector3(x,y,z),Quaternion.Euler(tilt,yaw,0),mat);
    protected void Beam(Vector3 a,Vector3 b,float width,Material mat) {
        var d=b-a;
        Add(box,(a+b)/2,new Vector3(width,width,d.magnitude),Quaternion.LookRotation(d,Mathf.Abs(d.normalized.y)>.99f?Vector3.right:Vector3.up),mat);
    }
    protected MeshRenderer Part(string label,Mesh mesh,Material mat) {
        var obj=new GameObject(label);obj.transform.SetParent(transform,false);
        obj.AddComponent<MeshFilter>().sharedMesh=mesh;
        var renderer=obj.AddComponent<MeshRenderer>();
        renderer.sharedMaterial=mat;renderer.shadowCastingMode=ShadowCastingMode.Off;
        return renderer;
    }
    protected Mesh Round(int sides,bool canopy) {
        var v=new List<Vector3>();var idx=new List<int>();
        int rings=canopy?2:5;
        for(int j=0;j<=rings;j++){
            float a=Mathf.PI*j/rings;
            float r=canopy?(j==0?0:j==1?.34f:.52f):.5f*Mathf.Sin(a);
            float y=canopy?(j==0?.4f:j==1?.29f:.06f):.5f*Mathf.Cos(a);
            for(int k=0;k<sides;k++){
                float t=2*Mathf.PI*k/sides;
                v.Add(new Vector3(Mathf.Cos(t)*r,y,Mathf.Sin(t)*r));
                if(j==0)continue;
                int m=(j-1)*sides+k,n=(j-1)*sides+(k+1)%sides;
                idx.AddRange(new[]{m,n,m+sides,n,n+sides,m+sides});
                if(canopy)idx.AddRange(new[]{m+sides,n,m,m+sides,n+sides,n});
            }
        }
        var mesh=Own(new Mesh());mesh.SetVertices(v);mesh.SetTriangles(idx,0);mesh.RecalculateNormals();return mesh;
    }
    protected void Init(Renderer field,Renderer foundation,Camera camera) {
        court=field;baseDeck=foundation;view=camera;
        sun=GameObject.Find("Warm evening light").GetComponent<Light>();
        foreach(var obj in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if(obj.name=="Floodlight mast"||obj.name=="Floodlight"||obj.name=="KAOS  /  ARENA")oldObjects.Add(obj.gameObject);
        box=Primitive(PrimitiveType.Cube);sphere=Primitive(PrimitiveType.Sphere);
    }
    protected void Combine(string label) {
        foreach(var pair in batch){
            var mesh=Own(new Mesh{name=label+" batch",indexFormat=IndexFormat.UInt32});
            mesh.CombineMeshes(pair.Value.ToArray(),true,true);
            Part(label,mesh,pair.Key);
        }
        batch.Clear();
    }
    protected void Show() {
        gameObject.SetActive(true);
        foreach(var obj in oldObjects)obj.SetActive(false);
        ambient=RenderSettings.ambientLight;fog=RenderSettings.fogColor;density=RenderSettings.fogDensity;
        sunRotation=sun.transform.rotation;sunColor=sun.color;brightness=sun.intensity;
        background=view.backgroundColor;flags=view.clearFlags;
    }
    protected void Hide() {
        foreach(var obj in oldObjects)obj.SetActive(true);
        RenderSettings.ambientLight=ambient;RenderSettings.fogColor=fog;RenderSettings.fogDensity=density;
        sun.intensity=brightness;sun.color=sunColor;sun.transform.rotation=sunRotation;
        view.clearFlags=flags;view.backgroundColor=background;
        gameObject.SetActive(false);
    }
    protected virtual void OnDestroy(){foreach(var res in resources)if(res)Destroy(res);}
}
