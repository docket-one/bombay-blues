using UnityEngine;

namespace BombayBlues.Experiences
{
    // Fifteen people round a car in the pits: three to a wheel, two on the jacks, one with the fuel. Their poses come from
    // make_crew.py; here they are put at the car and moved along with CircuitPits' clock. One crew works at any box.
    public sealed class CircuitCrew : MonoBehaviour
    {
        const float k_Work = 0.78f;
        static readonly int s_Now = Shader.PropertyToID("_CrewNow"), s_Seed = Shader.PropertyToID("_CrewSeed"), s_Sun = Shader.PropertyToID("_CarSun"), s_Main = Shader.PropertyToID("_Main"), s_Second = Shader.PropertyToID("_Second"), s_Trim = Shader.PropertyToID("_Trim"),
            s_Wheel = Shader.PropertyToID("_CarWheel"), s_At = Shader.PropertyToID("_CarAt");
        // Yours, then the ten teams (paint_car.py).
        static readonly (Color32 main, Color32 second, Color32 trim)[] s_Teams =
        {
            (new(17, 25, 66, 255), new(214, 48, 26, 255), new(246, 238, 222, 255)), (new(18, 120, 116, 255), new(12, 32, 36, 255), new(190, 230, 60, 255)), (new(236, 234, 228, 255), new(30, 58, 160, 255), new(225, 60, 120, 255)), (new(24, 24, 28, 255), new(242, 178, 28, 255), new(250, 246, 236, 255)),
            (new(16, 78, 48, 255), new(10, 30, 22, 255), new(214, 170, 60, 255)), (new(92, 48, 160, 255), new(28, 20, 56, 255), new(80, 220, 210, 255)), (new(74, 160, 226, 255), new(16, 34, 74, 255), new(250, 250, 250, 255)), (new(30, 30, 34, 255), new(90, 92, 100, 255), new(236, 40, 120, 255)),
            (new(20, 40, 60, 255), new(150, 200, 40, 255), new(250, 210, 40, 255)), (new(186, 190, 198, 255), new(150, 20, 30, 255), new(30, 32, 38, 255)), (new(120, 22, 44, 255), new(40, 10, 22, 255), new(230, 160, 90, 255)),
        };

        // Whose colours car i wears.
        public static (Color32 main, Color32 second, Color32 trim) Team(int car) => s_Teams[car == 0 ? 0 : 1 + (car - 1) % 10];

        [Tooltip("For each wheel (front left, front right, back left, back right) the gun, the one who takes off, the one who puts on; then front jack, back jack, fuel.")]
        public MeshRenderer[] People;
        [Tooltip("The four fresh wheels.")]
        public MeshRenderer[] Spares;
        [Tooltip("Where a wheel is while it is carried off, and on, from its hub's foot: one for each pose.")]
        public Vector3[] Off, On;

        MaterialPropertyBlock m_Block;
        // The tyres the car came in on.
        CircuitTyre m_Old;
        float m_OldWear, m_Moved;
        CircuitPits.Step m_Last;

        // How high the car is off the ground.
        public float Raised { get; private set; }

        public void Hide()
        {
            Raised = 0f;
            m_Last = CircuitPits.Step.Away;
            if (gameObject.activeSelf)
                gameObject.SetActive(false);
        }

