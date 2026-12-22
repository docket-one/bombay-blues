using System.Collections.Generic;
using CardboardXR.Interaction;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Stereo.Tests
{
    public class TrialLaunchTests
    {
        [Test]
        public void MovieTrialCanOnlyStartOncePerRun()
        {
            const string key = "QA.LastMovieRun";
            int old = PlayerPrefs.GetInt(key, 0);
            try
            {
                PlayerPrefs.DeleteKey(key);
                Assert.IsFalse(LaunchOptions.ArmMovieTrial(1800, 0));
                Assert.IsFalse(LaunchOptions.ArmMovieTrial(5, 1));
                Assert.IsTrue(LaunchOptions.ArmMovieTrial(1800, 1));
                Assert.AreEqual(1800, LaunchOptions.TakeMovieTrial());
                Assert.AreEqual(0, LaunchOptions.TakeMovieTrial());
                Assert.IsFalse(LaunchOptions.ArmMovieTrial(1800, 1));
                Assert.IsTrue(LaunchOptions.ArmMovieTrial(360, 2));
                Assert.AreEqual(360, LaunchOptions.TakeMovieTrial());
            }
            finally
            {
                LaunchOptions.TakeMovieTrial();
                if (old == 0) PlayerPrefs.DeleteKey(key);
                else PlayerPrefs.SetInt(key, old);
                PlayerPrefs.Save();
            }
        }
    }

    // The pointer sits at the origin looking down +z.
    public class GazePointerTests
    {
        readonly List<GameObject> m_Created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var created in m_Created)
            {
                if (created != null)
                    Object.DestroyImmediate(created);
            }
            m_Created.Clear();
        }

        [Test]
        public void TrialBlocksPressAndPeekUntilReleased()
        {
            var pointer = CreatePointer();
            var cube = CreateCube(new Vector3(0f, 0f, 2f));
            var recorder = cube.AddComponent<PointerEventRecorder>();
            pointer.UpdateGaze();
            pointer.TriggerDown();
            pointer.BlockTrialInput(true);
            pointer.UpdateGaze();
            Assert.IsNull(pointer.Target);
            Assert.IsFalse(pointer.Peek(new Ray(Vector3.zero, Vector3.forward), out _, out _));
            pointer.TriggerDown();
            pointer.TriggerUp();
            Assert.AreEqual("enter down up exit", recorder.ToString());
            pointer.BlockTrialInput(false);
            pointer.UpdateGaze();
            pointer.TriggerDown();
            pointer.TriggerUp();
            Assert.AreEqual("enter down up exit enter down up click", recorder.ToString());
        }

        [Test]
        public void InputModeSwitchCancelsWithoutClick()
        {
            var pointer = CreatePointer();
            var cube = CreateCube(new Vector3(0f, 0f, 2f));
            var recorder = cube.AddComponent<PointerEventRecorder>();
            pointer.UpdateGaze();
            pointer.TriggerDown();
            pointer.CancelPress();
            pointer.TriggerUp();
            Assert.AreEqual("enter down up", recorder.ToString());
        }

        [Test]
        public void Collider_GetsEnterDownUpClickExit()
        {
            var pointer = CreatePointer();
            var cube = CreateCube(new Vector3(0f, 0f, 2f));
            var recorder = cube.AddComponent<PointerEventRecorder>();

            pointer.UpdateGaze();
            Assert.AreSame(cube, pointer.Target);
            Assert.AreEqual(1.5f, pointer.TargetDistance, 1e-4f, "The cube's near face is 1.5 m away.");

            pointer.TriggerDown();
            pointer.TriggerUp();
            MoveTo(cube, new Vector3(0f, 5f, 2f));
            pointer.UpdateGaze();

            Assert.IsNull(pointer.Target);
            Assert.AreEqual("enter down up click exit", recorder.ToString());
        }

        [Test]
        public void LookingAwayBeforeRelease_DoesNotClick()
        {
            var pointer = CreatePointer();
            var cube = CreateCube(new Vector3(0f, 0f, 2f));
            var recorder = cube.AddComponent<PointerEventRecorder>();

            pointer.UpdateGaze();
            pointer.TriggerDown();
            MoveTo(cube, new Vector3(0f, 5f, 2f));
            pointer.UpdateGaze();
            pointer.TriggerUp();

            Assert.AreEqual("enter down exit up", recorder.ToString());
        }

        [Test]
        public void WindowDragAndZoomKeepTheViewingDistance()
        {
            var eyes = CreatePointer().transform;
            eyes.position = new Vector3(1, 1.6f, 1);
            var root = Track(new GameObject("Launcher"));
            var panel = root.AddComponent<BombayBlues.UI.BBWindow>();
            var pivot = eyes.position + Vector3.forward * 2f;
            panel.GroupCentre = () => root.transform.TransformPoint(pivot);
            panel.Move(eyes.position, new Vector3(1f,.2f,1f));
            var moved = panel.Centre;
            Assert.Greater(moved.x, eyes.position.x);
            Assert.AreEqual(2f, Vector3.Distance(moved,eyes.position), .001f);
            panel.Toggle(eyes);
            Assert.Less(Vector3.Distance(panel.Centre,pivot), .001f);
            Assert.Greater(root.transform.localScale.x,1f);
            panel.Toggle(eyes);
            Assert.Less(Vector3.Distance(panel.Centre,moved), .001f);
            Assert.AreEqual(Vector3.one, root.transform.localScale);
        }

        [Test]
        public void PullingTheCornerResizesAroundTheCentreWithinLimits()
        {
            var root = Track(new GameObject("Browser"));
            root.transform.position = Vector3.forward * 1.65f;
            root.transform.localScale = Vector3.one * .002f;
            var window = root.AddComponent<BombayBlues.UI.BBWindow>();
            var centre = window.Centre;
            var corner = centre + new Vector3(.4f, -.3f, 0);
            window.BeginResize(corner);
            window.Resize(centre + (corner - centre) * 1.25f);
            Assert.AreEqual(1.25f, window.Scale, .001f, "The corner stays under the hand");
            Assert.Less(Vector3.Distance(window.Centre, centre), .0001f);
            window.Resize(centre + (corner - centre) * 9f);
            Assert.AreEqual(BombayBlues.UI.BBWindow.MaxScale, window.Scale, .001f);
            window.CancelResize();
            Assert.AreEqual(1f, window.Scale, .001f, "Losing the hand restores the size");
            // A second pull starts from the current size, not the original.
            window.Resize(centre + (corner - centre) * 1.2f);
            window.BeginResize(corner);
            window.Resize(centre + (corner - centre) * .1f);
            Assert.AreEqual(BombayBlues.UI.BBWindow.MinScale, window.Scale, .001f);
            window.StepSize();
            Assert.AreEqual(1f, window.Scale, .001f);
        }

        [Test]
        public void ControllerSkipsDisabledButtonsAndReturnsToHeadAim()
        {
            var pointer = CreatePointer();
            var canvas = CreateWorldCanvas(Vector3.forward * 2f);
            var middle = CreateGraphic<Image>(canvas, "Centre", new Vector2(100, 80)).gameObject.AddComponent<Button>();
            var disabled = CreateGraphic<Image>(canvas, "Disabled", new Vector2(100, 80)).gameObject.AddComponent<Button>();
            disabled.transform.localPosition = Vector3.right * 150;
            disabled.interactable = false;
            var right = CreateGraphic<Image>(canvas, "Right", new Vector2(100, 80)).gameObject.AddComponent<Button>();
            right.transform.localPosition = Vector3.right * 300;
            var nav = new BombayBlues.Shell.BBPadFocus();
            pointer.UpdateGaze();
            Assert.AreSame(middle.gameObject, pointer.Target);
            nav.Update(pointer, Vector2.right, null);
            Assert.AreSame(right.gameObject, pointer.Target);
            nav.Update(pointer, Vector2.left, null);
            Assert.AreSame(middle.gameObject, pointer.Target);
            pointer.transform.rotation = Quaternion.Euler(0, 15, 0);
            nav.Update(pointer, Vector2.zero, null);
            Assert.IsFalse(pointer.RayOverride.HasValue);
        }

        [Test]
        public void StationaryGazeStaysLockedThroughPanelChangesButExplicitClicksWork()
        {
            var pointer = CreatePointer();
            pointer.RequireNewAim();
            pointer.Dwell(false);
            var prop = CreateCube(Vector3.forward * 2);
            var recorder = prop.AddComponent<PointerEventRecorder>();
            pointer.transform.rotation = Quaternion.Euler(0, .5f, 0);
            pointer.UpdateGaze();
            pointer.Dwell(true);
            Assert.IsTrue(pointer.WaitingForNewAim);
            Assert.IsTrue(pointer.TryControllerClick());
            StringAssert.Contains("click", recorder.ToString());
            pointer.transform.rotation = Quaternion.Euler(0, 3, 0);
            pointer.Dwell(true);
            Assert.IsFalse(pointer.WaitingForNewAim);
        }

        [Test]
        public void SystemPanelBlocksSceneAndClosingClick()
        {
            var pointer = CreatePointer();
            var prop = CreateCube(Vector3.forward * 2);
            var recorder = prop.AddComponent<PointerEventRecorder>();
            var panel = CreateWorldCanvas(Vector3.forward * 3);
            var previous = GazePointer.SystemPanel;
            try
            {
                pointer.UpdateGaze();
                pointer.TriggerDown();
                GazePointer.SystemPanel = () => panel.transform;
                Assert.IsNull(pointer.Target);
                pointer.TriggerUp();
                Assert.IsFalse(recorder.ToString().Contains("click"));
                Assert.IsFalse(pointer.Peek(new Ray(Vector3.zero, Vector3.forward), out _, out _));
                var button = CreateGraphic<Image>(panel,"Panel button",new Vector2(120,80)).gameObject.AddComponent<Button>();
                pointer.UpdateGaze();
                Assert.AreSame(button.gameObject, pointer.Target);
                Assert.IsTrue(GazePointer.SystemInputActive);
                GazePointer.SystemPanel = null;
                pointer.UpdateGaze();
                Assert.AreSame(prop, pointer.Target);
            }
            finally { GazePointer.SystemPanel = previous; }
        }

        [Test]
        public void CinemaStickWaitsForReleaseAndCancelsAfterScreenSnapOrTileChange()
        {
            var stick = new BombayBlues.Experiences.CinemaDemo.StickConfirm();
            Assert.IsFalse(stick.Update(0, true, false, true));
            Assert.IsFalse(stick.Update(0, false, false, true));
            stick = default; // ScreenSnap opened while held
            Assert.IsFalse(stick.Update(0, false, true, false));
            Assert.IsFalse(stick.Update(0, true, false, true));
            Assert.IsFalse(stick.Update(1, false, true, false));
            Assert.IsFalse(stick.Update(1, true, false, true));
            Assert.IsTrue(stick.Update(1, false, true, false));
            Assert.IsFalse(stick.Update(1, false, true, false));
            Assert.IsTrue(stick.Update(0, true, true, false));
        }

        [Test]
        public void ControllerStaysInsideModalPanel()
        {
            var pointer = CreatePointer();
            var background = CreateWorldCanvas(Vector3.forward * 2f);
            var other = CreateGraphic<Image>(background,"Behind",new Vector2(90,90)).gameObject.AddComponent<Button>();
            other.transform.localPosition = Vector3.right * 180;
            var modal = CreateWorldCanvas(Vector3.forward);
            var selected = CreateGraphic<Image>(modal,"Confirm",new Vector2(80,80)).gameObject.AddComponent<Button>();
            selected.transform.localPosition = Vector3.right * 250;
            var nav = new BombayBlues.Shell.BBPadFocus();
            pointer.UpdateGaze();
            nav.Update(pointer, Vector2.right, modal.transform);
            Assert.AreSame(selected.gameObject, pointer.Target);
            selected.gameObject.SetActive(false);
            nav.Update(pointer, Vector2.zero, modal.transform);
            Assert.IsFalse(pointer.RayOverride.HasValue);
        }

        [Test]
        public void DragNeedsBothTimeAndMovement()
        {
            Assert.IsFalse(BombayBlues.Input.BBHandPinch.ShouldDrag(.05f, 12f));
            Assert.IsFalse(BombayBlues.Input.BBHandPinch.ShouldDrag(.55f, 1f));
            Assert.IsTrue(BombayBlues.Input.BBHandPinch.ShouldDrag(.25f, 6f));
        }

        [Test]
        public void DragPreviewOnlyCommitsOnRelease()
        {
            var canvas = CreateWorldCanvas(Vector3.forward);
            var track = CreateGraphic<Image>(canvas,"Seek",new Vector2(200,20)).rectTransform;
            var active = CreateGraphic<Image>(canvas,"Active",new Vector2(10,10)).rectTransform;
            var handle = CreateGraphic<Image>(canvas,"Handle",new Vector2(20,20)).rectTransform;
            var slider = track.gameObject.AddComponent<BombayBlues.UI.BBSlider>();
            slider.Initialize(track,active,handle,20);
            int commits = 0;
            slider.Clicked += value => { Assert.AreEqual(.75f, value, .001f); commits++; };
            var hit = track.TransformPoint(new Vector3(50,0,0));
            slider.Preview(hit);
            Assert.AreEqual(.75f,slider.Value,.001f);
            Assert.AreEqual(0,commits);
            slider.SetFromPoint(hit);
            Assert.AreEqual(1,commits);
        }

        [Test]
        public void FingerOnlyHoversOverOffsetButtonUntilPinch()
        {
            var pointer = CreatePointer();
            var canvas = CreateWorldCanvas(Vector3.forward * 2f);
            var centre = CreateGraphic<Image>(canvas, "Centre", new Vector2(130,90)).gameObject.AddComponent<Button>();
            var tile = CreateGraphic<Image>(canvas, "Right", new Vector2(130,90)).gameObject.AddComponent<Button>();
            tile.transform.localPosition = Vector3.right * 240;
            int headClicks = 0, fingerClicks = 0;
            centre.onClick.AddListener(() => headClicks++);
            tile.onClick.AddListener(() => fingerClicks++);
            pointer.UpdateGaze();
            Assert.AreSame(centre.gameObject, pointer.Target);
            foreach (float depth in new[] { .39f, .43f, .48f, .49f })
            {
                var tip = new Vector3(.12f, 0, 1).normalized * depth;
                pointer.RayOverride = new Ray(Vector3.zero,
                    BombayBlues.Input.BBHandCursor.RoomDirection(Vector3.zero, tip));
                pointer.UpdateGaze();
                Assert.AreSame(tile.gameObject, pointer.Target);
                pointer.Dwell(false);
                Assert.Zero(fingerClicks);
            }
            var previous = typeof(CardboardXR.Hands.PinchRouter).GetField("s_LastClick",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var lastTime = previous.GetValue(null);
            try
            {
                previous.SetValue(null,float.NegativeInfinity);
                Assert.IsTrue(CardboardXR.Hands.PinchRouter.TryTouch(pointer));
            }
            finally { previous.SetValue(null,lastTime); }
            Assert.Zero(headClicks);
            Assert.AreEqual(1, fingerClicks);
        }

        [Test]
        public void RepeatedPinchReleaseClicksReachableButtonOnce()
        {
            var pointer = CreatePointer();
            var canvas = CreateWorldCanvas(Vector3.forward * BombayBlues.Shell.BBLauncher.k_Distance);
            var button = CreateGraphic<Image>(canvas, "Tile", new Vector2(150f, 100f)).gameObject.AddComponent<Button>();
            int clicks = 0;
            button.onClick.AddListener(() => clicks++);
            pointer.RayOverride = new Ray(Vector3.zero, Vector3.forward);
            pointer.UpdateGaze();
            Assert.AreSame(button.gameObject, pointer.Target);
            Assert.AreEqual(2f, pointer.TargetDistance, .001f);
            var last = typeof(CardboardXR.Hands.PinchRouter).GetField("s_LastClick",
                System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            var previous = last.GetValue(null);
            try
            {
                last.SetValue(null, float.NegativeInfinity);
                Assert.IsTrue(CardboardXR.Hands.PinchRouter.TryTouch(pointer));
                Assert.IsFalse(CardboardXR.Hands.PinchRouter.TryTouch(pointer));
                Assert.AreEqual(1, clicks);
            }
            finally { last.SetValue(null, previous); }
        }

        [Test]
        public void WorldSpaceButton_IsClickedOverItsBackground()
        {
            var pointer = CreatePointer();
            var canvas = CreateWorldCanvas(new Vector3(0f, 0f, 2f));
            CreateGraphic<Image>(canvas, "Background", new Vector2(1000f, 1000f));
            var button = CreateGraphic<Image>(canvas, "Button", new Vector2(200f, 100f)).gameObject.AddComponent<Button>();
            var clicks = 0;
            button.onClick.AddListener(() => clicks++);

            pointer.UpdateGaze();
            Assert.AreSame(button.gameObject, pointer.Target, "The button is drawn over the background.");
            Assert.AreEqual(2f, pointer.TargetDistance, 1e-4f);

            pointer.TriggerDown();
            pointer.TriggerUp();
            Assert.AreEqual(1, clicks);
        }

        [Test]
        public void NearestTargetWins()
        {
            var pointer = CreatePointer();
            CreateCube(new Vector3(0f, 0f, 4f));
            var canvas = CreateWorldCanvas(new Vector3(0f, 0f, 2f));
            var panel = CreateGraphic<Image>(canvas, "Panel", new Vector2(500f, 500f));

            pointer.UpdateGaze();
            Assert.AreSame(panel.gameObject, pointer.Target);

            var nearCube = CreateCube(new Vector3(0f, 0f, 1f));
            pointer.UpdateGaze();
            Assert.AreSame(nearCube, pointer.Target);
        }

        [Test]
        public void RealSurfaces_DoNotHideGraphicsBehindThem()
        {
            const int realSurfaceLayer = 30;
            var pointer = CreatePointer();
            pointer.RealSurfaceMask = 1 << realSurfaceLayer;
            var surface = CreateCube(new Vector3(0f, 0f, 1f));
            surface.layer = realSurfaceLayer;
            var canvas = CreateWorldCanvas(new Vector3(0f, 0f, 2f));
            var panel = CreateGraphic<Image>(canvas, "Panel", new Vector2(500f, 500f));

            pointer.UpdateGaze();
            Assert.AreSame(panel.gameObject, pointer.Target);

            canvas.gameObject.SetActive(false);
            pointer.UpdateGaze();
            Assert.AreSame(surface, pointer.Target, "With nothing behind it, the surface is the target.");
        }

        [Test]
        public void RealSurfaces_HideOnlyUnclickableObjectsBehindThem()
        {
            const int realSurfaceLayer = 30;
            var pointer = CreatePointer();
            pointer.RealSurfaceMask = 1 << realSurfaceLayer;
            var surface = CreateCube(new Vector3(0f, 0f, 1f));
            surface.layer = realSurfaceLayer;
            CreateCube(new Vector3(0f, 0f, 3f));

            pointer.UpdateGaze();
            Assert.AreSame(surface, pointer.Target, "An object that can't be clicked, like a virtual wall, stays hidden.");

            var clickable = CreateCube(new Vector3(0f, 0f, 2f));
            clickable.AddComponent<PointerEventRecorder>();
            pointer.UpdateGaze();
            Assert.AreSame(clickable, pointer.Target);
        }

        // The virtual room's floor lined up with the detected one: whichever is a hair nearer, the
        // real surface is pointed at, every frame, rather than whichever rounding favours.
        [Test]
        public void VirtualSurfaceLevelWithARealOne_LetsTheRealOneWin()
        {
            const int realSurfaceLayer = 30;
            var pointer = CreatePointer();
            pointer.RealSurfaceMask = 1 << realSurfaceLayer;
            var real = CreateCube(new Vector3(0f, 0f, 2f));
            real.layer = realSurfaceLayer;
            var virtualFloor = CreateCube(new Vector3(0f, 0f, 1.99f));

            pointer.UpdateGaze();
            Assert.AreSame(real, pointer.Target, "1 cm nearer is level.");

            MoveTo(virtualFloor, new Vector3(0f, 0f, 2.03f));
            pointer.UpdateGaze();
            Assert.AreSame(real, pointer.Target);

            MoveTo(virtualFloor, new Vector3(0f, 0f, 1.5f));
            pointer.UpdateGaze();
            Assert.AreSame(virtualFloor, pointer.Target, "A virtual surface clearly nearer still hides the real one.");
        }

        [Test]
        public void RayOverride_PointsInsteadOfTheHead()
        {
            var pointer = CreatePointer();
            var ahead = CreateCube(new Vector3(0f, 0f, 2f));
            var aside = CreateCube(new Vector3(3f, 0f, 2f));

            pointer.UpdateGaze();
            Assert.AreSame(ahead, pointer.Target);

            pointer.RayOverride = new Ray(new Vector3(3f, 0f, 0f), Vector3.forward);
            pointer.UpdateGaze();
            Assert.AreSame(aside, pointer.Target);

            pointer.RayOverride = null;
            pointer.UpdateGaze();
            Assert.AreSame(ahead, pointer.Target);
        }

        [Test]
        public void GraphicsOutsideTheRayOrFacingAway_AreMissed()
        {
            var pointer = CreatePointer();
            var canvas = CreateWorldCanvas(new Vector3(0f, 0f, 2f));
            var offToTheSide = CreateGraphic<Image>(canvas, "Off to the side", new Vector2(100f, 100f));
            ((RectTransform)offToTheSide.transform).anchoredPosition = new Vector2(300f, 0f);

            pointer.UpdateGaze();
            Assert.IsNull(pointer.Target);

            var facingAway = CreateWorldCanvas(new Vector3(0f, 0f, 3f));
            facingAway.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            CreateGraphic<Image>(facingAway, "Facing away", new Vector2(500f, 500f));
            pointer.UpdateGaze();
            Assert.IsNull(pointer.Target);
        }

        GazePointer CreatePointer() => Track(new GameObject("Head")).AddComponent<GazePointer>();

        GameObject CreateCube(Vector3 position)
        {
            var cube = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            MoveTo(cube, position);
            return cube;
        }

        static void MoveTo(GameObject target, Vector3 position)
        {
            target.transform.position = position;
            Physics.SyncTransforms();
        }

        // One canvas unit is a millimeter.
        Canvas CreateWorldCanvas(Vector3 position)
        {
            var canvasObject = Track(new GameObject("Canvas", typeof(RectTransform)));
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvasObject.AddComponent<GazeCanvas>();
            var rect = (RectTransform)canvasObject.transform;
            rect.sizeDelta = new Vector2(1000f, 1000f);
            rect.localScale = Vector3.one * 0.001f;
            rect.position = position;
            return canvas;
        }

        static T CreateGraphic<T>(Canvas canvas, string name, Vector2 size) where T : Graphic
        {
            var graphicObject = new GameObject(name, typeof(RectTransform));
            graphicObject.transform.SetParent(canvas.transform, false);
            ((RectTransform)graphicObject.transform).sizeDelta = size;
            return graphicObject.AddComponent<T>();
        }

        GameObject Track(GameObject created)
        {
            m_Created.Add(created);
            return created;
        }
    }
}
