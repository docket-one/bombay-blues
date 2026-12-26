using System;
using System.Collections.Generic;
using CardboardXR.Stereo;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

namespace CardboardXR.Hands
{
    // One camera image for the hand models, with what's needed to place its joints in the world.
    public struct HandImage
    {
        public int Width;
        public int Height;
        // On the clock the image was stamped with (see CameraClock).
        public long TimestampNs;
        public Vector2 FocalLength;
        public Vector2 PrincipalPoint;
        // Which screen direction (x right, y up) the image's x (right) and y (down) axes point.
        public Vector2 XOnScreen;
        public Vector2 YOnScreen;
        // The camera's pose when the image was taken, in the XR Origin's space (x right, y up and z
        // forward on the screen).
        public Vector3 Position;
        public Quaternion Rotation;
    }

    // Where HandTracker's images come from: the AR session's camera in 6DoF (ArHandCamera), the phone's
    // camera opened directly in 3DoF (PhoneHandCamera). Images are RGBA, top row first.
    public interface IHandCamera
    {
        string Description { get; }
        // Once a frame while the hands run.
        void Tick();
        // The newest image not yet taken, copied into rgba (resized to fit).
        bool TryTake(ref NativeArray<byte> rgba, out HandImage image);
        void Stop();
    }

    // The phone's rear camera opened directly, for 3DoF, supplied by the platform (Bombay Blues'
    // Android one is Camera2 at a fixed 30 fps: BombayBlues/Platform/Android). Without one,
    // WebCamHandCameraDevice.
    public interface IHandCameraDevice : IDisposable
    {
        string Description { get; }
        // Null while it works; why there are no frames otherwise.
        string Error { get; }
        // Frames counted since it opened, for the status line.
        int FrameCount { get; }
        void Tick();
        // The newest frame if it's newer than afterNs: RGBA, top row first, in the sensor's own
        // orientation; intrinsics (fx, fy, cx, cy) in its pixels; how far it's turned clockwise from
        // upright on the screen, in degrees.
        bool TryTakeFrame(ref NativeArray<byte> rgba, long afterNs, out int width, out int height, out long timestampNs,
            out Vector4 intrinsics, out int rotation);
    }

    // Optional for a push-based camera that can skip unused conversions.
    public interface IIdleHandCamera
    {
        void DeferConversion(int milliseconds);
    }

    // Optional for a camera whose shutter can be kept short, so that quick hands don't smear: noisier and a little darker,
    // so only while hands are the controls.
    public interface IQuickHandCamera
    {
        void Quick(bool on);
    }

    public static class HandCameraDevices
    {
        // Set by a platform adapter before the hands start: the size and frame rate wanted.
        public static Func<Vector2Int, int, IHandCameraDevice> Factory;

        public static IHandCameraDevice Create(Vector2Int size, int fps) =>
            Factory?.Invoke(size, fps) ?? new WebCamHandCameraDevice(size, fps);

        internal static void Resize(ref NativeArray<byte> rgba, int length)
        {
            if (rgba.IsCreated && rgba.Length == length)
                return;
            if (rgba.IsCreated)
                rgba.Dispose();
            rgba = new NativeArray<byte>(length, Allocator.Persistent);
        }
    }

    // 6DoF: the AR session's camera images, each with the camera pose ARCore or ARKit had for it.
    public sealed class ArHandCamera : IHandCamera
    {
        const int k_PoseHistory = 30;
        // An image and a pose belong together if their timestamps are this close.
        const long k_PoseMatchNs = 1_000_000;
        // Poses up to this far apart can be interpolated between, for an image with no pose of its own.
        const long k_MaxPoseGapNs = 100_000_000;

        readonly ARCameraManager m_CameraManager;
        readonly ArPoseSource m_PoseSource;
        readonly Transform m_SessionRoot;
        long m_DisplayedNs;
        public bool AllowCameraRelative { get; set; }
        public uint CameraRelativeImages { get; private set; }

        public static bool CanUseDisplayedPose(bool room, bool tracking, long frame, long image) =>
            room && frame > 0 && image > 0 &&
            Math.Abs(frame - image) <= (tracking ? 35_000_000L : 50_000_000L);
        readonly int m_MaxWidth;
        readonly int m_AxesVariant;
        readonly List<ArPoseSource.Sample> m_Poses = new();
        Vector2 m_XOnScreen;
        Vector2 m_YOnScreen;
        bool m_HasAxes;
        long m_LastImageNs;
        bool m_Subscribed;

        // Images whose pose had to be interpolated, and that had none at all.
        public int InterpolatedPoses { get; set; }
        public int WithoutPose { get; set; }

