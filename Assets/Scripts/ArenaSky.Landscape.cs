using UnityEngine;
using System.Collections.Generic;

public sealed partial class ArenaSky {
    void Landscape(){
        // Vertex colours keep the horizon independent of light and the stock Unity skybox.
        var skyMaterial=Own(new Material(Shader.Find("Sprites/Default")));skyMaterial.renderQueue=1001;
        var autumn=new[]{Hex(0xffc392),Hex(0xfff0c5),Hex(0x95d2ec),Hex(0x408dc9),Hex(0x2869b7)};
        float[] bands={-.58f,-.06f,.125f,.47f,1.571f};
        var v=new List<Vector3>();var c=new List<Color>();var tri=new List<int>();
        var dir=new Vector3(.14f,.234f,.94f).normalized;
        for(int j=0;j<=56;j++){
            float latitude=Mathf.Lerp(-1.571f,1.571f,j/56f);
            int k=0;while(k<3&&latitude>bands[k+1])k++;
            var tint=Color.Lerp(autumn[k],autumn[k+1],Mathf.InverseLerp(bands[k],bands[k+1],latitude));
            for(int i=0;i<96;i++){
                float a=i*2*Mathf.PI/96;
                var u=new Vector3(Mathf.Cos(a)*Mathf.Cos(latitude),Mathf.Sin(latitude),Mathf.Sin(a)*Mathf.Cos(latitude));
                v.Add(u*113);
                float intensity=Mathf.Pow(Mathf.Max(0,Vector3.Dot(u,dir)),12);
                c.Add(Color.Lerp(tint,Hex(0xffd196),intensity*.85f));
                if(j==0)continue;
                int l=(j-1)*96+i,r=(j-1)*96+(i+1)%96;
                tri.AddRange(new[]{l,r,r+96,l,r+96,l+96});
            }
        }
        var dome=Own(new Mesh());dome.SetVertices(v);dome.SetColors(c);dome.SetTriangles(tri,0);
        Part("Dawn",dome,skyMaterial);
        var daylight=Own(new Material(Shader.Find("Sprites/Default")));daylight.color=Hex(0xffffd3);daylight.renderQueue=1002;
        Oval(dir*98,10,10,10,daylight);
        var haze=Paint(0x99839e,.38f);var valley=Paint(0xd17b5b,.11f);
        var sandstone=Paint(0xe2976a,.15f);var russet=Paint(0x9d5f57,.19f);
        var grass=Paint(0x7a9e74,.18f);var stream=Paint(0x63b3bc,.16f);
        var white=Paint(0xffeddf,.26f);
        var blush=Paint(0xf9dacf,.27f);
        Box(new Vector3(0,-41,0),190,1,190,grass);
        for(int j=-13;j<=13;j++){
            Vector3 Bend(float a)=>new Vector3(9*Mathf.Sin(a*.38f),-40.45f,a*7);
            var start=Bend(j);var end=Bend(j+1);
            Add(box,(start+end)/2,new Vector3(6,.12f,8.8f),Quaternion.LookRotation(end-start),stream);
        }
        for(int i=0;i<110;i++){
            float a=i*2.4f,d=R(41,82);
            float h=R(20,32)+4*Mathf.Sin(a*3.5f);
            var b=new Vector3(Mathf.Cos(a)*d,-41,Mathf.Sin(a)*d);
            float w=R(9,23);
            Oval(b,w*1.34f,h*2,w*1.43f,haze);
        }
        for(int i=0;i<85;i++){
            float a=i*2.4f,d=R(19,56);
            float h=R(11,31);float w=R(4.5f,11);
            var b=new Vector3(Mathf.Cos(a)*d,-41,Mathf.Sin(a)*d);
            Oval(b,w*2.1f,h*1.4f,w*2.15f,russet);
            Oval(b+Vector3.up*h*.38f,w*1.31f,h,w*1.29f,valley);
            Oval(b+Vector3.up*h*.78f,w*.71f,h*.46f,w*.76f,sandstone);
            Oval(b+Vector3.up*h*.964f,w*.77f,R(3.1f,6.2f),w*.76f,russet);
        }
        var group=new GameObject("Drifting valley").transform;group.SetParent(transform,false);panorama=group;
        FlushTo(group);
        for(int j=0;j<38;j++){
            float a=(j+.7f)*2.4f,d=j<25?R(32,67):R(52,76);
            var cloud=new GameObject("Cloud bank").transform;cloud.SetParent(transform,false);
            cloudBanks.Add(cloud);
            cloudOrigin.Add(new Vector3(Mathf.Cos(a)*d,j<25?R(-17,-10):R(4,14),Mathf.Sin(a)*d));
            float scale=R(.69f,1.42f);
            for(int k=-4;k<=4;k++){
                float h=R(5.6f,10.1f)*(1-.124f*Mathf.Abs(k))*scale;
                var p=new Vector3(k*2.28f*scale,.21f*h,R(-2,2));
                Oval(p,7*scale,h,8*scale,white);
                Oval(p-Vector3.up*(.28f*h),5*scale,3.3f*scale,6*scale,blush);
            }
            FlushTo(cloud);
        }
    }
    void FlushTo(Transform parent){
        int before=transform.childCount;
        Combine("Valley");
        while(transform.childCount>before)transform.GetChild(before).SetParent(parent,false);
    }
}
