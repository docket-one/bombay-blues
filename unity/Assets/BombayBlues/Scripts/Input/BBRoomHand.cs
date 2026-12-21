using UnityEngine;

namespace BombayBlues.Input
{
    // Two camera-aligned markers. A closed pinch shows the physical contact
    // and a separate ring on the captured control. No hand silhouette mesh.
    public sealed class BBRoomHand : MonoBehaviour
    {
        public enum Mark { Index, Thumb, Pinch, Target }
        public static int RenderFrames { get; private set; }

        readonly Vector3[] positions = new Vector3[8];
        readonly Color32[] colors = new Color32[8];
        static readonly Vector2[] Corners =
        {
            new(-1,-1), new(-1,1), new(1,1), new(1,-1)
        };
        Mesh mesh;
        MeshRenderer surface;
        Material material;
        int lastFrame = -1;

        public static BBRoomHand Create()
        {
            var shader = Resources.Load<Shader>("BBRoomHand");
            if (!shader || !shader.isSupported)
            {
                Debug.LogError("[RoomHand] Marker shader unavailable");
                return null;
            }
            var root = new GameObject("Fingertip markers");
            if (Application.isPlaying) DontDestroyOnLoad(root);
            var markers = root.AddComponent<BBRoomHand>();
            markers.mesh = new Mesh { name = "Pinch indicators" };
            markers.mesh.MarkDynamic();
            markers.mesh.vertices = markers.positions;
            markers.mesh.uv = new[] { Corners[0], Corners[1], Corners[2], Corners[3],
                Corners[0], Corners[1], Corners[2], Corners[3] };
            markers.mesh.triangles = new[] { 0,1,2,0,2,3,4,5,6,4,6,7 };
            root.AddComponent<MeshFilter>().sharedMesh = markers.mesh;
            markers.surface = root.AddComponent<MeshRenderer>();
            markers.material = new Material(shader);
            markers.surface.sharedMaterial = markers.material;
            markers.surface.sortingOrder = 30000;
            markers.surface.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            markers.surface.receiveShadows = false;
            markers.surface.allowOcclusionWhenDynamic = false;
            markers.surface.enabled = false;
            return markers;
        }

        void OnWillRenderObject()
        {
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            RenderFrames++;
        }

        void OnDestroy()
        {
            if (Application.isPlaying)
            {
                if (mesh) Destroy(mesh);
                if (material) Destroy(material);
            }
            else
            {
                if (mesh) DestroyImmediate(mesh);
                if (material) DestroyImmediate(material);
            }
        }

        public static Vector3 Contact(Vector3 index, Vector3 thumb) => (index + thumb) * .5f;

        public void Draw(Transform eyes, Vector3 index, Vector3 thumb, Vector3 target,
            bool pinched, bool hover, bool showThumb, float alpha)
        {
            if (pinched)
            {
                Place(0,eyes,Contact(index,thumb),Mark.Pinch,.012f,alpha);
                Place(4,eyes,target,Mark.Target,.022f,alpha);
            }
            else
            {
                Place(0,eyes,thumb,Mark.Thumb,.010f,showThumb ? alpha : 0);
                Place(4,eyes,index,Mark.Index,hover ? .014f : .011f,alpha,hover);
            }
            mesh.SetVertices(positions);
            mesh.SetColors(colors);
            mesh.RecalculateBounds();
            surface.enabled = true;
        }

        void Place(int start, Transform eyes, Vector3 point, Mark mark, float radius, float alpha, bool hover = false)
        {
            float depth = Vector3.Dot(eyes.forward, point-eyes.position);
            if (!(depth > .04f) || !float.IsFinite(depth) || alpha <= 0)
            {
                point = eyes.position + eyes.forward;
                depth = 1;
                alpha = 0;
            }
            var ink = new Color32((byte)((int)mark * 85), hover ? (byte)255 : (byte)0, 0,
                (byte)(255 * Mathf.Clamp01(alpha)));
            for (int i = 0; i < 4; i++)
            {
                positions[start+i] = point + (eyes.right * Corners[i].x + eyes.up * Corners[i].y) * (depth * radius);
                colors[start+i] = ink;
            }
        }
    }
}