        public ArHandCamera(ARCameraManager cameraManager, ArPoseSource poseSource, int maxWidth, Transform sessionRoot)
        {
            m_CameraManager = cameraManager;
            m_PoseSource = poseSource;
            m_SessionRoot = sessionRoot;
            m_MaxWidth = maxWidth;
            // The "handAxes" launch option (1 to 8) overrides how the camera image's axes lie on the screen.
            m_AxesVariant = LaunchOptions.GetInt("handAxes", 0);
        }

        public string Description { get; private set; } = "AR camera";

        public bool IsAvailable => m_CameraManager != null && m_CameraManager.enabled;

        public void Tick()
        {
            if (!m_Subscribed)
            {
                m_CameraManager.frameReceived += OnCameraFrame;
                m_Subscribed = true;
            }
            if (m_PoseSource.isActiveAndEnabled && m_PoseSource.TryGetLatest(out var pose) && pose.timestampNs != 0 &&
                (m_Poses.Count == 0 || m_Poses[^1].timestampNs != pose.timestampNs))
            {
                m_Poses.Add(pose);
                if (m_Poses.Count > k_PoseHistory)
                    m_Poses.RemoveAt(0);
            }
        }

        public void Stop()
        {
            if (m_Subscribed)
                m_CameraManager.frameReceived -= OnCameraFrame;
            m_Subscribed = false;
            m_Poses.Clear();
            m_DisplayedNs = 0;
            m_HasAxes = false;
        }

        void OnCameraFrame(ARCameraFrameEventArgs args)
        {
            m_DisplayedNs = args.timestampNs ?? 0;
            if (m_HasAxes || !args.displayMatrix.HasValue)
                return;
            if (m_AxesVariant is >= 1 and <= 8)
                HandGeometry.ImageAxesVariant(m_AxesVariant, out m_XOnScreen, out m_YOnScreen);
            else
                HandGeometry.ImageAxesOnScreen(args.displayMatrix.Value, out m_XOnScreen, out m_YOnScreen);
            m_HasAxes = true;
        }

        public bool TryTake(ref NativeArray<byte> rgba, out HandImage result)
        {
            result = default;
            if (!m_HasAxes || !m_CameraManager.TryAcquireLatestCpuImage(out var image))
                return false;
            using (image)
            {
                var timestampNs = (long)Math.Round(image.timestamp * 1e9);
                if (timestampNs == m_LastImageNs || !m_CameraManager.TryGetIntrinsics(out var intrinsics))
                    return false;
                // The CPU image can arrive after Tick but before ReadPose. Do
                // not permanently reject a frame just because its pose is late.
                if (!TryFindPose(timestampNs, out var pose))
                {
                    // Limit the camera-relative fallback to the displayed frame
                    // or its immediate neighbour. This never drives world anchors.
                    bool tracking = m_PoseSource.isActiveAndEnabled && m_PoseSource.TryGetLatest(out _);
                    if (!CanUseDisplayedPose(AllowCameraRelative, tracking, m_DisplayedNs, timestampNs))
                    {
                        WithoutPose++;
                        return false;
                    }
                    var camera = m_CameraManager.transform;
                    pose.position = m_SessionRoot.InverseTransformPoint(camera.position);
                    pose.rotation = Quaternion.Inverse(m_SessionRoot.rotation) * camera.rotation;
                    pose.timestampNs = timestampNs;
                    CameraRelativeImages++;
                }
                m_LastImageNs = timestampNs;
                var divisor = Mathf.Max(1, Mathf.CeilToInt(image.width / (float)m_MaxWidth));
                var size = new Vector2Int(image.width / divisor, image.height / divisor);
                HandCameraDevices.Resize(ref rgba, size.x * size.y * 4);
                image.Convert(new XRCpuImage.ConversionParams
                {
                    inputRect = new RectInt(0, 0, image.width, image.height),
                    outputDimensions = size,
                    outputFormat = TextureFormat.RGBA32,
                    // CPU images start at the top row, which the samplers expect.
                    transformation = XRCpuImage.Transformation.None,
                }, rgba);
                var scale = new Vector2((float)size.x / intrinsics.resolution.x, (float)size.y / intrinsics.resolution.y);
                result = new HandImage
                {
                    Width = size.x,
                    Height = size.y,
                    TimestampNs = timestampNs,
                    FocalLength = Vector2.Scale(intrinsics.focalLength, scale),
                    PrincipalPoint = Vector2.Scale(intrinsics.principalPoint, scale),
                    XOnScreen = m_XOnScreen,
                    YOnScreen = m_YOnScreen,
                    Position = pose.position,
                    Rotation = pose.rotation,
                };
                if (Description == "AR camera")
                    Description = $"AR camera {image.width}x{image.height} -> {size.x}x{size.y}, focal {intrinsics.focalLength:F1}, " +
                                  $"image x on screen {m_XOnScreen}, y {m_YOnScreen}" + (m_AxesVariant is >= 1 and <= 8 ? $" (handAxes {m_AxesVariant})" : "");
                return true;
            }
        }

