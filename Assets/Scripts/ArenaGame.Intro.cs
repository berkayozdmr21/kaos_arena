using System;
using System.IO;
using UnityEngine;

public partial class ArenaGame {
    const float IntroLength=3.8f;
    OpeningBall openingBall;
    Texture2D stadium, wordmark, flare;
    AudioSource introSource;
    AudioClip introClip;
    GUIStyle skipStyle;
    float introClock;
    bool capturingIntro;
    double introStart;
    int introBlockFrame=-1;

    static Texture2D IntroImage(string name) {
        var file=Path.Combine(Application.streamingAssetsPath,"Intro",name+".png");
        byte[] data=File.ReadAllBytes(file);
        var texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
        if(!texture.LoadImage(data,true)) {Destroy(texture);throw new InvalidDataException(name);}
        texture.wrapMode=TextureWrapMode.Clamp;
        texture.filterMode=FilterMode.Bilinear;
        return texture;
    }
    void BeginIntro() {
        try {
            stadium=IntroImage("Floodlights");
            wordmark=IntroImage("KaosArena");
            flare=IntroImage("Glow");
            openingBall=new OpeningBall();
            openingBall.Build();
            openingBall.Render(0);
            try {
                introClip=MatchAudio.LoadPcm("Kickoff","Intro");
                introSource=gameObject.AddComponent<AudioSource>();
                introSource.playOnAwake=false;
                introSource.spatialBlend=0;
                introSource.clip=introClip;
                introSource.volume=.84f;
                introSource.Play();
            }catch(Exception soundError) { Debug.LogWarning("Opening music unavailable: "+soundError.Message); }
            introClock=0;
            introStart=Time.realtimeSinceStartupAsDouble;
            Debug.Log("ARENA_INTRO_BEGIN");
        }catch(Exception error) {
            Debug.LogWarning("Opening skipped: "+error.Message);
            EndIntro();
        }
    }
    bool TickIntro() {
        if(openingBall==null)return false;
        if(!capturingIntro) {
            introClock=(float)(Time.realtimeSinceStartupAsDouble-introStart);
            bool skip=Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.Escape)||
                Input.GetKeyDown(KeyCode.Return)&&!Input.GetKey(KeyCode.LeftAlt)&&!Input.GetKey(KeyCode.RightAlt)||
                Input.GetMouseButtonDown(0);
            if(skip || introClock>=IntroLength) {
                EndIntro();
                Debug.Log(skip?"ARENA_INTRO_SKIP":"ARENA_INTRO_END");
                return true;
            }
        }
        if(introClock<1.97f)openingBall.Render(introClock);
        return true;
    }
    void EndIntro() {
        if(introSource){introSource.Stop();Destroy(introSource);introSource=null;}
        if(introClip){Destroy(introClip);introClip=null;}
        if(stadium){Destroy(stadium);stadium=null;}
        // Keep the same lettering for the menu header.
        if(flare){Destroy(flare);flare=null;}
        if(openingBall!=null) {
            openingBall.Dispose();
            openingBall=null;
            introBlockFrame=Time.frameCount;
            if(cam && menu) {
                cam.transform.position=new Vector3(22,24,-26);
                cam.transform.LookAt(Vector3.zero);
            }
        }
    }
    static float Ramp(float a,float b,float time) => Mathf.SmoothStep(0,1,Mathf.InverseLerp(a,b,time));
    static void Stamp(Texture texture,float x,float y,float w,float h,Color color) {
        if(color.a<=0||w<=0||h<=0)return;
        var target=new Rect(x-w*.5f,y-h*.5f,w,h);
        if (replayingToTexture) {
            Graphics.DrawTexture(target,texture,new Rect(0,0,1,1),0,0,0,0,color*.5f);
            return;
        }
        GUI.color=color;
        GUI.DrawTexture(target,texture,ScaleMode.StretchToFill,true);
    }
    void Shine(float x,float y,float w,float h,Color c,float intensity) {
        c.a=Mathf.Clamp01(intensity);
        Stamp(flare,x,y,w,h,c);
    }
    void KickoffAction(float t) {
        // y is the projected height above the turf. The contact instants of the
        // successive parabolas line up with the two bounces and the final strike.
        float x, altitude;
        float launch=Mathf.InverseLerp(1.36f,1.95f,t);
        if(t<.38f) {
            float p=t/.38f;
            x=162+302*p; altitude=564*(1-p*p);
        } else if(t<.95f) {
            float p=(t-.38f)/.57f;
            x=464+438*p;altitude=4*263*p*(1-p);
        } else if(t<1.36f) {
            float p=(t-.95f)/.41f;
            x=902+197*p;altitude=4*128*p*(1-p);
        } else {
            x=Mathf.Lerp(1099,640,1-(1-launch)*(1-launch));
            altitude=0;
        }
        float floor=500+110*Mathf.Min(t/1.36f,1);
        float d=98+137*Mathf.Min(t/1.36f,1);
        float y=floor-altitude-d*.49f;
        if(launch>0) {
            // Perspective growth under a nearly constant velocity towards the lens.
            d=235/(1-.964f*launch);
            y=Mathf.Lerp(495,360,1-Mathf.Pow(1-launch,3)) - 34*Mathf.Sin(Mathf.PI*launch);
        }
        float contact=Mathf.Max(0,1-altitude/370)*(1-Ramp(0,.5f,launch));
        Shine(x,floor,450,56,Color.black,.88f*contact);
        Shine(x,floor,218,32,Color.black,.94f*contact);
        for(int i=0;i<3;i++) {
            float f=(t-(i==0?.38f:i==1?.95f:1.36f))/.34f;
            if(f<0||f>1)continue;
            float bx=i==0?464:i==1?902:1099, by=i==0?531:i==1?577:610;
            Shine(bx,by,310+300*f,48,colors[0],.8f*(1-f));
            for(int j=0;j<24;j++) {
                float offset=(j%2==0?1:-1)*f*(73+(j*43)%191);
                float height=f*(1-f)*((j*71)%300+60);
                Stamp(Texture2D.whiteTexture,bx+offset,by-height,(1-f)*9,3,new Color(.52f,1,.91f,1-f));
            }
        }
        Shine(x,y,d*1.85f,d*1.85f,colors[0],.25f+launch*.55f);
        Stamp(openingBall.Picture,x,y,d,d,Color.white);
    }
    void IntroLogo(float t) {
        float age=t-1.95f;
        float scale=1+Mathf.Exp(-12*age)*.45f*Mathf.Cos(23*age)+.036f*age;
        float y=345+Mathf.Exp(-10*age)*Mathf.Sin(30*age)*36;
        Shine(640,360,1500,712,new Color(.025f,.1f,.28f),.96f);
        for(int i=0;i<90;i++) {
            float a=i*2.399963f;
            float distance=(130+i*59%420)*(1-Mathf.Exp(-5*age))+78*age;
            float px=640+Mathf.Cos(a)*distance*1.68f;
            float py=y+Mathf.Sin(a)*distance*.93f-120*age+119*age*age;
            Color c=colors[i%4];c.a=1-Ramp(1.27f,1.78f,age);
            float roll=57*i+age*(84+17*(i%9));
            if(replayingToTexture){
                GL.PushMatrix();
                GL.MultMatrix(Matrix4x4.TRS(new Vector3(px,py,0), Quaternion.Euler(0,0,roll), Vector3.one) *
                             Matrix4x4.Translate(new Vector3(-px,-py,0)));
            }else GUIUtility.RotateAroundPivot(roll,new Vector2(px,py));
            Stamp(Texture2D.whiteTexture,px,py,5+i%7,3+i%3,c);
            if(replayingToTexture) GL.PopMatrix(); else GUI.matrix=introTransform;
        }
        Stamp(wordmark,640,y,910*scale,438*scale,Color.white);
        float sparkle=Ramp(.14f,.62f,age);
        float intensity=Mathf.Sin(sparkle*Mathf.PI);
        Shine(286+682*sparkle,249,350,12,Color.white,intensity);
        Shine(286+682*sparkle,249,85,85,Color.white,intensity);
    }
    Matrix4x4 introTransform;
    static bool replayingToTexture;
    bool DrawIntro() {
        if(openingBall==null)return Time.frameCount==introBlockFrame;
        if(Event.current.type!=EventType.Repaint)return true;
        Matrix4x4 previous=GUI.matrix;
        Color tint=GUI.color;
        float unit=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        var offset=new Vector3(Screen.width*.5f-640*unit,Screen.height*.5f-360*unit,0);
        GUI.matrix=introTransform=Matrix4x4.TRS(offset,Quaternion.identity,new Vector3(unit,unit,1));
        PaintIntro(introClock,Screen.width/unit,Screen.height/unit);
        GUI.matrix=previous;GUI.color=tint;
        return true;
    }
    void PaintIntro(float t,float w,float h) {
        float zoom=1.02f+.054f*Mathf.Min(t,1.95f)-.05f*Ramp(1.95f,2.27f,t);
        float frame=Mathf.Max(w/1280f,h/720f)*zoom;
        Stamp(stadium,640,360,1281*frame,721*frame,Color.white);
        Stamp(Texture2D.whiteTexture,640,360,w,h,new Color(.012f,.038f,.11f,.36f*Ramp(1.82f,2.22f,t)));
        if(t<1.95f)KickoffAction(t); else IntroLogo(t);
        float flash=Ramp(1.886f,1.95f,t)*(1-Ramp(1.95f,2.09f,t));
        Stamp(Texture2D.whiteTexture,640,360,w,h,new Color(.82f,1,.99f,.84f*flash));
        if(!replayingToTexture) {
            if(skipStyle==null)skipStyle=new GUIStyle(GUI.skin.label) {fontSize=15,fontStyle=FontStyle.Bold,alignment=TextAnchor.MiddleRight};
            GUI.color=new Color(1,1,1,.76f*Ramp(.32f,.63f,t));
            GUI.Label(new Rect(640+w/2-192,360+h/2-52,160,32),"ATLA   [ BOŞLUK ]",skipStyle);
        }
        float fade=1-Ramp(0,.2f,t)+Ramp(3.47f,IntroLength,t);
        Stamp(Texture2D.whiteTexture,640,360,w+2,h+2,new Color(.008f,.022f,.066f,fade));
    }
}
