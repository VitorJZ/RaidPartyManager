using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Bone transforms are keyed by semantic slot. Only a shared sprite in a
    // shared slot can interpolate. A change of drawing is a clean exposure.
    internal sealed class StagePartsView : IDisposable
    {
        private const int Divisions = 10;
        private const int Line = Divisions + 1;
        private const int Vertices = Line * Line;
        internal readonly StageParts Source;
        internal Texture2D Atlas => Source.Art.Texture;
        internal Mesh Mesh { get; private set; }
        private Vector3[] points;
        private Vector2[] uv;
        private ushort[] indices;
        private Vertex[] ui;
        private int[] spriteIds;
        private float[] horizontal;
        private float[] vertical;
        private int previousCel = -1, previousRow = -1;
        private double changed, started;
        private bool resetUV;

        internal StagePartsView(StageParts source) => Source = source;

        private void Resize(int size)
        {
            if (spriteIds != null && spriteIds.Length == size) return;
            points = new Vector3[Vertices * size];
            uv = new Vector2[points.Length];
            indices = new ushort[size * Divisions * Divisions * 6];
            spriteIds = new int[size];
            ui = null;
            horizontal = new float[Line];
            vertical = new float[Line];
            int j = 0;
            for (int n = 0; n < size; ++n)
            {
                spriteIds[n] = -1;
                for (int row = 0; row < Divisions; ++row)
                    for (int col = 0; col < Divisions; ++col)
                    {
                        int i = n * Vertices + row * Line + col;
                        indices[j++] = (ushort)i;
                        indices[j++] = (ushort)(i + 1);
                        indices[j++] = (ushort)(i + Line);
                        indices[j++] = (ushort)(i + Line);
                        indices[j++] = (ushort)(i + 1);
                        indices[j++] = (ushort)(i + Line + 1);
                    }
            }
            resetUV = true;
        }

        private void TimeKeys(int cell, double seconds, out int from, out int to, out float blend)
        {
            StageParts.Clip c = Source.Animation;
            var role = (SceneRole)c.role;
            int length = role == SceneRole.Audience ? 4 : 16;
            cell = Mathf.Clamp(cell, 0, c.frames.Length - 1);
            int first = cell / length * length;
            float duration = role == SceneRole.Audience
                ? first == 12 ? 4 / 5.8f : first == 8 ? .89f : first == 4 ? 1.53f : 2.81f
                : c.seconds;
            if (previousRow != first || seconds < started)
            {
                previousRow = first;
                // Changing the shop reaction and restoring it in the same
                // frame must reproduce exactly the same idle sample.
                started = role is SceneRole.Town or SceneRole.Counter
                    ? 0d : seconds - (cell - first) * duration / length;
                previousCel = -1;
            }
            if (previousCel != cell || seconds < changed)
            {
                previousCel = cell;
                changed = seconds;
            }
            if (role == SceneRole.Event)
            {
                // Game logic owns the lead-in, contact and hold times.
                from = cell;
                to = cell == 15 ? cell : cell + 1;
                blend = Mathf.Clamp01((float)(seconds - changed) * length / duration);
                return;
            }
            double elapsed = seconds - started;
            double progress = elapsed / duration;
            float sample = (float)((progress - Math.Floor(progress)) * length);
            int index = Mathf.Min(length - 1, (int)sample);
            from = first + index;
            to = first + (index + 1) % length;
            blend = sample - index;
        }

        private void Evaluate(int cell, double time, float top, float crop)
        {
            var clip = Source.Animation;
            TimeKeys(cell, time, out int first, out int second, out float blend);
            var current = clip.frames[first].parts;
            var next = clip.frames[second].parts;
            Resize(current.Length);
            var art = Source.Art;
            float ratio = clip.tileW / (float)clip.tileH;
            float invRatio = 1f / ratio;
            float invCrop = 1f / crop;
            float wave = (float)(time % 4096d);
            for (int n = 0; n < current.Length; n++)
            {
                var p = current[n];
                var q = p;
                // A different expression, hand, or view of the same character
                // must not drag the old texture through the new key's pose.
                foreach (var candidate in next)
                    if (candidate.slot == p.slot && candidate.image == p.image && candidate.w * p.w > 0)
                    { q = candidate; break; }
                var sprite = art.sprites[p.image];
                bool mirror = p.w < 0;
                int imageKey = p.image * 2 + (mirror ? 1 : 0);
                bool change = spriteIds[n] != imageKey;
                if (change)
                {
                    spriteIds[n] = imageKey;
                    resetUV = true;
                }
                float angle = Mathf.LerpAngle(p.rot, q.rot, blend) * Mathf.Deg2Rad;
                float s = Mathf.Sin(angle), c = Mathf.Cos(angle);
                float w = Mathf.Abs(Mathf.LerpUnclamped(p.w, q.w, blend)) * ratio;
                float h = Mathf.LerpUnclamped(p.h, q.h, blend);
                float px = Mathf.LerpUnclamped(p.x, q.x, blend);
                float py = Mathf.LerpUnclamped(p.y, q.y, blend);
                float ax = Mathf.LerpUnclamped(p.ax, q.ax, blend);
                if (mirror) ax = 1 - ax;
                float ay = Mathf.LerpUnclamped(p.ay, q.ay, blend);
                for (int i = 0; i < Line; ++i)
                {
                    float t = (float)i / Divisions;
                    horizontal[i] = (t - ax) * w;
                    vertical[i] = (t - ay) * h;
                }
                int vertex = n * Vertices;
                for (int row = 0; row < Line; ++row)
                {
                    float v = (float)row / Divisions, offset = 0;
                    // A root anchored at the collar lets the ends of loose hair
                    // or a cape follow the head without moving the face or feet.
                    if (p.bend == 1 || p.bend == 2)
                        offset = h * .012f * v * v * Mathf.Sin(wave * 2.32f - v * 1.9f);
                    else if (p.bend == 3 && v > .41f)
                        offset = h * .009f * (v - .41f) * Mathf.Sin(wave * 2.17f - 1.31f * v);
                    for (int col = 0; col < Line; ++col, ++vertex)
                    {
                        float u = (float)col / Divisions;
                        float dx = horizontal[col] + offset *
                            (p.bend == 3 ? Mathf.Clamp01((Mathf.Abs(u - .5f) - .296f) * 7.5f) : 1f);
                        float dy = vertical[row];
                        float x = px + (dx * c - dy * s) * invRatio;
                        float y = py + dx * s + dy * c;
                        // The service stage and auditorium both write depth.
                        // A small separation preserves the authored draw order
                        // at oblique camera angles without changing the pivots.
                        points[vertex] = new Vector3(x - .5f, top - y * invCrop, -.0004f * n);
                        if (change)
                            uv[vertex] = new Vector2((sprite.x + (mirror ? 1 - u : u) * sprite.w) / art.width,
                                1 - (sprite.y + v * sprite.h) / art.height);
                    }
                }
            }
        }

        internal void Draw(int frame, double time, float top, float crop)
        {
            Evaluate(frame, time, top, crop);
            if (Mesh == null)
            {
                Mesh = new Mesh { name = "Scene Rig2D " + Source.Art.group };
                Mesh.MarkDynamic();
            }
            bool topology = Mesh.vertexCount != points.Length;
            if (topology) Mesh.Clear();
            Mesh.vertices = points;
            if (resetUV || topology) Mesh.uv = uv;
            if (topology) Mesh.SetIndices(indices, MeshTopology.Triangles, 0, false);
            Mesh.bounds = new Bounds(new Vector3(0, top - .5f, 0), new Vector3(1, 1, .01f));
            resetUV = false;
        }

        internal void Paint(MeshGenerationContext ctx, int frame, double time, Vector2 center, Vector2 size)
        {
            Evaluate(frame, time, .5f, 1);
            ui ??= new Vertex[points.Length];
            var mesh = ctx.Allocate(points.Length, indices.Length, Atlas);
            for (int i = 0; i < points.Length; ++i)
            {
                ui[i].position = new Vector3(center.x + points[i].x * size.x,
                    center.y - points[i].y * size.y, Vertex.nearZ);
                ui[i].uv = uv[i];
                ui[i].tint = new Color32(255, 255, 255, 255);
            }
            mesh.SetAllVertices(ui);
            mesh.SetAllIndices(indices);
        }

        public void Dispose()
        {
            if (Mesh == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(Mesh);
            else UnityEngine.Object.DestroyImmediate(Mesh);
            Mesh = null;
        }
    }
}
