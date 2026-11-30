using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class EquipmentIcon : VisualElement
    {
        private const float SkillArtworkScale = 0.61f;
        private static Texture2D skillBookScroll;
        private static Texture2D goldBackground;
        private static Texture2D diamondBackground;

        public EquipmentIcon(EquipmentDefinition item, Texture2D artwork = null, bool showScroll = true, bool disabled = false)
        {
            name = "equipment-icon";
            pickingMode = PickingMode.Ignore;
            style.flexGrow = 1;
            if (disabled)
            {
                var grayscale = new FilterFunction(FilterFunctionType.Grayscale);
                grayscale.AddParameter(new FilterParameter(1f));
                style.filter = new System.Collections.Generic.List<FilterFunction> { grayscale };
                style.opacity = .72f;
            }
            var image = CreateArtwork(item, artwork, showScroll);
            PrototypeStyle.Fill(image);
            Add(image);
        }

        internal static Image CreateArtwork(EquipmentDefinition item, Texture2D artwork, bool showScroll = true)
        {
            var image = new Image
            {
                image = artwork, scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore
            };
            image.style.flexGrow = 1;
            if (item != null && item.Quality != ItemQuality.Standard)
            {
                bool diamond = item.Quality == ItemQuality.Diamond;
                image.AddToClassList(diamond ? "item-quality-diamond" : "item-quality-gold");
                image.style.backgroundImage = diamond
                    ? (diamondBackground ??= Resources.Load<Texture2D>("EquipmentQualityDiamond"))
                    : (goldBackground ??= Resources.Load<Texture2D>("EquipmentQualityGold"));
                image.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                image.style.backgroundPositionX = image.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center);
                image.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat);
            }
            if (artwork == null)
            {
                if (item != null)
                    image.generateVisualContent += context => Paint(context.painter2D, image.contentRect, item);
                return image;
            }
            if (!showScroll || item is not SkillBookDefinition)
                return image;

            skillBookScroll ??= Resources.Load<Texture2D>("SkillBookScroll");
            if (skillBookScroll == null)
                return image;

            image.image = skillBookScroll;
            var symbol = new Image
            {
                name = "skill-scroll-symbol", image = artwork,
                scaleMode = ScaleMode.ScaleToFit, pickingMode = PickingMode.Ignore
            };
            PrototypeStyle.Fill(symbol);
            symbol.style.scale = new Scale(new Vector2(SkillArtworkScale, SkillArtworkScale));
            image.Add(symbol);
            return image;
        }

        private static void Paint(Painter2D pen, Rect area, EquipmentDefinition item)
        {
            float unit = Mathf.Min(area.width, area.height) / 75f;
            if (unit <= 0f)
                return;

            Vector2 Point(float x, float y) => area.center + new Vector2(x, y) * unit;
            if (item == null)
                return;

            bool mark = item.Bonus.Attack > 0;
            var accent = mark ? new Color32(223, 121, 94, 255) : new Color32(153, 194, 208, 255);
            var metal = mark ? new Color32(107, 48, 43, 255) : new Color32(58, 89, 110, 255);
            var dark = new Color32(20, 22, 28, 255);
            pen.lineWidth = 2f * unit;
            Polygon(pen, dark, metal, Point(-29, 0), Point(-19, -24), Point(19, -24), Point(29, 0),
                Point(19, 24), Point(-19, 24));
            if (mark)
            {
                Polygon(pen, metal, accent, Point(0, -27), Point(21, -8), Point(17, 17), Point(0, 27),
                    Point(-17, 17), Point(-21, -8));
                Polygon(pen, accent, accent, Point(-7, 14), Point(-2, 3), Point(-10, 1), Point(7, -17),
                    Point(2, -3), Point(10, -2));
            }
            else
            {
                Polygon(pen, metal, accent, Point(-19, -19), Point(19, -19), Point(16, 9), Point(8, 19), Point(0, 24),
                    Point(-8, 19), Point(-16, 9));
                Polygon(pen, accent, accent, Point(0, -13), Point(7, -2), Point(0, 10), Point(-7, -2));
            }
        }

        private static void Polygon(Painter2D pen, Color fill, Color edge, params Vector2[] points)
        {
            pen.fillColor = fill;
            pen.strokeColor = edge;
            pen.BeginPath();
            pen.MoveTo(points[0]);
            for (int i = 1; i < points.Length; i++)
                pen.LineTo(points[i]);
            pen.ClosePath();
            pen.Fill();
            pen.Stroke();
        }
    }
}
