using UnityEngine;

namespace BombayBlues.Experiences
{
    // Night Circuit as you see it: every car on its own physics, its damage and its crew, the road going past, rain on your visor. The film
    // and the game both use it. Your head never moves: the circuit is placed round it (design.md 7.3).
    public sealed class CircuitStage : MonoBehaviour
    {
        static readonly int s_From = Shader.PropertyToID("_CircuitFrom"), s_To = Shader.PropertyToID("_CircuitTo"), s_Velocity = Shader.PropertyToID("_CircuitVelocity"),
            s_Way = Shader.PropertyToID("_CircuitWay"), s_Time = Shader.PropertyToID("_CircuitTime"), s_Night = Shader.PropertyToID("_CircuitNight"), s_Wet = Shader.PropertyToID("_CircuitWet"),
            s_At = Shader.PropertyToID("_CarAt"), s_Sun = Shader.PropertyToID("_CarSun"), s_Brake = Shader.PropertyToID("_CarBrake"), s_Dash = Shader.PropertyToID("_CarDash"), s_Race = Shader.PropertyToID("_CarRace"), s_Rear = Shader.PropertyToID("_Rear"), s_Parts = Shader.PropertyToID("_CarParts"), s_Glass = Shader.PropertyToID("_CircuitGlass"),
            s_Wheel = Shader.PropertyToID("_CarWheel"), s_Hurt = Shader.PropertyToID("_CarHurt"), s_Tyres = Shader.PropertyToID("_CarTyres"), s_Number = Shader.PropertyToID("_CarNumber");

        // Where your eyes rest, in the car.
        public static readonly Vector3 Seat = new(0f, 0.86f, -1.62f);
        // The shade on the road, looked up here so cars darken under trees: every 4 m round, 9 places across.
        public const int ShadeAcross = 9;
        public const float ShadeStep = 4f, ShadeWide = 3f;

        [SerializeField] Transform m_World, m_Sky;
        [Tooltip("Yours first.")]
        [SerializeField] CircuitBody[] m_Bodies;
        [SerializeField] CircuitMarks m_Marks;
        [SerializeField] MeshFilter m_Clouds;
        [SerializeField] GameObject m_Glass, m_Glare;
        [SerializeField] Camera m_Behind;
        [SerializeField] CircuitCrew[] m_Crews;

        // How much more the body leans on its springs than a real one's: seen, not driven.
        float Leaning => m_Calm ? 1f : 2.4f;
        // Where your eyes' frame has got to: it follows the car late and softly, so the car shakes and leans round you.
        float m_High, m_Nose, m_Lean, m_Blown;
        bool m_Calm;
        CircuitLine m_Line;
        CircuitTrack m_Track;
        CircuitWreck m_Wreck;
        int[] m_Lost;
        float m_LastTime;
        MaterialPropertyBlock m_Block;
        RenderTexture m_Rear;

        // As many as Grid put out; yours first.
        public CircuitCar[] Cars { get; private set; } = new CircuitCar[0];
        public CircuitPilot[] Pilots { get; private set; } = new CircuitPilot[0];
        public int Most => m_Bodies.Length;
        public Transform World => m_World;
        // Who is being served, for the crews to work on; none outside a race.
        public CircuitPits Pits;
        public CircuitHead Head { get; private set; } = new();
        public CircuitMarks Marks => m_Marks;
        public CircuitDust Dust { get; } = new();
        // What your dash shows: place, lap, seconds to the car in front (-1: nobody), laps in all; and how your three
        // parts of the lap went (CircuitTimes.Mark).
        public Vector4 Race = new(3f, 1f, 0.6f, 3f), Parts = new(2f, 1f, 0f, 0f);
        // Two cars met: which, how each was going just before, and how hard (m/s).
        public System.Action<int, int, Vector3, Vector3, float> Met;
        public Camera Behind => m_Behind;

