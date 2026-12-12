using System.Collections.Generic;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // The cells own energy state and timing in both the projected and fallback HUDs.
    internal sealed class FootlightRow : VisualElement
    {
        internal const float Height = 18;
        internal const float BottomGap = 4;

        internal readonly struct LampFrame
        {
            internal readonly float Light, Flicker, Relight;

            internal LampFrame(float light, float flicker, float relight)
            {
                Light = light;
                Flicker = flicker;
                Relight = relight;
            }
        }

        private readonly List<Footlight> lamps = new();
        private readonly bool paintFallback;

        public float Brightness { get; private set; }
        public float Flicker { get; private set; }
        public int LitCount { get; private set; }

        public FootlightRow(BattleEnergy energy, int previouslyLit) : this(energy, previouslyLit, true) { }

        internal FootlightRow(BattleEnergy energy, int previouslyLit, bool paintFallback)
        {
            this.paintFallback = paintFallback;
            name = "equipment-energy";
            style.flexDirection = FlexDirection.Row;
            style.justifyContent = Justify.Center;
            style.alignItems = Align.Center;
            style.width = 100;
            style.maxWidth = Length.Percent(100);
            style.height = Height;
            style.marginBottom = BottomGap;
            style.flexShrink = 0;
            Paint(energy, previouslyLit);
            if (paintFallback) schedule.Execute(Tick).Every(16);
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
                var lamp = new Footlight(index, index < (previouslyLit < 0 ? energy.Remaining : previouslyLit), paintFallback);
                lamps.Add(lamp);
                Add(lamp);
            }

            double now = Time.unscaledTimeAsDouble;
            int relit = 0;
            // A wider pitch for pairs, a small counting gap between banks of four.
            float width = Mathf.Min(34, (lamps.Count > 4 ? 88f : 94f) / lamps.Count);
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                lamp.style.width = width;
                lamp.style.height = Height;
                lamp.style.marginRight = lamps.Count > 4 && i == (lamps.Count - 1) / 2 ? 6 : 0;
                bool on = i < LitCount;
                if (on != lamp.Lit)
                    lamp.Set(on, on ? now + .14 * relit++ : now);
            }
            Tick();
        }

        internal LampFrame FrameAt(int index) => lamps[index].Frame;

        internal void Tick()
        {
            double now = Time.unscaledTimeAsDouble;
            float light = 0, shimmer = 0;
            foreach (var lamp in lamps)
            {
                lamp.Tick(now);
                light += lamp.Frame.Light;
                shimmer += lamp.Frame.Flicker * lamp.Frame.Light;
                if (paintFallback) lamp.MarkDirtyRepaint();
            }
            Brightness = light / Mathf.Max(1, lamps.Count);
            Flicker = light > 0 ? shimmer / light : 0;
        }

        private sealed class Footlight : VisualElement
        {
            private readonly float phase;
            private double changedAt = double.NegativeInfinity;
            private float snuffedLight;

            internal bool Lit { get; private set; }
            internal LampFrame Frame { get; private set; }

            internal Footlight(int index, bool lit, bool paintFallback)
            {
                name = $"energy-cell-{index + 1}";
                pickingMode = PickingMode.Ignore;
                style.flexShrink = 1;
                style.minWidth = 0;
                phase = index * 1.71f;
                Set(lit, double.NegativeInfinity);
                Tick(Time.unscaledTimeAsDouble);
                if (paintFallback) generateVisualContent += PaintIcon;
            }

            internal void Set(bool lit, double at)
            {
                snuffedLight = Frame.Light;
                Lit = lit;
                changedAt = at;
                EnableInClassList("footlight-lit", lit);
                EnableInClassList("footlight-out", !lit);
            }

            internal void Tick(double now)
            {
                float age = (float)(now - changedAt);
                float flicker = .5f + .32f * Mathf.Sin((float)now * 4.2f + phase) +
                    .14f * Mathf.Sin((float)now * 9.1f + phase * 2);
                float light = Lit ? Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .22f)) :
                    snuffedLight * (1 - Mathf.SmoothStep(0, 1, Mathf.Clamp01(age / .14f)));
                float relight = Lit && age > 0 && age < .32f ? Mathf.Sin(Mathf.PI * age / .32f) : 0;
                Frame = new LampFrame(light, flicker, relight);
            }

            private void PaintIcon(MeshGenerationContext context)
            {
                var center = contentRect.center;
                float radius = Mathf.Min(contentRect.width, contentRect.height) * .43f;
                if (radius < 1) return;
                var pen = context.painter2D;
                pen.fillColor = new Color32(145, 94, 50, 255);
                pen.BeginPath();
                pen.Arc(center, radius, 0, 360);
                pen.Fill();
                pen.fillColor = Color.Lerp(new Color32(47, 53, 67, 255), new Color32(255, 206, 90, 255), Frame.Light);
                pen.BeginPath();
                pen.Arc(center, radius * .72f, 0, 360);
                pen.Fill();
            }
        }
    }
}
