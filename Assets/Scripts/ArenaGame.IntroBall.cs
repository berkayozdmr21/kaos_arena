using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public partial class ArenaGame {
    // Truncating a regular icosahedron yields the 12 pentagons and 20 hexagons
    // of a football. Round each panel independently, leaving a narrow seam.
    sealed class OpeningBall {
        const int Layer = 29;
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<int>[] faces = {new List<int>(), new List<int>(), new List<int>(), new List<int>()};
        readonly Material[] panels = new Material[4];
        GameObject root;
        Mesh mesh;
        Camera camera;
        Transform spinner;
        public RenderTexture Picture { get; private set; }

        void Triangle(Vector3 a, Vector3 b, Vector3 c, int material, int depth) {
            if (depth > 0) {
                var ab = (a+b)*.5f;
                var bc = (b+c)*.5f;
                var ca = (c+a)*.5f;
                Triangle(a,ab,ca,material,depth-1);
                Triangle(b,bc,ab,material,depth-1);
                Triangle(c,ca,bc,material,depth-1);
                Triangle(ab,bc,ca,material,depth-1);
                return;
            }
            int n = points.Count;
            points.Add(a.normalized); points.Add(b.normalized); points.Add(c.normalized);
            faces[material].Add(n);
            faces[material].Add(n+1);
            faces[material].Add(n+2);
        }
        void Panel(Vector3[] corners, int material) {
            Vector3 centre = Vector3.zero;
            foreach (var p in corners) centre+=p;
            centre /= corners.Length;
            if (Vector3.Dot(Vector3.Cross(corners[0]-centre,corners[1]-centre),centre)<0)
                System.Array.Reverse(corners);
            for (int i=0; i<corners.Length; ++i) {
                var a = corners[i];
                var b = corners[(i+1)%corners.Length];
                var insetA = Vector3.Lerp(centre, a, .976f);
                var insetB = Vector3.Lerp(centre, b, .976f);
                Triangle(insetA,a,b,0,1);
                Triangle(b,insetB,insetA,0,1);
                if (material == 1) {
                    var u = Vector3.Lerp(centre,a,.902f);
                    var v = Vector3.Lerp(centre,b,.902f);
                    Triangle(u,insetA,insetB,3,2);
                    Triangle(insetB,v,u,3,2);
                    insetA=u; insetB=v;
                }
                Triangle(centre,insetA,insetB,material,3);
            }
        }
        static Vector3 Cut(Vector3 a, Vector3 b) => (2*a+b)/3;
        void Generate() {
            var v = new List<Vector3>();
            float phi = (1+Mathf.Sqrt(5))*.5f;
            for(int i=-1;i<=1;i+=2) for(int j=-1;j<=1;j+=2) {
                v.Add(new Vector3(0,i,j*phi)); v.Add(new Vector3(i,j*phi,0)); v.Add(new Vector3(j*phi,0,i));
            }
            for(int i=0; i<12; i++) {
                Vector3 a=v[i];
                Vector3 x=Vector3.Cross(a, Vector3.up).normalized, y=Vector3.Cross(a.normalized,x);
                var ring=new List<Vector3>();
                for(int j=0; j<12; ++j) {
                    Vector3 b=v[j];
                    if (j==i || (b-a).sqrMagnitude>4.01f) continue;
                    ring.Add(Cut(a,b));
                    if (i>j) continue;
                    for(int k=j+1; k<12; ++k) {
                        Vector3 c=v[k];
                        if ((c-a).sqrMagnitude>4.01f || (c-b).sqrMagnitude>4.01f) continue;
                        Panel(new[]{Cut(a,b),Cut(b,a),Cut(b,c),Cut(c,b),Cut(c,a),Cut(a,c)},2);
                    }
                }
                float Angle(Vector3 p) => Mathf.Atan2(Vector3.Dot(p,y),Vector3.Dot(p,x));
                ring.Sort((p,q)=>Angle(p).CompareTo(Angle(q)));
                Panel(ring.ToArray(),1);
            }
            mesh=new Mesh { name="Stitched opening football" };
            mesh.SetVertices(points); mesh.SetNormals(points);
            mesh.subMeshCount=4;
            for(int i=0;i<4;++i) mesh.SetTriangles(faces[i],i);
            mesh.RecalculateBounds();
            points.Clear();
            foreach (var indices in faces) indices.Clear();
        }
        public void Build() {
            Generate();
            var style = new[]{new Color(.21f,.31f,.38f),new Color(.032f,.059f,.117f),new Color(.92f,.97f,1),new Color(.02f,.88f,.72f)};
            for (int i=0;i<4;i++) {
                panels[i] = new Material(Shader.Find("Standard")) { color=style[i] };
                panels[i].SetFloat("_Glossiness",i==1?.48f:.28f);
            }
            root=new GameObject("Intro studio");
            root.transform.position=new Vector3(300,20,0);
            spinner=new GameObject("Opening ball").transform;
            spinner.SetParent(root.transform,false);
            spinner.gameObject.layer=Layer;
            spinner.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=spinner.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterials=panels;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            camera=root.AddComponent<Camera>();
            camera.enabled=false;
            camera.orthographic=true;
            camera.orthographicSize=1.04f;
            camera.cullingMask=1<<Layer;
            camera.clearFlags=CameraClearFlags.SolidColor;
            camera.backgroundColor=Color.clear;
            camera.allowHDR=false;
            camera.farClipPlane=7;
            spinner.localPosition=new Vector3(0,0,3);
            Picture=new RenderTexture(768,768,24,RenderTextureFormat.ARGB32);
            Picture.antiAliasing=2;
            Picture.Create();
            camera.targetTexture=Picture;
            var rim=new GameObject("Stadium rim").AddComponent<Light>();
            rim.transform.SetParent(root.transform,false);
            rim.transform.localPosition=new Vector3(1.1f,.85f,3.55f);
            rim.type=LightType.Point;
            rim.cullingMask=1<<Layer;
            rim.range=3;
            rim.intensity=4;
            rim.color=new Color(.15f,.95f,1);
        }
        public void Render(float time) {
            float spin=Mathf.Max(0,time-1.36f);
            spinner.localRotation=Quaternion.Euler(-156*time-420*spin, -34+91*time+204*spin, 12-236*time-380*spin);
            camera.Render();
        }
        public void Dispose() {
            if (root) { root.SetActive(false); Destroy(root); }
            if (Picture) { Picture.Release(); Destroy(Picture); }
            if (mesh) Destroy(mesh);
            foreach (var material in panels) if (material) Destroy(material);
        }
    }
}
