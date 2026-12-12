using System.Collections.Generic;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class FloatingCombatNumbers : VisualElement
    {
        private enum Weight { Light, Solid, Heavy, Massive }

        private static readonly Texture2D IvoryGlyphs = Resources.Load<Texture2D>("DamageGlyphs/Ivory");
        private static readonly Texture2D SteelGlyphs = Resources.Load<Texture2D>("DamageGlyphs/Steel");
        private static readonly Texture2D ShatterGlyphs = Resources.Load<Texture2D>("DamageGlyphs/Shatter");
        private static readonly Texture2D PoisonGlyphs = Resources.Load<Texture2D>("DamageGlyphs/Poison");
        private static readonly Texture2D DamageMarks = Resources.Load<Texture2D>("DamageGlyphs/Types");

        private readonly List<Number> numbers = new();
        private readonly double startedAt, interval, lastLaunchAt, endsAt;
        private readonly float speed, laneWidth, lineHeight;
        private readonly float verticalOffset;
        private readonly bool centered;
        private Vector2? origin;

        public string TargetId { get; }
        internal int Count => numbers.Count;
        internal (int Amount, string Kind, float Progress) ReadNumber(int index, double now)
        {
            var number = numbers[index];
            double elapsed = now - startedAt - index * interval;
            return (number.Amount, number.Kind, (float)(elapsed * speed / number.Duration));
        }
        public float StackHeight => centered ? lineHeight * numbers.Count : lineHeight;

        public FloatingCombatNumbers(BattleEvent entry, int healed, BattleUnitCard target, double now, float verticalOffset)
        {
            TargetId = entry.TargetId;
            startedAt = now;
            this.verticalOffset = verticalOffset;
            centered = entry.VisualCue == BattleVisualCue.PiercingArrow && target?.PositionSlots > 1;
            CaptureOrigin(target);
            name = "floating-combat-numbers";
            pickingMode = PickingMode.Ignore;
            PrototypeStyle.Fill(this);

            if (healed > 0)
                AddNumber(healed, "healing", new Color32(116, 255, 125, 255), healing: true);
            else
            {
                foreach (var (type, amount) in entry.DamageForDisplay)
                {
                    var (kind, color) = entry.PoisonDamage ? ("poison", new Color32(188, 230, 62, 255)) : type switch
                    {
                        DamageType.Physical => ("physical", new Color32(255, 255, 255, 255)),
                        DamageType.Magic => ("magic", new Color32(111, 207, 255, 255)),
                        DamageType.Fire => ("fire", new Color32(255, 158, 63, 255)),
                        DamageType.Lightning => ("lightning", new Color32(203, 142, 255, 255)),
                        DamageType.True => ("true", new Color32(255, 224, 151, 255)),
                        DamageType.Fixed => ("fixed", new Color32(224, 232, 244, 255)),
                        _ => ("other", new Color32(255, 244, 221, 255))
                    };
                    AddNumber(amount, kind, color);
                }
            }
            int count = numbers.Count;
            speed = 1f + 1.4f * (count - 1f) / (count + 2f);
            interval = count > 1 ? System.Math.Min(.16 / speed, .8 / (count - 1)) : 0;
            lastLaunchAt = startedAt + interval * (count - 1);
            endsAt = startedAt;
            for (int index = 0; index < count; index++)
            {
                var number = numbers[index];
                endsAt = System.Math.Max(endsAt, startedAt + index * interval + number.Duration / speed);
                lineHeight = Mathf.Max(lineHeight, number.Height + 5f);
                laneWidth = Mathf.Max(laneWidth, number.Width + 4f);
            }
        }

        private void AddNumber(int amount, string kind, Color color, bool healing = false)
        {
            if (amount > 0)
                numbers.Add(new Number(amount, kind, color, healing));
        }

        public bool ActiveAt(double now) => now < endsAt;
        public bool RecentlyStarted(double now) => now < lastLaunchAt + .15;

        public void Draw(VisualElement layer, BattleUnitCard target, double now)
        {
            CaptureOrigin(target);
            var bounds = layer.layout.size;
            if (!origin.HasValue || !(bounds.x > 0 && bounds.y > 0))
                return;
            if (parent != layer)
                layer.Add(this);

            var anchor = layer.WorldToLocal(origin.Value);
            float lane = Mathf.Min(laneWidth, bounds.x / 5);
            bool burst = numbers.Count > 1;
            for (int index = 0; index < numbers.Count; index++)
            {
                double elapsed = now - startedAt - index * interval;
                if (elapsed < 0) break;
                var number = numbers[index];
                float progress = (float)(elapsed * speed / number.Duration);
                if (progress >= 1)
                {
                    if (number.parent == this) number.RemoveFromHierarchy();
                    continue;
                }
                if (number.parent != this) Add(number);
                var offset = centered
                    ? new Vector2(0, -verticalOffset - index * lineHeight)
                    : new Vector2((index % 3) switch { 1 => -lane, 2 => lane, _ => 0 }, -verticalOffset);
                number.Draw(bounds, anchor + offset, progress, burst, centered);
            }
        }

        private sealed class Number : VisualElement
        {
            public int Amount { get; }
            public string Kind { get; }
            private readonly Weight weight;
            private readonly Color accent;
            private readonly bool miniature;
            private float flare;
            public float Width { get; }
            public float Height { get; }

            public Number(int amount, string kind, Color color, bool healing)
            {
                Amount = amount;
                Kind = kind;
                weight = healing ? Weight.Light : amount switch
                {
                    >= 24 => Weight.Massive,
                    >= 12 => Weight.Heavy,
                    >= 6 => Weight.Solid,
                    _ => Weight.Light
                };
                accent = color;
                var (size, atlas) = weight switch
                {
                    Weight.Massive => (48, ShatterGlyphs),
                    Weight.Heavy => (36, SteelGlyphs),
                    Weight.Solid => (28, IvoryGlyphs),
                    _ => (23, IvoryGlyphs)
                };
                bool poisonArt = kind == "poison" && PoisonGlyphs != null;
                if (poisonArt) atlas = PoisonGlyphs;
                string value = (healing ? "+" : "−") + amount;
                var label = PrototypeStyle.Text(value, size, color);
                label.name = "combat-number";
                label.AddToClassList("combat-number-" + kind);
                label.pickingMode = PickingMode.Ignore;
                label.style.unityFontStyleAndWeight = weight >= Weight.Heavy ? FontStyle.BoldAndItalic : FontStyle.Bold;
                label.style.whiteSpace = WhiteSpace.NoWrap;
                Height = Mathf.Ceil(6f + size * 1.18f);
                Width = atlas != null ? PaintGlyphs(label, atlas, value, kind, poisonArt ? Color.white : color, Height) :
                    Mathf.Ceil(10f + value.Length * size * .62f);
                if (atlas == null)
                {
                    label.style.unityTextOutlineColor = (Color)new Color32(26, 14, 21, 255);
                    label.style.unityTextOutlineWidth = weight >= Weight.Heavy ? 2f : 1f;
                }
                label.style.width = Width;
                label.style.height = Height;
                label.style.marginLeft = label.style.marginRight = 0;
                label.style.flexShrink = 0;
                PrototypeStyle.Middle(label);
                pickingMode = PickingMode.Ignore;
                style.position = Position.Absolute;
                style.width = Width;
                style.height = Height;
                Add(label);
                if (weight == Weight.Massive)
                {
                    miniature = ChildrenMode.Enabled;
                    generateVisualContent += DrawFlare;
                }
            }

            public double Duration => weight switch
            {
                Weight.Massive => .76,
                Weight.Heavy => .64,
                Weight.Solid => .54,
                _ => .50
            };

            public void Draw(Vector2 bounds, Vector2 anchor, float progress, bool burst, bool centered)
            {
                float punch = 1f - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(0, .31f, progress));
                var (stretch, rise, padding) = weight switch
                {
                    Weight.Massive => (.43f, 53f, 30f),
                    Weight.Heavy => (.29f, 43f, 8f),
                    Weight.Solid => (.13f, 34f, 3f),
                    _ => (.05f, 30f, 3f)
                };
                if (burst) rise *= 1.3f;
                float recoil = Mathf.Sin(Mathf.PI * Mathf.InverseLerp(.24f, .52f, progress)) * .18f;
                float scaleX = 1 + stretch * (punch * .55f + recoil);
                float scaleY = 1 + stretch * (punch - recoil);
                float centreX = Mathf.Clamp(anchor.x, 0, bounds.x);
                float availableWidth = centered ? 2 * Mathf.Min(centreX, bounds.x - centreX) : bounds.x;
                float fit = Mathf.Min(1, availableWidth / ((Width + 2 * padding) * scaleX));
                scaleX *= fit;
                scaleY *= fit;
                style.scale = new Scale(new Vector2(scaleX, scaleY));
                float halfWidth = (Width * .5f + padding) * scaleX;
                float halfHeight = Height * .5f * scaleY;
                centreX = Mathf.Clamp(centreX, halfWidth, bounds.x - halfWidth);
                float headClearance = centered ? halfHeight + 3f : Height * .26f;
                float centreY = Mathf.Clamp(anchor.y - headClearance - progress * rise,
                    halfHeight + 5f, Mathf.Max(halfHeight + 5f, bounds.y - halfHeight));
                style.left = centreX - Width * .5f;
                style.top = centreY - Height * .5f;
                style.opacity = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.58f, 1f, progress));
                if (weight == Weight.Massive)
                {
                    flare = Mathf.InverseLerp(.47f, 0f, progress);
                    MarkDirtyRepaint();
                }
            }

            private void DrawFlare(MeshGenerationContext context)
            {
                if (flare <= 0) return;
                var pen = context.painter2D;
                var color = Color.Lerp(accent, Color.white, .32f);
                color.a = flare * .91f;
                pen.fillColor = color;
                for (int side = -1; side <= 1; side += 2)
                {
                    float edge = side < 0 ? 3f : Width - 3f;
                    if (miniature)
                    {
                        MiniatureEffects.Star(pen, new Vector2(edge + side * (18 - 9 * flare), Height * .5f), 9 * flare, color);
                        continue;
                    }
                    for (int ray = -1; ray <= 1; ray++)
                    {
                        var direction = new Vector2(side, ray * .8f).normalized;
                        var normal = Vector2.Perpendicular(direction);
                        var tip = new Vector2(edge, Height * .5f + ray * 10f) + direction * (21 - 10 * flare);
                        float thickness = ray == 0 ? 3.2f : 2.1f;
                        pen.BeginPath();
                        pen.MoveTo(tip - direction * 10f + normal * thickness);
                        pen.LineTo(tip + direction * (ray == 0 ? 10f : 5f));
                        pen.LineTo(tip - direction * 10f - normal * thickness);
                        pen.ClosePath();
                        pen.Fill();
                    }
                }
            }
        }

        private static float PaintGlyphs(Label label, Texture2D atlas, string value, string kind, Color color, float glyphHeight)
        {
            // Keep the label value available to the UI while the artwork renders its glyphs.
            label.style.color = Color.clear;
            var row = PrototypeStyle.Row("combat-number-glyphs");
            row.pickingMode = PickingMode.Ignore;
            row.style.alignItems = Align.Center;
            row.style.justifyContent = Justify.Center;
            PrototypeStyle.Fill(row);
            float rowWidth = 0;
            foreach (char c in value)
            {
                int index = c == '−' ? 10 : c == '+' ? 11 : c - '0';
                var cell = AnimationCels.RectFor(atlas, index, columns: 4, rows: 3);
                float glyphWidth = glyphHeight * cell.width / cell.height * (index >= 10 ? .78f : 1f);
                bool useMark = c == '−' && DamageMarks != null;
                var image = new Image
                {
                    name = useMark ? "combat-number-type-mark" : "combat-number-glyph",
                    image = useMark ? MiniatureInk.Paint(DamageMarks) : atlas,
                    sourceRect = useMark ? AnimationCels.RectFor(DamageMarks, DamageMarkIndex(kind), columns: 4, rows: 2) : cell,
                    tintColor = useMark ? Color.white : color,
                    scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore
                };
                image.style.width = glyphWidth;
                image.style.height = glyphHeight;
                image.style.flexShrink = 0;
                row.Add(image);
                rowWidth += glyphWidth;
            }
            label.Add(row);
            return Mathf.Ceil(rowWidth + 4f);
        }

        private static int DamageMarkIndex(string kind) => kind switch
        {
            "physical" => 0,
            "magic" => 1,
            "fire" => 2,
            "lightning" => 3,
            "poison" => 4,
            "true" => 5,
            "fixed" => 6,
            _ => 7
        };

        private void CaptureOrigin(BattleUnitCard target)
        {
            if (origin.HasValue || target == null)
                return;
            // Each pierced slot uses the same anchor, even while the target recoils between hits.
            var body = centered ? target.RestingBodyBounds : target.BodyBounds;
            if (body.width > 0 && body.height > 0)
                origin = new Vector2(body.center.x, body.yMin);
        }
    }
}