        public void Begin(Transform eye, bool calm = false)
        {
            (m_Calm, m_Block) = (calm, new MaterialPropertyBlock());
            m_Glass.transform.SetParent(eye, false);
            m_Marks.Begin();
            m_Clouds.sharedMesh = Dust.Begin();
            foreach (var body in m_Bodies)
                body.Begin();
            m_Rear = new RenderTexture(512, 256, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            m_Behind.targetTexture = m_Rear;
        }

        // Another circuit: its line and its scenery.
        public void Use(CircuitLine line, CircuitTrack track)
        {
            (m_Line, m_Track) = (line, track);
            track.transform.SetParent(m_World, false);
            track.Use();
            Dust.Gravel = track.Stones.gamma * 0.95f;
            m_Wreck?.Drop();
            m_Wreck = new CircuitWreck(line, m_World);
            m_Marks.Clear();
        }

        void OnDestroy()
        {
            if (m_Rear != null)
                m_Rear.Release();
            if (m_Glass != null)
                DestroyImmediate(m_Glass);
            if (m_Clouds != null)
                DestroyImmediate(m_Clouds.sharedMesh);
        }

        float Sun(float round, float across)
        {
            var rows = m_Track.Shade.Length / ShadeAcross;
            float a = Mathf.Repeat(round / ShadeStep, rows), b = Mathf.Clamp(across / ShadeWide + (ShadeAcross - 1) / 2f, 0f, ShadeAcross - 1.001f);
            int i = (int)a % rows, j = (int)b;
            float Row(int row) => Mathf.Lerp(m_Track.Shade[row * ShadeAcross + j], m_Track.Shade[row * ShadeAcross + j + 1], b - j);
            return Mathf.Lerp(Row(i), Row((i + 1) % rows), a - (int)a) / 255f;
        }

        void Follow(float seconds)
        {
            var car = Cars[0];
            float E(float speed) => seconds <= 0f ? 1f : 1f - Mathf.Exp(-seconds * speed);
            m_High = Mathf.Lerp(m_High - (seconds <= 0f ? 0f : -car.Going.magnitude * seconds * m_Line.Along(car.Round).y * Mathf.Sign(car.Forward)), car.Lift - CircuitCar.Rest, E(16f));
            m_Nose = Mathf.Lerp(m_Nose, car.RoadNose + (car.Nose - car.RoadNose) * 0.6f, E(8f));
            m_Lean = Mathf.Lerp(m_Lean, car.RoadLean * 0.8f + (car.Lean - car.RoadLean) * 0.6f, E(6f));
        }
        // Moves everyone. you: drives your car instead of its pilot.
        public void Step(float seconds, System.Action<CircuitCar, CircuitPilot> you = null)
        {
            var many = Cars.Length;
            for (var i = 0; i < many; i++)
            {
                if (Cars[i].Gone)
                    continue;
                Pilots[i].Mind(Cars[i], Cars, seconds);
                if (i == 0 && you != null)
                    you(Cars[0], Pilots[0]);
                else
                    Pilots[i].Drive(Cars[i]);
            }
            for (var i = 0; i < many; i++)
                if (!Cars[i].Gone)
                    Cars[i].Move(seconds);
            for (var i = 0; i < many; i++)
                for (var j = i + 1; j < many; j++)
                {
                    if (Cars[i].Gone || Cars[j].Gone)
                        continue;
                    var (a, b) = (Cars[i].Going, Cars[j].Going);
                    var hard = CircuitCar.Meet(Cars[i], Cars[j]);
                    if (hard > 0f)
                        Met?.Invoke(i, j, a, b, hard);
                }
            Head.Move(Cars[0], seconds);
            Follow(seconds);
            m_Blown += (Cars[0].Speed / 90f * 0.95f - 0.035f) * seconds;
            for (var i = 0; i < many; i++)
            {
                var car = Cars[i];
                Part(i);
                // Too far off to see its marks and smoke.
                if (car.Gone || (car.At - Cars[0].At).sqrMagnitude > 280f * 280f)
                {
                    (car.Struck, car.Popped) = (default, -1);
                    continue;
                }
                for (var w = 0; w < 4; w++)
                {
                    ref var wheel = ref car.Wheels[w];
                    var level = wheel.On == CircuitGround.Road ? Mathf.InverseLerp(1.15f, 3.2f, wheel.Sliding) * Mathf.InverseLerp(300f, 2600f, wheel.Load) * Mathf.InverseLerp(1f, 5f, car.Speed) : 0f;
                    // A rim or the floor scores the road.
                    if (wheel.Burst || wheel.Lost)
                        level = Mathf.Max(level, 0.6f * Mathf.InverseLerp(1f, 6f, car.Speed));
                    Marks.Lay(i * 4 + w, Foot(car, w), car.Ahead, level);
                }
                Dust.Raise(i, car, Foot, seconds);
            }
            Dust.Blow(Cars, seconds);
            m_Wreck.Move(seconds);
        }

        // What a car has lost since last time flies off it.
        void Part(int which)
        {
            var (car, body) = (Cars[which], m_Bodies[which]);
            var lost = car.Lost & ~m_Lost[which];
            m_Lost[which] = car.Lost;
            for (var i = 0; lost != 0 && i < 8; i++)
                if ((lost & 1 << i) != 0)
                    m_Wreck.Fly(body.Loose[i], m_World.worldToLocalMatrix * body.Loose[i].transform.localToWorldMatrix, car, i >= 4, Sun(car.Round, car.Across));
        }

        static Vector3 Foot(CircuitCar car, int w)
        {
            var p = car.At + car.Ahead * (w < 2 ? CircuitCar.FrontAxle : CircuitCar.RearAxle) + car.Right * ((w % 2 == 0 ? -1f : 1f) * (w < 2 ? 0.80f : 0.76f));
            p.y = car.Wheels[w].Ground;
            return p;
        }
        static (Vector3, Quaternion) Frame(CircuitCar car, float high, float nose, float lean)
        {
            var q = Quaternion.Euler(0f, car.Yaw * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-nose * Mathf.Rad2Deg, 0f, -lean * Mathf.Rad2Deg);
            return (new Vector3(car.At.x, high, car.At.z) + q * new Vector3(0f, 0f, CircuitCar.FrontAxle), q);
        }
        void Dress(int which, float time)
        {
            var (car, body) = (Cars[which], m_Bodies[which]);
            var far = (car.At - m_From).sqrMagnitude;
            var near = which == 0 || far < 46f * 46f;
            if (body.Whole.gameObject.activeSelf != near)
                body.Whole.gameObject.SetActive(near);
            if (body.Far != null && body.Far.enabled == near)
                body.Far.enabled = !near;
            var rough = 0.0006f + 0.0010f * (car.Runs ? car.Revs : 0f) + 0.0014f * (1f - car.Health);
            foreach (var wheel in car.Wheels)
                rough += wheel.On == CircuitGround.Road ? 0.0004f * Mathf.Clamp01(wheel.Sliding - 1f) : 0.0016f * Mathf.Clamp01(car.Speed / 20f);
            // A torn tyre beats the car up and down.
            foreach (var wheel in car.Wheels)
                rough += wheel.Burst ? 0.004f * Mathf.Clamp01(car.Speed / 15f) : 0f;
            var sun = Sun(car.Round, car.Across);
            var team = (which - 1) % 10;
            m_Block.Clear();
            m_Block.SetVector(s_At, new Vector4(car.Round, car.Across, car.Speed / 2.26f, car.Revs));
            m_Block.SetFloat(s_Sun, sun);
            m_Block.SetFloat(s_Brake, car.Brake);
            // Two in a team: 7 and 8, 17 and 18, and so on.
            m_Block.SetFloat(s_Number, which == 0 ? 0f : 1f + team * 4f + (which - 1) / 10 * 41f % 50f);
            m_Block.SetFloat(s_Hurt, Mathf.Clamp01((1f - car.Health) * 0.8f));
            if (which == 0)
            {
                m_Block.SetVector(s_Dash, new Vector4(car.Speed * 3.6f, car.Reverse ? 10f : car.Gear, car.Health, car.Fuel / CircuitCar.Tank));
                m_Block.SetVector(s_Race, Race);
                m_Block.SetTexture(s_Rear, m_Rear);
                m_Block.SetVector(s_Parts, Parts);
                float Left(in CircuitCar.Wheel wheel) => wheel.Lost ? -2f : wheel.Burst ? -1f : 1f - wheel.Wear;
                m_Block.SetVector(s_Tyres, new Vector4(Left(car.Wheels[0]), Left(car.Wheels[1]), Left(car.Wheels[2]), Left(car.Wheels[3])));
            }
            if (!near)
                body.Far.SetPropertyBlock(m_Block);
            else
            {
                foreach (var part in body.Rest)
                    part.SetPropertyBlock(m_Block);
                for (var i = 0; i < 4; i++)
                {
                    m_Block.SetFloat(s_Hurt, 1f - (i == 0 ? car.FrontWing : i == 1 ? car.RearWing : car.Radiator[i - 2]));
                    body.Loose[i].GetComponent<Renderer>().SetPropertyBlock(m_Block);
                }
                for (var w = 0; w < 4; w++)
                {
                    ref var wheel = ref car.Wheels[w];
                    m_Block.SetVector(s_Wheel, new Vector4(wheel.Wear, Mathf.InverseLerp(560f, 1250f, wheel.Disc), wheel.Burst ? 1f : 0f, 1f + (int)car.Tyre));
                    body.Rims[w].SetPropertyBlock(m_Block);
                }
                body.Bend(car, time);
            }
            // The body rides on its springs and trembles with the engine; the wheels stay on the road.
            float Shake(float seed) => (Mathf.PerlinNoise(time * 23f, seed) - 0.5f) * 2f + (Mathf.PerlinNoise(time * 41f, seed + 9f) - 0.5f);
            var (p, q) = Frame(car, car.Lift - CircuitCar.Rest, car.RoadNose + (car.Nose - car.RoadNose) * Leaning, car.RoadLean + (car.Lean - car.RoadLean) * Leaning);
            var raised = Vector3.up * m_Raised[which];
            body.transform.SetLocalPositionAndRotation(p + raised + q * new Vector3(Shake(which + 1f) * 0.5f, Shake(which + 2f), 0f) * rough, q);
            if (!near)
                return;
            for (var w = 0; w < 4; w++)
            {
                var hub = body.Wheels[w].parent;
                // On its rim it sits lower; a bent arm lets it lean and points it aside.
                var place = Foot(car, w) + raised + Vector3.up * (0.36f - (car.Wheels[w].Burst ? 0.075f : 0f));
                hub.localPosition = body.transform.InverseTransformPoint(m_World.TransformPoint(place));
                var level = Quaternion.Inverse(body.transform.localRotation) * Quaternion.Euler(0f, car.Yaw * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-car.RoadNose * Mathf.Rad2Deg, 0f, -car.RoadLean * Mathf.Rad2Deg);
                hub.localRotation = level;
                body.Wheels[w].localPosition = Vector3.zero;
                body.Wheels[w].localRotation = Quaternion.Euler(car.Wheels[w].Turned * Mathf.Rad2Deg, 0f, 0f);
                hub.localRotation *= Quaternion.Euler(0f, ((w < 2 ? car.Wheeled : 0f) + car.Wheels[w].Toe * 1.6f) * Mathf.Rad2Deg, (w % 2 == 0 ? -1f : 1f) * 13f * (1f - car.Wheels[w].Arm));
            }
            // Yours follows your hands, a little less at speed, and never so far that an arm hides the dash. The front wheels turn
            // too little at speed to be seen.
            var over = car.Hand is { } hand ? hand * Mathf.Lerp(42f, 26f, Mathf.InverseLerp(15f, 70f, car.Speed)) : Mathf.Clamp(car.Wheeled * Mathf.Rad2Deg * 7.5f, -78f, 78f);
            body.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f) * Quaternion.Euler(0f, 0f, -over);
            body.Steering.localPosition = CircuitBody.Wheel + new Vector3(Shake(which + 3f), Shake(which + 4f), 0f) * rough * 1.2f;
            body.Reach();
        }
        // 0 day, 1 night, 2 rain.
        public void Weather(int condition)
        {
            Shader.SetGlobalFloat(s_Night, condition == 1 ? 1f : 0f);
            Shader.SetGlobalFloat(s_Wet, condition == 2 ? 1f : 0f);
            Shader.SetGlobalFloat("_BBEnvDim", 0f);
        }

