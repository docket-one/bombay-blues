using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace BombayBlues.Experiences
{
    // The football movements, packed by unity/Tools/pack_football_moves.py from Gameplay Football's public-domain
    // set, and how they are put on our players, whose skeleton is a different one.
    public sealed class FootballMoves
    {
        public enum Joint { Body, Middle, Neck, LeftShoulder, LeftElbow, RightShoulder, RightElbow, LeftThigh, LeftKnee, LeftAnkle, RightThigh, RightKnee, RightAnkle }
        const int k_Joints = 13;
        static readonly int[] k_Parent = { -1, 0, 1, 1, 3, 1, 5, 0, 7, 8, 0, 10, 11 };

        public sealed class Move
        {
            public string Name;
            public float Seconds;
            // When and where the foot meets the ball; TouchAt below zero means it never does.
            public float TouchAt;
            public Vector3 Touch;
            internal float[] PlaceAt;
            internal Vector3[] Place;
            internal float[][] TurnAt;
            internal Quaternion[][] Turn;

            // Where the hips are from the start of the move; y is up from standing height.
            public Vector3 Root(float time)
            {
                Find(PlaceAt, time, out var i, out var part);
                return Vector3.Lerp(Place[i], Place[Mathf.Min(i + 1, Place.Length - 1)], part);
            }

            internal Quaternion Local(int joint, float time)
            {
                Find(TurnAt[joint], time, out var i, out var part);
                var turns = Turn[joint];
                return Quaternion.Slerp(turns[i], turns[Mathf.Min(i + 1, turns.Length - 1)], part);
            }

            static void Find(float[] at, float time, out int i, out float part)
            {
                i = 0;
                while (i < at.Length - 1 && at[i + 1] <= time)
                    i++;
                part = i < at.Length - 1 ? Mathf.Clamp01((time - at[i]) / (at[i + 1] - at[i])) : 0f;
            }
        }

        readonly Dictionary<string, Move> m_Moves = new();
        public int Count => m_Moves.Count;
        public IEnumerable<string> Names => m_Moves.Keys;
        public Move this[string name] => m_Moves[name];

        public FootballMoves(byte[] packed)
        {
            using var reader = new BinaryReader(new MemoryStream(packed));
            if (reader.ReadInt32() != 0x314D4642)
                throw new InvalidDataException("Not a pack of football movements");
            for (var left = reader.ReadInt32(); left > 0; left--)
            {
                var move = new Move { Name = reader.ReadString(), Seconds = reader.ReadUInt16() / 100f };
                var touch = reader.ReadInt16();
                move.TouchAt = touch < 0 ? -1f : touch / 100f;
                move.Touch = Point(reader);
                var keys = reader.ReadUInt16();
                move.PlaceAt = new float[keys];
                move.Place = new Vector3[keys];
                for (var k = 0; k < keys; k++)
                {
                    move.PlaceAt[k] = reader.ReadUInt16() / 100f;
                    move.Place[k] = Point(reader);
                }
                move.TurnAt = new float[k_Joints][];
                move.Turn = new Quaternion[k_Joints][];
                for (var j = 0; j < k_Joints; j++)
                {
                    keys = reader.ReadUInt16();
                    move.TurnAt[j] = new float[keys];
                    move.Turn[j] = new Quaternion[keys];
                    for (var k = 0; k < keys; k++)
                    {
                        move.TurnAt[j][k] = reader.ReadUInt16() / 100f;
                        move.Turn[j][k] = new Quaternion(reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16(), reader.ReadInt16()).normalized;
                    }
                }
                m_Moves.Add(move.Name, move);
            }
        }

        static Vector3 Point(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());

        // One player's bones, ready to be posed. The player stands at its own origin facing +z.
        public sealed class Body
        {
            struct Bone
            {
                public Transform Transform;
                public int From, To;
                public float Part;
                public Quaternion Rest;
            }

            const float k_Hips = 0.949f;
            readonly Transform m_Player, m_Hips;
            readonly Bone[] m_Bones;
            readonly Transform[] m_Soles;
            readonly float[] m_SoleHeights;
            readonly Quaternion[] m_World = new Quaternion[k_Joints];
            // Each leg: hip, knee, ankle, ball of the foot; where it is planted, and how firmly.
            readonly Transform[][] m_Legs;
            readonly Vector3[] m_Planted = new Vector3[2];
            readonly float[] m_Hold = new float[2];
            readonly bool[] m_Was = new bool[2];
            float m_Height = k_Hips;
            public readonly Transform Head, Back, LeftHand, RightHand, LeftFoot, RightFoot;

            public Body(Transform player)
            {
                m_Player = player;
                var named = new Dictionary<string, Transform>();
                foreach (var part in player.GetComponentsInChildren<Transform>(true))
                    named.TryAdd(part.name, part);
                var toPlayer = Quaternion.Inverse(player.rotation);
                Vector3 At(string bone) => player.InverseTransformPoint(named[bone].position);
                Bone Make(string bone, Joint from, Joint to, float part, string next = null)
                {
                    // Arms are out in our model and down in theirs: turn each limb's rest to hang first.
                    var hang = next == null ? Quaternion.identity : Quaternion.FromToRotation(At(next) - At(bone), Vector3.down);
                    return new Bone { Transform = named[bone], From = (int)from, To = (int)to, Part = part, Rest = hang * (toPlayer * named[bone].rotation) };
                }
                m_Hips = named["pelvis"];
                m_Bones = new[]
                {
                    Make("pelvis", Joint.Body, Joint.Body, 0f), Make("spine_01", Joint.Body, Joint.Middle, 0.4f),
                    Make("spine_02", Joint.Body, Joint.Middle, 0.7f), Make("spine_03", Joint.Middle, Joint.Middle, 0f),
                    Make("neck_01", Joint.Middle, Joint.Neck, 0.5f), Make("Head", Joint.Neck, Joint.Neck, 0f),
                    Make("upperarm_l", Joint.LeftShoulder, Joint.LeftShoulder, 0f, "lowerarm_l"), Make("lowerarm_l", Joint.LeftElbow, Joint.LeftElbow, 0f, "hand_l"),
                    Make("upperarm_r", Joint.RightShoulder, Joint.RightShoulder, 0f, "lowerarm_r"), Make("lowerarm_r", Joint.RightElbow, Joint.RightElbow, 0f, "hand_r"),
                    Make("thigh_l", Joint.LeftThigh, Joint.LeftThigh, 0f, "calf_l"), Make("calf_l", Joint.LeftKnee, Joint.LeftKnee, 0f, "foot_l"), Make("foot_l", Joint.LeftAnkle, Joint.LeftAnkle, 0f),
                    Make("thigh_r", Joint.RightThigh, Joint.RightThigh, 0f, "calf_r"), Make("calf_r", Joint.RightKnee, Joint.RightKnee, 0f, "foot_r"), Make("foot_r", Joint.RightAnkle, Joint.RightAnkle, 0f),
                };
                m_Soles = new[] { named["foot_l"], named["ball_l"], named["foot_r"], named["ball_r"] };
                m_Legs = new[] { new[] { named["thigh_l"], named["calf_l"], named["foot_l"], named["ball_l"] }, new[] { named["thigh_r"], named["calf_r"], named["foot_r"], named["ball_r"] } };
                m_SoleHeights = Array.ConvertAll(m_Soles, sole => player.InverseTransformPoint(sole.position).y);
                (Head, Back, LeftHand, RightHand, LeftFoot, RightFoot) = (named["Head"], named["spine_03"], named["hand_l"], named["hand_r"], named["ball_l"], named["ball_r"]);
                // A relaxed hand, not a flat one.
                foreach (var (bone, part) in named)
                    if (bone.StartsWith("index_") || bone.StartsWith("middle_") || bone.StartsWith("ring_") || bone.StartsWith("pinky_"))
                        if (part.childCount > 0)
                        {
                            var along = (part.GetChild(0).position - part.position).normalized;
                            part.rotation = Quaternion.AngleAxis(24f, Vector3.Cross(along, -player.up)) * part.rotation;
                        }
            }

            // Put somewhere new: the feet forget where they stood.
            public void Place()
            {
                m_Was[0] = m_Was[1] = false;
                m_Hold[0] = m_Hold[1] = 0f;
            }

            // A player in motion. Feet that are down stay where they landed, in the world, while the body travels on.
            public void Pose(FootballMotion motion, float dt)
            {
                m_Player.localRotation = Quaternion.Euler(0f, motion.Heading, 0f);
                m_Player.localPosition = motion.Position;
                foreach (var bone in m_Bones)
                    bone.Transform.rotation = m_Player.rotation * (bone.Part > 0f ? Quaternion.Slerp(motion.World[bone.From], motion.World[bone.To], bone.Part) : motion.World[bone.From]) * bone.Rest;
                // The hips ride on whichever foot is down and sail between steps.
                m_Hips.position = m_Player.TransformPoint(new Vector3(0f, k_Hips, 0f));
                var low = Lowest();
                var down = motion.Down[0] || motion.Down[1] || motion.Doing != null;
                var tilt = Vector3.Dot(motion.Whole * Vector3.up, Vector3.up);
                // On a foot the legs decide; in the air or on the ground the movement itself does.
                var free = Mathf.Max(Mathf.InverseLerp(0.75f, 0.45f, tilt), Mathf.InverseLerp(0.06f, 0.30f, Mathf.Abs(motion.Hips)));
                var height = Mathf.Lerp(k_Hips - low, k_Hips, free) + motion.Hips;
                m_Height = Mathf.Lerp(m_Height, height, dt <= 0f ? 1f : 1f - Mathf.Exp(-(down ? 26f : 9f) * dt));
                // Leaning turns the body about its feet, so the hips swing out over them.
                var over = motion.Whole * new Vector3(0f, m_Height, 0f);
                m_Hips.position = m_Player.TransformPoint(new Vector3(over.x * 0.9f, m_Height, over.z * 0.9f));
                // A long stride sinks the hips until the planted foot is within reach, as a runner's do.
                if (motion.Doing == null)
                    m_Hips.position -= m_Player.up * Mathf.Min(0.14f, Mathf.Max(Short(0, motion.Down[0]), Short(1, motion.Down[1])));
                for (var leg = 0; leg < 2; leg++)
                    Plant(leg, motion.Down[leg], dt);
            }

            float Lowest()
            {
                var low = float.MaxValue;
                for (var s = 0; s < m_Soles.Length; s++)
                    low = Mathf.Min(low, m_Player.InverseTransformPoint(m_Soles[s].position).y - m_SoleHeights[s]);
                return low;
            }

            // How much too high the hips are for a foot that is held.
            float Short(int leg, bool down)
            {
                if (!down || !m_Was[leg])
                    return 0f;
                var bones = m_Legs[leg];
                var planted = m_Player.parent ? m_Player.parent.TransformPoint(m_Planted[leg]) : m_Planted[leg];
                var way = bones[2].position + planted - bones[3].position - bones[0].position;
                var reach = (Vector3.Distance(bones[0].position, bones[1].position) + Vector3.Distance(bones[1].position, bones[2].position)) * 0.99f;
                var down_ = -Vector3.Dot(way, m_Player.up);
                var flat = Mathf.Sqrt(Mathf.Max(0f, way.sqrMagnitude - down_ * down_));
                return Mathf.Max(0f, down_ - Mathf.Sqrt(Mathf.Max(0f, reach * reach - flat * flat))) * Mathf.SmoothStep(0f, 1f, m_Hold[leg]);
            }

            void Plant(int leg, bool down, float dt)
            {
                var bones = m_Legs[leg];
                var space = m_Player.parent;
                Vector3 In(Vector3 p) => space ? space.InverseTransformPoint(p) : p;
                Vector3 Out(Vector3 p) => space ? space.TransformPoint(p) : p;
                var ball = In(bones[3].position);
                if (down && !m_Was[leg])
                    m_Planted[leg] = new Vector3(ball.x, m_SoleHeights[leg * 2 + 1], ball.z);
                m_Was[leg] = down;
                m_Hold[leg] = Mathf.MoveTowards(m_Hold[leg], down ? 1f : 0f, dt * (down ? 26f : 11f));
                var turn = bones[2].rotation;
                var ankle = In(bones[2].position);
                var hold = Mathf.SmoothStep(0f, 1f, m_Hold[leg]);
                var to = ankle + (m_Planted[leg] - ball) * hold;
                // A flexed foot that is down lies flat: turned about its ball, not lifted off it.
                var foot = bones[2].position - bones[3].position;
                float least = m_SoleHeights[leg * 2] - m_SoleHeights[leg * 2 + 1], length = foot.magnitude;
                var under = Mathf.Asin(Mathf.Clamp(least / length, -1f, 1f)) - Mathf.Asin(Mathf.Clamp(Vector3.Dot(foot, m_Player.up) / length, -1f, 1f));
                if (under > 0f && hold > 0f)
                {
                    var flatten = Quaternion.AngleAxis(under * Mathf.Rad2Deg * hold, Vector3.Cross(foot, m_Player.up).normalized);
                    turn = flatten * turn;
                    var turned = In(bones[3].position + flatten * foot);
                    to += turned - ankle;
                    ankle = turned;
                }
                // Nobody's foot goes into the ground.
                var toe = to.y + (ball.y - ankle.y);
                to.y += Mathf.Max(0f, Mathf.Max(m_SoleHeights[leg * 2 + 1] - toe, m_SoleHeights[leg * 2] - to.y));
                if ((to - ankle).sqrMagnitude < 1e-8f && under <= 0f)
                    return;
                var at = Out(to);
                var hip = bones[0].position;
                var far = (Vector3.Distance(hip, bones[1].position) + Vector3.Distance(bones[1].position, bones[2].position)) * 0.995f;
                // Past the end of the leg the heel comes up and the foot rolls over its ball, which stays where it is.
                if (Vector3.Distance(hip, at) > far)
                {
                    var toes = at + Out(ball) - Out(ankle);
                    var axis = Vector3.Cross(at - toes, hip - toes).normalized;
                    for (var step = 1; step <= 14; step++)
                    {
                        var roll = Quaternion.AngleAxis(step * 5f, axis);
                        if (step < 14 && Vector3.Distance(hip, toes + roll * (at - toes)) > far)
                            continue;
                        at = toes + roll * (at - toes);
                        turn = roll * turn;
                        break;
                    }
                }
                Reach(bones[0], bones[1], bones[2], at);
                bones[2].rotation = turn;
            }

            // Bends hip and knee so the ankle gets to a place, keeping the way the knee points.
            static void Reach(Transform hip, Transform knee, Transform ankle, Vector3 to)
            {
                Vector3 a = hip.position, b = knee.position, c = ankle.position;
                float upper = Vector3.Distance(a, b), lower = Vector3.Distance(b, c);
                var way = to - a;
                var far = Mathf.Clamp(way.magnitude, 0.25f, (upper + lower) * 0.998f);
                var axis = Vector3.Cross(b - a, c - b);
                if (axis.sqrMagnitude < 1e-7f)
                    axis = Vector3.Cross(b - a, hip.root.forward);
                axis.Normalize();
                float Bend(float x) => Mathf.Acos(Mathf.Clamp((upper * upper + lower * lower - x * x) / (2f * upper * lower), -1f, 1f)) * Mathf.Rad2Deg;
                knee.rotation = Quaternion.AngleAxis(Bend(Vector3.Distance(a, c)) - Bend(far), axis) * knee.rotation;
                hip.rotation = Quaternion.FromToRotation(ankle.position - a, way) * hip.rotation;
            }

            // grounded: keep the soles on the grass, whatever their leg length was.
            public void Pose(Move move, float time, bool grounded = true)
            {
                for (var j = 0; j < k_Joints; j++)
                    m_World[j] = k_Parent[j] < 0 ? move.Local(j, time) : m_World[k_Parent[j]] * move.Local(j, time);
                foreach (var bone in m_Bones)
                    bone.Transform.rotation = m_Player.rotation * (bone.Part > 0f ? Quaternion.Slerp(m_World[bone.From], m_World[bone.To], bone.Part) : m_World[bone.From]) * bone.Rest;
                m_Hips.position = m_Player.TransformPoint(new Vector3(0f, k_Hips + move.Root(time).y, 0f));
                var low = float.MaxValue;
                for (var s = 0; s < m_Soles.Length; s++)
                    low = Mathf.Min(low, m_Player.InverseTransformPoint(m_Soles[s].position).y - m_SoleHeights[s]);
                if (low < 0f || grounded && low < 0.09f)
                    m_Hips.position -= m_Player.up * low;
            }
        }
    }
}
