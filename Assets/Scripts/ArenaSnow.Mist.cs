using UnityEngine;

public sealed partial class ArenaSnow {
    // Depth-tested camera slices also work when the Windows player stripped fog variants.
    const int Layers=9;
    readonly Vector3[] mistVerts=new Vector3[Layers*4];
    readonly Color32[] mistTint=new Color32[Layers*4];
    Mesh mist;
    void BuildMist(){
        var mat=Own(new Material(Shader.Find("Sprites/Default")));
        mat.renderQueue=3010;
        var noise=Own(new Texture2D(128,128,TextureFormat.RGBA32,false));
        Color32[] data=new Color32[128*128];
        for(int i=0;i<data.Length;i++){
            float a=i%128/128f,b=i/128/128f;
            float patch=Mathf.PerlinNoise(a*6,b*3)+.34f*Mathf.PerlinNoise(a*13,b*10);
            data[i]=new Color(1,1,1,.68f+.29f*patch);
        }
        noise.SetPixels32(data);noise.Apply(false,true);mat.mainTexture=noise;
        int[] indices=new int[Layers*6];Vector2[] uv=new Vector2[mistVerts.Length];
        for(int i=0;i<Layers;i++){
            int a=i*4,b=i*6;
            uv[a]=Vector2.zero;uv[a+1]=Vector2.right;uv[a+2]=Vector2.one;uv[a+3]=Vector2.up;
            indices[b]=a;indices[b+1]=a+1;indices[b+2]=a+2;indices[b+3]=a;indices[b+4]=a+2;indices[b+5]=a+3;
        }
        mist=Own(new Mesh{name="Snow haze"});mist.MarkDynamic();
        mist.vertices=mistVerts;mist.triangles=indices;mist.uv=uv;
        mist.bounds=new Bounds(Vector3.zero,Vector3.one*320);Part("Mountain mist",mist,mat);
    }
    void DrawMist(Camera lens,float time){
        var t=lens.transform;
        float slope=Mathf.Tan(lens.fieldOfView*Mathf.Deg2Rad*.5f);
        for(int i=0;i<Layers;i++){
            float distance=(Playing?6.4f:16)+i*(Playing?2.45f:3.7f);
            float pulse=.96f+.085f*Mathf.Sin(time*.8f+.32f*i);
            Vector3 center=t.position+t.forward*distance;
            Vector3 x=t.right*(slope*lens.aspect*distance*1.24f),y=t.up*(slope*distance*1.03f);
            center+=x*(.16f*Mathf.Sin(.44f*time+2.3f*i));
            int a=i*4;
            mistVerts[a]=center-x-y;mistVerts[a+1]=center+x-y;mistVerts[a+2]=center+x+y;mistVerts[a+3]=center-x+y;
            float opacity=Playing?Mathf.Min(.318f,.06f+.04f*i):.085f+.015f*i;
            mistTint[a]=mistTint[a+1]=mistTint[a+2]=mistTint[a+3]=new Color32(183,207,229,(byte)(opacity*pulse*255));
        }
        mist.vertices=mistVerts;mist.colors32=mistTint;
    }
}
