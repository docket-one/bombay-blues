using System;
using System.Collections.Generic;
using System.Diagnostics;
using CardboardXR.Stereo;
using Unity.Collections;
using Unity.InferenceEngine;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using Debug = UnityEngine.Debug;

namespace CardboardXR.Hands
{
    // Tracks up to two hands in the rear camera's images with MediaPipe's BlazeHand models, in 3DoF and 6DoF
    // alike: in 6DoF the images are the AR session's (ArHandCamera), in 3DoF the phone camera opened
    // directly at a steady 30 fps (PhoneHandCamera). The models run where the platform runs them fastest
    // (HandModelRunners: LiteRT's GPU delegate on Android, 11 ms a run on the G57). As in MediaPipe,
    // each image's landmarks give the next image's region for that hand, and the palm detector only
    // looks for hands not yet followed: often while none is (m_SearchInterval), less often for a second
    // one (m_SecondHandInterval). Each hand (TrackedHand) has its own landmarker, so the two run side
    // by side on their own threads, and the detector alongside them; a hand the detector finds is
    // followed from the next image. Hands[] holds both; Primary is the one held longest, which drives
    // the cursor, and the single-hand properties below are its. Results take a few frames to come back and rendering never waits
    // for them. The 21 joints are placed in 3D (see HandGeometry) with the camera pose for their
    // image, and into the world through this XR Origin. Put it on the XR Origin. On switching to 6DoF
    // the phone camera is let go at once (ModeChanging) so the AR session can open it; on switching
    // back it's opened again k_HandoffSeconds later, since it can come up silent if reopened at once.
    // The joints and the hand's depth are smoothed with One Euro filters, and every frame the joints
    // are moved on by the palm's speed for the time since their image (see PredictJoints), which makes up
    // for most of the camera's and the models' delay and keeps them moving between results. It runs
    // before HandSubsystemFeed and Bombay Blues' input (BBHandCursor, BBHandPinch, BBGestures,
    // BBGrabber), which use them. To keep the phone cool, the models don't run on every
    // image: the palm detector runs at most every m_SearchInterval while no hand is tracked, and every
    // m_SecondHandInterval while one is. While one is, m_TrackInterval can hold the landmarker
    // back too, with prediction filling in between; by default it runs on every image, since at 10 a
    // second tracking felt laggy. Tracking pauses at the start of a RoomBoundary room scan, which
    // leaves the CPU to ARCore's plane finding; the hand isn't needed then. Logs [Hands]. The
    // "handAxes" launch option (1 to 8) overrides how the AR camera image's axes lie on the screen.
    [DefaultExecutionOrder(-120)]
    public class HandTracker : MonoBehaviour
    {
        const int k_LandmarkerSize = 224;
        // The models' outputs, by name: the detector's boxes and scores, and the landmarker's
        // landmarks in crop pixels, hand presence, handedness and landmarks in meters. Found by name
        // because ONNX and LiteRT (.tflite) imports can list them in different orders; the index is
        // the ONNX order, used if the name isn't there.
        static readonly (string name, int index) k_BoxesOutput = ("Identity", 0);
        static readonly (string name, int index) k_ScoresOutput = ("Identity_1", 1);
        static readonly (string name, int index) k_LandmarksOutput = ("Identity", 0);
        static readonly (string name, int index) k_PresenceOutput = ("Identity_1", 1);
        static readonly (string name, int index) k_HandednessOutput = ("Identity_2", 2);
        static readonly (string name, int index) k_MetricOutput = ("Identity_3", 3);
        const float k_StatusSeconds = 5f;
        const float k_HandoffSeconds = 1f;
        // A fit closer than this, in meters, is wrong: the hand would fill the image.
        const float k_MinHandDistance = 0.05f;
        // Consecutive results whose distances differ by more than this ratio are logged.
        const float k_JumpRatio = 1.3f;
        // The palm's size in 3D (see HandGeometry.PalmSize) for a typical adult hand, in meters, and
        // the range the user's can be learned within.
        const float k_TypicalPalmSize = 0.055f;
        const float k_MinPalmSize = 0.04f;
        const float k_MaxPalmSize = 0.075f;
        // How much of each well-fitting shape's palm size goes into the learned size.
        const float k_PalmSizeRate = 0.02f;
        // Measured depth teaches the palm size only from this far out, in meters. Against a ruler,
        // the iPhone 15 Pro's LiDAR read 30 cm at 30 cm but 16.7 cm at 15 cm.
        const float k_MinCalibrationDepth = 0.25f;
        // And only within arm's reach: the first test's first "hand" was 1.1 m away, a false detection.
        const float k_MaxCalibrationDepth = 0.7f;
        // A hand the palm detector first finds farther than this from the camera, in meters, isn't
        // taken: in testing it kept finding "hands" 0.9 to 1.7 m away. Only when
        // first found, though. Distance alone can't tell them from the real hand, which at full
        // stretch, the phone held at the chest, was measured 1.03 m away. What does is how they
        // arrive: a stray appears far away, and the real hand gets there by being followed outward.
        const float k_MaxReach = 0.8f;
        // A depth sensor sees the hand's skin; the fit places its joints, about this far inside.
        const float k_SkinToJoints = 0.01f;
        // Shapes that miss their landmarks by more than this, in pixels, are replaced by the last good
        // one; by less than k_GoodFitError they teach the palm size from the model's own estimates
        // (measured depth has its own, k_CalibrationFitError). The model's shape collapses when the
        // hand is edge-on or pinching.
        const float k_MaxFitError = 25f;
        const float k_GoodFitError = 10f;
        // Measured depth teaches the palm size from fits closer than this, in pixels: looser than
        // k_GoodFitError, which left it untaught. Holding still at 30 cm, one hand fitted at 7-10 px
        // and calibrated in 5 s; the same hold angled differently fitted at 12-13 px, so only 12
        // results qualified and the palm stayed 11% off. Those rougher fits still agreed closely
        // (1.14-1.18x) and implied a palm within 5% of the finer ones'.
        const float k_CalibrationFitError = 15f;
        // One Euro filter settings: the cutoff in Hz when still, and how much it rises per m/s.
        const float k_JointMinCutoff = 1.5f;
        const float k_JointBeta = 8f;
        const float k_DepthMinCutoff = 1f;
        const float k_DepthBeta = 4f;
        // The joints are moved on by this share of their speed times the time since their image, for
        // up to k_MaxPredictionSeconds; less than all of it, so they don't overshoot when the hand stops.
        const float k_PredictionGain = 0.6f;
        const float k_MaxPredictionSeconds = 0.10f;
        // Results further apart than this, in seconds, don't give a speed.
        const double k_MaxSpeedGapSeconds = 0.2;
        readonly LowLightInput m_DetectorFilter = new(PalmDecoder.InputSize);

