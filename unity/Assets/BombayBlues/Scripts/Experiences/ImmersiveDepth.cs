using System;
using BombayBlues.Platform;
using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // The rendered picture never waits for inference. A late depth map loses influence
    // and local motion is rejected independently for each pixel in BBScreen.
    sealed class ImmersiveDepth : IDisposable
    {
        readonly IVisualMedia media;
        readonly Material left, right;
        readonly byte[] input = new byte[256*256*4];
        Texture2D map;
        int generation, submitted = -1;
        float next, sampled, validSince, gain;
        bool pending, reset = true, disposed, valid, failed, wasStill;
        public bool Failed => failed;

        public ImmersiveDepth(IVisualMedia media, Material left, Material right)
        {
            this.media = media;
            this.left = left;
            this.right = right;
        }
        void Shift(float value)
        {
            left.SetFloat("_EyeShift", -value);
            right.SetFloat("_EyeShift", value);
        }
        public void Reset()
        {
            generation++;
            valid = false;
            reset = true;
            gain = next = 0;
            Shift(0);
        }
        void Fail()
        {
            if (failed) return;
            failed = true;
            Reset();
            media?.CloseDepth();
            Debug.LogWarning("[Cinema] Immersive unavailable. Showing the original picture.");
        }
        public void Tick(Texture source, bool still)
        {
            if (failed || disposed || source == null) return;
            if (media == null || !SystemInfo.supportsAsyncGPUReadback) { Fail(); return; }
            try
            {
                // A paused frame can differ from the last moving sample. Discard any
                // in-flight result, then take one fresh sample for the paused picture.
                if (still && !wasStill) Reset();
                wasStill = still;
                float now = Time.unscaledTime;
                int state = media.DepthState;
                if (state < 0) { Fail(); return; }
                if (state == 3)
                {
                    if (map == null)
                    {
                        map = new Texture2D(256,256,TextureFormat.RGBA32,false,true)
                            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                        left.SetTexture("_StereoDepth",map);
                        right.SetTexture("_StereoDepth",map);
                    }
                    media.Receive(map);
                    valid = submitted == generation;
                    validSince = sampled;
                    state = 1;
                }
                float freshness = still ? 1 : 1-Mathf.InverseLerp(.16f,.36f,now-validSince);
                gain = Mathf.MoveTowards(gain, valid ? freshness : 0, Time.unscaledDeltaTime*5);
                Shift(.007f*gain);
                if (state != 1 || pending || now < next || (still && valid)) return;
                next = now + .10f;
                int epoch = generation;
                float captured = now;
                var small = RenderTexture.GetTemporary(256,256,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                Graphics.Blit(source,small);
                pending = true;
                AsyncGPUReadback.Request(small,0,TextureFormat.RGBA32,request =>
                {
                    RenderTexture.ReleaseTemporary(small);
                    pending = false;
                    if (disposed || failed || epoch != generation) return;
                    if (request.hasError) { Fail(); return; }
                    try
                    {
                        request.GetData<byte>().CopyTo(input);
                        media.Estimate(input,reset);
                        sampled = captured;
                        submitted = epoch;
                        reset = false;
                    }
                    catch (Exception) { Fail(); }
                });
            }
            catch (Exception) { Fail(); }
        }
        public void Dispose()
        {
            disposed = true;
            if (left != null && right != null)
            {
                Shift(0);
                left.SetTexture("_StereoDepth",null);
                right.SetTexture("_StereoDepth",null);
            }
            if (map != null) UnityEngine.Object.Destroy(map);
            media?.CloseDepth();
        }
    }
}
