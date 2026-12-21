#if DEVELOPMENT_BUILD || UNITY_EDITOR
using UnityEngine;
using System.IO;
using System.Collections;
using Unity.Collections;
public partial class ArenaGame {
    IEnumerator SnowCapture(string directory) {
        if(!Path.IsPathRooted(directory)||GraphicsDeviceUnavailable()||
           (Directory.Exists(directory)&&Directory.GetFiles(directory).Length!=0)) {
            Application.Quit(1);yield break;
        }
        Directory.CreateDirectory(directory);
        bool stills=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-stills")>=0;
        Time.captureFramerate=25;
        selectedCharacter=0;selectedArena=SnowId;
        Open(true,true);practice=false;localSlot=-1;
        StartMatch();state.holding=false;resetAt=0;
        for(int i=0;i<4;i++)labels[i].gameObject.SetActive(false);
        PlaceCapturePlayer(0,new Vector3(-1,.04f,-6),0);
        PlaceCapturePlayer(1,new Vector3(5,.04f,5),216);
        PlaceCapturePlayer(2,new Vector3(-4,.04f,6),152);
        PlaceCapturePlayer(3,new Vector3(-3,.04f,-1),72);
        PlaceCaptureBall(new Vector3(-1,0,-5));
        var lens=new GameObject("Snow replay").AddComponent<Camera>();lens.CopyFrom(cam);lens.enabled=false;
        var target=new RenderTexture(1280,720,24){antiAliasing=2};target.Create();
        var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);lens.targetTexture=target;
        var end=new WaitForEndOfFrame();
        bool recording=AudioRenderer.Start();
        using(var audio=new BinaryWriter(File.Create(Path.Combine(directory,"snow.f32")))){
            for(int n=0;n<250;n++){
                if(n==0){inputs[0].z=1;inputs[1].z=.52f;inputs[3].z=.49f;}
                if(n==34)inputs[1].z=inputs[3].z=0;
                if(n==42){inputs[0].shot=true;inputs[0].power=.57f;inputs[0].lift=.23f;}
                if(n==48)inputs[0].z=0;
                if(n==64){
                    ResetPlayers();
                    PlaceCapturePlayer(0,new Vector3(2,.04f,4),107);
                    PlaceCapturePlayer(1,new Vector3(7,.04f,6),230);
                    PlaceCapturePlayer(2,new Vector3(-7,.04f,-4),163);
                    PlaceCapturePlayer(3,new Vector3(-3,.04f,1),27);
                    PlaceCaptureBall(new Vector3(3,0,3.7f));
                }
                if(n==122)inputs[0].z=1;
                if(n==144){
                    ResetPlayers();
                    PlaceCapturePlayer(0,new Vector3(-6,.04f,-7),36);
                    PlaceCapturePlayer(1,new Vector3(5,.04f,5),216);
                    PlaceCapturePlayer(2,new Vector3(-4,.04f,6),152);
                    PlaceCapturePlayer(3,new Vector3(4,.04f,-2),293);
                    PlaceCaptureBall(new Vector3(-5.4f,0,-6.18f));
                    inputs[0].z=1;
                }
                if(n==169)practice=true;
                if(n==197){inputs[0].shot=true;inputs[0].power=.76f;inputs[0].lift=.18f;}
                if(n==216)inputs[0].z=0;
                yield return null;
                yield return end;
                if(recording){
                    int samples=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                    using var pcm=new NativeArray<float>(samples,Allocator.Temp);
                    AudioRenderer.Render(pcm);
                    for(int k=0;k<samples;k++)audio.Write(pcm[k]);
                }
                if(stills && n!=8&&n!=35&&n!=55&&n!=72&&n!=82&&n!=90&&n!=98&&n!=110&&n!=120&&n!=133&&n!=165&&n!=176&&n!=200&&n!=232)continue;
                var player=avatars[0].position;
                Vector3 aim,from;
                if(n<64){
                    snow.SetVisibility(false);
                    from=new Vector3(-4.2f+n*.128f,14.5f-n*.14f,-21+.17f*n);
                    aim=new Vector3(0,1.86f,1);lens.fieldOfView=61;
                }else if(n<144){
                    snow.SetVisibility(true);
                    aim=player+new Vector3(.31f,1.42f,0);
                    from=aim+new Vector3(2.32f-(n-64)*.018f,.04f,-2.86f);
                    lens.fieldOfView=33;
                }else if(n<212){
                    snow.SetVisibility(true);
                    aim=player+Vector3.up*1.4f+Quaternion.Euler(0,36,0)*Vector3.right*1.02f;
                    from=aim+Quaternion.Euler(39,36,0)*new Vector3(1.92f,0,-5.2f);
                    lens.fieldOfView=65;
                }else{
                    snow.SetVisibility(false);
                    aim=new Vector3(-4,1.12f,6);
                    from=aim+new Vector3(14-(n-212)*.16f,5.8f,-12f);
                    lens.fieldOfView=59;
                }
                lens.transform.position=from;lens.transform.LookAt(aim);
                snow.RenderWeather(lens,Time.time);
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
        bool passed=snow.BreathCount>20;
        Debug.Log($"SNOW_CAPTURE {(passed?"PASS":"FAIL")} puffs={snow.BreathCount} rate={AudioSettings.outputSampleRate}");
        Application.Quit(passed?0:1);
    }
}
#endif
