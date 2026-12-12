using UnityEngine;
using UnityEngine.UIElements;
using V = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // Shadow ellipses live in the same projected frame as each support, not the
    // bottom of the UI card. Separate contacts cover footwear, wheels and grounded accessories.
    internal sealed class RigGround
    {
        private const int Sides = 24;
        private readonly RegisteredPose pose;
        private readonly RigLayout data;
        private Vector3[] positions;
        private Vector2[] uv;
        private Mesh ground;
        internal RigGround(RegisteredPose pose, RigLayout layout)
        {
            this.pose = pose;
            data = layout;
        }

        private V Contact(int index, out float w, out float h, out float opacity)
        {
            if (index < pose.ShadowCount) return pose.Shadow(index, out w, out h, out opacity);
            w = data.span * (pose.ShadowCount == 0 ? .56f : .98f);
            h = data.span * .048f;
            opacity = pose.ShadowCount == 0 ? .55f : pose.Fall * .81f;
            return new V(data.rootX, data.ground - data.span * .009f);
        }

        internal void Paint(MeshGenerationContext context, float centre, float floor, Vector2 scale)
        {
            for (int j = 0; j <= pose.ShadowCount; j++)
            {
                var p = Contact(j, out float width, out float height, out float opacity);
                if (opacity < .005f) continue;
                var mesh = context.Allocate(Sides + 1, Sides * 3);
                var origin = new Vector3(centre + scale.x * (p.X - data.rootX),
                    floor + scale.y * (p.Y - data.ground), Vertex.nearZ);
                mesh.SetNextVertex(new Vertex {position = origin, tint = new Color32(8, 11, 23, (byte)(190 * opacity))});
                for (int i = 0; i < Sides; ++i)
                {
                    float a = i * Mathf.PI * 2 / Sides;
                    Vector3 offset = new Vector3(.5f * scale.x * width * Mathf.Cos(a), .5f * scale.y * height * Mathf.Sin(a), 0);
                    mesh.SetNextVertex(new Vertex {position = origin + offset, tint = new Color32(8, 11, 23, 0)});
                }
                for (int i = 0; i < Sides; ++i)
                {
                    mesh.SetNextIndex(0);
                    mesh.SetNextIndex((ushort)(i + 1));
                    mesh.SetNextIndex((ushort)((i + 1) % Sides + 1));
                }
            }
        }

        // The original contact shader reads radial coverage from UV. Each fan
        // gets its own pressure; a raised boot loses opacity without a floating shadow.
        internal Mesh Project(float cellWidth, float cellHeight)
        {
            if (ground == null)
            {
                int count = pose.ShadowCount + 1;
                positions = new Vector3[(Sides + 1) * count];
                uv = new Vector2[positions.Length];
                var tris = new int[Sides * 3 * count];
                int k = 0;
                for (int j = 0; j < count; ++j)
                for (int i = 0; i < Sides; ++i)
                {
                    int start = j * (Sides + 1);
                    tris[k++] = start;
                    tris[k++] = start + i + 1;
                    tris[k++] = start + 1 + (i + 1) % Sides;
                }
                ground = new Mesh {name = "Rig2D foot contacts"};
                ground.MarkDynamic();
                ground.vertices = positions;
                ground.triangles = tris;
            }
            float dx = data.unitsPerPixel / cellWidth, dy = data.unitsPerPixel / cellHeight;
            for (int j = 0; j <= pose.ShadowCount; ++j)
            {
                var p = Contact(j, out float w, out float h, out float opacity);
                var centre = new Vector3((p.X - data.rootX) * dx, data.footInset / cellHeight + (data.ground - p.Y) * dy, 0);
                int offset = j * (Sides + 1);
                positions[offset] = centre;
                uv[offset] = new Vector2(1 - .40f * Mathf.Clamp01(opacity), .5f);
                for (int i = 0; i < Sides; ++i)
                {
                    float a = i * Mathf.PI * 2 / Sides;
                    int v = offset + i + 1;
                    positions[v] = centre + new Vector3(dx * .5f * w * Mathf.Cos(a), dy * .5f * h * Mathf.Sin(a), 0);
                    uv[v] = new Vector2(1, .5f);
                }
            }
            ground.vertices = positions;
            ground.uv = uv;
            ground.RecalculateBounds();
            return ground;
        }

        internal void Release()
        {
            if (ground != null) Object.Destroy(ground);
            ground = null;
        }
    }
}