        Vector3 m_From;
        float[] m_Raised;

        // Draws everyone where they are. place: where the car's own space sits in Unity's, so the head can stay still.
        // still: a place in the circuit to look from instead, which doesn't move at all.
        public void Show(float time, Matrix4x4 place, bool outside = false, Matrix4x4? still = null)
        {
            var car = Cars[0];
            var (p, q) = Frame(car, m_High, m_Nose, m_Lean);
            var to = place * (still ?? Matrix4x4.TRS(p, q, Vector3.one)).inverse;
            outside |= still != null;
            m_From = still != null ? (Vector3)still.Value.GetColumn(3) : car.At;
            m_World.SetPositionAndRotation(to.GetColumn(3), to.rotation);
            m_Sky.position = place.MultiplyPoint3x4(still != null ? Vector3.zero : Seat);
            Shader.SetGlobalMatrix(s_From, to.inverse);
            Shader.SetGlobalMatrix(s_To, to);
            Shader.SetGlobalVector(s_Velocity, still != null ? Vector3.zero : car.Going);
            var way = m_Line.Along(car.Round);
            Shader.SetGlobalVector(s_Way, new Vector4(way.x, way.y, way.z, car.Round));
            Shader.SetGlobalFloat(s_Time, time);
            Shader.SetGlobalFloat(s_Sun, Sun(car.Round, car.Across));
            Shader.SetGlobalVector(s_Glass, new Vector4(m_Blown, car.Speed / 90f, 0f, 0f));
            for (var i = 0; i < m_Bodies.Length; i++)
            {
                var here = i < Cars.Length && !Cars[i].Gone && (Cars[i].At - m_From).sqrMagnitude < 900f * 900f;
                if (m_Bodies[i].gameObject.activeSelf != here)
                    m_Bodies[i].gameObject.SetActive(here);
                if (here)
                    Dress(i, time);
            }
            Serve(Mathf.Clamp(time - m_LastTime, 0f, 0.1f));
            m_LastTime = time;
            m_Marks.Show();
            Dust.Show();
            m_Glass.SetActive(!outside && !Wiped);
            m_Glare.SetActive(!outside);
        }

