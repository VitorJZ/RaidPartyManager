using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // UI Toolkit version of the same actor mesh. Keep the Image and sourceRect
    // for layout, accessibility, scene tests and platforms without a track.
    internal sealed class SceneImage : Image
    {
        private readonly SceneRole role;
        private Texture previous;
        private SceneSurface surface;
        private StagePartsView parts;
        private Vertex[] points;
        private int cel;

        internal SceneImage(SceneRole role)
        {
            this.role = role;
            generateVisualContent += Draw;
        }

        internal void SetCel(Texture2D atlas, int frame, int columns = 4, int rows = 4)
        {
            if (atlas != previous)
            {
                previous = atlas;
                image = atlas;
                var track = atlas == null ? null : SceneMotion.Find(role, atlas.name);
                surface = track != null && track.Matches(atlas) ? new SceneSurface(track) : null;
                parts?.Dispose();
                var art = surface != null ? StageParts.Find(track) : null;
                parts = art == null ? null : new StagePartsView(art);
                tintColor = surface == null ? Color.white : Color.clear;
                points = surface == null ? null : new Vertex[track.Length];
            }
            if (atlas == null) return;
            cel = frame;
            sourceRect = AnimationCels.RectFor(atlas, cel, columns, rows);
            if (surface != null) MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext ctx)
        {
            var box = contentRect;
            if (surface == null || image == null || box.width <= 0 || box.height <= 0) return;
            var src = sourceRect;
            if (src.width <= 0 || src.height <= 0) return;
            float scale = Mathf.Min(box.width / src.width, box.height / src.height);
            Vector2 size = src.size * scale;
            Vector2 center = box.center;
            if (parts?.Atlas != null)
            {
                parts.Paint(ctx, cel, Time.unscaledTimeAsDouble, center, size);
                return;
            }
            surface.Sample(cel, Time.unscaledTimeAsDouble, .5f);
            var mesh = ctx.Allocate(points.Length, surface.Indices.Length, image);
            for (int i = 0; i < points.Length; i++)
            {
                Vector3 p = surface.Points[i];
                Vector2 uv = surface.UV[i];
                points[i].position = new Vector3(center.x + p.x * size.x, center.y - p.y * size.y, Vertex.nearZ);
                points[i].uv = new Vector2((src.x + uv.x * src.width) / image.width,
                    1 - (src.yMax - uv.y * src.height) / image.height);
                points[i].tint = new Color32(255, 255, 255, 255);
            }
            mesh.SetAllVertices(points);
            mesh.SetAllIndices(surface.Indices);
        }
    }
}
