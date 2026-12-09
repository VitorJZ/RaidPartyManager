using System;
using System.Collections;
using System.IO;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace RaidPartyManager.Presentation
{
    internal sealed class StageBroadcast : MonoBehaviour
    {
        internal string Folder { get; private set; }
        internal string Status { get; private set; }
        internal bool Ready { get; private set; }
        StageEncoder encoder;
        StageMixTap tap;
        RenderTexture screen, scaled;
        Material framing;
        bool pending, running;
        double nextPicture, nextListenerCheck;
        readonly WaitForEndOfFrame endOfFrame = new();

        internal void Begin()
        {
            if (running) return;
            running = true;
            try
            {
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null || !SystemInfo.supportsAsyncGPUReadback)
                    throw new NotSupportedException("图形设备不支持舞台采集");
                bool windows = Application.platform is RuntimePlatform.WindowsEditor or RuntimePlatform.WindowsPlayer;
                bool mac = Application.platform is RuntimePlatform.OSXEditor or RuntimePlatform.OSXPlayer;
                if (!mac && !windows) throw new NotSupportedException("此平台暂不支持舞台直播");
                string executable = Path.Combine(Application.streamingAssetsPath, "StageEncoder", windows ? "stage.exe" : "stage-mac");
                if (!File.Exists(executable)) throw new FileNotFoundException("缺少随游戏附带的视频编码器");
                if (mac && access(executable, 1) != 0 && chmod(executable, 493) != 0)
                    throw new IOException("视频编码器没有执行权限");
                framing = new Material(Resources.Load<Shader>("StageBroadcastFrame"));
                scaled = Surface(StageEncoder.Width, StageEncoder.Height);
                string path = Path.Combine(Application.temporaryCachePath, "stage-" + Guid.NewGuid().ToString("N"));
                encoder = new StageEncoder(executable, path, windows, AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000,
                    SystemInfo.graphicsUVStartsAtTop);
                Folder = path;
                StartCoroutine(Capture());
            }
            catch (Exception e) { Fail(e.Message); }
        }
        [DllImport("libc")] static extern int access(string path, int mode);
        [DllImport("libc")] static extern int chmod(string path, int mode);
        static RenderTexture Surface(int width, int height)
        {
            var target = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            target.Create();
            return target;
        }
        IEnumerator Capture()
        {
            while (running)
            {
                yield return endOfFrame;
                if (!running || pending || Time.realtimeSinceStartupAsDouble < nextPicture) continue;
                int width = Screen.width, height = Screen.height;
                if (width < 1 || height < 1) continue;
                double now = Time.realtimeSinceStartupAsDouble;
                nextPicture = Math.Max(nextPicture + 1.0 / StageEncoder.Fps, now);
                if (screen == null || screen.width != width || screen.height != height)
                {
                    if (screen != null) Destroy(screen);
                    screen = Surface(width, height);
                }
                ScreenCapture.CaptureScreenshotIntoRenderTexture(screen);
                float ratio = (float)width / height / ((float)StageEncoder.Width / StageEncoder.Height);
                framing.SetVector("_FrameScale", new Vector4(Mathf.Max(1, 1 / ratio), Mathf.Max(1, ratio), 0, 0));
                Graphics.Blit(screen, scaled, framing);
                pending = true;
                AsyncGPUReadback.Request(scaled, 0, TextureFormat.BGRA32, ReadPicture);
            }
        }
        void ReadPicture(AsyncGPUReadbackRequest request)
        {
            pending = false;
            if (!running) return;
            if (request.hasError) { Fail("图形设备未能读取舞台画面"); return; }
            encoder.Picture(request.GetData<byte>());
        }
        void Update()
        {
            if (!running || encoder == null) return;
            if (encoder.Failure != null) { Fail(encoder.Failure); return; }
            if (Time.realtimeSinceStartupAsDouble < nextListenerCheck) return;
            nextListenerCheck = Time.realtimeSinceStartupAsDouble + .5;
            if (!Ready) Ready = File.Exists(Path.Combine(Folder, "live.m3u8"));
            if (tap != null && tap.TryGetComponent<AudioListener>(out var listener) && listener.isActiveAndEnabled) return;
            if (tap != null) { tap.Source = null; Destroy(tap); tap = null; }
            foreach (var active in FindObjectsByType<AudioListener>())
            {
                if (!active.isActiveAndEnabled) continue;
                tap = active.gameObject.AddComponent<StageMixTap>();
                tap.Source = encoder;
                break;
            }
        }
        void Fail(string reason)
        {
            Status = "舞台直播暂不可用";
            Debug.LogWarning(Status + " · " + reason);
            StopBroadcast();
        }
        internal void StopBroadcast()
        {
            running = false;
            Ready = false;
            Folder = null;
            StopAllCoroutines();
            if (tap != null) { tap.Source = null; Destroy(tap); tap = null; }
            encoder?.Dispose();
            encoder = null;
            if (screen != null) Destroy(screen);
            if (scaled != null) Destroy(scaled);
            if (framing != null) Destroy(framing);
            screen = scaled = null;
            framing = null;
        }
        void OnDestroy() => StopBroadcast();
    }
}
