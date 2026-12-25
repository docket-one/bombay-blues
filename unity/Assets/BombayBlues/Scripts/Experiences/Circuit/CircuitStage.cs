using UnityEngine;

namespace BombayBlues.Experiences
{
    // Night Circuit as you see it: four cars on their own physics, the road going past, rain on your visor. The film
    // and the game both use it. Your head never moves: the circuit is placed round it (design.md 7.3).
    public sealed class CircuitStage : MonoBehaviour
    {
        static readonly int s_From = Shader.PropertyToID("_CircuitFrom"), s_To = Shader.PropertyToID("_CircuitTo"), s_Velocity = Shader.PropertyToID("_CircuitVelocity"),
            s_Way = Shader.PropertyToID("_CircuitWay"), s_Time = Shader.PropertyToID("_CircuitTime"), s_Night = Shader.PropertyToID("_CircuitNight"), s_Wet = Shader.PropertyToID("_CircuitWet"),
            s_At = Shader.PropertyToID("_CarAt"), s_Sun = Shader.PropertyToID("_CarSun"), s_Brake = Shader.PropertyToID("_CarBrake"), s_Dash = Shader.PropertyToID("_CarDash"), s_Race = Shader.PropertyToID("_CarRace"), s_Parts = Shader.PropertyToID("_CarParts"), s_Glass = Shader.PropertyToID("_CircuitGlass");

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
        [SerializeField] Material m_Mine;
        [SerializeField] byte[] m_Shade;

        // How much more the body leans on its springs than a real one's: seen, not driven.
        float Leaning => m_Calm ? 1f : 2.4f;
        // Where your eyes' frame has got to: it follows the car late and softly, so the car shakes and leans round you.
        float m_High, m_Nose, m_Lean, m_Blown;
        bool m_Calm;
        CircuitLine m_Line;
        MaterialPropertyBlock m_Block;
        RenderTexture m_Rear;

        public CircuitCar[] Cars { get; } = new CircuitCar[4];
        public CircuitPilot[] Pilots { get; } = new CircuitPilot[4];
        public CircuitHead Head { get; private set; } = new();
        public CircuitMarks Marks => m_Marks;
        public CircuitDust Dust { get; } = new();
        // What your dash shows: place, lap, seconds to the car in front (-1: nobody), laps in all; and how your three
        // parts of the lap went (CircuitTimes.Mark).
        public Vector4 Race = new(3f, 1f, 0.6f, 3f), Parts = new(2f, 1f, 0f, 0f);
        // Two cars met: which, how each was going just before, and how hard (m/s).
        public System.Action<int, int, Vector3, Vector3, float> Met;
        public Camera Behind => m_Behind;