        // No drops on the visor while there is a menu to read.
        public bool Wiped;

        // Your crew when you are in the pits, and one more for whoever else is being served nearest to you.
        void Serve(float seconds)
        {
            System.Array.Clear(m_Raised, 0, m_Raised.Length);
            if (m_Crews.Length < 2 || Pits == null || (m_Line.Point(m_Line.PitIn + m_Line.PitLong / 2f, -m_Line.Base) - m_From).magnitude > 330f)
            {
                foreach (var crew in m_Crews)
                    crew.Hide();
                return;
            }
            int other = -1, box = CircuitPits.BoxOf(0);
            var nearest = float.MaxValue;
            for (var i = 1; i < Cars.Length; i++)
            {
                if (Pits.Stops[i].Now == CircuitPits.Step.Away || Cars[i].Gone || !m_Bodies[i].gameObject.activeSelf)
                    continue;
                // The one being worked on keeps its crew; else the closest to its own marks.
                var far = (Cars[i].At - m_From).magnitude * 0.3f + Mathf.Abs(Pits.Miss(i).along) - (i == m_Served ? 25f : 0f);
                if (Pits.Stops[i].Made > 0 && Pits.Stops[i].Now == CircuitPits.Step.Lane && Pits.Miss(i).along > 25f)
                    continue;
                if (far < nearest)
                    (nearest, other) = (far, i);
            }
            void Work(CircuitCrew crew, int which)
            {
                m_Bodies[which].Whole.gameObject.SetActive(true);
                if (m_Bodies[which].Far != null)
                    m_Bodies[which].Far.enabled = false;
                crew.Show(which, Cars[which], m_Bodies[which], Pits.Stops[which], m_Line, Sun(m_Line.Box(box), -m_Line.Base), seconds);
                m_Raised[which] = crew.Raised;
            }
            if (Pits.Stops[0].Now != CircuitPits.Step.Away)
                Work(m_Crews[0], 0);
            else
                m_Crews[0].Hide();
            if (other != m_Served)
                m_Crews[1].Hide();
            m_Served = other;
            if (other > 0)
                Work(m_Crews[1], other);
            else
                m_Crews[1].Hide();
        }

