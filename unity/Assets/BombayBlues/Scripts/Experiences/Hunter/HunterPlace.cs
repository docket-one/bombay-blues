using System;
using TMPro;
using UnityEngine;
using UnityEngine.AI;

namespace BombayBlues.Experiences
{
    // One building: where people start, where one can walk, and the things in it that do something. HunterSetup fills it in.
    public sealed class HunterPlace : MonoBehaviour
    {
        [SerializeField] NavMeshData m_Ways;
        public string Title, Known;
        // How long a hunt lasts in here.
        public float Minutes = 2.5f;
        // Night Shift, in this building's own words.
        public string Piece, Pieces, Desk, Show;
        public Vector3 Gather;
        public Vector3[] MonkeyStarts, MonsterStarts, Spots, PieceSpots;
        public HunterDoor[] Doors;
        public HunterShutter[] Shutters;
        public HunterThing[] Things;
        public Transform Machine, Bell;
        public Bounds Exit;
        // Its two street doors open when the show runs.
        public Transform[] WayOut;
        public GameObject[] ShowOn;
        public Bounds Water;
        public Renderer Sheet;
        public HunterBeast Beast;
        // A ball that finds its way home, and the rings it belongs in.
        public HunterThing Ball;
        public Vector3[] Hoops = Array.Empty<Vector3>();
        public TMP_Text Score;
        // What it sounds like when nothing happens.
        public AudioClip Air;

        NavMeshDataInstance m_Open;
        float m_Out;

        public float WaterLevel => Water.max.y;

        void OnEnable() => Open();
        void OnDisable() => Close();

        public void Open()
        {
            if (!m_Open.valid && m_Ways != null)
                m_Open = NavMesh.AddNavMeshData(m_Ways);
        }

        public void Close()
        {
            if (m_Open.valid)
                m_Open.Remove();
        }

        // A way on foot, from the floor under somebody who may be in the air. False if there is none.
        public static bool Way(Vector3 from, Vector3 to, NavMeshPath path) =>
            Foot(Physics.Raycast(from, Vector3.down, out var below, 20f, HunterMover.Solid, QueryTriggerInteraction.Ignore) ? below.point : from, out var a) && Foot(to, out var b) && NavMesh.CalculatePath(a.position, b.position, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid;

        // What stands on a counter is reached from before it, not from the floor above.
        static bool Foot(Vector3 at, out NavMeshHit foot) => NavMesh.SamplePosition(at, out foot, 1.7f, NavMesh.AllAreas) || NavMesh.SamplePosition(at, out foot, 3f, NavMesh.AllAreas);

        public static Vector3 Floor(Vector3 near) => NavMesh.SamplePosition(near, out var hit, 4f, NavMesh.AllAreas) ? hit.position : near;

        // Where a body can stand up: here, unless here is too near a wall, or in it.
        public static Vector3 Room(Vector3 floor) => NavMesh.SamplePosition(floor, out _, 0.6f, NavMesh.AllAreas) ? floor : Floor(floor);

        // As it was before anybody came.
        public void Tidy()
        {
            foreach (var door in Doors)
                door.Mend();
            foreach (var shutter in Shutters)
                shutter.Raise();
            foreach (var thing in Things)
                thing.Home();
            foreach (var one in ShowOn)
                one.SetActive(false);
            m_Out = 0f;
            Count(0, 0);
            Swing();
            if (Sheet != null)
                Sheet.SetPropertyBlock(null);
            if (Beast != null)
                Beast.transform.position = Water.center + Vector3.down * 9f;
        }

        public void Count(int monkeys, int monsters)
        {
            if (Score != null)
                Score.text = $"<size=30%>MONKEYS    MONSTERS</size>\n<color=#FFC24A>{monkeys}</color> : <color=#FF4A38>{monsters}</color>";
        }

        public void Run()
        {
            foreach (var one in ShowOn)
                one.SetActive(true);
        }

        public void Step(float dt, bool open)
        {
            foreach (var door in Doors)
                door.Step(dt);
            foreach (var shutter in Shutters)
                shutter.Step(dt);
            var was = m_Out;
            m_Out = Mathf.MoveTowards(m_Out, open ? 1f : 0f, dt * 0.8f);
            if (was != m_Out)
                Swing();
        }

        void Swing()
        {
            for (var i = 0; i < WayOut.Length; i++)
                WayOut[i].localRotation = Quaternion.Euler(0f, (i == 0 ? -1f : 1f) * 105f * Mathf.SmoothStep(0f, 1f, m_Out), 0f);
        }
    }
}