        [SerializeField] HeadPoseFusion m_Fusion;
        [SerializeField] ArPoseSource m_PoseSource;
        [SerializeField] ARCameraManager m_CameraManager;
        [Tooltip("Environment depth, measured at the palm to learn the hand's real size. Only turned on " +
                 "where the depth comes from a sensor.")]
        [SerializeField] AROcclusionManager m_Occlusion;
        [Tooltip("Optional: tracking pauses while it scans for surfaces.")]
        [SerializeField] RoomBoundary m_Room;
        [SerializeField] ModelAsset m_Detector;
        [SerializeField] ModelAsset m_Landmarker;
        [Tooltip("Camera images are scaled down to at most this width for the models.")]
        [SerializeField] int m_MaxImageWidth = 640;
        [Tooltip("The phone camera's size and frame rate in 3DoF.")]
        [SerializeField] Vector2Int m_PhoneCameraSize = new(640, 480);
        [SerializeField] int m_PhoneCameraFps = 30;
        [Tooltip("While no hand is tracked, the palm detector runs at most this often, in seconds. A raised " +
                 "hand is found within about this long: 0.5 s felt like the hand being ignored.")]
        [SerializeField] float m_SearchInterval = 0.15f;
        [Tooltip("While one hand is tracked, the palm detector looks for the other at most this often, in seconds.")]
        [SerializeField] float m_SecondHandInterval = 0.3f;
        [Tooltip("How many hands to follow at once: 1 or 2.")]
        [SerializeField, Range(1, 2)] int m_MaxHands = 2;
        [Tooltip("While a hand is tracked, the landmarker runs at most this often, in seconds; 0 runs it on every image.")]
        [SerializeField] float m_TrackInterval;
        [SerializeField, Range(0f, 1f)] float m_MinPalmScore = 0.5f;
        [SerializeField, Range(0f, 1f)] float m_MinHandPresence = 0.5f;
        // A tracked hand rides through up to k_MaxWeakResults results in a row scoring at least
        // k_KeepPresence (but under m_MinHandPresence), keeping its region and its predicted joints: on
        // the G57 a single weak result dropped a hand in plain view every few seconds, and finding it
        // again took 0.3-0.8 s, which read as the hand being recognised late (founder, 9 Dec).
        const float k_KeepPresence = 0.2f;
        const int k_MaxWeakResults = 4, k_MaxEmptyResults = 3;
        // After a hand is lost, the detector looks on every image for this long, so a hand that is still
        // there is found again within a frame or two instead of the next m_SearchInterval.
        const float k_FastSearchSeconds = 1f;
        float m_FastSearchUntil = float.NegativeInfinity;
        const float k_AgainPalmScore = 0.2f;

        // Both hands, tracked or not.
        public TrackedHand[] Hands { get; } =
        {
            new(0, k_JointMinCutoff, k_JointBeta, k_DepthMinCutoff, k_DepthBeta),
            new(1, k_JointMinCutoff, k_JointBeta, k_DepthMinCutoff, k_DepthBeta),
        };

        // The hand that drives the cursor: the one tracked longest (when it goes, the other takes over).
        public TrackedHand Primary => Hands[m_Primary];

        // How many hands are tracked now.
        public int TrackedCount => (Hands[0].IsTracking ? 1 : 0) + (Hands.Length > 1 && Hands[1].IsTracking ? 1 : 0);

        // The primary hand's state, for everything that follows one hand.
        public bool IsTracking => Primary.IsTracking;
        public Vector3[] Joints => Primary.Joints;
        public float HandDistance => Primary.HandDistance;
        public float PinchDistance => Primary.PinchDistance;
        public Vector3 PinchPoint => Primary.PinchPoint;
        public float PinchRatio => Primary.PinchRatio;
        public float Presence => Primary.Presence;
        public bool ShapeFits => Primary.ShapeFits;
        public float HandednessScore => Primary.HandednessScore;
        public IReadOnlyList<Vector2> ImageLandmarks => Primary.ImageLandmarks;
        public float EdgeDistance => Primary.EdgeDistance;

        // Goes up with each result placed for either hand, and when the primary hand changes.
        public int ResultCount { get; private set; }

        int m_Primary;
        float m_PrimaryLostAt = -1f;
        const float k_PrimaryLostSeconds = 0.5f;

        IHandModelRunner m_DetectorRunner;
        ArHandCamera m_ArCamera;
        PhoneHandCamera m_PhoneCamera;
        IHandCamera m_Camera;
        float m_ThreeDofSince;
        // The outputs' indices in the loaded models.
        int m_BoxesIndex;
        int m_ScoresIndex;
        float[] m_DetectorPixels;
        float[] m_Boxes;
        float[] m_Scores;
        readonly Palm[] m_Palms = new Palm[2];
        Vector2[] m_Anchors;

        NativeArray<byte> m_Image;
        int m_ImageWidth;
        int m_ImageHeight;
        Vector2 m_FocalLength;
        Vector2 m_PrincipalPoint;
        bool m_Running;
        bool m_LoopActive;
        bool m_WasPaused;
        // When the palm detector may next look for a hand, and the landmarkers next run.
        float m_NextSearch, m_TwoAt = float.NegativeInfinity, m_SearchedAt = float.NegativeInfinity;
        float m_NextTrack;
        // Results dropped because two hands had become one (both following the same hand).
        int m_Merged;

        // Whether tracking is paused while the room is scanned, leaving the CPU to plane detection
        // (RoomBoundary.PausesHands).
        public bool IsPaused => m_Room != null && m_Room.PausesHands;

        // Screen directions of the camera image's x and y axes.
        Vector2 m_ImageXOnScreen;
        Vector2 m_ImageYOnScreen;
        string m_LoggedCamera;

        readonly Vector3[] m_MetricLandmarks = new Vector3[HandGeometry.JointCount];
        // The user's palm size in 3D, in meters, learned from shapes that fit well.
        float m_PalmSize = k_TypicalPalmSize;
        // Each hand's joints move on by its palm's speed (TrackedHand.HandSpeed). Each joint once had
        // its own, and a pinch's fingertips, hiding each other, jump in the image: their speeds doubled
        // the jitter the eye saw while pinching on the iPhone, 25-38 mm a step against 13-17 held. The
        // palm is what the fit locks on to, and a hand dragging something moves mostly as one piece.
        // Tells how old a camera image is. The camera shares the native sensors' clock on Android
        // and stamps on the system clock on iOS, where there are no native sensors; this works out
        // which from the first result rather than assuming a platform.
        readonly CameraClock m_CameraClock = new("[Hands]", "the native sensors' clock");
        // Measured depth at the palm, which teaches the palm size that scales the hand's estimated
        // depth, joints and pinch (see MeasureDepth).
        readonly DepthSampler m_DepthSampler = new();
        bool m_UseDepth;
        bool m_LoggedDepth;
        // Measured over estimated palm depth, split at 20 cm, inside which the LiDAR reads long.
        readonly List<float> m_NearDepthRatios = new();
        readonly List<float> m_FarDepthRatios = new();
        int m_DepthNoPixels;
        int m_DepthCalibrations;
        int m_ImplausibleDepths;
        // Whether measured depth has taken over teaching the palm size.
        bool m_PalmFromDepth;
        // Results dropped as too far away to be the user's hand, and whether the last one was, so
        // each run of them is logged once.
        int m_OutOfReach;
        bool m_DroppingStray;
        // The fingertip's steps as each result arrives, shown and without prediction (see MeasureJump).
        double m_ShownDepthJumps, m_ShownAcrossJumps, m_HeldDepthJumps, m_HeldAcrossJumps, m_ShownPalmJumps, m_HeldPalmJumps;
        int m_Jumps;
        readonly Vector3[] m_CameraJoints = new Vector3[HandGeometry.JointCount];

        // Statistics for the [Hands] status line.
        // Counts usable AR images, independently of whether anyone is holding up a hand.
        public event System.Action<NativeArray<byte>,int,int,bool> ViewerFrame;
        public uint ArImageCount { get; private set; }
        public uint CameraRelativeImages => m_ArCamera?.CameraRelativeImages ?? 0;
        int m_Images;
        int m_Results;
        int m_Detections;
        int m_Losses;
        int m_PhoneFrames;
        double m_SampleMs;
        double m_DetectMs;
        double m_LandmarkMs;
        float m_PresenceSum;
        float m_Handedness;
        // Images with two hands placed, for the status line.
        int m_TwoHandImages;
        int m_LandmarkerRuns, m_Beside;
        float m_NearestHand = float.PositiveInfinity;
        float m_FarthestHand;
        int m_Fits;
        int m_BadFits;
        int m_RejectedFits;
        float m_ClosestPinch = float.PositiveInfinity;
        float m_WidestPinch;
        // How old results are when they arrive, and how far ahead they're predicted, in seconds.
        double m_ResultAgeSum;
        int m_ResultAges;
        double m_LeadSum;
        int m_Leads;
        float m_FitErrorSum;
        float m_StatusStart;

        // Which camera the images come from now, for the log.
        public string CameraDescription => m_Camera?.Description ?? "none";

        void Awake()
        {
            m_ArCamera = new ArHandCamera(m_CameraManager, m_PoseSource, m_MaxImageWidth, transform);
            m_PhoneCamera = new PhoneHandCamera(m_Fusion, transform, m_PhoneCameraSize, m_PhoneCameraFps);
        }

