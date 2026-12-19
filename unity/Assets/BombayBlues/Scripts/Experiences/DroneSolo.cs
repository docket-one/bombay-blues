using System;
using System.Collections.Generic;
using CardboardXR.Demos;
using CardboardXR.Interaction;
using BombayBlues.UI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace BombayBlues.Experiences
{
    // A tabletop race seen from one fixed hangar seat. Core is the only head/camera owner.
    public sealed class DroneSolo : Demo
    {
        enum Mode { Ready, Driving, Watching, Replay, Paused, Done }
        static readonly string[] Circuits = { "Monsoon Freight", "Dockyard Switchback", "Beacon Run" };
        const float Tick = 1f / 60f, Sample = 0.1f;
        const int MaxSamples = 1200;
        [Serializable] sealed class Trace { public float time; public Vector2[] frames; }
        readonly List<Vector2> trail = new();
        readonly List<Material> materials = new();
        readonly List<Renderer[]> gates = new();
        DroneSoloRace race;
        CoreServices core;
        Transform room, route, pilot, ghost, activeMarker;
        [SerializeField] Shader m_HangarShader;
        Material stone, steel, gold, teal, rust, light, shade;
        TMP_Text circuitLabel, status, bestLabel;
        BBButton action;
        Trace playback, best;
        Mode mode, resume;
        bool headSteering;
        Quaternion neutral;

        Vector2 Steering(Gamepad pad)
        {
            var stick = pad.leftStick.ReadValue();
            if (!headSteering || stick.sqrMagnitude > .04f) return stick;
            var aim = Quaternion.Inverse(neutral) * core.Head.forward;
            return Vector2.ClampMagnitude(new Vector2(
                DroneSoloRace.Axis(aim.x), DroneSoloRace.Axis(aim.y)), 1f);
        }
        int course;
        RaceVoice voice;
        RoomTransport transport;
        readonly Dictionary<int, Transform> peers = new();
        bool muted;
        bool joined;
        float nextPose;
        ushort tick;
        string invite;

        void LeaveRoom()
        {
            transport?.Dispose();
            transport = null;
            joined = false;
            if (voice != null) voice.enabled = false;
            foreach (var peer in peers.Values)
                if (peer != null) Destroy(peer.gameObject);
            peers.Clear();
        }

        void RoomInput(Gamepad pad)
        {
            if (invite == null) return;
            if (pad?.dpad.up.wasPressedThisFrame == true)
            {
                if (transport != null) { LeaveRoom(); UpdateText(); return; }
                transport = new RoomTransport();
                _ = transport.Run($"{RoomTransport.Local}/race_{invite}_{course}");
                if (voice == null) voice = gameObject.AddComponent<RaceVoice>();
                voice.enabled = !muted;
                UpdateText();
            }
            if (transport == null) return;
            if (transport.Ended) { LeaveRoom(); UpdateText(); return; }
            if (pad?.dpad.down.wasPressedThisFrame == true)
            {
                muted = !muted;
                voice.enabled = !muted;
                UpdateText();
            }
            while (transport.Read(out var packet))
            {
                int id = packet[1];
                if (id < 1 || id > 8) continue;
                if (packet[0] == 32) { joined = true; UpdateText(); }
                else if (packet[0] == 34)
                {
                    voice.Leave(id);
                    if (peers.TryGetValue(id, out var body) && body != null) Destroy(body.gameObject);
                    peers.Remove(id);
                }
                else if (packet[0] == 35 && !muted) voice.Receive(id, packet);
                else if (packet[0] == 33 && packet.Length == 24)
                {
                    float x = BitConverter.ToSingle(packet, 4), z = BitConverter.ToSingle(packet, 12);
                    if (!(Mathf.Abs(x) <= 15 && Mathf.Abs(z) <= 15)) continue;
                    if (!peers.TryGetValue(id, out var body) || body == null)
                        peers[id] = body = Craft("Guest " + id, gold, teal);
                    body.localPosition = new Vector3(x,.23f,z);
                }
            }
            if (!joined) return;
            bool talking = voice.Talking;
            if (mode == Mode.Driving && !muted) voice.Pump(transport);
            else voice.StopMic();
            if (talking != voice.Talking) UpdateText();
            if (Time.unscaledTime < nextPose || mode != Mode.Driving) return;
            nextPose = Time.unscaledTime + .05f;
            var data = new byte[24];
            data[0] = 33;
            Buffer.BlockCopy(BitConverter.GetBytes(tick++), 0, data, 2, 2);
            Buffer.BlockCopy(BitConverter.GetBytes(pilot.localPosition.x), 0, data, 4, 4);
            Buffer.BlockCopy(BitConverter.GetBytes(pilot.localPosition.z), 0, data, 12, 4);
            transport.Send(data);
        }
        float accumulator, nextSample, replayTime;
        bool entered;
        string Key => "bombay.drone.solo.v1." + course;

        public override void OnDemoEnter(CoreServices services)
        {
            if (entered) return;
            entered = true; core = services; invite = RoomTransport.Room;
            room = new GameObject("Fixed spectator hangar").transform;
            room.SetParent(transform, false);
            Shader shader = m_HangarShader != null ? m_HangarShader : Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            stone = Paint(shader, new Color(.35f,.27f,.21f), .15f);
            steel = Paint(shader, new Color(.17f,.21f,.23f), .38f);
            gold = Paint(shader, new Color(.86f,.58f,.27f), .45f);
            teal = Paint(shader, new Color(.34f,.82f,.74f), .22f);
            rust = Paint(shader, new Color(.61f,.29f,.16f), .25f);
            light = Paint(shader, new Color(.98f,.83f,.52f), .25f);
            shade = Paint(shader, new Color(.25f,.30f,.31f), .12f);
            BuildRoom();
            BuildConsole();
            Select(0);
        }

        Material Paint(Shader shader, Color color, float smooth)
        {
            var m = new Material(shader) { color = color };
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            materials.Add(m); return m;
        }
        static Transform Box(string name, Transform parent, Material mat, Vector3 p, Vector3 s)
        {
            var obj = GameObject.CreatePrimitive(PrimitiveType.Cube); obj.name = name;
            obj.transform.SetParent(parent, false); obj.transform.localPosition = p; obj.transform.localScale = s;
            obj.GetComponent<Renderer>().sharedMaterial = mat;
            var collider = obj.GetComponent<Collider>(); collider.enabled = false; Destroy(collider);
            return obj.transform;
        }
        void BuildRoom()
        {
            Box("Grounded sandstone floor", room, stone, new Vector3(0,-1.4f,4), new Vector3(15, .5f, 22));
            Box("Weathered deck ceiling", room, shade, new Vector3(0,5.1f,4), new Vector3(15,.3f,22));
            Box("South shutter", room, steel, new Vector3(0,2,-5), new Vector3(15,6,.3f));
            Box("Harbour shutter", room, steel, new Vector3(0,2,13), new Vector3(15,6,.3f));
            foreach (int sign in new[]{ -1, 1 })
            {
                Box("Lateral sandstone wall",room,stone,new Vector3(7*sign,2,4),new Vector3(.4f,6,20));
                Box("Viewer parapet",room,steel,new Vector3(1.9f*sign,-.68f,2.1f),new Vector3(1.7f,.65f,.35f));
                for(int i=0;i<5;i++)
                {
                    float z=-3+i*3.4f;
                    Box("Riveted support",room,steel,new Vector3(6.5f*sign,1.9f,z),new Vector3(.4f,5.8f,.4f));
                    Box("Warm wayfinding strip",room,light,new Vector3(6.25f*sign,2.6f,z),new Vector3(.1f,1.4f,.24f));
                    Box("Cargo",room,i%2==0?rust:shade,new Vector3(5.3f*sign,-.6f,z+.9f),new Vector3(1.4f,1.1f,1.15f));
                }
            }
            for(int i=0;i<5;i++)
            {
                float z=-2+i*3.1f;
                Box("Span beam",room,steel,new Vector3(0,4.8f,z),new Vector3(13.5f,.4f,.38f));
                Box("Brass roof fixture",room,light,new Vector3(0,4.54f,z),new Vector3(3.5f,.07f,.18f));
            }
            for(int i=0;i<13;i++)
            {
                float y=-.53f+i*.36f;
                Box("Rolled shutter slat",room,i%4==0?shade:steel,new Vector3(0,y,12.80f),new Vector3(13.3f,.24f,.07f));
            }
            for(int i=0;i<8;i++)
            {
                float z=4.6f+i*.68f;
                foreach(int side in new[]{-1,1})
                {
                    Box("Quay deck stripe",room,i%2==0?gold:shade,new Vector3(3.36f*side,-.321f,z),new Vector3(.12f,.022f,.36f));
                    Box("Quay deck fastener",room,steel,new Vector3(3.14f*side,-.315f,z),new Vector3(.047f,.018f,.047f));
                }
            }
            var lamp = new GameObject("Hangar skylight").AddComponent<Light>();
            lamp.transform.SetParent(room, false);
            lamp.transform.localRotation = Quaternion.Euler(58,-28,0);
            lamp.type = LightType.Directional; lamp.color = new Color(1f,.89f,.74f); lamp.intensity = 1.28f;
            lamp.shadows = LightShadows.None;
            Text("Painted depot sign",room,new Vector3(0,3.3f,12.78f),.47f,"BOMBAY BLUES  /  HARBOUR FREIGHT");
            Text("South shutter sign",room,new Vector3(0,2.2f,-4.78f),.35f,"OBSERVATION DECK").transform.Rotate(0,180,0);
            Box("Raised race platform",room,steel,new Vector3(0,-.51f,7.35f),new Vector3(7.2f,.35f,6.7f));
            for(int i=0;i<13;i++)
                Box("Alternating deck marker",room,i%2==0?gold:shade,new Vector3(-3.2f+i*.54f,-.32f,4.19f),new Vector3(.46f,.024f,.15f));
        }

        static TextMeshPro Text(string name, Transform parent, Vector3 at, float scale, string text)
        {
            var label = new GameObject(name).AddComponent<TextMeshPro>();
            label.transform.SetParent(parent, false); label.transform.localPosition = at;
            label.alignment = TextAlignmentOptions.Center; label.rectTransform.sizeDelta = new Vector2(17,7);
            label.fontSize = 2.1f; label.transform.localScale = Vector3.one * scale;
            label.color = new Color(.99f,.93f,.79f); label.richText = false; label.text = text;
            return label;
        }

        void BuildConsole()
        {
            const float distance = 2.35f;
            var console = BB.Canvas("Harbour flight console", room, new Vector2(592,182), distance, BBTheme.Surface);
            console.gameObject.AddComponent<GazeCanvas>();
            Vector3 seat = room.InverseTransformPoint(core.Head.position);
            console.localPosition = new Vector3(seat.x, seat.y-.62f, seat.z+distance);
            BB.Text("Console identity",console,"DRONE RACER",BBTheme.Type.Headline,new Vector2(-103,63),new Vector2(326,31),BBTheme.AccentText,TextAlignmentOptions.Left);
            bestLabel = BB.Text("Time record",console,"",BBTheme.Type.Callout,new Vector2(182,63),new Vector2(160,30),BBTheme.AccentText,TextAlignmentOptions.Right);
            circuitLabel = BB.Text("Circuit",console,"",BBTheme.Type.Title1,new Vector2(0,31),new Vector2(552,37),BBTheme.OnSurface);
            status = BB.Text("Flight status",console,"",BBTheme.Type.Body,new Vector2(0,-5),new Vector2(554,31),BBTheme.OnSurfaceVariant);
            action = BB.Button("Race action",console,"Watch race",BBButton.Variant.Filled,new Vector2(-203,-56),Activate,width:156);
            BB.Button("Choose next circuit",console,"Circuit",BBButton.Variant.Outlined,new Vector2(-56,-56),Change,width:120);
            BB.Button("Play best recording",console,"Replay best",BBButton.Variant.Outlined,new Vector2(73,-56),ReplayBest,width:132);
            BB.Button("Return home",console,"Home",BBButton.Variant.Text,new Vector2(211,-56),() => core.Demos.ExitToLobby(),width:130);
        }

        void Select(int index)
        {
            LeaveRoom();
            course=index; best = Read(); Reset(Mode.Ready);
        }
        Trace Read()
        {
            try
            {
                var raw=PlayerPrefs.GetString(Key,"");
                if (raw.Length>110000) return null;
                var data=JsonUtility.FromJson<Trace>(raw);
                return data?.frames!=null && data.frames.Length>1 && data.frames.Length<=MaxSamples && data.time>0 && data.time<=120 ? data : null;
            }
            catch (Exception) { return null; }
        }
        void Reset(Mode next)
        {
            race=new DroneSoloRace(course); mode=next; trail.Clear(); accumulator=0; nextSample=0; replayTime=0;
            if (route!=null) { route.gameObject.SetActive(false); Destroy(route.gameObject); }
            route=new GameObject("Fictional miniature course").transform; route.SetParent(room,false);
            gates.Clear();
            for(int i=0;i<race.Gates.Length;i++)
            {
                var point=race.Gates[i]; var at=At(point);
                var left=Box("Gate pillar", route, steel,at+new Vector3(-.57f,0,0),new Vector3(.13f,1.05f,.14f));
                var right=Box("Gate pillar",route,steel,at+new Vector3(.57f,0,0),new Vector3(.13f,1.05f,.14f));
                var top=Box("Gate beam",route,steel,at+new Vector3(0,.51f,0),new Vector3(1.25f,.15f,.15f));
                gates.Add(new[]{left.GetComponent<Renderer>(),right.GetComponent<Renderer>(),top.GetComponent<Renderer>()});
                Text("Gate "+(i+1),route,at+new Vector3(0,.83f,0),.25f,(i+1).ToString());
            }
            activeMarker=Box("Next checkpoint diamond",route,light,Vector3.zero,new Vector3(.30f,.30f,.075f));
            activeMarker.localRotation=Quaternion.Euler(0,0,45);
            pilot=Craft("Pilot",rust,light); ghost=Craft("Personal best replay",teal,teal);
            ghost.gameObject.SetActive(next==Mode.Driving && best!=null); pilot.localPosition=At(race.Position); Mark(); UpdateText();
        }
        Transform Craft(string title,Material outer,Material inner)
        {
            var body=new GameObject(title).transform; body.SetParent(route,false);
            Box("Hollow hull",body,outer,Vector3.zero,new Vector3(.35f,.17f,.4f));
            Box("Arm",body,outer,Vector3.zero,new Vector3(.68f,.09f,.13f));
            foreach(int i in new[]{-1,1})
                Box("Rotor guard",body,inner,new Vector3(.29f*i,0,.02f),new Vector3(.18f,.085f,.27f));
            Box("Nose",body,inner,new Vector3(0,.035f,.19f),new Vector3(.19f,.16f,.15f));
            return body;
        }
        static Vector3 At(DroneSoloRace.Point p) => new Vector3(p.X,.23f,p.Z);
        static Vector3 At(Vector2 p) => new Vector3(p.x,.23f,p.y);
        void Mark()
        {
            activeMarker.gameObject.SetActive(!race.Finished);
            if(!race.Finished)activeMarker.localPosition=At(race.Gates[race.TargetIndex])+new Vector3(0,1.15f,0);
            for(int i=0;i<gates.Count;i++)
                foreach(var r in gates[i]) r.sharedMaterial=!race.Finished && i==race.TargetIndex?gold:steel;
        }
        void Change() { if(mode!=Mode.Driving && mode!=Mode.Watching && mode!=Mode.Replay) Select((course+1)%Circuits.Length); }
        void ReplayBest()
        {
            if(best==null){status.text="NO PERSONAL BEST  /  Finish a timed run";return;}
            if(mode==Mode.Driving || mode==Mode.Watching || mode==Mode.Replay) return;
            playback=best; Reset(Mode.Replay);
        }
        void Activate()
        {
            if(mode==Mode.Paused)
            {
                if(resume!=Mode.Driving || Gamepad.current!=null){mode=resume;UpdateText();}
                else Reset(Mode.Watching);
                return;
            }
            if(mode==Mode.Driving || mode==Mode.Watching || mode==Mode.Replay){Pause();return;}
            Reset(Gamepad.current!=null?Mode.Driving:Mode.Watching);
        }
        void Pause(){voice?.StopMic();resume=mode;mode=Mode.Paused;UpdateText();}
        void OnApplicationPause(bool p){if(p)LeaveRoom();if(p&&(mode==Mode.Driving||mode==Mode.Watching||mode==Mode.Replay))Pause();}
        static void Apply(Transform craft,Trace tape,float elapsed)
        {
            var segment=Mathf.Clamp(elapsed/Sample,0,tape.frames.Length-1);
            int index=Mathf.FloorToInt(segment);
            craft.localPosition=At(Vector2.Lerp(tape.frames[index],tape.frames[Mathf.Min(index+1,tape.frames.Length-1)],segment-index));
        }
        void Update()
        {
            if(!entered)return;
            if (CardboardXR.Interaction.GazePointer.SystemInputActive) return;
            var pad=Gamepad.current;
            RoomInput(pad);
            if(pad?.buttonEast.wasPressedThisFrame==true){core.Demos.ExitToLobby();return;}
            if(pad?.buttonSouth.wasPressedThisFrame==true || pad?.startButton.wasPressedThisFrame==true)Activate();
            if(pad?.dpad.right.wasPressedThisFrame==true)Change();
            if (pad?.rightStickButton.wasPressedThisFrame == true)
            {
                headSteering = !headSteering;
                neutral = core.Head.rotation;
                UpdateText();
            }
            if (headSteering && pad?.leftStickButton.wasPressedThisFrame == true)
                neutral = core.Head.rotation;
            if(pad?.buttonNorth.wasPressedThisFrame==true)ReplayBest();
            if(mode==Mode.Replay)
            {
                replayTime+=Time.unscaledDeltaTime;Apply(pilot,playback,replayTime);
                if(replayTime>=playback.time)mode=Mode.Done;
                UpdateText();return;
            }
            if(mode!=Mode.Driving&&mode!=Mode.Watching)return;
            bool driven=mode==Mode.Driving;
            if(driven&&pad==null){Pause();return;}
            accumulator+=Mathf.Min(Time.unscaledDeltaTime,0.10f);
            while(accumulator>=Tick&&!race.Finished&&race.Seconds<120)
            {
                accumulator-=Tick;
                var v=driven?Steering(pad):Vector2.zero;
                if(!driven){var assist=race.Assist();v=new Vector2(assist.X,assist.Z);}
                int previous=race.Passed; race.Step(v.x,v.y,Tick);
                if(driven&&race.Seconds>=nextSample&&trail.Count<MaxSamples){trail.Add(new Vector2(race.Position.X,race.Position.Z));nextSample+=Sample;}
                if(previous!=race.Passed)Mark();
            }
            pilot.localPosition=At(race.Position);
            if(driven&&best!=null)Apply(ghost,best,race.Seconds);
            if(race.Finished||race.Seconds>=120)
            {
                if(driven&&race.Finished&&(best==null||race.Seconds<best.time))
                {
                    best=new Trace{time=race.Seconds,frames=trail.ToArray()};
                    PlayerPrefs.SetString(Key,JsonUtility.ToJson(best));PlayerPrefs.Save();
                }
                mode=Mode.Done;
            }
            UpdateText();
        }
        void UpdateText()
        {
            string bestTime=best==null?"--":best.time.ToString("0.0")+" s";
            string header=Circuits[course].ToUpperInvariant()+"  /  "+(course+1)+"/3";
            string readout=mode switch {
                Mode.Ready => "A start   /   Stick steer   /   R3 head steering",
                Mode.Driving => $"GATE {race.TargetIndex+1}  |  LAP {race.Passed/race.Gates.Length+1}/2  |  {race.Seconds:0.0} s",
                Mode.Watching => $"EXHIBITION  |  GATE {race.TargetIndex+1}  |  {race.Seconds:0.0} s",
                Mode.Replay => $"PERSONAL BEST REPLAY  |  {replayTime:0.0} s",
                Mode.Paused => "PAUSED  /  Reconnect your pad or watch instead.",
                _ => race.Finished?$"FINISH  |  {race.Seconds:0.0} s":playback!=null&&replayTime>=playback.time?"REPLAY COMPLETE":"TIME LIMIT / TRY AGAIN"
            };
            if(circuitLabel.text!=header)circuitLabel.text=header;
            if(status.text!=readout)status.text=readout;
            string record=headSteering ? "HEAD / L3 centre" : "BEST "+bestTime;
            if (invite != null)
                record = transport == null ? "Up: join" : !joined ? "Joining" : muted ? "Muted" : voice.Talking ? "MIC ON" : "Left: talk";
            if(bestLabel.text!=record)bestLabel.text=record;
            action.Text=mode==Mode.Paused?"Resume / Watch":mode==Mode.Driving||mode==Mode.Watching||mode==Mode.Replay?"Pause":Gamepad.current==null?"Watch race":"Start race";
        }
        public override void OnDemoExit(CoreServices unused)
        {
            LeaveRoom();
            entered=false;
            if(room!=null){room.gameObject.SetActive(false);Destroy(room.gameObject);}
            foreach(var m in materials)Destroy(m);
            materials.Clear();gates.Clear();
        }
    }
    public sealed class DroneSoloClick : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        Action click; Renderer face; Material plain, focus;
        public void Init(Action callback,Renderer renderer,Material normal,Material active)
        { click=callback;face=renderer;plain=normal;focus=active; }
        public void OnPointerClick(PointerEventData data)=>click?.Invoke();
        public void OnPointerEnter(PointerEventData data){face.sharedMaterial=focus;}
        public void OnPointerExit(PointerEventData data){face.sharedMaterial=plain;}
    }
}
