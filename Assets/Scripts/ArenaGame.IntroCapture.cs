#if DEVELOPMENT_BUILD || UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;
public partial class ArenaGame {
    IEnumerator CaptureIntro(string path) {
        if(string.IsNullOrWhiteSpace(path)||!Path.IsPathRooted(path)||GraphicsDeviceUnavailable()
            ||(Directory.Exists(path)&&Directory.GetFiles(path).Length>0)) {
            Debug.LogError("INTRO_CAPTURE_FAIL invalid or nonempty output folder");
            Application.Quit(1);yield break;
        }
        Directory.CreateDirectory(path);
        const int fps=30;
        Time.captureFramerate=fps;
        capturingIntro=true;
        bool recording=AudioRenderer.Start();
        var end=new WaitForEndOfFrame();
        BeginIntro();
        bool passed=openingBall!=null&&introClip&&recording;
        using(var pcm=new BinaryWriter(File.Create(Path.Combine(path,"kickoff.f32")))) {
            try {
                for(int i=0;i<114 && openingBall!=null;++i) {
                    introClock=(float)i/fps;
                    if(i>0)yield return null;
                    yield return end;
                    if(recording) {
                        int n=AudioRenderer.GetSampleCountForCaptureFrame()*2;
                        using var samples=new NativeArray<float>(n,Allocator.Temp);
                        passed&=AudioRenderer.Render(samples);
                        for(int j=0;j<n;j++)pcm.Write(samples[j]);
                    }
                    SaveIntroFrame(Path.Combine(path,"frame-"+i.ToString("D3")+".png"));
                }
            } finally {
                EndIntro();
                if(recording)AudioRenderer.Stop();
                Time.captureFramerate=0;
                capturingIntro=false;
            }
        }
        yield return null;
        yield return end;
        passed &= menu && !host && openingBall==null && introClip==null && sounds.Loaded==34;
        Debug.Log((passed?"INTRO_CAPTURE_PASS ":"INTRO_CAPTURE_FAIL ")+Screen.width+"x"+Screen.height+" rate "+AudioSettings.outputSampleRate);
        Application.Quit(passed?0:1);
    }

    void SaveIntroFrame(string path) {
        // A hidden Windows player has no readable back buffer. Reuse the animated
        // layers in a dedicated target, without the interactive Skip overlay.
        int w=Screen.width,h=Screen.height;
        var image=new Texture2D(w,h,TextureFormat.RGB24,false);
        var prev=RenderTexture.active;
        var frame=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
        RenderTexture.active=frame;
        GL.PushMatrix();
        try {
            GL.Clear(true,true,Color.black);
            float unit=Mathf.Min(w/1280f,h/720f);
            GL.LoadPixelMatrix(640-w/(2*unit),640+w/(2*unit),360+h/(2*unit),360-h/(2*unit));
            replayingToTexture=true;
            PaintIntro(introClock,w/unit,h/unit);
            image.ReadPixels(new Rect(0,0,w,h),0,0);
            byte[] bytes=image.EncodeToPNG();
            if(introClock>.4f && introClock<1.35f && bytes.Length<w*h/20) throw new InvalidDataException("Empty frame");
            File.WriteAllBytes(path,bytes);
        } finally {
            replayingToTexture=false;
            GL.PopMatrix();
            RenderTexture.active=prev;
            RenderTexture.ReleaseTemporary(frame);
            Destroy(image);
        }
    }
}
#endif