        int m_Served = -1;

        // Puts cars out, yours first: how far round, how far off the line, how fast (of what the place allows), how good a driver, hanging the tail out or not.
        public void Grid(int condition, params (float round, float beside, float speed, float bold, bool shows)[] places)
        {
            Weather(condition);
            Head = new CircuitHead();
            Dust.Clear();
            m_Wreck.Clear();
            Pits = null;
            (Cars, Pilots, m_Lost, m_Raised) = (new CircuitCar[places.Length], new CircuitPilot[places.Length], new int[places.Length], new float[places.Length]);
            for (var i = 0; i < places.Length; i++)
            {
                var (round, beside, speed, bold, shows) = places[i];
                Pilots[i] = i == 0 ? new CircuitPilot(m_Line, condition == 2 ? 1f : 0f) : new CircuitPilot(Pilots[0]);
                (Pilots[i].Beside, Pilots[i].Shows) = (beside, shows);
                if (bold < 1f)
                    Pilots[i].Learn(bold);
                Cars[i] = new CircuitCar(m_Line) { Wet = condition == 2 ? 1f : 0f };
                Cars[i].Fresh(condition == 2 ? CircuitTyre.Rain : CircuitTyre.Hard, CircuitCar.Tank);
                Cars[i].Put(round, m_Line.Line(round) + beside, Mathf.Min(Pilots[i].Fast(round) * speed, 90f));
                Cars[i].Move(1f / 240f);
                Cars[i].Hit = 0f;
            }
            Follow(0f);
        }
    }
}
