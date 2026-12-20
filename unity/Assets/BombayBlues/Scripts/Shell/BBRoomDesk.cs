using BombayBlues.Input;
using BombayBlues.UI;
using CardboardXR.Demos;
using CardboardXR.Hands;
using CardboardXR.Interaction;
using CardboardXR.Stereo;
using TMPro;
using UnityEngine;

namespace BombayBlues.Shell
{
    // Anchors belong to the AR session. The shell keeps its own transforms
    // so a lost anchor cannot destroy the launcher or a held clock.
    public sealed class BBRoomDesk : MonoBehaviour, IPinchHandler
    {
        CoreServices core;
        RoomBoundary room;
        BBLauncher launcher;
        RectTransform bar;
        BBButton apps, scan, pin, clock;
        TMP_Text status, time;
        Transform windowAnchor, clockAnchor;
        Pose windowOffset;
        int windowRevision, clockRevision;
        bool following, placing, pinning, addingClock;
        float yaw, speed, refresh;
        BBGrabbable prop;
        Material finish;
        Vector3 lastPoint;
        bool wasOpen;
        int minute = -1;
        public bool WindowLocated => windowAnchor && room.Located(windowAnchor);
        public bool Active => bar && bar.gameObject.activeSelf;

        public void Initialize(CoreServices services, BBLauncher library, UnityEngine.Events.UnityAction recenter,
            UnityEngine.Events.UnityAction settings, UnityEngine.Events.UnityAction leave)
        {
            core = services;
            room = core.Boundary;
            launcher = library;
            bar = BB.Canvas("Room toolbar", transform, new Vector2(652,111), 1.35f,
                new Color(.055f,.067f,.105f,.94f), 43f);
            bar.gameObject.AddComponent<GazeCanvas>();
            BBButton Item(int i, string icon, string label, UnityEngine.Events.UnityAction action) =>
                BB.ToolbarItem(label,bar,icon,label,new Vector2((i-3)*90,10),90,action);
            apps = Item(0,"apps","Apps",ToggleApps);
            Item(1,"recenter","Recenter",recenter);
            scan = Item(2,"room","Scan",ToggleScan);
            pin = Item(3,"screen-size","Pin",TogglePin);
            clock = Item(4,"timer","Clock",ToggleClock);
            Item(5,"settings","Controls",settings);
            Item(6,"home","Home",leave);
            status = BB.Text("Tracking",bar,"",BBTheme.Type.Caption,new Vector2(0,-36),new Vector2(598,22),BBTheme.AccentText);
            foreach (var t in bar.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 5;
            bar.gameObject.SetActive(false);
        }

        public void Enter()
        {
            launcher.SetRoom(true);
            launcher.Window.BeforeMove = Unpin;
            PinchRouter.Handler = this;
            bar.gameObject.SetActive(true);
            Summon();
            Refresh();
        }

        public void Summon()
        {
            yaw = BBFollow.HeadingOf(core.Head,0);
            following = false;
            speed = 0;
            if (!placing && !windowAnchor && !pinning) launcher.Open(core.Head.position,yaw);
            core.Gaze.RequireNewAim();
        }

        public void Leave()
        {
            if (!Active) return;
            if (PinchRouter.Handler == this) PinchRouter.Clear();
            Unpin();
            RemoveClock();
            launcher.Window.BeforeMove = null;
            launcher.SetRoom(false);
            room.FinishScan();
            bar.gameObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (PinchRouter.Handler == this) PinchRouter.Clear();
            if (finish) Destroy(finish);
            if (prop) Destroy(prop.gameObject);
        }

        public void ToggleApps()
        {
            if (placing) { CancelPlacement(); return; }
            Unpin();
            if (launcher.IsOpen) launcher.Close();
            else launcher.Open(core.Head.position,yaw);
            core.Gaze.RequireNewAim();
        }

        public void ToggleScan()
        {
            if (room.FullScan) room.FinishScan();
            else room.ScanRoom();
            Refresh();
        }

        public void Unpin()
        {
            windowRevision++;
            pinning = false;
            room.Unpin(windowAnchor);
            windowAnchor = null;
        }

        public async void TogglePin()
        {
            if (windowAnchor || pinning) { Unpin(); return; }
            if (!launcher.IsOpen || !room.TrackingRoom)
            {
                BBToasts.Show("room", "Open Apps and slowly look around to track the room");
                return;
            }
            var revision = ++windowRevision;
            pinning = true;
            var root = launcher.Window.transform;
            var pose = new Pose(launcher.Window.Centre, root.rotation);
            var anchor = await CreateAnchor(pose);
            if (!this || revision != windowRevision || !Active)
            {
                if (room) room.Unpin(anchor);
                return;
            }
            pinning = false;
            if (!anchor) { BBToasts.Show("room","Could not pin here. Scan the room and retry"); return; }
            windowAnchor = anchor;
            windowOffset = Relative(pose, new Pose(root.position,root.rotation));
            BBToasts.Show("check","Pinned here. Drag to unpin");
        }

        async Awaitable<Transform> CreateAnchor(Pose pose)
        {
            try { return await room.Pin(pose); }
            catch (System.Exception error)
            {
                Debug.LogWarning("[Room] Anchor unavailable " + error.GetType().Name);
                return null;
            }
        }

        public static Pose Relative(Pose origin, Pose world)
        {
            var inverse = Quaternion.Inverse(origin.rotation);
            return new Pose(inverse * (world.position-origin.position), inverse * world.rotation);
        }

        public static Pose Follow(Pose anchor, Pose offset) =>
            new Pose(anchor.position + anchor.rotation * offset.position, anchor.rotation * offset.rotation);

        public void ToggleClock()
        {
            if (placing) { CancelPlacement(); return; }
            if (prop || addingClock) { RemoveClock(); return; }
            if (!room.TrackingRoom || room.UpwardSurfaces == 0)
            {
                room.ScanRoom();
                BBToasts.Show("room","Scan a table, then choose Clock");
                return;
            }
            wasOpen = launcher.IsOpen;
            Unpin();
            launcher.Close();
            placing = true;
            room.ShowAll = true;
            Refresh();
        }

        void CancelPlacement()
        {
            placing = false;
            room.ShowAll = false;
            if (wasOpen) launcher.Open(core.Head.position,yaw);
            core.Gaze.RequireNewAim();
        }

        public bool TryBeginPinch(GameObject target, PinchSource source)
        {
            if (!placing || source != PinchSource.Hand) return false;
            var ray = core.Gaze.RayOverride ?? new Ray(core.Head.position, core.Head.forward);
            if (!room.DeskPoint(ray,out var point))
            {
                BBToasts.Show("room","Point inside a scanned surface");
                return true;
            }
            CancelPlacement();
            PutClock(point);
            return true;
        }

        public void EndPinch() { }

        void RemoveClock()
        {
            clockRevision++;
            addingClock = placing = false;
            room.ShowAll = false;
            room.Unpin(clockAnchor);
            clockAnchor = null;
            if (prop) Destroy(prop.gameObject);
            prop = null;
            if (finish) Destroy(finish);
            finish = null;
        }

        async void PutClock(Vector3 point)
        {
            var rev = ++clockRevision;
            addingClock = true;
            var pose = new Pose(point,Quaternion.Euler(0,BBFollow.HeadingOf(core.Head,yaw),0));
            var anchor = await CreateAnchor(pose);
            if (!this || rev != clockRevision || !Active)
            {
                if (room) room.Unpin(anchor);
                return;
            }
            addingClock = false;
            if (!anchor)
            {
                BBToasts.Show("room","Placement failed. Check tracking");
                if (prop) prop.transform.position = lastPoint + Vector3.up * .045f;
                return;
            }
            room.Unpin(clockAnchor);
            clockAnchor = anchor;
            lastPoint = point;
            if (!prop) MakeClock();
            prop.transform.SetPositionAndRotation(point + Vector3.up * .045f,pose.rotation);
            minute = -1;
        }

        void MakeClock()
        {
            var root = new GameObject("Room clock");
            root.AddComponent<BoxCollider>().size = new Vector3(.16f,.09f,.052f);
            prop = root.AddComponent<BBGrabbable>();
            prop.Configure(false,Vector3.zero,Vector3.zero,.055f);
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.transform.SetParent(root.transform,false);
            body.transform.localScale = new Vector3(.16f,.09f,.052f);
            var renderer = body.GetComponent<Renderer>();
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            finish = lit ? new Material(lit) : renderer.material;
            finish.color = new Color(.08f,.13f,.20f);
            renderer.sharedMaterial = finish;
            var face = BB.Canvas("Clock face",root.transform,new Vector2(152,83),.70f,
                new Color(.025f,.032f,.05f),12);
            face.localPosition = Vector3.back * .027f;
            time = BB.Text("Time",face,"",BBTheme.Type.Title1,new Vector2(0,6),new Vector2(148,48),Color.white);
            time.fontSize = 39;
            BB.Surface("Accent",face,new Vector2(0,-25),new Vector2(44,3),BBTheme.AccentText,1.5f);
            prop.Grabbed += _ => { clockRevision++; addingClock = false; };
            prop.Released += (_,__) =>
            {
                if (!Active || !prop) return;
                if (room.DeskPoint(new Ray(prop.transform.position + Vector3.up * .08f,Vector3.down),out var point))
                    PutClock(point);
                else BBToasts.Show("room","Returned to the last surface");
            };
        }

        public static string Message(bool locating, bool scanning, bool placing, int surfaces)
        {
            if (!locating) return scanning ? "Scanning   ·   Slowly look around a well-lit room" : "Move your head slowly to start room tracking";
            if (placing) return "Point at a scanned table and pinch to place the clock";
            if (!scanning && surfaces == 0) return "No surfaces found   ·   Select Scan to try again";
            return (scanning ? "Scanning" : "6DoF active") + "   ·   " + surfaces +
                (surfaces == 1 ? " surface" : " surfaces") + (scanning ? "   ·   Select Stop to finish" : "");
        }

        public static string ScanHint(bool detecting, float travel)
        {
            if (!detecting) return "Starting surface detection…";
            return travel < .18f ? "Move sideways slowly while looking at a table" :
                "Keep the tabletop visible   ·   Include edges and texture";
        }

        void Refresh()
        {
            scan.Selected = room.FullScan;
            scan.Label.text = room.FullScan ? "Stop" : "Scan";
            apps.Selected = launcher.IsOpen;
            pin.Selected = windowAnchor || pinning;
            pin.Label.text = windowAnchor ? "Unpin" : pinning ? "Cancel" : "Pin";
            clock.Selected = placing || prop || addingClock;
            clock.Label.text = placing || addingClock ? "Cancel" : prop ? "Remove" : "Clock";
            status.text = core.Fusion.NeedsLight ? "More light needed   ·   Face a brighter surface" :
                room.TrackingRoom && room.FullScan && !placing && room.UpwardSurfaces == 0 ?
                    ScanHint(room.HorizontalDetection, room.ScanTravel) :
                Message(room.TrackingRoom,room.FullScan,placing,room.SurfaceCount);
            refresh = Time.unscaledTime + .3f;
        }

        void LateUpdate()
        {
            if (!Active) return;
            yaw = BBFollow.Yaw(yaw,BBFollow.HeadingOf(core.Head,yaw),28f,ref following,ref speed,Time.unscaledDeltaTime);
            BBPlace.Around(bar,core.Head.position,yaw,-23f,1.35f);
            if (Time.unscaledTime >= refresh) Refresh();
            if (windowAnchor && room.Located(windowAnchor))
            {
                var pose = Follow(new Pose(windowAnchor.position,windowAnchor.rotation),windowOffset);
                launcher.Window.transform.SetPositionAndRotation(pose.position,pose.rotation);
            }
            if (!prop || prop.IsHeld) return;
            if (!clockAnchor && !addingClock)
            {
                RemoveClock();
                BBToasts.Show("room","Clock anchor lost. Scan again");
                return;
            }
            if (room.Located(clockAnchor))
            {
                lastPoint = clockAnchor.position;
                prop.transform.SetPositionAndRotation(lastPoint + Vector3.up * .045f,clockAnchor.rotation);
            }
            var now = System.DateTime.Now;
            if (minute == now.Minute) return;
            minute = now.Minute;
            time.text = now.ToString("HH:mm");
        }
    }
}
