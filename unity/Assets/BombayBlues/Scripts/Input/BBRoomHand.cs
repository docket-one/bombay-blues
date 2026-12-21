using System.Collections.Generic;
using CardboardXR.Hands;
using UnityEngine;

namespace BombayBlues.Input
{
    // A camera cutout, independent of the XR skeleton driver. Draw both outlines first,
    // then cover internal seams with opaque live pixels from the same camera texture.
    public sealed class BBRoomHand : MonoBehaviour
    {
        readonly List<Vector3> vertices = new(2300);
        readonly List<Color32> colors = new(2300);
        readonly List<int> indices = new(6200);
        readonly Vector3[] joints = new Vector3[21];
        readonly float[] sizes = new float[21];
        readonly BBHandVisibility[] visibility = { new(), new() };
        readonly float[] opacity = new float[2];
        readonly Vector3[][] display = { new Vector3[21], new Vector3[21] };
        readonly float[] width = new float[2];
        readonly int[] last = { -1, -1 };
        static readonly int[] palm = { 0, 1, 2, 5, 9, 13, 17 };
        static readonly Vector2[] circle = Circle();
        Mesh mesh;
        MeshRenderer surface;
        Material material;
        int lastFrame = -1;
        Matrix4x4 eyeToWorld;
        bool buildIndices;
        int previousLayout = -1;
        public static int RenderFrames { get; private set; }

        static Vector2[] Circle()
        {
            var result = new Vector2[20];
            for (int i = 0; i < result.Length; i++)
            {
                float angle = i * Mathf.PI * 2 / result.Length;
                result[i] = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
            }
            return result;
        }

        public static BBRoomHand Create()
        {
            var shader = Resources.Load<Shader>("BBRoomHand");
            if (!shader || !shader.isSupported)
            {
                Debug.LogError("[RoomHand] Foreground shader unavailable");
                return null;
            }
            var root = new GameObject("Room hand foreground");
            DontDestroyOnLoad(root);
            var hand = root.AddComponent<BBRoomHand>();
            hand.mesh = new Mesh { name = "Room hand mask" };
            hand.mesh.MarkDynamic();
            root.AddComponent<MeshFilter>().sharedMesh = hand.mesh;
            hand.surface = root.AddComponent<MeshRenderer>();
            hand.material = new Material(shader);
            hand.surface.sharedMaterial = hand.material;
            hand.surface.sortingOrder = 30000;
            hand.surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            hand.surface.receiveShadows = false;
            hand.surface.allowOcclusionWhenDynamic = false;
            return hand;
        }

        void OnWillRenderObject()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            RenderFrames++;
        }

        void OnDisable()
        {
            for (int i = 0; i < 2; i++)
            {
                visibility[i].Reset();
                last[i] = -1;
                width[i] = 0;
            }
            if (surface) surface.enabled = false;
        }

        void OnDestroy()
        {
            if (mesh) Destroy(mesh);
            if (material) Destroy(material);
        }

