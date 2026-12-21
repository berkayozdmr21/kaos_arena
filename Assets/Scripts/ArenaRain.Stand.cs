using UnityEngine;
using System.Collections.Generic;

public sealed partial class ArenaRain {
    readonly List<Transform> fans=new List<Transform>();
    public int Fans {get;private set;}
    Mesh rounded,umbrella;
    Mesh Round(int sides,bool canopy) {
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
    void Terrace(int sign) {
        if(!rounded){rounded=Round(8,false);umbrella=Round(10,true);}
        var coats=new[]{orange,teal,gold,blue,ivory,Paint(0xe74974,.24f),Paint(0x7967f0,.3f),Paint(0x34ba8b,.26f)};
        var skin=new[]{Paint(0xffcf99,.24f),Paint(0xd3976a,.3f),Paint(0x945039,.3f)};
        Material stripe=sign>0?orange:teal;
        Vector3 P(float x,float y,float z)=>new Vector3(sign*x,y,z);
        void Oval(Vector3 p,float w,float h,float d,Material m)=>Add(rounded,p,new Vector3(w,h,d),Quaternion.identity,m);
        for(int row=0;row<3;row++){
            float x=16.8f+row*1.55f,y=1.1f+row*.91f;
            Box(P(x,y/2-.06f,0),1.64f,y,21.2f,wall);
            Box(P(x-.81f,y-.15f,0),.12f,.09f,21.2f,stripe);
            for(int n=-9;n<=9;n++){
                if(n==0||random.Next(15)==0)continue;
                Fans++;
                float z=n*1.07f+R(-.07f,.07f),height=R(.93f,1.15f);
                var c=coats[random.Next(coats.Length)];var face=skin[random.Next(skin.Length)];
                Vector3 F(float dx,float dy,float dz)=>P(x+dx,y+dy*height,z+dz);
                for(int side=-1;side<=1;side+=2){
                    Box(F(0,.24f,side*.135f),.23f,.54f,.18f,navy);
                    Box(F(-.07f,.02f,side*.135f),.35f,.13f,.2f,ivory);
                    var wrist=F(-.14f,random.Next(3)==0?.69f:R(1.14f,1.53f),side*.45f);
                    Beam(F(0,.86f,side*.19f),wrist,.155f,c);
                    Oval(wrist,.17f,.17f,.17f,face);
                    Oval(F(-.218f,1.238f,side*.09f),.047f,.075f,.049f,iron);
                }
                Oval(F(0,.71f,0),.52f,.77f,.61f,c);
                Oval(F(0,1.22f,0),.47f,.52f,.49f,face);
                Oval(F(.018f,1.427f,0),.54f,.27f,.54f,n%3==0?navy:c);
                Box(F(-.12f,1,0),.32f,.115f,.55f,ivory);
                if(n%4==0 && row==0) {
                    Beam(F(-.25f,.9f,.26f),F(-.25f,1.86f,.26f),.039f,steel);
                    Add(umbrella,F(-.25f,1.68f,.26f),new Vector3(1.78f,1.48f,1.78f),Quaternion.identity,coats[random.Next(6)]);
                }else if((n+row)%3==0){
                    var scarf=Part("Supporter's scarf",box,c).transform;
                    scarf.position=F(-.04f,1.81f,0);scarf.localScale=new Vector3(.06f,.19f,.95f);
                    fans.Add(scarf);
                }
            }
        }
        for(int i=-2;i<=2;i++){
            float z=i*5.33f;
            Beam(P(21.6f,0,z),P(21.6f,6.9f,z),.28f,iron);
            Beam(P(21.6f,4,z),P(16.1f,6.8f,z),.17f,steel);
            Beam(P(21.6f,6.6f,z),P(15.5f,7,z),.15f,ice);
        }
        Box(P(18.78f,7.02f,0),6.9f,.38f,22.2f,wall);
        Box(P(15.3f,7,0),.14f,.32f,22.4f,stripe);
        Box(P(15.33f,6.8f,0),.25f,.07f,22.4f,ivory);
        for(int n=-1;n<=1;n+=2)for(int j=0;j<5;j++)
            Box(P(15.06f,7.19f,n*(5.35f+j*.86f)),.125f,.97f,.4f,ivory,0,27);
        Box(P(15.2f,7.22f,0),.17f,1.5f,9.8f,navy);
        Sign(sign==1?"R I H T I M    /    0 3":"K A O S    A R E N A",P(15.06f,7.22f,0),.088f,sign*90,Hex(0xe6faff));
        for(int i=-3;i<=3;i++)Box(P(18,6.75f,i*3.1f),4,.12f,.18f,gold);
    }
}