        void OnEnable()
        {
            // The models are the largest part of the app's heat, so their rate is a launch option:
            // "handHz 10" runs the landmarker at most ten times a second, 0 on every image.
            var handHz = LaunchOptions.GetInt("handHz", 0);
            if (handHz > 0)
                m_TrackInterval = 1f / handHz;
            m_Fusion.ModeChanging += OnModeChanging;
            m_ThreeDofSince = Time.unscaledTime - k_HandoffSeconds;
            // Only on iOS for now, where environment depth comes from the Pro models' LiDAR. ARCore
            // offers it through the same API, but a Pixel 9 Pro has no depth sensor, so its depth is
            // inferred from motion, which assumes a still scene and can't follow a moving hand, and
            // costs heat the hand models already strain.
            m_UseDepth = m_Occlusion != null && Application.platform == RuntimePlatform.IPhonePlayer;
            if (m_UseDepth)
                m_Occlusion.enabled = true;
            m_StatusStart = Time.unscaledTime;
            m_Running = true;
            if (!m_LoopActive)
                RunLoop();
        }

        void OnDisable()
        {
            m_Running = false;
            m_Fusion.ModeChanging -= OnModeChanging;
            if (m_Occlusion != null)
                m_Occlusion.enabled = false;
            UseCamera(null);
            LoseAll();
        }

        // The AR session is about to open the camera: the phone camera lets go of it first.
        void OnModeChanging(HeadPoseFusion.Mode next)
        {
            if (next == HeadPoseFusion.Mode.SixDof)
                UseCamera(null);
            else
                m_ThreeDofSince = Time.unscaledTime;
        }

        void UseCamera(IHandCamera camera)
        {
            if (m_Camera == camera)
                return;
            m_Camera?.Stop();
            m_Camera = camera;
            LoseAll();
        }

        void Update()
        {
            // The AR camera's images in 6DoF; the phone camera in 3DoF, once the AR session has let go of it.
            IHandCamera wanted = null;
            if (m_Fusion.CurrentMode == HeadPoseFusion.Mode.SixDof)
            {
                if (m_ArCamera.IsAvailable)
                    wanted = m_ArCamera;
            }
            else if (Time.unscaledTime - m_ThreeDofSince >= k_HandoffSeconds)
            {
                wanted = m_PhoneCamera;
            }
            m_ArCamera.AllowCameraRelative = m_Fusion.EyesAtCamera;
            UseCamera(wanted);
            m_Camera?.Tick();
            if (TrackedCount > 0)
                PowerBudget.HandSeen();
            var paused = IsPaused;
            if (paused != m_WasPaused)
            {
                m_WasPaused = paused;
                Debug.Log(paused ? "[Hands] Paused while the room is scanned" : "[Hands] Resumed after the scan");
            }
            foreach (var hand in Hands)
                PredictJoints(hand);
            UpdatePrimary();
            LogStatus();
        }

        // Makes a tracked hand the primary one: the cursor's arbiter (BBHandArbiter) hands the cursor to
        // the hand that pinched last.
        public void SetPrimary(int index)
        {
            if (index == m_Primary || index < 0 || index >= m_MaxHands || !Hands[index].IsTracking)
                return;
            m_Primary = index;
            ResultCount++;
        }

        // The primary hand stays the cursor's while it's tracked. Once it has been gone
        // k_PrimaryLostSeconds (design.md 6, interaction.lostHandMs: a brief miss keeps the cursor
        // where it was) and the other is tracked, the other takes over, and ResultCount moves so readers
        // see a new hand.
        void UpdatePrimary()
        {
            if (Hands[m_Primary].IsTracking)
            {
                m_PrimaryLostAt = -1f;
                return;
            }
            if (m_PrimaryLostAt < 0f)
                m_PrimaryLostAt = Time.unscaledTime;
            var other = 1 - m_Primary;
            if (m_MaxHands > 1 && Hands[other].IsTracking && Time.unscaledTime - m_PrimaryLostAt >= k_PrimaryLostSeconds)
            {
                m_Primary = other;
                m_PrimaryLostAt = -1f;
                ResultCount++;
            }
        }

        // Moves the latest result's joints on by the hand's speed for the time since their image, so
        // they keep up with the hand between results and make up for most of the delay. Only where the
        // image timestamps' clock can be read.
        void PredictJoints(TrackedHand hand)
        {
            if (!hand.IsTracking)
                return;
            var lead = 0f;
            if (TryGetImageAge(hand.ResultImageNs, out var sinceImage))
            {
                // Where the hands are the controls, being late is worse than going a little too far.
                lead = PowerBudget.HandsFirst ? Mathf.Clamp((float)sinceImage, 0f, 0.15f) * 0.75f : Mathf.Clamp((float)sinceImage, 0f, k_MaxPredictionSeconds) * k_PredictionGain;
                if (hand.WeakResults>0) lead=0;
                m_LeadSum += hand.HandSpeed.sqrMagnitude > 1e-8f ? lead : 0;
                m_Leads++;
            }
            for (var i = 0; i < HandGeometry.JointCount; i++)
                hand.Joints[i] = hand.ResultJoints[i] + hand.HandSpeed * lead;
        }

        // How far the index fingertip jumps as each result replaces the last: as shown, with
        // prediction, and as it would with the last result simply held. Each result is a step the eye
        // sees, 20-30 times a second, so these are the jitter. Split along the line from the eyes,
        // where the depth and palm size move it, and across it, where the landmarks do. If prediction
        // makes the steps larger it's adding jitter; if they're alike, the tracking is the source.
        // The palm's middle too, which a ray aimed from the knuckles would follow instead: while
        // pinching, the fingertips hide each other and jump, and the palm doesn't.
        void MeasureJump(Vector3 shownBefore, Vector3 shownAfter, Vector3 heldBefore, Vector3 heldAfter,
            Vector3 shownPalmBefore, Vector3 shownPalmAfter, Vector3 heldPalmBefore, Vector3 heldPalmAfter)
        {
            var along = (heldAfter - m_Fusion.transform.position).normalized;
            Accumulate(shownAfter - shownBefore, along, ref m_ShownDepthJumps, ref m_ShownAcrossJumps);
            Accumulate(heldAfter - heldBefore, along, ref m_HeldDepthJumps, ref m_HeldAcrossJumps);
            m_ShownPalmJumps += (shownPalmAfter - shownPalmBefore).sqrMagnitude;
            m_HeldPalmJumps += (heldPalmAfter - heldPalmBefore).sqrMagnitude;
            m_Jumps++;

            static void Accumulate(Vector3 jump, Vector3 along, ref double depthSquares, ref double acrossSquares)
            {
                var depth = Vector3.Dot(jump, along);
                depthSquares += depth * depth;
                acrossSquares += (jump - along * depth).sqrMagnitude;
            }
        }

        string JumpSummary()
        {
            if (m_Jumps == 0)
                return "";
            string Rms(double depthSquares, double acrossSquares) =>
                $"{Math.Sqrt((depthSquares + acrossSquares) / m_Jumps) * 1000:F1} mm " +
                $"({Math.Sqrt(depthSquares / m_Jumps) * 1000:F1} deep, {Math.Sqrt(acrossSquares / m_Jumps) * 1000:F1} across)";
            return $"; fingertip steps between results, rms over {m_Jumps}: shown {Rms(m_ShownDepthJumps, m_ShownAcrossJumps)}, " +
                   $"without prediction {Rms(m_HeldDepthJumps, m_HeldAcrossJumps)}; palm steps shown " +
                   $"{Math.Sqrt(m_ShownPalmJumps / m_Jumps) * 1000:F1} mm, without prediction {Math.Sqrt(m_HeldPalmJumps / m_Jumps) * 1000:F1} mm";
        }

