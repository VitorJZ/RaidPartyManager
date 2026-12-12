using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class MainMenuLogo : VisualElement
    {
        private readonly VisualElement harbour;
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
        }
    }
}
