#if DEVELOPMENT_BUILD || UNITY_EDITOR
using UnityEngine;
using System.IO;
using System.Collections;
using Unity.Collections;
public partial class ArenaGame {
    IEnumerator SkyCapture(string directory) {
        if(!Path.IsPathRooted(directory)||GraphicsDeviceUnavailable()||
           (Directory.Exists(directory)&&Directory.GetFiles(directory).Length!=0)) {
            Application.Quit(1);yield break;
        }
        Directory.CreateDirectory(directory);
        bool stills=System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-stills")>=0;
        Time.captureFramerate=25;
        selectedCharacter=0;selectedArena=SkyId;
        Open(true,true);practice=false;localSlot=-1;
        StartMatch();state.holding=false;resetAt=0;
        for(int i=0;i<4;i++)labels[i].gameObject.SetActive(false);
        PlaceCapturePlayer(0,new Vector3(-1,.04f,-6),0);
        PlaceCapturePlayer(1,new Vector3(5,.04f,5),216);
        PlaceCapturePlayer(2,new Vector3(-4,.04f,6),152);
        PlaceCapturePlayer(3,new Vector3(-3,.04f,-1),72);
        PlaceCaptureBall(new Vector3(-1,0,-5));
        var lens=new GameObject("Sky replay").AddComponent<Camera>();lens.CopyFrom(cam);lens.enabled=false;
        var target=new RenderTexture(1280,720,24){antiAliasing=4};target.Create();
        var pixels=new Texture2D(1280,720,TextureFormat.RGB24,false);lens.targetTexture=target;
        var end=new WaitForEndOfFrame();
        bool recording=AudioRenderer.Start();
        using(var audio=new BinaryWriter(File.Create(Path.Combine(directory,"sky.f32")))){
            for(int n=0;n<310;n++){
                if(n==0) {inputs[0].z=.36f;inputs[1].z=.28f;inputs[3].z=.39f;}
                if(n==53)inputs[0].z=inputs[1].z=inputs[3].z=0;
                if(n==140){
                    ResetPlayers();
                    PlaceCapturePlayer(0,new Vector3(-1,.04f,-7),0);
                    PlaceCapturePlayer(1,new Vector3(6,.04f,4),222);
                    PlaceCapturePlayer(2,new Vector3(-4,.04f,7),166);
                    PlaceCapturePlayer(3,new Vector3(5,.04f,-1),295);
                    PlaceCaptureBall(new Vector3(-1,0,-6));
                    inputs[0].z=1;
                }
                if(n==166){inputs[0].shot=true;inputs[0].power=.24f;inputs[0].lift=.54f;}
                if(n==171){inputs[0].z=0;practice=true;}
                if(n==235){inputs[0].z=.66f;}
                if(n==259)inputs[0].z=0;
                yield return null;
                yield return end;
                if(recording){
                    int samples=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                    using var pcm=new NativeArray<float>(samples,Allocator.Temp);
                    AudioRenderer.Render(pcm);
                    for(int k=0;k<samples;k++)audio.Write(pcm[k]);
                }
                if(stills && n!=5&&n!=37&&n!=68&&n!=91&&n!=123&&n!=151&&n!=176&&n!=188&&n!=225&&n!=263&&n!=295)continue;
                var player=avatars[0].position;
                Vector3 aim,from;
                if(n<83){
                    from=new Vector3(-7+.185f*n,42-.208f*n,-48-.056f*n);
                    aim=new Vector3(0,11.8f,0);lens.fieldOfView=55;
                }else if(n<140){
                    aim=new Vector3(16.75f,6.87f,16.75f);
                    from=aim+new Vector3(-11+(n-83)*.124f,.7f+(n-83)*.026f,-8.5f);
                    lens.fieldOfView=39;
                }else if(n<213){
                    aim=player+Vector3.up*1.4f+Vector3.right*1.03f;
                    from=aim+Quaternion.Euler(Mathf.Lerp(27,6,Mathf.InverseLerp(161,177,n)),0,0)*new Vector3(1.48f,0,-5.85f);
                    lens.fieldOfView=65;
                }else if(n<261){
                    aim=new Vector3(0,2,0);
                    from=new Vector3(12-(n-213)*.32f,11,-18);
                    lens.fieldOfView=62;
                }else{
                    aim=new Vector3(0,12,0);
                    from=new Vector3(51-(n-261)*.16f,14+(n-261)*.46f,-8+(n-261)*.29f);
                    lens.fieldOfView=57;
                }
                lens.transform.position=from;lens.transform.LookAt(aim);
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
        bool passed=sky.Ready;
        Debug.Log($"SKY_CAPTURE {(passed?"PASS":"FAIL")} balloons={sky.Balloons} passengers={sky.Passengers} rate={AudioSettings.outputSampleRate}");
        Application.Quit(passed?0:1);
    }
}
#endif