        void TakeDepth(long imageNs)
        {
            if (!m_DepthSampler.TryTake(m_Occlusion, imageNs) || m_LoggedDepth)
                return;
            m_LoggedDepth = true;
            Debug.Log($"[Hands] Environment depth {m_DepthSampler.Width}x{m_DepthSampler.Height}, " +
                      $"{(m_DepthSampler.HasConfidence ? "with" : "without")} confidence, " +
                      $"mode {m_Occlusion.currentEnvironmentDepthMode}");
        }

        // Compares the depth measured at the palm's middle with the estimate from palm size, and from
        // far enough out, where the sensor is accurate, learns the palm size that makes them agree.
        // The palm size then scales the hand at every distance, closer ones included, and its pinch.
        void MeasureDepth(float estimate, float measured, bool fitsForCalibration)
        {
            var joints = measured + k_SkinToJoints;
            (estimate < 0.2f ? m_NearDepthRatios : m_FarDepthRatios).Add(joints / estimate);
            if (!fitsForCalibration || measured < k_MinCalibrationDepth || measured > k_MaxCalibrationDepth)
                return;
            var target = HandGeometry.PalmSizeForDepth(m_PalmSize, estimate, joints);
            // A measurement implying a palm no adult has was of something else.
            if (target < k_MinPalmSize || target > k_MaxPalmSize)
            {
                m_ImplausibleDepths++;
                return;
            }
            var learned = Mathf.Exp(Mathf.Lerp(Mathf.Log(m_PalmSize), Mathf.Log(target), k_PalmSizeRate));
            m_PalmSize = Mathf.Clamp(learned, k_MinPalmSize, k_MaxPalmSize);
            m_DepthCalibrations++;
            if (m_PalmFromDepth)
                return;
            m_PalmFromDepth = true;
            Debug.Log($"[Hands] Palm size now learned from measured depth, starting from {m_PalmSize * 100f:F1} cm " +
                      $"(hand {measured * 100f:F0} cm away, estimated at {estimate * 100f:F0})");
        }

        // The depth sensor's reading at the palm's middle, in meters, for the image just taken.
        bool TryMeasurePalm(TrackedHand hand, out float measured)
        {
            var palm = hand.ImagePalm;
            var uv = new Vector2(palm.x / m_ImageWidth, palm.y / m_ImageHeight);
            // Two depth pixels either side stays inside a palm at arm's length, and medium confidence
            // or better leaves out the pixels ARKit itself doubts.
            if (m_DepthSampler.TrySample(uv, 2, 1, out measured, out _))
                return true;
            measured = float.NaN;
            return false;
        }

        // Whether a hand this far away could be the user's: by the depth sensor's measurement where
        // there is one, which is accurate this far out, and by the estimate from palm size otherwise.
        // measured is NaN where there's none.
        public static bool WithinReach(float estimate, float measured) =>
            (float.IsNaN(measured) ? estimate : measured) <= k_MaxReach;

        // Drops a newly found hand too far away to be the user's, and forgets its region, so the palm
        // detector searches the whole image again rather than following the stray.
        void DropOutOfReach(TrackedHand hand, float estimate, float measured)
        {
            m_OutOfReach++;
            if (!m_DroppingStray)
            {
                m_DroppingStray = true;
                Debug.Log(float.IsNaN(measured)
                    ? $"[Hands] Ignored a new hand estimated {estimate:F2} m away, beyond reach; searching again"
                    : $"[Hands] Ignored a new hand measured {measured:F2} m away (estimated {estimate:F2}), beyond reach; searching again");
            }
            if (hand.IsTracking)
                Lose(hand);
            else
                hand.Forget();
        }

        string DepthSummary()
        {
            if (!m_UseDepth)
                return "";
            return $"; measured joint depth over estimate: under 20 cm {RatioSummary(m_NearDepthRatios)}, " +
                   $"20 cm and over {RatioSummary(m_FarDepthRatios)}; palm size taught by {m_DepthCalibrations} " +
                   $"measurements ({m_ImplausibleDepths} implying no real palm left out); {m_DepthNoPixels} palms " +
                   $"without a confident depth, {m_DepthSampler.NoImage} images " +
                   $"without depth, {m_DepthSampler.Unmatched} unmatched";
        }

        static string RatioSummary(List<float> ratios)
        {
            if (ratios.Count == 0)
                return "none";
            ratios.Sort();
            float At(float share) => ratios[Mathf.Clamp(Mathf.RoundToInt(share * (ratios.Count - 1)), 0, ratios.Count - 1)];
            return $"{ratios.Count} palms, median {At(0.5f):F2}x (middle half {At(0.25f):F2}-{At(0.75f):F2}x)";
        }

        // How old a camera image is now, in seconds, on the clock it was stamped with. False until
        // that clock is known. NativeImu.NowNs is 0 where there are no native sensors, which
        // CameraClock rejects, so on iOS it settles on the system clock.
        bool TryGetImageAge(long imageNs, out double seconds)
        {
            seconds = 0;
            if (!m_CameraClock.TryToTrackerClock(imageNs, NativeImu.NowNs(), CameraClock.SystemNowNs(), out _))
                return false;
            seconds = m_CameraClock.ArrivalAgeNs * 1e-9;
            return true;
        }

        async void RunLoop()
        {
            m_LoopActive = true;
            try
            {
                await Setup();
                while (m_Running)
                {
                    if (!await TrackImage())
                        await Soon();
                }
                while (m_Searching && !m_DetectorRunner.IsDone)
                    await Awaitable.NextFrameAsync();
                m_Searching = false;
            }
            catch (Exception e)
            {
                Debug.LogException(e);
            }
            finally
            {
                Teardown();
                m_LoopActive = false;
            }
        }

        // Loads the detector and a landmarker per hand, on their own threads where the platform's runner
        // does, without holding up the frame. A runner that can't load is replaced by Unity Inference on the CPU.
        async Awaitable Setup()
        {
            m_Anchors = PalmDecoder.CreateAnchors();
            m_DetectorRunner = HandModelRunners.Create(HandModel.Detector, m_Detector);
            for (var i = 0; i < m_MaxHands; i++)
                Hands[i].Landmarker = HandModelRunners.Create(HandModel.Landmarker, m_Landmarker);
            while (m_Running && !AllReady())
                await Awaitable.NextFrameAsync();
            // A scene or controller change can stop us while the native runners load.
            // Their output tables only exist once AllReady succeeds. RunLoop owns disposal.
            if (!m_Running) return;
            var landmarker = Hands[0].Landmarker;
            m_BoxesIndex = m_DetectorRunner.OutputIndex(k_BoxesOutput.name, k_BoxesOutput.index);
            m_ScoresIndex = m_DetectorRunner.OutputIndex(k_ScoresOutput.name, k_ScoresOutput.index);
            if (landmarker is IOffThread thread)
                m_Relay = new HandRelay(thread, Search);
            foreach (var look in new[] { m_Look, m_Relay?.Look })
            {
                if (look == null)
                    continue;
                look.Landmarks = landmarker.OutputIndex(k_LandmarksOutput.name, k_LandmarksOutput.index);
                look.Presence = landmarker.OutputIndex(k_PresenceOutput.name, k_PresenceOutput.index);
                look.Handedness = landmarker.OutputIndex(k_HandednessOutput.name, k_HandednessOutput.index);
                look.Metric = landmarker.OutputIndex(k_MetricOutput.name, k_MetricOutput.index);
                look.MinPresence = m_MinHandPresence;
            }
            Debug.Log($"[Hands] Detector: {m_DetectorRunner.Description}; landmarker: {landmarker.Description}, one per hand, " +
                      $"up to {m_MaxHands} hands; landmarker at most {(m_TrackInterval > 0f ? $"{1f / m_TrackInterval:F0}/s" : "every image")}, " +
                      $"detector at most {1f / m_SearchInterval:F0}/s while no hand, {1f / m_SecondHandInterval:F0}/s for a second");
            m_DetectorPixels = new float[PalmDecoder.InputSize * PalmDecoder.InputSize * 3];
            for (var i = 0; i < m_MaxHands; i++)
            {
                Hands[i].Pixels = new float[k_LandmarkerSize * k_LandmarkerSize * 3];
                Hands[i].InputFilter = new LowLightInput(k_LandmarkerSize);
            }
            m_Boxes = new float[PalmDecoder.AnchorCount * PalmDecoder.ValuesPerAnchor];
            m_Scores = new float[PalmDecoder.AnchorCount];
        }

