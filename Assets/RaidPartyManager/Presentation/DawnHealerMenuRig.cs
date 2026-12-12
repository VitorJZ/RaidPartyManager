using System;
using UnityEngine;
using UnityEngine.UIElements;
using V2 = System.Numerics.Vector2;
using Part = RaidPartyManager.Presentation.DawnHealerPose.Part;

namespace RaidPartyManager.Presentation
{
    // A display-only paper puppet. The roster, savegame, battle art and global cel clock stay untouched.
    internal sealed class DawnHealerMenuRig : VisualElement
    {
        public const string CharacterId = "DawnHealer";
        private const string Folder = "DawnHealerPoc/";

        [Serializable]
        private sealed class Layout
        {
            public int width = 0, height = 0, rootX = 0, ground = 0;
            public Layer[] layers = null;
        }

        [Serializable]
        private sealed class Layer
        {
            public string file = null, bone = null;
            public int x = 0, y = 0, w = 0, h = 0, cols = 0, rows = 0;
            [NonSerialized] public Part Bone;
            [NonSerialized] public Texture2D Art;
            [NonSerialized] public V2[] Rest;
            [NonSerialized] public Vertex[] Vertices;
            [NonSerialized] public ushort[] Triangles;

            public bool Bind()
            {
                if (cols <= 0 || rows <= 0 || !Enum.TryParse(bone, out Bone))
                    return false;
                Art = Resources.Load<Texture2D>(Folder + file);
                if (Art == null || Art.width != w || Art.height != h) return false;
                int n = (cols + 1) * (rows + 1);
                Rest = new V2[n];
                Vertices = new Vertex[n];
                Triangles = new ushort[6 * cols * rows];
                int t = 0;
                for (int j = 0; j <= rows; j++)
                for (int i = 0; i <= cols; i++)
                {
                    int a = j * (cols + 1) + i;
                    float u = (float)i / cols, v = (float)j / rows;
                    Rest[a] = new V2(x + u * w, y + v * h);
                    Vertices[a].uv = new Vector2(u, 1f - v);
                    if (i == cols || j == rows) continue;
                    int b = a + cols + 1;
                    Triangles[t++] = (ushort)a;
                    Triangles[t++] = (ushort)(a+1);
                    Triangles[t++] = (ushort)b;
                    Triangles[t++] = (ushort)(a+1);
                    Triangles[t++] = (ushort)(b+1);
                    Triangles[t++] = (ushort)b;
                }
                return true;
            }
        }

        private readonly Layout layoutData;
        private readonly DawnHealerPose pose = new DawnHealerPose();
        private float artScale, roadSpeed;

        public static DawnHealerMenuRig Create()
        {
            var source = Resources.Load<TextAsset>(Folder + "rig");
            if (source == null) return null;
            var data = JsonUtility.FromJson<Layout>(source.text);
            if (data?.layers == null || data.width <= 0 || data.height <= 0) return null;
            foreach (var layer in data.layers)
                if (!layer.Bind()) return null;
            return new DawnHealerMenuRig(data);
        }

        private DawnHealerMenuRig(Layout data)
        {
            layoutData = data;
            name = "menu-rig-DawnHealer";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.overflow = Overflow.Visible;
            generateVisualContent += Paint;
        }

        public void Place(float x, float floor, float height, float pixelsPerSecond)
        {
            artScale = height / layoutData.height;
            roadSpeed = pixelsPerSecond / artScale;
            style.left = x - layoutData.rootX * artScale;
            style.top = floor - layoutData.ground * artScale;
            style.width = artScale * layoutData.width;
            style.height = height;
        }

        public void Advance(double seconds)
        {
            if (artScale <= 0) return;
            pose.Set(seconds, roadSpeed, layoutData.ground);
            MarkDirtyRepaint();
        }

        private void PaintShadow(MeshGenerationContext context)
        {
            const int sides = 24;
            var mesh = context.Allocate(sides + 1, sides * 3);
            if (mesh.vertexCount == 0) return;
            var centre = new Vector3(layoutData.rootX * artScale, (layoutData.ground - 13) * artScale, Vertex.nearZ);
            mesh.SetNextVertex(new Vertex { position = centre, tint = new Color32(12, 15, 28, 175) });
            for (int i = 0; i < sides; i++)
            {
                float angle = i * (2 * Mathf.PI / sides);
                var delta = new Vector3(388 * Mathf.Cos(angle), 54 * Mathf.Sin(angle), 0) * artScale;
                mesh.SetNextVertex(new Vertex { position = centre + delta, tint = new Color32(12, 15, 28, 0) });
            }
            for (int i = 0; i < sides; i++)
            {
                mesh.SetNextIndex(0);
                mesh.SetNextIndex((ushort)(i + 1));
                mesh.SetNextIndex((ushort)(1 + (i + 1) % sides));
            }
        }

        private void Paint(MeshGenerationContext context)
        {
            if (artScale <= 0) return;
            PaintShadow(context);
            foreach (var layer in layoutData.layers)
            {
                float opacity = layer.Bone == Part.Lids ? pose.Blink : 1f;
                if (opacity <= 0) continue;
                var mesh = context.Allocate(layer.Vertices.Length, layer.Triangles.Length, layer.Art);
                if (mesh.vertexCount == 0) continue;
                var tint = new Color32(255,255,255,(byte)Mathf.RoundToInt(opacity * 255));
                for (int i = 0; i < layer.Rest.Length; i++)
                {
                    var point = pose.Skin(layer.Bone, layer.Rest[i]) * artScale;
                    layer.Vertices[i].position = new Vector3(point.X, point.Y, Vertex.nearZ);
                    layer.Vertices[i].tint = tint;
                }
                mesh.SetAllVertices(layer.Vertices);
                mesh.SetAllIndices(layer.Triangles);
            }
        }
    }
}
