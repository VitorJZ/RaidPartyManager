using System.Collections.Generic;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // One bead per energy cell. A spent cell snuffs its bead without moving the row.
    internal sealed class FootlightRow : VisualElement
    {
        private readonly List<Footlight> lamps = new();

        public float Brightness { get; private set; }
        public float Flicker { get; private set; }
        public int LitCount { get; private set; }

        public FootlightRow(BattleEnergy energy, int previouslyLit)
        {
            name = "equipment-energy";
            style.flexDirection = FlexDirection.Row;
            style.justifyContent = Justify.Center;
            style.alignItems = Align.Center;
            style.maxWidth = Length.Percent(100);
            style.height = 16;
            style.marginBottom = 4;
            style.flexShrink = 0;
            Paint(energy, previouslyLit);
            schedule.Execute(Tick).Every(16);
        }

        public void Paint(BattleEnergy energy) => Paint(energy, LitCount);

        private void Paint(BattleEnergy energy, int previouslyLit)
        {
            LitCount = energy.Remaining;
            tooltip = $"能量  {energy.Remaining}/{energy.Capacity}";
            while (lamps.Count > energy.Capacity)
            {
                lamps[^1].RemoveFromHierarchy();
                lamps.RemoveAt(lamps.Count - 1);
            }
            while (lamps.Count < energy.Capacity)
            {
                int index = lamps.Count;
                var lamp = new Footlight(index, index < (previouslyLit < 0 ? energy.Remaining : previouslyLit));
                lamps.Add(lamp);
                Add(lamp);
            }

            double now = Time.unscaledTimeAsDouble;
            int relit = 0;
            bool compact = lamps.Count >= 5;
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                lamp.style.width = compact ? 10 : 12;
                lamp.style.height = compact ? 5 : 6;
                lamp.style.marginRight = i == lamps.Count - 1 ? 0 : 5;
                bool on = i < LitCount;
                if (on != lamp.Lit)
                    lamp.Set(on, on ? now + .14 * relit++ : now);
            }
            Tick();
        }

        private void Tick()
        {
            double now = Time.unscaledTimeAsDouble;
            float light = 0, shimmer = 0;
            foreach (var lamp in lamps)
            {
                lamp.Tick(now);
                light += lamp.Intensity;
                shimmer += lamp.Flicker * lamp.Intensity;
            }
            Brightness = light / Mathf.Max(1, lamps.Count);
            Flicker = light > 0 ? shimmer / light : 0;
        }

        private sealed class Footlight : VisualElement
        {
            private static readonly Color Bronze = new Color32(89, 75, 59, 255);
            private static readonly Color Charcoal = new Color32(38, 32, 29, 255);
            private static readonly Color Rim = new Color32(243, 210, 132, 255);
            private static readonly Color Core = new Color32(255, 243, 194, 255);
            private static readonly Color Amber = new Color32(248, 200, 92, 255);
            private readonly float phase;
            private double changedAt = double.NegativeInfinity;
            private float age, snuffedLight;

            internal bool Lit { get; private set; }
            internal float Intensity { get; private set; }
            internal float Flicker { get; private set; }

            internal Footlight(int index, bool lit)
            {
                name = $"energy-cell-{index + 1}";
                pickingMode = PickingMode.Ignore;
                phase = index * 1.71f;
                Set(lit, double.NegativeInfinity);
                generateVisualContent += PaintBead;
            }

            internal void Set(bool lit, double at)
            {
                snuffedLight = Intensity;
                Lit = lit;
                changedAt = at;
                EnableInClassList("footlight-lit", lit);
                EnableInClassList("footlight-out", !lit);
            }

            internal void Tick(double now)
            {
                age = (float)(now - changedAt);
                Flicker = .5f + .32f * Mathf.Sin((float)now * 4.2f + phase) +
                    .14f * Mathf.Sin((float)now * 9.1f + phase * 2);
                Intensity = Lit ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .22f)) :
                    snuffedLight * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .14f)));
                MarkDirtyRepaint();
            }

            private void PaintBead(MeshGenerationContext context)
            {
                var pen = context.painter2D;
                float w = contentRect.width, h = contentRect.height;
                if (w <= 3 || h <= 3) return;
                float glow = Intensity * (.74f + .26f * Flicker);
                Chip(pen, new Rect(-1, h - 1, w + 2, 3), 1, new Color(.04f, .025f, .02f, .27f));
                if (glow > 0)
                {
                    Chip(pen, new Rect(-2, -2, w + 4, h + 4), 2, Alpha(Amber, .075f * glow));
                    Chip(pen, new Rect(-1, -1, w + 2, h + 2), 1.5f, Alpha(Amber, .16f * glow));
                }
                Chip(pen, new Rect(0, 0, w, h), 1.3f, Bronze);
                Chip(pen, new Rect(.6f, .6f, w - 1.2f, h - 1.2f), 1, Color.Lerp(Bronze, Rim, Intensity));
                Chip(pen, new Rect(1.45f, 1.45f, w - 2.9f, h - 2.9f), .7f, Color.Lerp(Charcoal, Core, glow));
                if (Lit && age > 0 && age < .32f)
                {
                    float t = age / .32f;
                    Chip(pen, new Rect(Mathf.Lerp(2, w - 3, t), 1, 1, 1), 0,
                        Alpha(Color.white, .78f * Mathf.Sin(t * Mathf.PI)));
                }
                if (!Lit && snuffedLight > 0 && age >= 0 && age < .85f)
                    PaintSmoke(pen, w);
            }

            private void PaintSmoke(Painter2D pen, float width)
            {
                for (int curl = 0; curl < 3; curl++)
                {
                    float t = (age - .10f * curl) / .65f;
                    if (t <= 0 || t >= 1) continue;
                    float x = width * (.28f + .22f * curl) + Mathf.Sin(t * 5 + phase + curl) * 1.35f;
                    float y = -t * 6.5f;
                    pen.lineWidth = 1;
                    pen.strokeColor = new Color(.79f, .73f, .65f, .36f * Mathf.Sin(t * Mathf.PI));
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(x, y));
                    pen.BezierCurveTo(new Vector2(x - 1, y - 1), new Vector2(x + 1.7f, y - 2), new Vector2(x + .7f, y - 3.4f));
                    pen.Stroke();
                }
            }

            private static Color Alpha(Color color, float alpha)
            {
                color.a = alpha;
                return color;
            }

            private static void Chip(Painter2D pen, Rect rect, float corner, Color color)
            {
                corner = Mathf.Min(corner, Mathf.Min(rect.width, rect.height) * .5f);
                pen.fillColor = color;
                pen.BeginPath();
                pen.MoveTo(new Vector2(rect.xMin + corner, rect.yMin));
                pen.LineTo(new Vector2(rect.xMax - corner, rect.yMin));
                pen.LineTo(new Vector2(rect.xMax, rect.yMin + corner));
                pen.LineTo(new Vector2(rect.xMax, rect.yMax - corner));
                pen.LineTo(new Vector2(rect.xMax - corner, rect.yMax));
                pen.LineTo(new Vector2(rect.xMin + corner, rect.yMax));
                pen.LineTo(new Vector2(rect.xMin, rect.yMax - corner));
                pen.LineTo(new Vector2(rect.xMin, rect.yMin + corner));
                pen.ClosePath();
                pen.Fill();
            }
        }
    }
}