        bool AllReady()
        {
            // Every runner is asked each time, so all of them load side by side.
            var ready = Ready(ref m_DetectorRunner, HandModel.Detector, m_Detector);
            for (var i = 0; i < m_MaxHands; i++)
                ready &= Ready(ref Hands[i].Landmarker, HandModel.Landmarker, m_Landmarker);
            return ready;
        }

        static bool Ready(ref IHandModelRunner runner, HandModel which, ModelAsset fallback)
        {
            if (runner.IsReady)
                return true;
            if (runner.Error == null)
                return false;
            Debug.LogError($"[Hands] {runner.Error}; running it on Unity Inference instead");
            runner.Dispose();
            runner = HandModelRunners.CreateDefault(which, fallback);
            return runner.IsReady;
        }

        void Teardown()
        {
            m_Relay?.Dispose();
            m_Relay = null;
            m_DetectorRunner?.Dispose();
            m_DetectorRunner = null;
            foreach (var hand in Hands)
            {
                hand.Landmarker?.Dispose();
                hand.Landmarker = null;
            }
            if (m_Image.IsCreated)
                m_Image.Dispose();
        }

        bool AnyRegion => Hands[0].Region != null || (m_MaxHands > 1 && Hands[1].Region != null);

        // A hand read badly: the detector may know better where it went.
        bool AnyWeak => Hands[0].WeakResults > 0 || (m_MaxHands > 1 && Hands[1].WeakResults > 0);

        int RegionCount => (Hands[0].Region != null ? 1 : 0) + (m_MaxHands > 1 && Hands[1].Region != null ? 1 : 0);

        // The palm detector works beside the landmarkers, over as many images as it needs: waiting for it held back the hand that
        // was already followed, several times a second. What it was given, for when it is done.
        volatile bool m_Searching;
        Letterbox m_SearchBox;
        HandImage m_SearchImage;
        IHandCamera m_SearchCamera;
        readonly Stopwatch m_SearchClock = new();

        // From this thread or the relay's.
        void Search(NativeArray<byte> rgba, HandImage image)
        {
            m_SearchImage = image;
            m_SearchBox = Letterbox.Fit(image.Width, image.Height, PalmDecoder.InputSize);
            ImageSampler.SampleLetterbox(rgba, image.Width, image.Height, m_SearchBox, m_DetectorPixels);
            m_DetectorFilter.Process(m_DetectorPixels, PalmDecoder.InputSize, image.TimestampNs * 1e-9);
            m_DetectorRunner.Schedule(m_DetectorPixels);
            m_SearchClock.Restart();
            m_Searching = true;
        }

        void TakeSearch()
        {
            if (!m_Searching || !m_DetectorRunner.IsDone)
                return;
            m_Searching = false;
            m_DetectMs += m_SearchClock.Elapsed.TotalMilliseconds;
            m_Detections++;
            // From before a pause, or from another camera.
            if (m_SearchCamera == m_Camera && m_SearchClock.ElapsedMilliseconds < 400)
                TakeNewHands(m_SearchBox, Time.unscaledTime, m_SearchImage, m_SearchImage.TimestampNs);
        }

        // Runs the newest camera image through the models: each followed hand's landmarker, and the palm
        // detector when it's due (no hand followed, or a second one to look for). False if there was no
        // new image to run.
        async Awaitable<bool> TrackImage()
        {
            if (m_Camera == null || IsPaused)
            {
                LoseAll();
                return false;
            }
            TakeSearch();
            var now = Time.unscaledTime;
            var search = !m_Searching && (RegionCount < m_MaxHands || AnyWeak) && SearchDue(now);
            var track = AnyRegion && now >= m_NextTrack;
            if (!search && !track)
                return false;
            if (!m_Camera.TryTake(ref m_Image, out var image))
                return false;
            if (m_Camera == m_PhoneCamera)
                ViewerFrame?.Invoke(m_Image,image.Width,image.Height,image.XOnScreen.x < 0);
            var camera = m_Camera;
            var imageNs = image.TimestampNs;
            m_ImageWidth = image.Width;
            m_ImageHeight = image.Height;
            m_FocalLength = image.FocalLength;
            m_PrincipalPoint = image.PrincipalPoint;
            m_ImageXOnScreen = image.XOnScreen;
            m_ImageYOnScreen = image.YOnScreen;
            if (camera == m_ArCamera && m_UseDepth)
                TakeDepth(imageNs);
            if (m_LoggedCamera != camera.Description)
            {
                m_LoggedCamera = camera.Description;
                Debug.Log($"[Hands] Images from {camera.Description}");
            }
            if (camera == m_ArCamera)
                ArImageCount++;
            m_Images++;
#if DEVELOPMENT_BUILD
            HandFootage.Take(m_Image, image);
            HandFootage.Again(m_Image);
#endif

            // Sample and submit everything for this image, then wait for the hands already followed.
            var stopwatch = Stopwatch.StartNew();
            if (search)
            {
                (m_SearchCamera, m_SearchedAt) = (camera, now);
                Search(m_Image, image);
            }
            var running = 0;
            for (var i = 0; i < m_MaxHands; i++)
            {
                var hand = Hands[i];
                if (!track || hand.Region == null)
                    continue;
                m_Look.Ask(hand, m_Image, image, HandLook.Ahead(hand.Region.Value, hand.RegionRotation, hand.RegionNs, hand.Drift, image, out hand.StillCentre));
                running |= 1 << i;
            }
            m_SampleMs += stopwatch.Elapsed.TotalMilliseconds;
            stopwatch.Restart();
            if (track)
                m_NextTrack = now + Mathf.Max(m_TrackInterval, PowerBudget.HandInterval);
            var relayed = Relays(running);
            if (relayed)
            {
                m_Relay.Begin(camera, m_Image, image, Hands, running);
                while (m_Relay.Busy)
                {
                    TakeReadings();
                    if (!m_Running || camera != m_Camera || IsPaused || !PowerBudget.HandsFirst || !m_Relay.Follows(Hands, m_MaxHands))
                        m_Relay.Stop();
                    else if (m_Searching)
                        TakeSearch();
                    else if (!m_Relay.Wanted && RegionCount < m_MaxHands && SearchDue(Time.unscaledTime))
                    {
                        (m_SearchCamera, m_SearchedAt) = (camera, Time.unscaledTime);
                        m_Relay.Want();
                    }
                    await Soon();
                }
                TakeReadings();
                m_Relay.GiveBack();
                (m_Image, image) = (m_Relay.Pixels, m_Relay.Image);
                imageNs = image.TimestampNs;
                m_Images += m_Relay.Pictures;
                m_Beside += m_Relay.Pictures;
                if (!m_Relay.Left)
                    return true;
            }
            else
            {
                while (!Done(running))
                    await Soon();
            }
            if (running != 0)
                m_LandmarkMs += stopwatch.Elapsed.TotalMilliseconds;
            if (!m_Running || camera != m_Camera)
                return true;

            var placed = 0;
            for (var i = 0; i < m_MaxHands; i++)
            {
                if ((running & (1 << i)) == 0)
                    continue;
                var hand = Hands[i];
                var presence = relayed ? hand.Seen : m_Look.PresenceOf(hand);
                if (presence < m_MinHandPresence && hand.IsTracking && !relayed)
                {
                    for (var looks = m_Look.Again(hand, m_Image, image, presence); looks.MoveNext();)
                    {
                        await Soon();
                        if (!m_Running || camera != m_Camera)
                            return true;
                    }
                    presence = m_Look.Found;
                }
                if (hand.Region != null && PlaceHand(m_Look.Read(hand, image, hand.StillCentre, presence)))
                    placed++;
            }
            CountTwo(placed);
            MergeSameHand();
            return true;
        }

        // While a game is played with hands that are seen well, they are followed beside the game's frames.
        HandRelay m_Relay;
        readonly HandLook m_Look = new();

