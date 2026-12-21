#if DEVELOPMENT_BUILD || UNITY_EDITOR
using UnityEngine;
using System.IO;
using System.Collections;
using Unity.Collections;
public partial class ArenaGame {
    IEnumerator RainCapture(string directory) {
        if(!Path.IsPathRooted(directory)||GraphicsDeviceUnavailable()||
           (Directory.Exists(directory)&&Directory.GetFiles(directory).Length!=0)) {
            Application.Quit(1);yield break;
        }
        Directory.CreateDirectory(directory);
        bool stills=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-stills")>=0;
        Time.captureFramerate=25;
        selectedCharacter=10;selectedArena=RainId;
        Open(true,true);practice=false;localSlot=-1;
        StartMatch();state.holding=false;resetAt=0;
        for(int i=0;i<4;i++)labels[i].gameObject.SetActive(false);
        PlaceCapturePlayer(0,new Vector3(2,.04f,-6),0);
        PlaceCapturePlayer(1,new Vector3(5,.04f,5),216);
        PlaceCapturePlayer(2,new Vector3(-4,.04f,6),152);
        PlaceCapturePlayer(3,new Vector3(-3,.04f,-1),72);
        PlaceCaptureBall(new Vector3(2,0,-5));
        var lens=new GameObject("Rain replay").AddComponent<Camera>();lens.CopyFrom(cam);lens.enabled=false;
        var target=new RenderTexture(1280,720,24){antiAliasing=2};target.Create();
        var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);lens.targetTexture=target;
        var end=new WaitForEndOfFrame();
        bool slip=false,recovered=false,recording=AudioRenderer.Start();
        using(var audio=new BinaryWriter(File.Create(Path.Combine(directory,"rain.f32")))){
            for(int n=0;n<210;n++){
                if(n==0){inputs[0].z=1;inputs[1].z=.38f;inputs[3].z=.32f;}
                if(n==35){inputs[1].z=inputs[3].z=0;}
                if(n==37){inputs[0].shot=true;inputs[0].power=.5f;inputs[0].lift=.14f;}
                if(n==48)inputs[0].z=0;
                if(n==60){
                    ResetPlayers();
                    PlaceCapturePlayer(0,new Vector3(-.65f,.04f,3),90);
                    PlaceCapturePlayer(1,new Vector3(7,.04f,6),230);
                    PlaceCapturePlayer(2,new Vector3(3,.04f,9),163);
                    PlaceCapturePlayer(3,new Vector3(-3,.04f,1),27);
                    PlaceCaptureBall(new Vector3(2.7f,0,6));
                    inputs[0].z=1;
                }
                if(n>=79&&n<103&&!slip&&avatars[0].position.x>=4.7f)inputs[0].z=-1;
                if(n==115)inputs[0].z=0;
                if(n==140){inputs[0].z=1;inputs[0].yaw=275;}
                if(n==150){practice=true;}
                yield return null;
                yield return end;
                slip|=FallProgress(0)>=0;
                recovered|=slip&&FallProgress(0)<0&&n>115;
                if(recording){
                    int samples=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                    using var pcm=new NativeArray<float>(samples,Allocator.Temp);
                    AudioRenderer.Render(pcm);
                    for(int k=0;k<samples;k++)audio.Write(pcm[k]);
                }
                if(stills && n!=8&&n!=30&&n!=57&&n!=79&&n!=98&&n!=169&&n!=200)continue;
                var player=avatars[0].position;
                Vector3 aim,from;
                if(n<60){
                    from=new Vector3(4.5f-n*.04f,13-n*.153f,-21+.17f*n);
                    aim=new Vector3(0,2.75f,1);lens.fieldOfView=61;
                }else if(n<150){
                    aim=player+Vector3.up*.94f;
                    from=aim+new Vector3(2.32f-(n-60)*.038f,1.14f,-5.2f);
                    lens.fieldOfView=40;
                }else{
                    aim=player+Vector3.up*1.4f;
                    from=aim+Quaternion.Euler(24,275,0)*new Vector3(0,0,-6.25f);
                    lens.fieldOfView=65;
                }
                lens.transform.position=from;lens.transform.LookAt(aim);
                rain.Animate(lens,Time.time,0);
                lens.Render();
                var prev=RenderTexture.active;RenderTexture.active=target;
                pixels.ReadPixels(new Rect(0,0,1280,720),0,0);
                RenderTexture.active=prev;
                File.WriteAllBytes(Path.Combine(directory,"frame-"+n.ToString("D3")+".png"),pixels.EncodeToPNG());
            }
        }
        if(recording)AudioRenderer.Stop();
        Time.captureFramerate=0;lens.targetTexture=null;target.Release();
        Destroy(target);Destroy(pixels);Destroy(lens.gameObject);
        bool passed=slip&&recovered;
        Debug.Log($"RAIN_CAPTURE {(passed?"PASS":"FAIL")} slip={slip} recovered={recovered} rate={AudioSettings.outputSampleRate}");
        Application.Quit(passed?0:1);
    }
}
#endif
