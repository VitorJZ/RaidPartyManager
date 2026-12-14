using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    internal sealed class RigArt
    {
        [Serializable] private sealed class Catalog { public string[] ids = null; }
        private static HashSet<string> ids;
        private static readonly Dictionary<string, WeakReference<RigArt>> loaded = new();
        internal readonly RigLayout Layout;
        internal readonly RigGrid Grid;
        internal readonly ushort[] FallenIndices;
        internal readonly Texture2D Atlas;

        private RigArt(RigLayout layout, Texture2D texture)
        {
            Layout = layout;
            Grid = new RigGrid(layout);
            FallenIndices = RigDepth.Fallen(layout, Grid);
            Atlas = texture;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            ids = null;
            loaded.Clear();
        }

        // Only the small index is loaded eagerly. No atlas for an off-stage unit
        // is kept alive by the registry. Missing/invalid entries use the old cels.
        internal static RigArt Load(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            try
            {
                if (ids == null)
                {
                    var index = Resources.Load<TextAsset>("Rig2D/catalog");
                    var list = index == null ? null : JsonUtility.FromJson<Catalog>(index.text)?.ids;
                    ids = new HashSet<string>(list ?? Array.Empty<string>(), StringComparer.Ordinal);
                }
                if (!ids.Contains(id)) return null;
                if (loaded.TryGetValue(id, out var reference) && reference.TryGetTarget(out var art) &&
                    art.Atlas != null) return art;
                string path = "Rig2D/" + id + "/";
                var text = Resources.Load<TextAsset>(path + "rig_layout");
                if (text == null) return null;
                var layout = JsonUtility.FromJson<RigLayout>(text.text);
                if (layout == null || !layout.Bind(id)) return null;
                var texture = Resources.Load<Texture2D>(path + "atlas");
                if (texture == null || texture.width != layout.atlasWidth || texture.height != layout.atlasHeight) return null;
                var result = new RigArt(layout, texture);
                loaded[id] = new WeakReference<RigArt>(result);
                return result;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is UnityException || ex is OverflowException)
            {
                Debug.LogWarning("Rig2D " + id + " unavailable. Using the sprite sheet. " + ex.Message);
                ids?.Remove(id);
                return null;
            }
        }
    }

    internal sealed class RigView
    {
        public readonly RigArt Art;
        internal readonly RigGround Ground;
        internal bool Registered => Ground != null;

        // Invert the cosmetic sprite squash in rendering space only. Neither the
        // card bounds nor the virtual pose used by VFX, camera and hit logic change.
        internal Rect DisplayRect(StageActorImage actor, Rect rect)
        {
            if (!Registered || Sample.Action == RigAction.Walk) return rect;
            Vector3 scale = actor.resolvedStyle.scale.value;
            var translate = actor.resolvedStyle.translate;
            float sx = Mathf.Abs(scale.x), sy = Mathf.Abs(scale.y);
            if (!(sx > 0 && sy > 0)) return rect;
            bool surrogate = actor.InMotion && (actor.name == "battle-attack-pose" || actor.name == "battle-moving-character");
            float nx = actor.name == "battle-attack-pose" ? 2 : 1;
            float ny = surrogate ? 2 : 1;
            // Surrogates inherit their first scale from the original actor's worldBound.
            float w = rect.width / (surrogate ? sx * sx : sx);
            float h = rect.height / (surrogate ? sy * sy : sy);
            float dx = scale.x > 0 ? sx : -sx;
            return new Rect(rect.center.x - w * .5f - nx * translate.x / dx,
                rect.yMax - h - ny * translate.y / sy, w, h);
        }
        private readonly RigMotion motion;
        private Vertex[] ui;
        internal RigSample Sample { get; private set; }
        internal ushort[] DrawIndices => RigDepth.Falling(Sample) ? Art.FallenIndices : Art.Grid.Indices;

        internal RigView(RigArt art)
        {
            Art = art;
            motion = new RigMotion(art.Layout);
            if (motion.Complete != null) Ground = new RigGround(motion.Complete, art.Layout);
            Set(new RigSample(RigAction.Idle, 0, 0));
        }

        internal void Set(RigSample sample)
        {
            Sample = sample;
            motion.Set(sample);
        }

        internal void Paint(MeshGenerationContext context, Rect rect, Vector2 source, Color tint)
        {
            var data = Art.Layout;
            if (rect.width <= 0 || rect.height <= 0 || source.x <= 0 || source.y <= 0) return;
            Vector2 scale = new Vector2(rect.width / source.x, rect.height / source.y);
            Ground?.Paint(context, rect.center.x, rect.yMax - scale.y * data.footInset, scale * data.unitsPerPixel);
            Draw(context, rect.center.x, rect.yMax - scale.y * data.footInset, scale * data.unitsPerPixel, tint);
        }

        internal void Draw(MeshGenerationContext context, float x, float ground, Vector2 scale, Color tint)
        {
            var data = Art.Layout;
            var grid = Art.Grid;
            ui ??= new Vertex[grid.Rest.Length];
            var mesh = context.Allocate(ui.Length, grid.Indices.Length, Art.Atlas);
            var c = (Color32)tint;
            for (int i = 0; i < ui.Length; ++i)
            {
                var pt = motion.Skin(grid.Layer[i], grid.Rest[i]);
                ui[i].position = new Vector3(x + (pt.X - data.rootX) * scale.x,
                    ground + (pt.Y - data.ground) * scale.y, Vertex.nearZ);
                ui[i].uv = new Vector2(grid.UV[i].X, grid.UV[i].Y);
                ui[i].tint = c;
            }
            mesh.SetAllVertices(ui);
            mesh.SetAllIndices(DrawIndices);
        }

        // Keep the original actor box and foot pivot even on a wider attack canvas.
        // Stage projection, camera shots, hit testing and effect placement stay unchanged.
        internal void Project(Vector3[] vertices, float cellWidth, float cellHeight)
        {
            var d = Art.Layout;
            var g = Art.Grid;
            float x = d.unitsPerPixel / Mathf.Max(1, cellWidth);
            float y = d.unitsPerPixel / Mathf.Max(1, cellHeight);
            float floor = d.footInset / Mathf.Max(1, cellHeight);
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = motion.Skin(g.Layer[i], g.Rest[i]);
                vertices[i] = new Vector3((p.X - d.rootX) * x, floor + (d.ground - p.Y) * y, 0);
            }
        }
    }

    // A single dynamic paper mesh per visible performer. The projected shadow
    // uses the same mesh; its owner is the stage, not the global resource cache.
    internal sealed class RigStageMesh : IDisposable
    {
        internal readonly Mesh Mesh;
        private readonly RigGrid grid;
        private readonly Vector3[] vertices;
        private ushort[] drawIndices;
        public RigStageMesh(RigArt art)
        {
            grid = art.Grid;
            vertices = new Vector3[grid.Rest.Length];
            var uv = new Vector2[vertices.Length];
            for (int i = 0; i < uv.Length; i++) uv[i] = new Vector2(grid.UV[i].X, grid.UV[i].Y);
            Mesh = new Mesh { name = "Rig2D " + art.Layout.id };
            Mesh.MarkDynamic();
            Mesh.vertices = vertices;
            Mesh.uv = uv;
            drawIndices = grid.Indices;
            Mesh.SetIndices(drawIndices, MeshTopology.Triangles, 0, false);
            Mesh.bounds = new Bounds(Vector3.up * .5f, new Vector3(2.8f, 2.8f, .10f));
        }

        internal bool Matches(RigView view) => view.Art.Grid == grid;
        internal void UpdateCard(RigView view, bool reverse)
        {
            var d = view.Art.Layout;
            view.Project(vertices, d.cellWidth, d.cellHeight);
            for (int i = 0; i < vertices.Length; ++i)
            {
                if (reverse) vertices[i].x = -vertices[i].x;
                vertices[i].y -= .5f;
                // Service cards write depth. Coplanar pieces can alternate
                // which layer wins when the perspective camera looks down.
                vertices[i].z = -.00028f * grid.Layer[i];
            }
            Mesh.vertices = vertices;
            Mesh.bounds = new Bounds(Vector3.zero, new Vector3(1, 1, .042f));
        }

        internal void Update(RigView view, float w, float h)
        {
            view.Project(vertices, w, h);
            Mesh.vertices = vertices;
            // Each stage instance can be at a different phase on a shared grid.
            if (drawIndices != view.DrawIndices)
            {
                drawIndices = view.DrawIndices;
                Mesh.SetIndices(drawIndices, MeshTopology.Triangles, 0, false);
            }
        }
        public void Dispose() => Object.Destroy(Mesh);
    }
}