        bool Relays(int running)
        {
            if (running == 0 || m_Relay == null || !PowerBudget.HandsFirst || PowerBudget.HandInterval > 0f || m_TrackInterval > 0f || ViewerFrame != null ||
                m_Camera != m_PhoneCamera || !m_PhoneCamera.OffThread)
                return false;
#if DEVELOPMENT_BUILD
            if (HandFootage.Running)
                return false;
#endif
            for (var i = 0; i < m_MaxHands; i++)
            {
                if ((running & (1 << i)) != 0 && (!Hands[i].IsTracking || Hands[i].WeakResults > 0 || Hands[i].FromDetector))
                    return false;
            }
            return true;
        }

        // In a game, once the hand is back and seen well, only the calm look for a second one: each search takes the chip from the one
        // that is followed, and there was one with nearly every picture for a second after each loss.
        bool SearchDue(float now) =>
            PowerBudget.SearchesForBoth && RegionCount > 0 && !AnyWeak ? now >= m_SearchedAt + PowerBudget.SecondHand(now - m_TwoAt) : now >= m_NextSearch;

        void TakeReadings()
        {
            var (placed, ns) = (0, 0L);
            while (m_Relay.TryRead(out var reading))
            {
                // Let go of meanwhile: for a pause, or because it was the other hand.
                if (reading.Hand.Region == null)
                    continue;
                (placed, ns) = (reading.Image.TimestampNs == ns ? placed : 0, reading.Image.TimestampNs);
                reading.Hand.StillCentre = reading.Still;
                if (PlaceHand(reading))
                    placed++;
                CountTwo(placed);
                MergeSameHand();
            }
        }

        void CountTwo(int placed)
        {
            if (placed < 2)
                return;
            m_TwoHandImages++;
            m_TwoAt = Time.unscaledTime;
        }

        // The next chance to see whether a model is done or a picture has come: twice a frame. The model takes 11 ms, and asking
        // once a frame made that 30 to 50.
        bool m_Late;
        Awaitable Soon()
        {
            m_Late = !m_Late && !Application.isBatchMode;
            return m_Late ? Awaitable.EndOfFrameAsync() : Awaitable.NextFrameAsync();
        }

        static void Look(TrackedHand hand, HandRegion region, HandImage image, long imageNs, bool detector = true) =>
            (hand.Region, hand.RegionRotation, hand.RegionNs, hand.FromDetector) = (region, image.Rotation, imageNs, detector);

        bool Done(int running)
        {
            for (var i = 0; i < m_MaxHands; i++)
            {
                if ((running & (1 << i)) != 0 && !Hands[i].Landmarker.IsDone)
                    return false;
            }
            return true;
        }

        // Give plane detection more time while a first hand already controls the UI.
        // Lost hand reacquisition uses the independent fast-search path below.
        public static float SecondSearchDelay(float configured, float powerDelay, bool mapping) =>
            Mathf.Max(mapping ? Mathf.Max(.55f, configured) : configured, powerDelay * 2);

        void TakeNewHands(Letterbox letterbox, float now, HandImage image, long imageNs)
        {
            m_DetectorRunner.ReadOutput(m_ScoresIndex, m_Scores);
            m_DetectorRunner.ReadOutput(m_BoxesIndex, m_Boxes);
            // A hand that was there a moment ago is believed sooner; the landmarker still has the last word.
            var found = PalmDecoder.Decode(m_Boxes, m_Scores, m_Anchors, now < m_FastSearchUntil ? Mathf.Min(k_AgainPalmScore, m_MinPalmScore) : m_MinPalmScore, m_Palms);
            for (var p = 0; p < found; p++)
            {
                var region = HandRegion.FromPalm(m_Palms[p], letterbox);
                if (IsFollowed(region, image, imageNs))
                    continue;
                var free = FreeSlot();
                if (free == null)
                    break;
                free.Forget();
                Look(free, region, image, imageNs);
                free.Acquiring = true;
            }
            var interval = RegionCount == 0 ? Mathf.Max(m_SearchInterval, PowerBudget.SearchInterval) :
                SecondSearchDelay(m_SecondHandInterval,PowerBudget.SearchInterval,
                    m_Room && m_Room.FullScan && m_Room.TrackingRoom);
            m_NextSearch = now + (now < m_FastSearchUntil ? PowerBudget.HandInterval : interval);
            if (m_Camera == m_PhoneCamera && now >= m_FastSearchUntil)
                m_PhoneCamera.DeferIdleConversion(m_NextSearch - Time.unscaledTime, AnyRegion);
        }

        // Whether a region found by the detector is a hand already followed: its centre inside that
        // hand's region. One that was just read badly takes the detector's word for where it is.
        bool IsFollowed(HandRegion region, HandImage image, long imageNs)
        {
            for (var i = 0; i < m_MaxHands; i++)
            {
                var followed = Hands[i].Region;
                if (followed != null && Vector2.Distance(region.center, followed.Value.center) < followed.Value.size * 0.4f)
                {
                    if (Hands[i].WeakResults > 0)
                        Look(Hands[i], region, image, imageNs);
                    return true;
                }
            }
            for (var i = 0; i < m_MaxHands; i++)
            {
                var lost = Hands[i];
                if (lost.Region == null || lost.WeakResults == 0 || Vector2.Distance(region.center, lost.Region.Value.center) > lost.Region.Value.size * 0.7f)
                    continue;
                Look(lost, region, image, imageNs);
                lost.Drift = Vector2.zero;
                return true;
            }
            return false;
        }

        TrackedHand FreeSlot()
        {
            for (var i = 0; i < m_MaxHands; i++)
            {
                if (Hands[i].Region == null)
                    return Hands[i];
            }
            return null;
        }

        // Two hands whose palms land on the same spot of the image are following one hand (a second
        // region drifts onto the first when hands cross or one leaves): the newer one lets go.
        void MergeSameHand()
        {
            if (m_MaxHands < 2 || !Hands[0].IsTracking || !Hands[1].IsTracking)
                return;
            var a = Hands[0];
            var b = Hands[1];
            var span = Mathf.Max(1f, Mathf.Min(HandGeometry.PalmSpan(a.ImagePoints), HandGeometry.PalmSpan(b.ImagePoints)));
            float separation = Vector2.Distance(a.ImagePalm, b.ImagePalm) / span;
            // Suspend both owners before a merge can silently transfer a grab.
            if (BombayBlues.Hands.BBPinchIntent.Overlap(separation))
            {
                a.AmbiguousThrough = a.ResultCount;
                b.AmbiguousThrough = b.ResultCount;
            }
            if (separation > .5f) return;
            m_Merged++;
            var newer = a.TrackedSince > b.TrackedSince ? a : b;
            newer.Forget();
        }