        bool TryFindPose(long timestampNs, out ArPoseSource.Sample pose)
        {
            if (m_PoseSource.isActiveAndEnabled && m_PoseSource.TryGetLatest(out pose) &&
                pose.timestampNs > 0 && Math.Abs(pose.timestampNs - timestampNs) <= k_PoseMatchNs)
                return true;
            for (var i = m_Poses.Count - 1; i >= 0; i--)
            {
                if (Math.Abs(m_Poses[i].timestampNs - timestampNs) <= k_PoseMatchNs)
                {
                    pose = m_Poses[i];
                    return true;
                }
            }
            // ArPoseSource misses some images' poses; interpolate between the ones on either side.
            for (var i = m_Poses.Count - 1; i > 0; i--)
            {
                var before = m_Poses[i - 1];
                var after = m_Poses[i];
                if (before.timestampNs < timestampNs && timestampNs < after.timestampNs &&
                    after.timestampNs - before.timestampNs <= k_MaxPoseGapNs)
                {
                    var t = (float)((double)(timestampNs - before.timestampNs) / (after.timestampNs - before.timestampNs));
                    pose = new ArPoseSource.Sample
                    {
                        position = Vector3.Lerp(before.position, after.position, t),
                        rotation = Quaternion.Slerp(before.rotation, after.rotation, t),
                        timestampNs = timestampNs,
                    };
                    InterpolatedPoses++;
                    return true;
                }
            }
            pose = default;
            return false;
        }
    }

    // 3DoF: the phone's rear camera opened directly (no AR session), at a steady frame rate. Each image
    // is placed with the head's rotation at the moment it was taken, from a short history of the shown
    // head pose, and the camera's offset from the eyes (HeadPoseFusion.CameraFromEyes). If the camera
    // can't open (no permission yet), it tries again, less and less often.
    public sealed class PhoneHandCamera : IHandCamera
    {
        const float k_RetrySeconds = 1f;
        // A failure that only the user can clear (the camera permission was refused, another app holds
        // the camera) must not be retried once a second forever: after the first few tries, in case the
        // permission dialog is still up, the wait doubles up to this.
        const float k_MaxRetrySeconds = 30f;
        const int k_QuickRetries = 3;
        // A picture shows the world this long after its time stamp, on the clock of the poses kept here: it is stamped when the
        // sensor starts, and the head is noted a frame late. Measured on the Moto G57 from how the room moves across 1,358 pairs
        // of pictures against the gyroscope: they agree best at 0.05 s (0.93 to 0.95), and badly at 0 (0.46 to 0.63).
        const long k_SeenLaterNs = 50_000_000;
        const int k_History = 90;

        struct Sample
        {
            public long Ns;
            public Vector3 Position;
            public Quaternion Rotation;
        }

        readonly HeadPoseFusion m_Fusion;
        readonly Transform m_Origin;
        readonly Vector2Int m_Size;
        readonly int m_Fps;
        readonly List<Sample> m_History = new();
        IHandCameraDevice m_Device;
        float m_NextTry;
        float m_RetrySeconds = k_RetrySeconds;
        int m_Retries;
        long m_LastNs;
        string m_LastError;

        public PhoneHandCamera(HeadPoseFusion fusion, Transform origin, Vector2Int size, int fps)
        {
            m_Fusion = fusion;
            m_Origin = origin;
            m_Size = size;
            m_Fps = fps;
        }

        public string Description => m_Device?.Description ?? "phone camera (not open)";
        public string Error => m_Device?.Error ?? m_LastError;
        public int FrameCount => m_Device?.FrameCount ?? 0;
        // Whether pictures can be taken away from Unity's thread. Tick and Stop stay on it, and wait for one being taken.
        public bool OffThread => m_Device is IOffThread;
        readonly object m_Lock = new();

        // Leave enough time for a fresh Camera2 image plus the conversion before
        // the next detector deadline. Never postpone active landmark updates.
        public static int IdleDelay(float remainingSeconds, bool tracking) =>
            tracking ? 0 : Mathf.Clamp(Mathf.FloorToInt(remainingSeconds * 1000f) - 52, 0, 280);

