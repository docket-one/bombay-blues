using UnityEngine;

namespace BombayBlues.Experiences
{
    // All the blood in a map: drops that fly and fall, splashes where they land, pools that grow. A fixed number of each,
    // the oldest making room, in two meshes, so a phone draws all of it in two goes. Switched off, it is cotton.
    [ExecuteAlways]
    public sealed class HunterBlood : MonoBehaviour
    {
        public const int Drops = 320, Splashes = 200;
        const string k_Key = "hunter.blood";

        struct Drop { public Vector3 At, Speed; public float Size, Left, Seed; public bool Tear, Puff; }
        struct Splash { public Vector3 At, Normal, Side; public float Size, Goal, Age, Seed, Rate; }

        [SerializeField] Material m_Material;
        readonly System.Collections.Generic.List<MeshRenderer> m_Drawn = new();

        public static HunterBlood Make(Material material, Transform parent)
        {
            var go = new GameObject("Blood");
            go.SetActive(false);
            go.transform.SetParent(parent, false);
            var blood = go.AddComponent<HunterBlood>();
            blood.m_Material = material;
            go.SetActive(true);
            return blood;
        }

        public static HunterBlood Now { get; private set; }

        // The player's choice. Off: the same game with soft toys.
        public static bool Shown
        {
            get => PlayerPrefs.GetInt(k_Key, 1) == 1;
            set
            {
                PlayerPrefs.SetInt(k_Key, value ? 1 : 0);
                Shader.SetGlobalFloat("_HunterToys", value ? 0f : 1f);
            }
        }

        readonly Drop[] m_Drops = new Drop[Drops];
        readonly Splash[] m_Splashes = new Splash[Splashes];
        int m_NextDrop, m_NextSplash, m_Turn;
        Mesh m_Air, m_Floor;
        readonly Vector3[] m_AirAt = new Vector3[Drops * 4], m_AirNormal = new Vector3[Drops * 4], m_FloorAt = new Vector3[Splashes * 4], m_FloorNormal = new Vector3[Splashes * 4];
        readonly Vector4[] m_AirShape = new Vector4[Drops * 4], m_FloorShape = new Vector4[Splashes * 4];
        bool m_Changed;
        System.Random m_Random = new(3);

        // What is there now, for tests and for a monster's nose.
        public int Flying { get { var n = 0; foreach (var d in m_Drops) if (d.Left > 0f) n++; return n; } }
        public int Fallen { get { var n = 0; foreach (var s in m_Splashes) if (s.Goal > 0f) n++; return n; } }

        float Any(float from, float to) => from + (to - from) * (float)m_Random.NextDouble();
        Vector3 Round() => new Vector3(Any(-1f, 1f), Any(-1f, 1f), Any(-1f, 1f));

        void OnEnable()
        {
            Now = this;
            Shown = Shown;
            m_Air = Made("Drops", Drops);
            m_Floor = Made("Splashes", Splashes);
        }

        void OnDisable()
        {
            foreach (var drawn in m_Drawn)
                if (drawn != null)
                    DestroyImmediate(drawn.gameObject);
            m_Drawn.Clear();
            DestroyImmediate(m_Air);
            DestroyImmediate(m_Floor);
            if (Now == this)
                Now = null;
        }

        Mesh Made(string name, int count)
        {
            var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            mesh.vertices = new Vector3[count * 4];
            var order = new int[count * 6];
            for (var i = 0; i < count; i++)
                (order[i * 6], order[i * 6 + 1], order[i * 6 + 2], order[i * 6 + 3], order[i * 6 + 4], order[i * 6 + 5]) = (i * 4, i * 4 + 1, i * 4 + 2, i * 4, i * 4 + 2, i * 4 + 3);
            mesh.triangles = order;
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one * 500f);
            var go = new GameObject(name) { hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var drawn = go.AddComponent<MeshRenderer>();
            (drawn.sharedMaterial, drawn.shadowCastingMode, drawn.receiveShadows) = (m_Material, UnityEngine.Rendering.ShadowCastingMode.Off, false);
            m_Drawn.Add(drawn);
            return mesh;
        }

        public void Clear()
        {
            System.Array.Clear(m_Drops, 0, Drops);
            System.Array.Clear(m_Splashes, 0, Splashes);
            m_Changed = true;
        }

        void Throw(Vector3 at, Vector3 speed, float size)
        {
            m_Drops[m_NextDrop] = new Drop { At = at, Speed = speed, Size = size, Left = 2.4f, Seed = Any(0f, 10f) };
            m_NextDrop = (m_NextDrop + 1) % Drops;
        }