        static float Out(float t, float from, float to) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, to, t));

        // which: the car this crew works for. Moves its wheels too.
        public void Show(int which, CircuitCar car, CircuitBody body, in CircuitPits.Stop stop, CircuitLine line, float sun, float seconds)
        {
            if (!gameObject.activeSelf)
                gameObject.SetActive(true);
            var working = stop.Now is CircuitPits.Step.Work or CircuitPits.Step.Wait;
            if (working && m_Last is not (CircuitPits.Step.Work or CircuitPits.Step.Wait))
                (m_Old, m_OldWear, m_Moved) = (car.Tyre, 1f - car.Rubber, 0f);
            if (working || stop.Now == CircuitPits.Step.Lane && m_Moved > 0f)
                m_Moved += seconds;
            m_Last = stop.Now;
            // They wait on their marks and step over to wherever you really stopped.
            var box = line.Box(CircuitPits.BoxOf(which));
            var along = line.Along(box);
            var foot = line.Point(box, -line.Base - CircuitLine.PitStand) + along * CircuitCar.FrontAxle;
            var turn = Quaternion.LookRotation(along);
            if (m_Moved > 0f)
            {
                var step = Mathf.SmoothStep(0f, 1f, m_Moved / 0.35f);
                var there = car.At + car.Ahead * CircuitCar.FrontAxle;
                there.y = foot.y;
                foot = working ? Vector3.Lerp(foot, there, step) : transform.localPosition;
                turn = working ? Quaternion.Slerp(turn, Quaternion.Euler(-car.RoadNose * Mathf.Rad2Deg, car.Yaw * Mathf.Rad2Deg, 0f), step) : transform.localRotation;
            }
            transform.SetLocalPositionAndRotation(foot, turn);

            float time = working ? stop.Time : m_Moved > 0f ? 99f : 0f, end = stop.Need - 0.35f;
            // How far through a pose each job is.
            float Job(float need) => time <= 0f ? 0f : time < need ? time / need * k_Work : k_Work + (1f - k_Work) * Out(time, need, need + 0.7f);
            var wheels = Job(stop.Tyres);
            var jack = time <= 0f ? 0f : time < end ? Mathf.Min(time / 0.35f * 0.08f, 0.5f) * k_Work : time < end + 0.18f ? Mathf.Lerp(0.93f, 1f, (time - end) / 0.18f) * k_Work : k_Work + (1f - k_Work) * Out(time, end + 0.18f, end + 0.8f);
            var fuel = time <= 0f ? 0f : time < stop.Fuel ? Mathf.Lerp(0f, 0.95f, Mathf.Min(1f, time / 0.5f)) * k_Work : k_Work + (1f - k_Work) * Out(time, stop.Fuel, stop.Fuel + 0.8f);
            Raised = working ? 0.055f * Out(time, 0f, 0.3f) * (1f - Out(time, end, end + 0.15f)) : 0f;

            m_Block ??= new MaterialPropertyBlock();
            var team = Team(which);
            var last = Off.Length - 1;
            for (var i = 0; i < People.Length; i++)
            {
                m_Block.Clear();
                // Nobody moves quite with the others.
                var late = i < 12 && wheels is > 0f and < k_Work ? Mathf.Sin(i / 3 * 2.4f) * 0.012f : 0f;
                m_Block.SetFloat(s_Now, Mathf.Clamp01((i < 12 ? wheels + late : i < 14 ? jack : fuel)) * last);
                m_Block.SetFloat(s_Seed, i * 0.37f);
                m_Block.SetFloat(s_Sun, sun);
                m_Block.SetColor(s_Main, team.main);
                m_Block.SetColor(s_Second, team.second);
                m_Block.SetColor(s_Trim, team.trim);
                People[i].SetPropertyBlock(m_Block);
            }
            // The wheels in their hands: the car's own one leaves and comes back as the new one; the other lies beside it.
            for (var w = 0; w < 4; w++)
            {
                var pose = Mathf.Clamp01(wheels + (wheels is > 0f and < k_Work ? Mathf.Sin(w * 2.4f) * 0.012f : 0f)) * last;
                var a = Mathf.Min((int)pose, last - 1);
                Vector3 off = Vector3.Lerp(Off[a], Off[a + 1], pose - a), on = Vector3.Lerp(On[a], On[a + 1], pose - a);
                var side = w % 2 == 0 ? -1f : 1f;
                var hub = new Vector3(side * (w < 2 ? 0.80f : 0.76f), 0f, w < 2 ? 0f : -3.6f);
                Vector3 Place(Vector3 p) => hub + new Vector3(p.x * side, p.y, p.z * side);
                var worn = working && !stop.Shod;
                if (working)
                    body.Wheels[w].position = transform.TransformPoint(Place(worn ? off : on) + Vector3.up * Raised * (1f - Mathf.Clamp01((worn ? off : on).x * 3f)));
                Spares[w].transform.localPosition = Place(!working && m_Moved <= 0f || worn ? on : off);
                m_Block.Clear();
                var fresh = !working && m_Moved <= 0f || worn;
                m_Block.SetVector(s_Wheel, new Vector4(fresh ? 0f : m_OldWear, 0f, 0f, 1f + (int)(fresh ? working ? stop.Next : car.Tyre : m_Old)));
                m_Block.SetVector(s_At, new Vector4(car.Round, car.Across, 0f, 0f));
                m_Block.SetFloat(s_Sun, sun);
                Spares[w].SetPropertyBlock(m_Block);
            }
            if (stop.Now == CircuitPits.Step.Away)
                m_Moved = 0f;
        }
    }
}
