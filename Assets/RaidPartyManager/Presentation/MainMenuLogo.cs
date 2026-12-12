using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class MainMenuLogo : VisualElement
    {
        private const float SubtitleWidth = .69f, SubtitleAspect = 180f / 1500f;
        private const float ShineStart = 2.4f, ShinePeriod = 6.5f, ShineSweep = 1.15f;
        private readonly VisualElement harbour, subtitleGroup, subtitle;
        private readonly (VisualElement window, VisualElement shine, float width)[] subtitleGlints;
        private double previous;
        private float elapsed, width;

        internal MainMenuLogo()
        {
            name = "main-menu-title";
            tooltip = "讨伐队经理";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.overflow = Overflow.Visible;

            harbour = new VisualElement { name = "menu-harbour-title", pickingMode = PickingMode.Ignore };
            harbour.style.position = Position.Absolute;
            harbour.style.backgroundImage = ChildrenInterface.Art("Title");
            harbour.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            harbour.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(72));
            harbour.generateVisualContent += DrawLights;
            Add(harbour);

            subtitleGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            subtitleGroup.style.position = Position.Absolute;
            subtitle = Layer("LogoSubtitle");
            subtitle.name = "logo-subtitle";
            subtitleGroup.Add(subtitle);
            subtitleGlints = CreateGlints(subtitleGroup, "LogoSubtitleShine");
            Add(subtitleGroup);
            schedule.Execute(Tick).Every(1);
        }

        private void DrawLights(MeshGenerationContext context)
        {
            float t = elapsed;
            Star(.418f, .045f, 0);
            Star(.686f, .042f, 2.2f);
            Star(.478f, .014f, 3.6f);

            void Star(float x, float y, float phase)
            {
                float pulse = Mathf.Pow((1 + Mathf.Cos(t * 2.2f + phase)) * .5f, 4);
                MiniatureEffects.Star(context.painter2D, new Vector2(x, y) * width,
                    (.004f + .014f * pulse) * width, new Color(1, .96f, .68f, pulse));
            }
        }

        internal float Fit(float logoWidth)
        {
            if (width <= 0) previous = Time.unscaledTimeAsDouble;
            width = logoWidth;
            float height = width * .42f;
            style.width = harbour.style.width = width;
            style.height = height;
            harbour.style.left = harbour.style.top = 0;
            harbour.style.height = width / 3;
            float subtitleWidth = SubtitleWidth * width;
            float subtitleHeight = subtitleWidth * SubtitleAspect;
            Place(subtitleGroup, (width - subtitleWidth) / 2, width / 3, subtitleWidth, subtitleHeight);
            Place(subtitle, 0, 0, subtitleWidth, subtitleHeight);
            FitGlints(subtitleGlints, subtitleWidth, subtitleHeight);
            Tick();
            return height;
        }

        private void Tick()
        {
            if (width <= 0) return;
            double now = Time.unscaledTimeAsDouble;
            elapsed += Mathf.Clamp((float)(now - previous), 0, .05f);
            previous = now;
            float t = Mathf.Clamp01(elapsed / .54f);
            float lift = (1 - t) * (1 - t);
            harbour.style.opacity = Mathf.Min(1, 4 * t);
            harbour.style.scale = new Scale(Vector2.one * (1 - .19f * lift * Mathf.Cos(5 * t)));
            harbour.style.translate = new Translate(0, width * (.003f * Mathf.Sin(elapsed * 1.65f) - .055f * lift));
            harbour.MarkDirtyRepaint();

            float caption = EaseOut(Phase(elapsed, .42f, .55f));
            subtitleGroup.style.opacity = caption;
            subtitleGroup.style.translate = new Translate(0, Mathf.Lerp(.008f * width, 0, caption));
            float sweep = elapsed < ShineStart ? -1 : ((elapsed - ShineStart) % ShinePeriod) / ShineSweep;
            SweepGlints(subtitleGlints, sweep, width * SubtitleWidth);
        }

        private static (VisualElement window, VisualElement shine, float width)[] CreateGlints(VisualElement parent, string texture)
        {
            return new[] { (width: .13f, opacity: .1f), (width: .075f, opacity: .16f), (width: .03f, opacity: .26f) }.Select(spec =>
            {
                var window = new VisualElement { pickingMode = PickingMode.Ignore };
                window.style.position = Position.Absolute;
                window.style.overflow = Overflow.Hidden;
                window.style.opacity = spec.opacity;
                var shine = Layer(texture);
                window.Add(shine);
                parent.Add(window);
                return (window, shine, spec.width);
            }).ToArray();
        }

        private void FitGlints((VisualElement window, VisualElement shine, float width)[] layers, float imageWidth, float imageHeight)
        {
            foreach (var glint in layers)
            {
                Place(glint.window, 0, 0, glint.width * width, imageHeight);
                Place(glint.shine, 0, 0, imageWidth, imageHeight);
            }
        }

        private void SweepGlints((VisualElement window, VisualElement shine, float width)[] layers, float sweep, float imageWidth)
        {
            bool visible = sweep >= 0 && sweep <= 1;
            float centre = Mathf.Lerp(-.12f * width, imageWidth + .12f * width, EaseInOut(sweep));
            foreach (var glint in layers)
            {
                glint.window.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
                if (!visible) continue;
                float left = centre - glint.width * width / 2;
                glint.window.style.left = left;
                glint.shine.style.left = -left;
            }
        }

        private static float Phase(float time, float start, float length) => Mathf.Clamp01((time - start) / length);
        private static float EaseOut(float value) => 1 - Mathf.Pow(1 - value, 3);
        private static float EaseInOut(float value) => value * value * (3 - 2 * value);

        private static void Place(VisualElement element, float left, float top, float width, float height)
        {
            element.style.left = left;
            element.style.top = top;
            element.style.width = width;
            element.style.height = height;
        }

        private static VisualElement Layer(string texture)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.style.position = Position.Absolute;
            layer.style.backgroundImage = Resources.Load<Texture2D>("MainMenu/Logo/" + texture);
            return layer;
        }
    }
}