        public void DeferIdleConversion(float remainingSeconds, bool tracking)
        {
            int delay = IdleDelay(remainingSeconds, tracking);
            if (delay > 0 && m_Device is IIdleHandCamera camera) camera.DeferConversion(delay);
        }

        public void Tick()
        {
            if (m_Device == null || m_Device.Error != null)
            {
                if (Time.unscaledTime < m_NextTry)
                    return;
                var hadError = m_Device?.Error;
                lock (m_Lock)
                {
                    m_Device?.Dispose();
                    m_Device = HandCameraDevices.Create(m_Size, m_Fps);
                }
                if (m_Device.Error != null)
                {
                    if (m_Device.Error != m_LastError)
                        Debug.LogWarning($"[Hands] Phone camera: {m_Device.Error}; trying again, waiting up to " +
                                         $"{k_MaxRetrySeconds:F0} s between tries while it keeps failing");
                    m_LastError = m_Device.Error;
                    m_Retries++;
                    if (m_Retries > k_QuickRetries)
                        m_RetrySeconds = Mathf.Min(m_RetrySeconds * 2f, k_MaxRetrySeconds);
                    m_NextTry = Time.unscaledTime + m_RetrySeconds;
                    return;
                }
                m_LastError = null;
                m_Retries = 0;
                m_RetrySeconds = k_RetrySeconds;
                m_NextTry = Time.unscaledTime + k_RetrySeconds;
                Debug.Log($"[Hands] Phone camera open{(hadError != null ? " after " + hadError : "")}: {m_Device.Description}");
            }
            m_Device.Tick();
            if (m_Device is IQuickHandCamera camera) camera.Quick(PowerBudget.HandsFirst);

            // The head as shown this frame: predicted ahead to when it's displayed.
            var head = m_Fusion.transform;
            var ns = Now() + (long)(m_Fusion.PredictionSeconds * 1e9);
            var rotation = Quaternion.Inverse(m_Origin.rotation) * head.rotation;
            var position = m_Origin.InverseTransformPoint(head.position) + rotation * m_Fusion.CameraFromEyes;
            lock (m_Lock)
            {
                m_History.Add(new Sample { Ns = ns, Position = position, Rotation = rotation });
                if (m_History.Count > k_History)
                    m_History.RemoveAt(0);
            }
        }

        public bool TryTake(ref NativeArray<byte> rgba, out HandImage image)
        {
            lock (m_Lock)
                return Take(ref rgba, out image);
        }

        bool Take(ref NativeArray<byte> rgba, out HandImage image)
        {
            image = default;
            if (m_Device == null || m_Device.Error != null || m_History.Count == 0)
                return false;
            if (!m_Device.TryTakeFrame(ref rgba, m_LastNs, out var width, out var height, out var ns, out var k, out var turned))
                return false;
            m_LastNs = ns;
            var upsideDown = Mathf.RoundToInt(turned / 90f) % 4 == 2;
            var pose = PoseAt(ns + k_SeenLaterNs);
            image = new HandImage
            {
                Width = width,
                Height = height,
                TimestampNs = ns,
                FocalLength = new Vector2(k.x, k.y),
                PrincipalPoint = new Vector2(k.z, k.w),
                XOnScreen = upsideDown ? Vector2.left : Vector2.right,
                YOnScreen = upsideDown ? Vector2.up : Vector2.down,
                Position = pose.Position,
                Rotation = pose.Rotation,
            };
            return true;
        }

        public void Stop()
        {
            lock (m_Lock)
            {
                m_Device?.Dispose();
                m_Device = null;
                m_History.Clear();
            }
            m_NextTry = 0f;
            m_Retries = 0;
            m_RetrySeconds = k_RetrySeconds;
        }

        static long Now()
        {
            var ns = NativeImu.NowNs();
            return ns != 0 ? ns : CameraClock.SystemNowNs();
        }

        Sample PoseAt(long ns)
        {
            if (ns <= m_History[0].Ns)
                return m_History[0];
            for (var i = m_History.Count - 1; i > 0; i--)
            {
                var before = m_History[i - 1];
                var after = m_History[i];
                if (ns < before.Ns || ns > after.Ns)
                    continue;
                var t = after.Ns == before.Ns ? 1f : (float)((double)(ns - before.Ns) / (after.Ns - before.Ns));
                return new Sample
                {
                    Ns = ns,
                    Position = Vector3.Lerp(before.Position, after.Position, t),
                    Rotation = Quaternion.Slerp(before.Rotation, after.Rotation, t),
                };
            }
            return m_History[^1];
        }
    }

