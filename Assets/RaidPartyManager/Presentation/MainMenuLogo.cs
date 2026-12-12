using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    /// <summary>
    /// Animated title lockup: a tattered war banner unfurls, the forged lettering of 讨伐队 lands character by character,
    /// then the manager's 经理 wax seal is pressed on. Afterwards a lantern glow breathes behind it,
    /// a glint runs across the gold now and then, and a few embers drift up.
    /// </summary>
    internal sealed class MainMenuLogo : VisualElement
    {
        // Layout in units of the logo width.
        private const float CalligraphyWidth = .8f, CalligraphyAspect = 501f / 1500f;
        private const float SwashAspect = 386f / 1500f;
        private const float SealSize = .2f, SealLeft = .755f, SealTop = .13f, SealTilt = 8f;
        private const float SubtitleWidth = .69f, SubtitleAspect = 180f / 1500f, SubtitleLeft = .055f, SubtitleTop = .252f;
        private static readonly float[] CharacterCentres = { .175f, .505f, .83f };
        private const float ShineStart = 2.4f, ShinePeriod = 6.5f, ShineSweep = 1.15f;
        private const float StampAt = 1.08f, StampLength = .15f;

        private readonly VisualElement glow, swashWindow, swash, shadow, seal, burst, lockup;
        private readonly VisualElement harbour;
        private readonly VisualElement[] characters = new VisualElement[3];
        private readonly (VisualElement window, VisualElement shine, float width)[] glints, subtitleGlints;
        private readonly VisualElement subtitleGroup, subtitle;
        private readonly List<Ember> embers = new();
        private double previous;
        private float elapsed;
        private readonly System.Random random = new(17);
        private float width;

        private sealed class Ember
        {
            public VisualElement Dot;
            public float Born, Life, X, Size, Drift, Phase;
        }

        internal MainMenuLogo()
        {
            name = "main-menu-title";
            tooltip = "讨伐队经理";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            style.overflow = Overflow.Visible;

            glow = Layer("LogoGlow");
            Add(glow);

            lockup = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(lockup);
            Add(lockup);

            swashWindow = new VisualElement { name = "logo-swash", pickingMode = PickingMode.Ignore };
            swashWindow.style.position = Position.Absolute;
            swashWindow.style.overflow = Overflow.Hidden;
            swash = Layer("LogoSwash");
            swash.style.unityBackgroundImageTintColor = new Color(.62f, .54f, .55f, 1);
            swashWindow.Add(swash);
            lockup.Add(swashWindow);

            subtitleGroup = new VisualElement { pickingMode = PickingMode.Ignore };
            subtitleGroup.style.position = Position.Absolute;
            subtitle = Layer("LogoSubtitle");
            subtitle.name = "logo-subtitle";
            subtitleGroup.Add(subtitle);
            subtitleGlints = CreateGlints(subtitleGroup, "LogoSubtitleShine");
            lockup.Add(subtitleGroup);

            shadow = Layer("LogoShadow");
            lockup.Add(shadow);
            for (int index = 0; index < characters.Length; index++)
            {
                characters[index] = Layer("LogoChar" + index);
                characters[index].name = "logo-character-" + index;
                characters[index].style.transformOrigin = new TransformOrigin(Length.Percent(CharacterCentres[index] * 100), Length.Percent(55));
                lockup.Add(characters[index]);
            }

            // A soft-edged glint built from nested windows onto a bright copy of the lettering.
            glints = CreateGlints(lockup, "LogoShine");

            burst = Layer("LogoEmber");
            burst.style.unityBackgroundImageTintColor = new Color(.85f, .25f, .16f, 1);
            burst.style.opacity = 0;
            lockup.Add(burst);

            seal = Layer("LogoSeal");
            seal.name = "logo-seal";
            seal.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            lockup.Add(seal);

            for (int index = 0; index < 11; index++)
            {
                var dot = Layer("LogoEmber");
                dot.style.opacity = 0;
                Add(dot);
                embers.Add(new Ember { Dot = dot, Born = -100 });
            }

            harbour = new VisualElement { name = "menu-harbour-title", pickingMode = PickingMode.Ignore };
            harbour.style.position = Position.Absolute;
            harbour.style.backgroundImage = ChildrenInterface.Art("Title");
            harbour.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
            harbour.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(72));
            harbour.generateVisualContent += DrawLights;
            Add(harbour);
            RegisterCallback<AttachToPanelEvent>(_ => ChildrenMode.Changed += SwitchTitle);
            RegisterCallback<DetachFromPanelEvent>(_ => ChildrenMode.Changed -= SwitchTitle);
            SwitchTitle();
            schedule.Execute(Tick).Every(1);
        }

        private void SwitchTitle()
        {
            bool toy = ChildrenMode.Enabled;
            harbour.style.display = toy ? DisplayStyle.Flex : DisplayStyle.None;
            glow.style.display = lockup.style.display = toy ? DisplayStyle.None : DisplayStyle.Flex;
            foreach (var ember in embers)
                ember.Dot.style.display = toy ? DisplayStyle.None : DisplayStyle.Flex;
            Tick();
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

        /// <summary>Lays the lockup out for a logo of the given width and returns its height.</summary>
        internal float Fit(float logoWidth)
        {
            if (width <= 0) previous = Time.unscaledTimeAsDouble;
            width = logoWidth;
            float letteringHeight = width * CalligraphyWidth * CalligraphyAspect;
            float height = width * .42f;
            style.width = width;
            style.height = height;
            Place(harbour, 0, 0, width, width / 3);

            Place(glow, -.12f * width, -.1f * width, 1.25f * width, .66f * width);
            float swashHeight = width * SwashAspect;
            Place(swashWindow, -.04f * width, .025f * width, width * 1.02f, swashHeight);
            Place(swash, 0, 0, width * 1.02f, swashHeight);
            Place(shadow, .008f * width, .012f * width, width * CalligraphyWidth, letteringHeight);
            foreach (var character in characters)
                Place(character, 0, 0, width * CalligraphyWidth, letteringHeight);
            FitGlints(glints, width * CalligraphyWidth, letteringHeight);
            float sealSize = SealSize * width;
            Place(seal, SealLeft * width, SealTop * width, sealSize, sealSize);
            Place(burst, SealLeft * width - sealSize * .4f, SealTop * width - sealSize * .4f, sealSize * 1.8f, sealSize * 1.8f);
            float subtitleWidth = SubtitleWidth * width;
            float subtitleHeight = subtitleWidth * SubtitleAspect;
            Place(subtitleGroup, SubtitleLeft * width, SubtitleTop * width, subtitleWidth, subtitleHeight);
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
            float time = elapsed;
            if (harbour.style.display.value == DisplayStyle.Flex)
            {
                float t = Phase(time, 0, .54f);
                float lift = (1 - t) * (1 - t);
                harbour.style.opacity = Mathf.Min(1, 4 * t);
                harbour.style.scale = new Scale(Vector2.one * (1 - .19f * lift * Mathf.Cos(5 * t)));
                harbour.style.translate = new Translate(0, width * (.003f * Mathf.Sin(time * 1.65f) - .055f * lift));
                harbour.MarkDirtyRepaint();
                return;
            }

            float brush = EaseOut(Phase(time, .22f, .36f));
            swashWindow.style.width = brush * width * 1.02f;

            float letters = 0;
            for (int index = 0; index < characters.Length; index++)
            {
                float land = Phase(time, .5f + index * .13f, .36f);
                float eased = EaseOut(land);
                characters[index].style.opacity = Mathf.Clamp01(land * 1.8f);
                characters[index].style.scale = new Scale(Vector2.one * Mathf.Lerp(1.32f, 1, eased));
                characters[index].style.translate = new Translate(0, Mathf.Lerp(-.02f * width, 0, eased));
                letters += land / characters.Length;
            }
            shadow.style.opacity = letters;

            float stamp = Phase(time, StampAt, StampLength);
            seal.style.opacity = Mathf.Clamp01(stamp * 2.2f);
            seal.style.scale = new Scale(Vector2.one * Mathf.Lerp(2.5f, 1, stamp * stamp));
            seal.style.rotate = new Rotate(Mathf.Lerp(-9, SealTilt, EaseOut(stamp)));

            float impact = Phase(time, StampAt + StampLength, .32f);
            float shake = impact > 0 && impact < 1 ? Mathf.Sin(impact * 26) * (1 - impact) * .006f * width : 0;
            lockup.style.translate = new Translate(shake * .4f, Mathf.Abs(shake));
            burst.style.opacity = impact > 0 && impact < 1 ? (1 - impact) * .55f : 0;
            burst.style.scale = new Scale(Vector2.one * Mathf.Lerp(.4f, 1.9f, EaseOut(impact)));

            float caption = EaseOut(Phase(time, 1.35f, .8f));
            subtitleGroup.style.opacity = caption;
            subtitleGroup.style.translate = new Translate(0, Mathf.Lerp(.008f * width, 0, caption));

            float breathe = 1 + Mathf.Sin(time * 1.6f) * .13f + Mathf.Sin(time * 6.9f) * .04f;
            glow.style.opacity = Mathf.Clamp01(Phase(time, .3f, 1.2f)) * .5f * breathe;

            float sweep = time < ShineStart ? -1 : ((time - ShineStart) % ShinePeriod) / ShineSweep;
            SweepGlints(glints, sweep, width * CalligraphyWidth);
            SweepGlints(subtitleGlints, caption > .01f ? sweep - .08f : -1, width * SubtitleWidth);

            UpdateEmbers(time);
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

        private void UpdateEmbers(float time)
        {
            if (time < 1.5f) return;
            float height = width * .42f;
            foreach (var ember in embers)
            {
                float age = time - ember.Born;
                if (age > ember.Life)
                {
                    if (random.NextDouble() > .025) { ember.Dot.style.opacity = 0; continue; }
                    ember.Born = time;
                    ember.Life = 2.6f + (float)random.NextDouble() * 2.4f;
                    ember.X = (float)(.04 + random.NextDouble() * .78) * width;
                    ember.Size = (2.5f + (float)random.NextDouble() * 4.5f) * width / 520f;
                    ember.Drift = ((float)random.NextDouble() - .5f) * .08f * width;
                    ember.Phase = (float)random.NextDouble() * 6.28f;
                    age = 0;
                }
                float life = age / ember.Life;
                float x = ember.X + ember.Drift * life + Mathf.Sin(age * 2.3f + ember.Phase) * .012f * width;
                float y = height * .62f - life * height * .78f;
                ember.Dot.style.left = x - ember.Size / 2;
                ember.Dot.style.top = y - ember.Size / 2;
                ember.Dot.style.width = ember.Dot.style.height = ember.Size;
                ember.Dot.style.opacity = Mathf.Sin(life * Mathf.PI) * (.55f + .35f * Mathf.Sin(age * 9 + ember.Phase));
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
            ChildrenInterface.Paint(layer, Resources.Load<Texture2D>("MainMenu/Logo/" + texture));
            return layer;
        }
    }
}
