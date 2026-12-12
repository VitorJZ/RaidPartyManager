using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal static class MiniatureEffects
    {
        // Follow the authored cel instead of running a second timer or copying large combat atlases.
        internal static void Accent(Image image, int lastCel = -1)
        {
            if (!ChildrenMode.Enabled) return;
            image.generateVisualContent += context =>
            {
                var sheet = image.image;
                var cell = image.sourceRect;
                if (sheet == null || !(cell.width > 0 && cell.height > 0)) return;
                int columns = Mathf.RoundToInt(sheet.width / cell.width);
                int last = lastCel >= 0 ? lastCel : columns * Mathf.RoundToInt(sheet.height / cell.height) - 1;
                if (last < 1) return;
                int index = Mathf.RoundToInt(cell.y / cell.height) * columns + Mathf.RoundToInt(cell.x / cell.width);
                Gleam(context.painter2D, image.contentRect, (float)index / last);
            };
        }

        internal static void Gleam(Painter2D pen, Rect bounds, float progress, float spread = .33f)
        {
            float size = Mathf.Min(bounds.width, bounds.height);
            if (!(size > 0) || progress <= 0 || progress >= 1) return;
            float light = Mathf.Sin(progress * Mathf.PI);
            float radius = Mathf.Clamp(size * .075f, 3, 8) * light;
            Vector2 offset = new Vector2(bounds.width * spread, -size * (.12f + progress * .23f));
            var gold = new Color(1f, .83f, .43f, light);
            Star(pen, bounds.center + offset, radius, gold);
            if (size > 56)
                Star(pen, bounds.center - offset * .93f, radius * .65f, gold);
        }

        internal static void Star(Painter2D pen, Vector2 center, float radius, Color color)
        {
            if (radius < 1f) return;
            Vector2 x = Vector2.right * (radius * .82f), y = Vector2.up * radius;
            pen.BeginPath();
            pen.MoveTo(center + y);
            pen.QuadraticCurveTo(center + (y + x) * .13f, center + x);
            pen.QuadraticCurveTo(center + (x - y) * .13f, center - y);
            pen.QuadraticCurveTo(center - (y + x) * .13f, center - x);
            pen.QuadraticCurveTo(center + (y - x) * .13f, center + y);
            pen.ClosePath();
            pen.fillColor = Color.Lerp(color, new Color(1, .98f, .86f, color.a), .65f);
            pen.Fill();
        }
    }
}