        // A lot at once: `amount` 0..1 is a scratch to everything there is.
        public void Burst(Vector3 at, Vector3 way, float amount, float wide = 0.5f)
        {
            var count = Mathf.RoundToInt(Mathf.Lerp(8f, 110f, amount));
            for (var i = 0; i < count; i++)
                Throw(at + Round() * 0.05f, way * Any(0.35f, 1.15f) + Round() * (way.magnitude * wide + 0.6f) + Vector3.up * Any(0f, 1.2f), Fine() * (0.8f + 0.5f * amount));
        }

        // Mostly specks, a few heavy ones.
        float Fine() => Mathf.Lerp(0.005f, 0.030f, Mathf.Pow(Any(0f, 1f), 2.6f));

        // One moment of a stream, from an open end.
        public void Spray(Vector3 at, Vector3 way, float much = 1f)
        {
            for (var i = 0; i < 3; i++)
                if (Any(0f, 1f) < much)
                    Throw(at, way * Any(0.7f, 1.1f) + Round() * (0.12f * way.magnitude + 0.15f), Fine());
        }

        public void Drip(Vector3 at, Vector3 speed, HunterBody of, float wet) => Throw(at, speed + Round() * 0.25f, Any(0.010f, 0.020f) * (0.7f + 0.5f * wet) * Mathf.Sqrt(of.Size));

        // Fire, then smoke.
        const float k_Puff = 1.5f;
        public void Blast(Vector3 at, float size)
        {
            for (var i = 0; i < 34; i++)
            {
                var way = Round();
                way.y = Mathf.Abs(way.y);
                m_Drops[m_NextDrop] = new Drop { At = at + way * 0.12f * size, Speed = way * (3.4f * size) + Vector3.up * 1.2f, Size = Any(0.16f, 0.36f) * size, Left = k_Puff * Any(0.5f, 1f), Seed = Any(0f, 10f), Puff = true };
                m_NextDrop = (m_NextDrop + 1) % Drops;
            }
        }

        // Water, not blood: gone where it lands.
        public void Tear(Vector3 at, Vector3 speed, float size)
        {
            m_Drops[m_NextDrop] = new Drop { At = at, Speed = speed + Round() * 0.12f, Size = Any(0.007f, 0.012f) * size, Left = 0.9f, Seed = 0f, Tear = true };
            m_NextDrop = (m_NextDrop + 1) % Drops;
        }

