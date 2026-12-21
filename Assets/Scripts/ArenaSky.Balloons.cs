using UnityEngine;
using System.Collections.Generic;

public sealed partial class ArenaSky {
    // Twenty-four inflated gores. Narrow seams, double chevrons and a woven lower band.
    static readonly float[] width={.163f,.235f,.36f,.514f,.683f,.831f,.941f,.997f,1,.965f,.891f,.776f,.59f,.365f,.081f};
    static readonly float[] level={0,.059f,.125f,.196f,.282f,.375f,.467f,.548f,.606f,.698f,.778f,.85f,.919f,.973f,1};
    void Canopy(int index,Vector3 throat,float radius,float height,float turn){
        const int panels=24,sub=5;
        var pts=new List<Vector3>();var uv=new List<Vector2>();
        var triangles=new List<int>[4];
        for(int i=0;i<4;i++)triangles[i]=new List<int>();
        int stride=sub+1;
        for(int k=0;k<panels;k++){
            int start=pts.Count;
            for(int j=0;j<width.Length;j++){
                for(int i=0;i<=sub;i++){
                    float f=i/(float)sub;
                    float a=turn+(k+f)*Mathf.PI*2/panels;
                    float r=radius*width[j]*(1+.026f*Mathf.Sin(f*Mathf.PI));
                    float y=height*level[j];
                    if(j==4||j==5||j==9||j==10)y+=height*.038f*(Mathf.Abs((k+f)%4-2)-1);
                    pts.Add(new Vector3(r*Mathf.Cos(a),y,r*Mathf.Sin(a)));
                    uv.Add(new Vector2((k+f)/panels,level[j]));
                    if(j==0||i==0)continue;
                    int mat=(k%4<2)?0:1;
                    if(j==1||j==14||j==2)mat=2;
                    if(j==4||j==11)mat=0;
                    if(j==5||j==10)mat=3;
                    if(j>=6&&j<=9)mat=k%4==0?1:k%4==2?2:0;
                    if(j==3||j==12)mat=k%2==0?2:0;
                    int v=start+j*stride+i;
                    var tr=triangles[mat];
                    tr.Add(v-stride-1);tr.Add(v-1);tr.Add(v);tr.Add(v-stride-1);tr.Add(v);tr.Add(v-stride);
                }
            }
        }
        var mesh=Own(new Mesh{name="Hand-sewn envelope"});
        mesh.SetVertices(pts);mesh.SetUVs(0,uv);mesh.subMeshCount=4;
        for(int i=0;i<4;i++)mesh.SetTriangles(triangles[i],i);
        mesh.RecalculateNormals();
        var part=Part("Balloon "+(index+1),mesh,hues[index]);
        part.sharedMaterials=new[]{hues[index],silk,alternate[index],brass};
        part.transform.position=throat;
        Oval(throat+Vector3.up*height,.22f*radius,.25f,.22f*radius,alternate[index]);
        Oval(throat,.345f*radius,.34f,.345f*radius,lead);
        Oval(throat-Vector3.up*.11f,.297f*radius,.3f,.297f*radius,fire);
    }
    void BuildBalloon(int index,Vector3 outward){
        Balloons++;
        Vector3 floor=outward*23.7f+Vector3.up*4.48f;
        Quaternion q=Quaternion.LookRotation(-outward);
        Vector3 P(float x,float y,float z)=>floor+q*new Vector3(x,y,z);
        void Board(float x,float y,float z,float w,float h,float d,Material m)=>
            Add(box,P(x,y,z),new Vector3(w,h,d),q,m);
        Canopy(index,P(0,6.33f,0),7.45f,17.83f,index*.138f);
        Board(0,-.25f,0,6.86f,.54f,3.33f,walnut);
        Board(0,-.43f,0,6.98f,.165f,3.49f,brass);
        for(int i=0;i<7;i++){
            float w=6.66f+.036f*i,d=3.1f+.046f*i;
            for(int s=-1;s<=1;s+=2){
                Board(0,.076f+.128f*i,s*(d-.1f)*.5f,w,.129f,.1f,i%2==0?wicker:timber);
                Board(s*(w-.1f)*.5f,.076f+.128f*i,0,.1f,.129f,d,i%2==0?wicker:timber);
            }
        }
        for(int side=-1;side<=1;side+=2){
            Board(0,.976f,side*1.71f,7.12f,.198f,.22f,walnut);
            Board(side*3.45f,.976f,0,.22f,.198f,3.64f,walnut);
        }
        Board(0,.38f,-.81f,6.51f,.72f,1.48f,rope);
        for(int i=-6;i<=6;i++)for(int s=-1;s<=1;s+=2)Board(.51f*i,.425f,1.685f*s,.068f,1,.14f,rope);
        for(int s=-1;s<=1;s+=2)for(int z=-1;z<=1;z+=2){
            var c=P(3.25f*s,0,1.52f*z);
            Beam(c,P(3.25f*s,3.28f,1.52f*z),.124f,lead);
            Beam(P(3.25f*s,3.28f,1.52f*z),P(1.12f*s,6.38f,z*.79f),.069f,lead);
            Beam(P(3.25f*s,3.28f,1.52f*z),P(3.51f*s,10.21f,2.04f*z),.05f,rope);
            Oval(P(3.25f*s,3.31f,1.52f*z),.28f,.31f,.28f,brass);
            // Anchor points straddle the goal, outside the playing volume and net.
            var bottom=outward*(z<0?18.18f:17.08f)+q*Vector3.right*s*(z<0?2.13f:3.13f);
            Beam(c-Vector3.up*.25f,bottom,.177f,rope);
            Beam(bottom,bottom+Vector3.up*.48f,.39f,brass);
            Beam(bottom-Vector3.up*.55f,bottom,.52f,navy);
            Beam(bottom-Vector3.up*.47f,outward*15.17f+q*Vector3.right*s*2.8f-Vector3.up*.71f,.46f,lead);
            Cables++;
        }
        for(int s=-1;s<=1;s+=2){
            Board(0,3.28f,s*1.52f,6.62f,.15f,.164f,navy);
            Board(3.25f*s,3.28f,0,.154f,.154f,3.1f,navy);
            Board(.77f*s,3.28f,0,.18f,.15f,3.07f,lead);
            for(int i=-1;i<=1;i++){
                var a=P(i*2.1f,3.24f,s*1.52f);
                Beam(a,P(i*2.1f-.13f,2.84f,s*1.52f),.038f,brass);
                Oval(P(i*2.1f-.13f,2.8f,s*1.52f),.24f,.26f,.24f,flame);
            }
        }
        Board(0,3.41f,0,1.88f,.32f,1.7f,navy);
        Board(0,3.68f,0,1.42f,.26f,1.38f,brass);
        var torch=new GameObject("Burner").transform;torch.SetParent(transform,false);torch.position=P(0,3.71f,0);torches.Add(torch);
        for(int f=0;f<7;f++){
            var t=Part("Flame",rounded,f%2==0?flame:fire).transform;
            t.SetParent(torch,false);
            float a=f*Mathf.PI/3;
            t.localPosition=f==6?Vector3.up*1.32f:new Vector3(Mathf.Cos(a)*.31f,.72f,Mathf.Sin(a)*.31f);
            t.localScale=f==6?new Vector3(.68f,3.02f,.68f):new Vector3(.39f,R(1.44f,1.9f),.39f);
        }
        for(int i=-2;i<=2;i++){
            Board(i*1.19f,.53f,1.788f,.97f,.59f,.039f,hues[index]);
            var center=P(i*1.19f,.54f,1.82f);
            Add(box,center,new Vector3(.31f,.31f,.055f),q*Quaternion.Euler(0,0,45),cream);
        }
        for(int row=0;row<2;row++)for(int k=0;k<4;k++){
            Passengers++;
            int id=index*8+row*4+k;
            float x=-2.45f+1.49f*k+row*.55f,h=.27f+row*.48f,z=1-row*1.89f;
            var coat=jackets[(k*3+index+row*2)%8];var skin=faces[id%3];
            Vector3 F(float dx,float dy,float dz)=>P(x+dx,h+dy,z+dz);
            for(int side=-1;side<=1;side+=2)Beam(F(side*.17f,-.26f,0),F(side*.17f,.58f,0),.23f,navy);
            Oval(F(0,.76f,0),.85f,1.05f,.73f,coat);
            Oval(F(0,1.49f,0),.67f,.69f,.673f,skin);
            Oval(F(0,1.74f,-.037f),.74f,.37f,.735f,id%3==0?walnut:id%3==1?navy:brass);
            Board(x,h+1.19f,z,.64f,.133f,.66f,id%2==0?cream:hues[index]);
            for(int s=-1;s<=1;s+=2){
                Oval(F(s*.134f,1.5f,.306f),.073f,.11f,.072f,navy);
                var wrist=F(.56f*s,id%3==0?2.12f:s>0?1.67f:.75f,.14f);
                Beam(F(s*.27f,.91f,0),wrist,.207f,coat);
                Oval(wrist,.24f,.25f,.24f,skin);
            }
            Beam(F(-.114f,1.39f,.32f),F(0,1.33f,.32f),.026f,walnut);
            Beam(F(0,1.33f,.32f),F(.114f,1.39f,.32f),.026f,walnut);
            if(id%3==0){
                var scarf=Part("Waving scarf",box,hues[(index+row+1)%4]).transform;
                scarf.position=F(0,2.14f,.12f);scarf.localScale=new Vector3(1.22f,.26f,.08f);scarf.rotation=q;scarves.Add(scarf);
            }
        }
    }
}