        // Places one hand from its landmarker's result. False if the result wasn't taken.
        bool PlaceHand(HandReading reading)
        {
            var (hand, image, imageNs, region) = (reading.Hand, reading.Image, reading.Image.TimestampNs, reading.Region);
            var (presence, handedness) = (reading.Presence, reading.Handedness);

            m_PresenceSum += presence;
            m_Handedness = handedness;
            m_LandmarkerRuns++;
            if (presence < m_MinHandPresence)
            {
                // Even a few pictures with nothing in them are forgiven: the detector looks at the next ones at the same time.
                if (hand.IsTracking && ++hand.WeakResults <= (presence >= k_KeepPresence ? k_MaxWeakResults : k_MaxEmptyResults))
                {
                    m_NextSearch = 0f;
                    m_FastSearchUntil = Time.unscaledTime + k_FastSearchSeconds;
                    return false;
                }
                Lose(hand);
                return false;
            }
            hand.WeakResults = 0;

            reading.Points(hand.ImagePoints);
            hand.ImageWidth = m_ImageWidth;
            hand.ImageHeight = m_ImageHeight;
            var seconds = (float)((imageNs - hand.RegionNs) * 1e-9);
            var at = HandRegion.FromLandmarks(hand.ImagePoints);
            hand.Drift = hand.IsTracking && !hand.FromDetector ? HandLook.Drift(hand.Drift, at.center, hand.StillCentre, seconds) : Vector2.zero;
            Look(hand, at, image, imageNs, false);
            hand.PinchRatio = Vector2.Distance(hand.ImagePoints[HandGeometry.ThumbTip], hand.ImagePoints[HandGeometry.IndexTip]) /
                              Mathf.Max(1f, HandGeometry.PalmSpan(hand.ImagePoints));
            hand.Presence = presence;
            var points = hand.ImagePoints[9] - hand.ImagePoints[0];
            hand.HandednessScore = HandGeometry.RightChance(handedness < 0f || handedness > 1f ? PalmDecoder.Sigmoid(handedness) : handedness,
                m_ImageXOnScreen * points.x + m_ImageYOnScreen * points.y);

            // The hand's real size doesn't change, but the model's estimate of it wavers from image to
            // image, so each shape is scaled to the user's palm size (one user: both hands share it).
            ShapeFromModel(reading.Metric, region.rotation, m_MetricLandmarks);
            hand.VisionGap = Vector3.Distance(m_MetricLandmarks[4], m_MetricLandmarks[8]) /
                Mathf.Max(.01f, Vector3.Distance(m_MetricLandmarks[0], m_MetricLandmarks[9]));
            var palmSize = HandGeometry.PalmSize(m_MetricLandmarks);
            if (!(palmSize > 0f))
            {
                m_BadFits++;
                hand.IsTracking = false;
                return false;
            }
            var scale = m_PalmSize / palmSize;
            for (var i = 0; i < HandGeometry.JointCount; i++)
                m_MetricLandmarks[i] *= scale;

            // The palm places the hand: the model's fingers bend and are less sure.
            var position = HandGeometry.FitPosition(hand.ImagePoints, m_MetricLandmarks, HandGeometry.Palm,
                m_FocalLength, m_PrincipalPoint, out var fitError);
            float depth;
            hand.ShapeFits = fitError <= k_MaxFitError;
            if (hand.ShapeFits)
            {
                // Once measured depth has taught the palm size, it alone does: against LiDAR, the size
                // learned from the model's own estimates wandered 10% in 20 s, and left depth 8% short
                // at 30 cm against a ruler. Until then this still runs, since a hand kept too close
                // to be measured would otherwise be stuck at the typical size.
                if (fitError < k_GoodFitError && !m_PalmFromDepth)
                {
                    var learned = Mathf.Exp(Mathf.Lerp(Mathf.Log(m_PalmSize), Mathf.Log(palmSize), k_PalmSizeRate));
                    m_PalmSize = Mathf.Clamp(learned, k_MinPalmSize, k_MaxPalmSize);
                }
                hand.PinchDistance = Vector3.Distance(m_MetricLandmarks[HandGeometry.ThumbTip], m_MetricLandmarks[HandGeometry.IndexTip]);
                hand.MetricGap = hand.PinchDistance / (palmSize * scale);
                m_ClosestPinch = Mathf.Min(m_ClosestPinch, hand.PinchDistance);
                m_WidestPinch = Mathf.Max(m_WidestPinch, hand.PinchDistance);
                depth = hand.DepthFilter.Filter(new Vector3(hand.Steady(position.z), 0f, 0f), imageNs * 1e-9).x;
                Array.Copy(m_MetricLandmarks, hand.GoodShape, HandGeometry.JointCount);
                hand.GoodDepth = depth;
                hand.HasGoodShape = true;
            }
            else if (hand.HasGoodShape)
            {
                // A collapsed shape. The landmarks in the image still hold, so the joints follow them
                // at the last good shape's depths, and the pinch keeps its last state.
                m_RejectedFits++;
                Array.Copy(hand.GoodShape, m_MetricLandmarks, HandGeometry.JointCount);
                depth = hand.GoodDepth;
            }
            else
            {
                m_RejectedFits++;
                return false;
            }
            HandGeometry.PlaceJoints(hand.ImagePoints, m_MetricLandmarks, depth, m_FocalLength, m_PrincipalPoint, m_CameraJoints);
            var distance = HandGeometry.PalmDepth(m_CameraJoints);
            if (float.IsNaN(distance) || distance < k_MinHandDistance)
            {
                m_BadFits++;
                hand.IsTracking = false;
                return false;
            }
            var measured = float.NaN;
            if (m_UseDepth && m_DepthSampler.TimestampNs == imageNs && !TryMeasurePalm(hand, out measured))
                m_DepthNoPixels++;
            if (hand.Acquiring && !WithinReach(distance, measured))
            {
                DropOutOfReach(hand, distance, measured);
                return false;
            }
            if (hand.Acquiring)
            {
                hand.TrackedSince = Time.unscaledTime;
                Debug.Log($"[Hands] Found a hand ({TrackedCount + 1} tracked), {distance:F2} m away, " +
                          $"chance of a right hand {hand.HandednessScore:F2}");
            }
            hand.Acquiring = false;
            m_DroppingStray = false;
            m_Fits++;
            m_FitErrorSum += fitError;
            // Only fresh estimates: a collapsed shape's depth is carried over from an earlier image.
            if (hand.ShapeFits && !float.IsNaN(measured))
                MeasureDepth(distance, measured, fitError < k_CalibrationFitError);
            m_NearestHand = Mathf.Min(m_NearestHand, distance);
            m_FarthestHand = Mathf.Max(m_FarthestHand, distance);
            LogDistanceJump(hand, distance, position.z, HandGeometry.PalmSpan(hand.ImagePoints), fitError, presence, region.size, palmSize);

            // A speed needs the previous result to be of this hand and recent.
            var gap = (imageNs - hand.ResultImageNs) * 1e-9;
            var hasSpeed = hand.IsTracking && gap > 0 && gap <= k_MaxSpeedGapSeconds;
            var shownTip = hand.Joints[HandGeometry.IndexTip];
            var heldTip = hand.ResultJoints[HandGeometry.IndexTip];
            var shownPalm = HandGeometry.PalmCentre(hand.Joints);
            var heldPalm = HandGeometry.PalmCentre(hand.ResultJoints);
            for (var i = 0; i < HandGeometry.JointCount; i++)
            {
                var joint = m_CameraJoints[i];
                // The AR camera's local space has x right, y up and z forward on the screen.
                var across = m_ImageXOnScreen * joint.x + m_ImageYOnScreen * joint.y;
                var session = image.Position + image.Rotation * new Vector3(across.x, across.y, joint.z);
                hand.ObservedJoints[i] = transform.TransformPoint(session);
                hand.ResultJoints[i] = hand.JointFilters[i].Filter(hand.ObservedJoints[i], imageNs * 1e-9);
            }
            hand.CameraPosition = transform.TransformPoint(image.Position);
            hand.Stabilizer.Apply(hand.ResultJoints, hasSpeed ? (float)gap : 0f,
                hand.InputFilter.Strength, presence);
            // In passthrough the image is itself delayed. Predicting ahead of
            // the texture can move an otherwise aligned outline off the hand.
            if (m_Fusion.EyesAtCamera)
                hand.Contour.Align(hand.CameraPosition,hand.ObservedJoints,hand.ResultJoints,
                    hasSpeed ? (float)gap : 0,hand.InputFilter.Strength,presence);
            else hand.Contour.Reset();
            hand.HandSpeed = m_Fusion.EyesAtCamera ? Vector3.zero : hand.Stabilizer.Velocity;
            hand.ResultImageNs = imageNs;
            hand.ObservedAt = Time.unscaledTime;
            hand.CameraAgeAtResult = 0;
            if (TryGetImageAge(imageNs, out var resultAge))
            {
                hand.CameraAgeAtResult = Mathf.Max(0, (float)resultAge);
                m_ResultAgeSum += resultAge;
                m_ResultAges++;
            }
            hand.HandDistance = distance;
            hand.IsTracking = true;
            PredictJoints(hand);
            if (hasSpeed && hand == Primary)
                MeasureJump(shownTip, hand.Joints[HandGeometry.IndexTip], heldTip, hand.ResultJoints[HandGeometry.IndexTip],
                    shownPalm, HandGeometry.PalmCentre(hand.Joints), heldPalm, HandGeometry.PalmCentre(hand.ResultJoints));
            m_Results++;
            hand.ResultCount++;
            ResultCount++;
            return true;
        }