        // Lands on what it hits: `size` metres wide, growing at `rate` if it is a pool.
        public void Land(Vector3 at, Vector3 normal, float size, float rate = 0f)
        {
            // Falls into one that is already there instead of lying on top of it.
            for (var i = 0; i < Splashes && rate <= 0f; i++)
            {
                ref var near = ref m_Splashes[i];
                if (near.Goal > size && near.Age < 6f && (near.At - at).sqrMagnitude < near.Size * near.Size * 0.05f)
                {
                    near.Goal = Mathf.Min(near.Goal + size * 0.05f, 1.6f);
                    return;
                }
            }
            var side = Quaternion.AngleAxis(Any(0f, 360f), normal) * Vector3.Cross(normal, Mathf.Abs(normal.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            m_Splashes[m_NextSplash] = new Splash { At = at + normal * (0.004f + 0.00003f * m_NextSplash), Normal = normal, Side = side, Goal = size, Size = rate > 0f ? size * 0.15f : size * 0.55f, Seed = Any(0f, 10f), Rate = rate > 0f ? rate : 9f };
            m_NextSplash = (m_NextSplash + 1) % Splashes;
            m_Changed = true;
        }

        // Under somebody who has stopped moving.
        public void Pool(Vector3 near, float size)
        {
            if (Shown && Physics.Raycast(near + Vector3.up * 0.1f, Vector3.down, out var hit, 3f, HunterMover.Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                Land(hit.point, hit.normal, size, 0.7f);
        }

        // A mark along a wall or a floor, as a body slides.
        public void Smear(Vector3 at, Vector3 into, float size)
        {
            if (Shown && Physics.Raycast(at - into * 0.4f, into, out var hit, 1.2f, HunterMover.Solid, QueryTriggerInteraction.Ignore) && hit.rigidbody == null)
                Land(hit.point, hit.normal, size);
        }

        public void Step(float dt)
        {
            var shown = Shown;
            m_Turn++;
            for (var i = 0; i < Drops; i++)
            {
                ref var drop = ref m_Drops[i];
                if (drop.Left <= 0f)
                    continue;
                drop.Left -= dt;
                if (drop.Puff)
                {
                    drop.Speed = drop.Speed * Mathf.Exp(-3.5f * dt) + Vector3.up * (0.9f * dt);
                    drop.At += drop.Speed * dt;
                    continue;
                }
                // Cotton floats.
                drop.Speed.y -= (shown || drop.Tear ? 11f : 3.5f) * dt;
                if (!shown && !drop.Tear)
                    drop.Speed *= Mathf.Exp(-2.2f * dt);
                // Each feels for the floor every other step, two steps ahead.
                if ((i + m_Turn & 1) == 0 && Physics.Raycast(drop.At, drop.Speed, out var hit, drop.Speed.magnitude * dt * 2.2f, HunterMover.Solid, QueryTriggerInteraction.Ignore))
                {
                    drop.Left = 0f;
                    if (shown && !drop.Tear && hit.rigidbody == null)
                        Land(hit.point, hit.normal, drop.Size * (7f + Mathf.Min(8f, drop.Speed.magnitude)));
                    continue;
                }
                drop.At += drop.Speed * dt;
            }
            for (var i = 0; i < Splashes; i++)
            {
                ref var splash = ref m_Splashes[i];
                if (splash.Goal <= 0f)
                    continue;
                splash.Age += dt;
                if (splash.Size < splash.Goal * 0.995f)
                {
                    splash.Size = Mathf.Lerp(splash.Size, splash.Goal, 1f - Mathf.Exp(-splash.Rate * dt));
                    m_Changed = true;
                }
                // Dries slowly: ten looks at it are enough.
                m_Changed |= (int)(splash.Age * 0.5f) != (int)((splash.Age - dt) * 0.5f) && splash.Age < 22f;
            }
        }

        // `eye`: where it is looked at from, so that drops face you.
        public void Draw(Vector3 eye)
        {
            for (var i = 0; i < Drops; i++)
            {
                ref var drop = ref m_Drops[i];
                var old = 1f - drop.Left / k_Puff;
                var size = drop.Left <= 0f ? 0f : drop.Puff ? drop.Size * (0.7f + 1.3f * Mathf.Sqrt(old)) : drop.Size * Mathf.Min(1f, drop.Left * 4f);
                var to = (eye - drop.At).normalized;
                // Long the way it flies.
                var speed = drop.Speed.magnitude;
                var along = Vector3.ProjectOnPlane(drop.Speed, to);
                along = (along.sqrMagnitude > 0.01f ? along.normalized : Vector3.up) * (size * (1f + (drop.Puff ? 0f : Mathf.Min(3.2f, speed * 0.6f))));
                var across = Vector3.Cross(to, along).normalized * size;
                for (var k = 0; k < 4; k++)
                {
                    float x = k is 1 or 2 ? 1f : -1f, y = k > 1 ? 1f : -1f;
                    m_AirAt[i * 4 + k] = drop.At + across * x + along * y;
                    m_AirNormal[i * 4 + k] = to;
                    m_AirShape[i * 4 + k] = new Vector4(x, y, drop.Seed, drop.Puff ? -3f - old : drop.Tear ? -2f : -1f);
                }
            }
            (m_Air.vertices, m_Air.normals) = (m_AirAt, m_AirNormal);
            m_Air.SetUVs(0, m_AirShape);
            if (m_Changed)
            {
                m_Changed = false;
                for (var i = 0; i < Splashes; i++)
                {
                    ref var splash = ref m_Splashes[i];
                    Vector3 u = splash.Side * (splash.Size * 0.5f), v = Vector3.Cross(splash.Normal, splash.Side) * (splash.Size * 0.5f);
                    for (var k = 0; k < 4; k++)
                    {
                        float x = k is 1 or 2 ? 1f : -1f, y = k > 1 ? 1f : -1f;
                        m_FloorAt[i * 4 + k] = splash.At + u * x + v * y;
                        m_FloorNormal[i * 4 + k] = splash.Normal;
                        m_FloorShape[i * 4 + k] = new Vector4(x, y, splash.Seed, Mathf.Clamp01(splash.Age / 20f));
                    }
                }
                (m_Floor.vertices, m_Floor.normals) = (m_FloorAt, m_FloorNormal);
                m_Floor.SetUVs(0, m_FloorShape);
            }
        }
    }
}