        public void Begin(CircuitLine line, Transform eye, bool calm = false)
        {
            (m_Line, m_Calm, m_Block) = (line, calm, new MaterialPropertyBlock());
            m_Glass.transform.SetParent(eye, false);
            m_Marks.Begin();
            m_Clouds.sharedMesh = Dust.Begin();
            foreach (var body in m_Bodies)
                body.Parts = body.GetComponentsInChildren<Renderer>();
            m_Rear = new RenderTexture(512, 256, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 2 };
            m_Behind.targetTexture = m_Rear;
            m_Mine.SetTexture("_Rear", m_Rear);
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
            var rows = m_Shade.Length / ShadeAcross;
            float a = Mathf.Repeat(round / ShadeStep, rows), b = Mathf.Clamp(across / ShadeWide + (ShadeAcross - 1) / 2f, 0f, ShadeAcross - 1.001f);
            int i = (int)a % rows, j = (int)b;
            float Row(int row) => Mathf.Lerp(m_Shade[row * ShadeAcross + j], m_Shade[row * ShadeAcross + j + 1], b - j);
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
            for (var i = 0; i < 4; i++)
            {
                Pilots[i].Mind(Cars[i], Cars, seconds);
                if (i == 0 && you != null)
                    you(Cars[0], Pilots[0]);
                else
                    Pilots[i].Drive(Cars[i]);
            }
            for (var i = 0; i < 4; i++)
                Cars[i].Move(seconds);
            for (var i = 0; i < 4; i++)
                for (var j = i + 1; j < 4; j++)
                {
                    var (a, b) = (Cars[i].Going, Cars[j].Going);
                    var hard = CircuitCar.Meet(Cars[i], Cars[j]);
                    if (hard > 0f)
                        Met?.Invoke(i, j, a, b, hard);
                }
            Head.Move(Cars[0], seconds);
            Follow(seconds);
            m_Blown += (Cars[0].Speed / 90f * 0.95f - 0.035f) * seconds;
            for (var i = 0; i < 4; i++)
                for (var w = 0; w < 4; w++)
                {
                    ref var wheel = ref Cars[i].Wheels[w];
                    var level = wheel.On == CircuitGround.Road ? Mathf.InverseLerp(1.15f, 3.2f, wheel.Sliding) * Mathf.InverseLerp(300f, 2600f, wheel.Load) * Mathf.InverseLerp(1f, 5f, Cars[i].Speed) : 0f;
                    Marks.Lay(i * 4 + w, Foot(Cars[i], w), Cars[i].Ahead, level);
                }
            for (var i = 0; i < 4; i++)
                Dust.Raise(i, Cars[i], Foot, seconds);
            Dust.Blow(Cars, seconds);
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
            var rough = 0.0006f + 0.0010f * car.Revs + 0.0012f * (1f - car.Health);
            foreach (var wheel in car.Wheels)
                rough += wheel.On == CircuitGround.Road ? 0.0004f * Mathf.Clamp01(wheel.Sliding - 1f) : 0.0016f * Mathf.Clamp01(car.Speed / 20f);
            m_Block.Clear();
            m_Block.SetVector(s_At, new Vector4(car.Round, car.Across, car.Speed / 2.26f, car.Revs));
            m_Block.SetFloat(s_Sun, Sun(car.Round, car.Across));
            m_Block.SetFloat(s_Brake, car.Brake);
            m_Block.SetVector(s_Dash, new Vector4(car.Speed * 3.6f, car.Gear, car.Health, 0f));
            m_Block.SetVector(s_Race, Race);
            m_Block.SetVector(s_Parts, Parts);
            foreach (var part in body.Parts)
                part.SetPropertyBlock(m_Block);
            // The body rides on its springs and trembles with the engine; the wheels stay on the road.
            float Shake(float seed) => (Mathf.PerlinNoise(time * 23f, seed) - 0.5f) * 2f + (Mathf.PerlinNoise(time * 41f, seed + 9f) - 0.5f);
            var (p, q) = Frame(car, car.Lift - CircuitCar.Rest, car.RoadNose + (car.Nose - car.RoadNose) * Leaning, car.RoadLean + (car.Lean - car.RoadLean) * Leaning);
            body.transform.SetLocalPositionAndRotation(p + q * new Vector3(Shake(which + 1f) * 0.5f, Shake(which + 2f), 0f) * rough, q);
            for (var w = 0; w < 4; w++)
            {
                var hub = body.Wheels[w].parent;
                var place = Foot(car, w) + Vector3.up * 0.36f;
                hub.localPosition = body.transform.InverseTransformPoint(m_World.TransformPoint(place));
                var level = Quaternion.Inverse(body.transform.localRotation) * Quaternion.Euler(0f, car.Yaw * Mathf.Rad2Deg, 0f) * Quaternion.Euler(-car.RoadNose * Mathf.Rad2Deg, 0f, -car.RoadLean * Mathf.Rad2Deg);
                hub.localRotation = level;
                body.Wheels[w].localRotation = Quaternion.Euler(car.Wheels[w].Turned * Mathf.Rad2Deg, 0f, 0f);
                if (w < 2)
                    hub.localRotation *= Quaternion.Euler(0f, car.Wheeled * Mathf.Rad2Deg, 0f);
            }
            body.Steering.localRotation = Quaternion.Euler(14f, 0f, 0f) * Quaternion.Euler(0f, 0f, -Mathf.Clamp(car.Wheeled * Mathf.Rad2Deg * 7.5f, -78f, 78f));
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

        // Draws everyone where they are. place: where the car's own space sits in Unity's, so the head can stay still.
        public void Show(float time, Matrix4x4 place, bool outside = false)
        {
            var car = Cars[0];
            var (p, q) = Frame(car, m_High, m_Nose, m_Lean);
            var to = place * Matrix4x4.TRS(p, q, Vector3.one).inverse;
            m_World.SetPositionAndRotation(to.GetColumn(3), to.rotation);
            m_Sky.position = place.MultiplyPoint3x4(Seat);
            Shader.SetGlobalMatrix(s_From, to.inverse);
            Shader.SetGlobalMatrix(s_To, to);
            Shader.SetGlobalVector(s_Velocity, car.Going);
            var way = m_Line.Along(car.Round);
            Shader.SetGlobalVector(s_Way, new Vector4(way.x, way.y, way.z, car.Round));
            Shader.SetGlobalFloat(s_Time, time);
            Shader.SetGlobalFloat(s_Sun, Sun(car.Round, car.Across));
            Shader.SetGlobalVector(s_Glass, new Vector4(m_Blown, car.Speed / 90f, 0f, 0f));
            for (var i = 0; i < 4; i++)
                Dress(i, time);
            m_Marks.Show();
            Dust.Show();
            m_Glass.SetActive(!outside);
            m_Glare.SetActive(!outside);
        }

        // Puts four cars out: how far round, how far off the line, how fast (of what the place allows), how bold, hanging the tail out or not.
        public void Grid(int condition, params (float round, float beside, float speed, float bold, bool shows)[] places)
        {
            Weather(condition);
            Head = new CircuitHead();
            Dust.Clear();
            for (var i = 0; i < 4; i++)
            {
                var (round, beside, speed, bold, shows) = places[i];
                Pilots[i] = new CircuitPilot(m_Line, condition == 2 ? 1f : 0f) { Beside = beside, Bold = bold, Shows = shows };
                Cars[i] = new CircuitCar(m_Line) { Wet = condition == 2 ? 1f : 0f };
                Cars[i].Put(round, m_Line.Line(round) + beside, Mathf.Min(Pilots[i].Fast(round) * speed, 90f));
                Cars[i].Move(1f / 240f);
                Cars[i].Hit = 0f;
            }
            Follow(0f);
        }
    }
}