        public void Draw(HandTracker tracker, Transform eyes, int active, float strength, Vector3 contact)
        {
            // Validate both hands before picking a topology. A partially clipped hand
            // must disappear from the index buffer as well as from the vertex buffer.
            var worldToEye = eyes.worldToLocalMatrix;
            eyeToWorld = eyes.localToWorldMatrix;
            int visible = 0;
            for (int i = 0; i < tracker.Hands.Length; i++)
            {
                var hand = tracker.Hands[i];
                bool live = hand.FreshAt(Time.unscaledTime) && CanDraw(hand.Joints, worldToEye);
                opacity[i] = visibility[i].Update(Time.unscaledTime, live);
                if (live)
                {
                    System.Array.Copy(hand.Joints, display[i], 21);
                    if (hand.ResultCount != last[i])
                    {
                        float measured = Mathf.Clamp(Vector3.Distance(hand.Joints[5],hand.Joints[17]), .05f, .095f);
                        width[i] = width[i] <= 0 ? measured : Mathf.Lerp(width[i],measured,.18f);
                        last[i] = hand.ResultCount;
                    }
                }
                if (opacity[i] > 0 && CanDraw(display[i],worldToEye)) visible |= 1 << i;
                else if (!live) width[i] = 0;
            }
            surface.enabled = visible != 0;
            if (!surface.enabled) return;
            int layout = Layout(visible, active, strength);
            buildIndices = previousLayout != layout;
            vertices.Clear();
            colors.Clear();
            if (buildIndices) indices.Clear();
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < tracker.Hands.Length; i++)
                if ((visible & (1 << i)) != 0)
                    AddHand(display[i], worldToEye, pass == 0, width[i], opacity[i]);
            if (active >= 0 && strength > 0 && (visible & (1 << active)) != 0)
                AddContact(worldToEye.MultiplyPoint3x4(contact), strength);
            if (buildIndices) mesh.Clear();
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            if (buildIndices)
            {
                mesh.SetTriangles(indices, 0);
                previousLayout = layout;
            }
            else mesh.RecalculateBounds();
        }

        // Cache by visible hands and indicator owner.
        public static int Layout(int visible, int active, float strength) =>
            visible | (strength > 0 && active >= 0 ? (visible & (1 << active)) << 8 : 0);

        public static bool CanDraw(Vector3[] source, Matrix4x4 worldToEye)
        {
            if (worldToEye.MultiplyPoint3x4(source[8]).z < .08f) return false;
            for (int i = 0; i < 21; i++)
                if (worldToEye.MultiplyPoint3x4(source[i]).z < .04f) return false;
            return true;
        }

        void AddHand(Vector3[] source, Matrix4x4 worldToEye, bool border, float width, float opacity)
        {
            // Flatten along optical rays so overlapping joints have identical image UVs.
            float depth = worldToEye.MultiplyPoint3x4(source[8]).z;
            for (int i = 0; i < 21; i++)
            {
                var local = worldToEye.MultiplyPoint3x4(source[i]);
                float ratio = depth / local.z;
                joints[i] = local * ratio;
                float radius = i switch
                {
                    0 => .39f, 1 => .28f, 2 => .20f, 3 => .155f, 4 => .138f,
                    _ => (((i - 1) % 4) switch { 0 => .17f, 1 => .14f, 2 => .122f, _ => .108f })
                        * (i >= 17 ? .82f : i >= 13 ? .94f : 1f)
                };
                sizes[i] = width * radius * ratio + (border ? depth * .0039f : 0f);
            }
            Color32 ink = border ? new Color32(255, 0, 0, 255) : new Color32(0, 0, 0, 255);
            ink.a = (byte)(255 * opacity);
            int start = vertices.Count;
            foreach (int index in palm) Add(joints[index], ink);
            for (int i = 2; i < palm.Length; i++) Triangle(start, start+i-1, start+i);
            // Bridge the finger roots. The uncovered wedges between tapered
            // knuckles otherwise look like cracks through the palm on a spread hand.
            for (int baseId = 5; baseId <= 13; baseId += 4)
            {
                int next = baseId + 4;
                start = vertices.Count;
                Add(joints[baseId],ink);
                Add(joints[next],ink);
                Add(Vector3.Lerp(joints[baseId],joints[baseId+1],.24f),ink);
                Add(Vector3.Lerp(joints[next],joints[next+1],.24f),ink);
                Triangle(start,start+1,start+2);
                Triangle(start+2,start+1,start+3);
            }
            for (int i = 0; i < 21; i++)
            {
                start = vertices.Count;
                Add(joints[i], ink);
                foreach (var v in circle) Add(joints[i] + (Vector3)v * sizes[i], ink);
                for (int j = 0; j < circle.Length; j++)
                    Triangle(start, start+1+j, start+1+(j+1)%circle.Length);
                if (i == 0) continue;
                int prev = i % 4 == 1 ? 0 : i-1;
                var normal = Vector3.Cross(Vector3.forward, joints[i] - joints[prev]).normalized;
                start = vertices.Count;
                Add(joints[i] + normal * sizes[i], ink);
                Add(joints[i] - normal * sizes[i], ink);
                Add(joints[prev] + normal * sizes[prev], ink);
                Add(joints[prev] - normal * sizes[prev], ink);
                Triangle(start, start+1, start+2);
                Triangle(start+2, start+1, start+3);
            }
        }

        // Draw last so a crossing second hand cannot hide the active selection.
        void AddContact(Vector3 contact, float strength)
        {
            int start = vertices.Count;
            var ink = new Color32(0, (byte)(strength * 255), 0, 255);
            Add(contact, ink);
            foreach (var v in circle) Add(contact + (Vector3)v * contact.z * .006f, ink);
            for (int j = 0; j < circle.Length; j++)
                Triangle(start, start+1+j, start+1+(j+1)%circle.Length);
        }

        void Add(Vector3 position, Color32 color)
        {
            vertices.Add(eyeToWorld.MultiplyPoint3x4(position));
            colors.Add(color);
        }

        void Triangle(int a, int b, int c)
        {
            if (!buildIndices) return;
            indices.Add(a);
            indices.Add(b);
            indices.Add(c);
        }
    }
}