    // The phone camera through Unity's WebCamTexture, for the Editor and for platforms whose own camera
    // isn't written yet (iOS until its Swift adapter). WebCamTexture can't hold the frame rate in dim
    // light, and its frames carry no capture time, so they're stamped as they arrive.
    public sealed class WebCamHandCameraDevice : IHandCameraDevice
    {
        // A 4:3 rear camera's view, for its intrinsics.
        const float k_HorizontalDegrees = 64f;

        readonly WebCamTexture m_Camera;
        NativeArray<byte> m_Latest;
        int m_Width, m_Height;
        long m_LatestNs;
        bool m_ReadbackInFlight;
        bool m_AsyncReadback = true;
        bool m_CheckedFormat;
        Color32[] m_Pixels;

        public WebCamHandCameraDevice(Vector2Int size, int fps)
        {
            string name = null;
            foreach (var device in WebCamTexture.devices)
            {
                if (!device.isFrontFacing)
                {
                    name = device.name;
                    break;
                }
            }
            if (name == null)
            {
                Error = "no rear camera";
                return;
            }
            m_Camera = new WebCamTexture(name, size.x, size.y, fps);
            m_Camera.Play();
            Description = $"WebCamTexture {name}, asked for {size.x}x{size.y} at {fps} fps";
        }

        public string Description { get; } = "WebCamTexture";
        public string Error { get; }
        public int FrameCount { get; private set; }

        public void Tick()
        {
            if (m_Camera == null || !m_Camera.didUpdateThisFrame || m_Camera.width < 32)
                return;
            if (!m_CheckedFormat)
            {
                m_CheckedFormat = true;
                m_AsyncReadback = SystemInfo.IsFormatSupported(m_Camera.graphicsFormat, GraphicsFormatUsage.ReadPixels);
            }
            if (m_AsyncReadback)
            {
                if (m_ReadbackInFlight)
                    return;
                m_ReadbackInFlight = true;
                AsyncGPUReadback.Request(m_Camera, 0, TextureFormat.RGBA32, request =>
                {
                    m_ReadbackInFlight = false;
                    if (request.hasError)
                    {
                        m_AsyncReadback = false;
                        return;
                    }
                    Store(request.GetData<Color32>(), request.width, request.height);
                });
            }
            else
            {
                if (m_Pixels == null || m_Pixels.Length != m_Camera.width * m_Camera.height)
                    m_Pixels = new Color32[m_Camera.width * m_Camera.height];
                m_Camera.GetPixels32(m_Pixels);
                using var pixels = new NativeArray<Color32>(m_Pixels, Allocator.Temp);
                Store(pixels, m_Camera.width, m_Camera.height);
            }
        }

        // Both readbacks give the bottom row first, so rows are turned over.
        void Store(NativeArray<Color32> source, int width, int height)
        {
            if (m_Camera == null)
                return;
            HandCameraDevices.Resize(ref m_Latest, width * height * 4);
            var pixels = m_Latest.Reinterpret<Color32>(1);
            for (var y = 0; y < height; y++)
                NativeArray<Color32>.Copy(source, (height - 1 - y) * width, pixels, y * width, width);
            m_Width = width;
            m_Height = height;
            var now = NativeImu.NowNs();
            m_LatestNs = now != 0 ? now : CameraClock.SystemNowNs();
            FrameCount++;
        }

        public bool TryTakeFrame(ref NativeArray<byte> rgba, long afterNs, out int width, out int height, out long timestampNs,
            out Vector4 intrinsics, out int rotation)
        {
            width = m_Width;
            height = m_Height;
            timestampNs = m_LatestNs;
            rotation = m_Camera != null ? Mathf.RoundToInt(m_Camera.videoRotationAngle) : 0;
            var focal = width / 2f / Mathf.Tan(k_HorizontalDegrees * 0.5f * Mathf.Deg2Rad);
            intrinsics = new Vector4(focal, focal, width / 2f, height / 2f);
            if (!m_Latest.IsCreated || m_LatestNs <= afterNs)
                return false;
            HandCameraDevices.Resize(ref rgba, m_Latest.Length);
            NativeArray<byte>.Copy(m_Latest, rgba);
            return true;
        }

        public void Dispose()
        {
            if (m_Camera != null)
            {
                m_Camera.Stop();
                UnityEngine.Object.Destroy(m_Camera);
            }
            if (m_Latest.IsCreated)
                m_Latest.Dispose();
        }
    }
}