        // The model's hand shape in the camera image's axes, in meters: x right, y down, z away. It
        // comes upright like the crop, so it's turned back by the region's rotation. (Of the eight
        // ways to read its turn and y and z signs, this one fit the landmarks best on the device.)
        static void ShapeFromModel(float[] values, float rotation, Vector3[] shape)
        {
            for (var i = 0; i < HandGeometry.JointCount; i++)
            {
                var across = HandRegion.Rotate(new Vector2(values[i * 3], values[i * 3 + 1]), rotation);
                shape[i] = new Vector3(across.x, across.y, values[i * 3 + 2]);
            }
        }

        void Lose(TrackedHand hand)
        {
            if (hand.IsTracking || hand.Region != null)
            {
                m_Losses++;
                LogLoss(hand);
            }
            // A hand that was being followed: look again on the next image, and on every one for a
            // moment. Not for a palm the detector found that never became a hand, which would keep the
            // detector running on every image (and the phone hot) while nothing is there.
            if (hand.IsTracking)
            {
                m_NextSearch = 0f;
                m_FastSearchUntil = Time.unscaledTime + k_FastSearchSeconds;
            }
            hand.Forget();
        }

        void LoseAll()
        {
            foreach (var hand in Hands)
                Lose(hand);
        }

        // Where the hand was when it went. One that left the camera's view goes at the frame's edge,
        // which tells that apart from a hand lost to a poor reading while in plain view: anything meant
        // to be reached for has to sit inside the camera's view (about 96 by 80 degrees on the G57's
        // wide lens, design.md 6).
        // At most one line a second per hand.
        void LogLoss(TrackedHand hand)
        {
            if (hand.Region == null || m_ImageWidth <= 0 || m_ImageHeight <= 0 || Time.unscaledTime - hand.LastLossLog < 1f)
                return;
            hand.LastLossLog = Time.unscaledTime;
            var center = hand.Region.Value.center;
            var across = center.x / m_ImageWidth;
            var down = center.y / m_ImageHeight;
            var toEdge = Mathf.Min(Mathf.Min(across, 1f - across), Mathf.Min(down, 1f - down));
            Debug.Log($"[Hands] Lost hand {hand.Index + 1} {across * 100f:F0}% across and {down * 100f:F0}% down the image " +
                      $"({toEdge * 100f:F0}% from the nearest edge), last {hand.LastDistance:F2} m away");
        }

        // Logs a sudden change in a hand's distance between consecutive results, with what the
        // models saw, to find what throws the estimate. At most one line a second.
        void LogDistanceJump(TrackedHand hand, float distance, float rawDepth, float palmSpan, float fitError, float presence, float regionSize, float palmSize)
        {
            var now = Time.unscaledTime;
            if (now - hand.LastResultTime < 0.25f && hand.LastDistance > 0f && now - hand.LastJumpLog > 1f &&
                Mathf.Abs(Mathf.Log(distance / hand.LastDistance)) > Mathf.Log(k_JumpRatio))
            {
                hand.LastJumpLog = now;
                Debug.Log($"[Hands] Distance jumped {hand.LastDistance:F2} -> {distance:F2} m (unsmoothed {rawDepth:F2}): palm spans " +
                          $"{hand.LastPalmSpan:F0} -> {palmSpan:F0} px, model's palm {palmSize * 100f:F1} cm (learned " +
                          $"{m_PalmSize * 100f:F1}), fit error {fitError:F1} px, presence {presence:F2}, region {regionSize:F0} px");
            }
            hand.LastDistance = distance;
            hand.LastPalmSpan = palmSpan;
            hand.LastResultTime = now;
        }

        void LogStatus()
        {
            var seconds = Time.unscaledTime - m_StatusStart;
            if (seconds < k_StatusSeconds)
                return;
            if (m_Images > 0)
            {
                var distance = float.IsPositiveInfinity(m_NearestHand) ? "no hand" : $"hand {m_NearestHand:F2}-{m_FarthestHand:F2} m away";
                Debug.Log($"[Hands] {m_Images / seconds:F1} images/s from {(m_Camera == m_PhoneCamera ? $"the phone camera ({(m_PhoneCamera.FrameCount - m_PhoneFrames) / seconds:F1} frames/s)" : "the AR camera")}, placed {m_Results} " +
                          $"({m_TwoHandImages} images with both hands, {TrackedCount} tracked now), {m_Detections} detector runs, " +
                          $"{m_Losses} lost, {m_Merged} merged, {m_ArCamera.WithoutPose} AR images without a pose; {distance}; per image sampling " +
                          $"{m_SampleMs / m_Images:F1} ms; detector {m_DetectMs / Mathf.Max(1, m_Detections):F0} ms and landmarkers " +
                          $"{m_LandmarkMs / Mathf.Max(1, m_Images):F0} ms including waits (without them {m_DetectorRunner.LastRunMs:F0} and {Hands[0].Landmarker.LastRunMs:F0}), {m_Look.FoundAgain + (m_Relay?.Look.FoundAgain ?? 0)} hands found by looking again, {m_Beside} images beside the game; presence {m_PresenceSum / Mathf.Max(1, m_LandmarkerRuns):F2}, " +
                          $"handedness {m_Handedness:F2}; fit error {m_FitErrorSum / Mathf.Max(1, m_Fits):F1} px, {m_RejectedFits} " +
                          $"collapsed shapes replaced, {m_BadFits} bad fits, {m_OutOfReach} new hands beyond reach ignored, " +
                          $"palm {m_PalmSize * 100f:F1} cm, " +
                          $"{m_ArCamera.InterpolatedPoses} poses interpolated, fingertips " +
                          (float.IsPositiveInfinity(m_ClosestPinch) ? "not seen" : $"{m_ClosestPinch * 100f:F1}-{m_WidestPinch * 100f:F1} cm apart") +
                          $"; results {m_ResultAgeSum * 1000 / Math.Max(1, m_ResultAges):F0} ms behind the camera image, " +
                          $"shadow lift {m_DetectorFilter.Strength:F2}, palm lift {Primary.InputFilter?.Strength ?? 0f:F2}, predicted {m_LeadSum * 1000 / Math.Max(1, m_Leads):F0} ms on" + JumpSummary() + DepthSummary());
            }
            m_ShownDepthJumps = m_ShownAcrossJumps = m_HeldDepthJumps = m_HeldAcrossJumps = m_ShownPalmJumps = m_HeldPalmJumps = 0;
            m_Jumps = 0;
            m_NearDepthRatios.Clear();
            m_FarDepthRatios.Clear();
            m_DepthNoPixels = m_DepthCalibrations = m_ImplausibleDepths = 0;
            m_DepthSampler.ClearCounts();
            m_Images = m_Results = m_Detections = m_Losses = m_Fits = m_BadFits = m_RejectedFits = 0;
            m_TwoHandImages = m_Merged = m_LandmarkerRuns = m_Beside = m_Look.FoundAgain = 0;
            if (m_Relay != null)
                m_Relay.Look.FoundAgain = 0;
            m_ArCamera.InterpolatedPoses = m_ArCamera.WithoutPose = 0;
            m_PhoneFrames = m_PhoneCamera.FrameCount;
            m_OutOfReach = 0;
            m_FitErrorSum = 0f;
            m_ClosestPinch = float.PositiveInfinity;
            m_WidestPinch = 0f;
            m_ResultAgeSum = m_LeadSum = 0;
            m_ResultAges = m_Leads = 0;
            m_SampleMs = m_DetectMs = m_LandmarkMs = 0;
            m_PresenceSum = 0f;
            m_NearestHand = float.PositiveInfinity;
            m_FarthestHand = 0f;
            m_StatusStart = Time.unscaledTime;
        }
    }
}
