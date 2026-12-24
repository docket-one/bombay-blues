using System;
using BombayBlues.Platform;
using UnityEngine;
using UnityEngine.Rendering;

namespace BombayBlues.Experiences
{
    // The rendered picture never waits for inference. Each depth map belongs to an older picture, so
    // BBImmersiveFollow finds what has moved since and carries the depth along. A cut drops to flat at once.
    sealed class ImmersiveDepth : IDisposable
    {
        readonly IVisualMedia media;
        readonly Material left, right;
        readonly byte[] input = new byte[256*256*4];
        readonly Material follow;
        Texture2D map;
        // Small copies: the picture now, the one being estimated, the one the depth belongs to; that depth; the results.
        RenderTexture now256, asked, key, coarse, motion, words;
        RenderTexture[] keyDepth, carried;
        long drawn = -1;
        float followed;
        bool fresh = true;
        int generation, submitted = -1;
        float next, sampled, validSince, gain;
        bool pending, reset = true, disposed, valid, failed, wasStill;
        public bool Failed => failed;

        public ImmersiveDepth(IVisualMedia media, Material left, Material right)
        {
            this.media = media;
            this.left = left;
            this.right = right;
            follow = new Material(left.shader) { name = "Immersive follow" };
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
            reset = fresh = true;
            drawn = -1;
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
        // frame: which picture this is, so a 24-a-second film is followed 24 times a second and not 60.
        public void Tick(Texture source, bool still, long frame) => Tick(source, still, frame, Time.unscaledTime, Time.unscaledDeltaTime);

        // The clock is passed in so the moving-edge test can run it frame by frame.
        internal void Tick(Texture source, bool still, long frame, float now, float elapsed)
        {
            if (failed || disposed || source == null) return;
            if (media == null || !SystemInfo.supportsAsyncGPUReadback) { Fail(); return; }
            try
            {
                // A paused frame can differ from the last moving sample. Discard any
                // in-flight result, then take one fresh sample for the paused picture.
                if (still && !wasStill) Reset();
                wasStill = still;
                int state = media.DepthState;
                if (state < 0) { Fail(); return; }
                if (state == 3)
                {
                    if (map == null)
                    {
                        map = new Texture2D(256,256,TextureFormat.RGBA32,false,true)
                            { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                        Prepare();
                    }
                    media.Receive(map);
                    valid = submitted == generation;
                    if (valid) NewKey();
                    validSince = sampled;
                    state = 1;
                }
                if (valid && frame != drawn) { drawn = frame; Follow(source, now); }
                // Motion can be followed for a while, but not for ever if the phone stalls.
                float freshness = still ? 1 : 1-Mathf.InverseLerp(.7f,1.1f,now-validSince);
                gain = Mathf.MoveTowards(gain, valid ? freshness : 0, elapsed*5);
                Shift(.007f*gain);
                if (state != 1 || pending || now < next || (still && valid)) return;
                next = now + .10f;
                int epoch = generation;
                float captured = now;
                if (asked == null) asked = Small(256,RenderTextureFormat.ARGB32,true);
                Graphics.Blit(source,asked);
                pending = true;
                AsyncGPUReadback.Request(asked,0,TextureFormat.RGBA32,request =>
                {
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
        static RenderTexture Small(int size, RenderTextureFormat format, bool mips)
        {
            var made = new RenderTexture(size,size,0,format,format == RenderTextureFormat.ARGB32 ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear)
                { useMipMap = mips, autoGenerateMips = mips, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "Immersive" };
            made.Create();
            return made;
        }
        void Prepare()
        {
            now256 = Small(256,RenderTextureFormat.ARGB32,true);
            key = Small(256,RenderTextureFormat.ARGB32,true);
            coarse = Small(64,RenderTextureFormat.ARGBHalf,false);
            motion = Small(128,RenderTextureFormat.ARGBHalf,true);
            words = Small(64,RenderTextureFormat.R8,false);
            keyDepth = new[] { Small(256,RenderTextureFormat.ARGBHalf,false), Small(256,RenderTextureFormat.ARGBHalf,false) };
            carried = new[] { Small(256,RenderTextureFormat.ARGBHalf,false), Small(256,RenderTextureFormat.ARGBHalf,false) };
        }
        void Pass(string name, RenderTexture target) => Graphics.Blit(null,target,follow,follow.FindPass(name));
        void Motion(Texture picture, Texture from)
        {
            follow.SetTexture("_Now",picture);
            follow.SetTexture("_Key",from);
            Pass("CoarseMotion",coarse);
            follow.SetTexture("_Coarse",coarse);
            Pass("FineMotion",motion);
            follow.SetTexture("_Motion",motion);
        }
        // Takes the newest estimate as the key, steadied by what the last one said about the same things.
        void NewKey()
        {
            Motion(asked,key);
            follow.SetTexture("_Before",keyDepth[0]);
            follow.SetTexture("_Key",asked);
            follow.SetTexture("_KeyDepth",map);
            follow.SetVector("_Follow",new Vector4(0,1,fresh ? 1 : 0,0));
            Pass("Settle",keyDepth[1]);
            (keyDepth[0],keyDepth[1]) = (keyDepth[1],keyDepth[0]);
            (key,asked) = (asked,key);
            drawn = -1;
        }
        void Follow(Texture source, float now)
        {
            Graphics.Blit(source,now256);
            Motion(now256,key);
            Graphics.Blit(source,words,follow,follow.FindPass("FindWords"));
            follow.SetTexture("_Words",words);
            follow.SetTexture("_KeyDepth",keyDepth[0]);
            follow.SetTexture("_Before",carried[0]);
            follow.SetVector("_Follow",new Vector4(Mathf.Clamp(now-followed,0,.1f),0,fresh ? 1 : 0,0));
            Pass("Carry",carried[1]);
            (carried[0],carried[1]) = (carried[1],carried[0]);
            left.SetTexture("_StereoDepth",carried[0]);
            right.SetTexture("_StereoDepth",carried[0]);
            followed = now;
            fresh = false;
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
            void Drop(UnityEngine.Object made)
            {
                if (made is RenderTexture target) target.Release();
                if (made == null) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(made);
                else UnityEngine.Object.DestroyImmediate(made);
            }
            Drop(map); Drop(follow); Drop(now256); Drop(asked); Drop(key); Drop(coarse); Drop(motion); Drop(words);
            if (keyDepth != null) foreach (var made in keyDepth) Drop(made);
            if (carried != null) foreach (var made in carried) Drop(made);
            media?.CloseDepth();
        }
    }
}
