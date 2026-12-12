using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Each plaque pops in on its own carrier. Hover/focus feedback on the button can
    // therefore run independently of the entrance, even on the first few frames.
    internal sealed class MainMenuBoard : VisualElement
    {
        private const float Stagger = .135f;
        private const float Bounce = .46f;
        private const float Gap = .33f;
        private readonly List<Plaque> options = new();
        private double previous = -1;
        private float size, elapsed;
        private bool settled;

        private sealed class Plaque
        {
            internal VisualElement Carrier, Face, Shadow;
            internal Button Button;
            internal Label Caption, Detail;
            internal Image Icon;
            internal float Units;
            internal bool Primary, Hovered, Focused, Clicked;
        }

        internal MainMenuBoard()
        {
            name = "main-menu";
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            RegisterCallback<AttachToPanelEvent>(_ => ChildrenMode.Changed += Repaint);
            RegisterCallback<DetachFromPanelEvent>(_ => ChildrenMode.Changed -= Repaint);
            schedule.Execute(Animate).Every(1);
        }

        internal static Texture2D Load(string texture) => Resources.Load<Texture2D>("MainMenu/" + texture);

        internal Button AddOption(string caption, string id, string icon, Action action = null, string detail = null)
        {
            var carrier = new VisualElement
            {
                name = id + "-entrance", pickingMode = PickingMode.Ignore, usageHints = UsageHints.DynamicTransform
            };
            carrier.style.position = Position.Absolute;
            carrier.style.opacity = 0;
            var button = new Button { name = id, text = caption, pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(button);
            var css = button.style;
            css.backgroundColor = css.color = Color.clear;
            css.backgroundImage = StyleKeyword.None;
            css.marginLeft = css.marginRight = css.marginTop = css.marginBottom = 0;
            css.paddingLeft = css.paddingRight = css.paddingTop = css.paddingBottom = 0;
            css.borderTopWidth = css.borderRightWidth = css.borderBottomWidth = css.borderLeftWidth = 0;
            css.overflow = Overflow.Visible;
            css.transitionProperty = new List<StylePropertyName> { new("scale") };
            css.transitionDuration = new List<TimeValue> { new(145, TimeUnit.Millisecond) };
            css.transitionTimingFunction = new List<EasingFunction> { new(EasingMode.EaseOutCubic) };

            bool primary = id == "open-route";
            var face = TextureFor(primary);
            var option = new Plaque
            {
                Carrier = carrier, Button = button, Primary = primary,
                Units = primary ? 3.34f : 1.38f + caption.Length * .405f,
                Shadow = Plate(button, face), Face = Plate(button, face),
                Icon = new Image { image = ChildrenInterface.Art(icon), name = id + "-icon", pickingMode = PickingMode.Ignore },
                Caption = Caption(id + "-caption", caption),
                Detail = string.IsNullOrEmpty(detail) ? null : Caption("menu-run-progress", detail)
            };
            option.Icon.style.position = Position.Absolute;
            option.Icon.scaleMode = ScaleMode.ScaleToFit;
            button.Add(option.Icon);
            button.Add(option.Caption);
            if (option.Detail != null) button.Add(option.Detail);
            button.RegisterCallback<PointerEnterEvent>(_ => { option.Hovered = true; Highlight(option); });
            button.RegisterCallback<PointerLeaveEvent>(_ => { option.Hovered = false; Highlight(option); });
            button.RegisterCallback<FocusInEvent>(_ => { option.Focused = true; Highlight(option); });
            button.RegisterCallback<FocusOutEvent>(_ =>
            {
                if (!option.Focused) return;
                option.Focused = false;
                option.Clicked = false;
                Highlight(option);
            });
            button.RegisterCallback<PointerMoveEvent>(_ =>
            {
                if (!option.Clicked) return;
                option.Clicked = false;
                Highlight(option);
            });
            button.clicked += () =>
            {
                option.Hovered = option.Focused = false;
                option.Clicked = true;
                Highlight(option);
            };
            if (action != null) button.clicked += action;
            carrier.Add(button);
            Add(carrier);
            options.Add(option);
            Highlight(option);
            return button;
        }

        private static VisualElement Plate(Button button, Texture2D art)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            PrototypeStyle.Fill(layer);
            layer.style.backgroundImage = art;
            layer.style.unitySliceLeft = layer.style.unitySliceRight = 92;
            layer.style.unitySliceTop = layer.style.unitySliceBottom = 92;
            button.Add(layer);
            return layer;
        }

        private static Label Caption(string id, string text)
        {
            var label = new Label(text) { name = id, pickingMode = PickingMode.Ignore };
            var css = label.style;
            css.position = Position.Absolute;
            css.unityTextAlign = TextAnchor.MiddleCenter;
            css.unityFontStyleAndWeight = FontStyle.Bold;
            css.whiteSpace = WhiteSpace.NoWrap;
            css.marginLeft = css.marginRight = css.marginTop = css.marginBottom = 0;
            css.paddingLeft = css.paddingRight = css.paddingTop = css.paddingBottom = 0;
            return label;
        }

        private static Texture2D TextureFor(bool primary) => ChildrenMode.Enabled
            ? ChildrenInterface.Art(primary ? "Gold" : "Button") : ChildrenInterface.Art(primary ? "Paper" : "Panel");

        private void Repaint()
        {
            foreach (var option in options)
            {
                option.Face.style.backgroundImage = option.Shadow.style.backgroundImage = TextureFor(option.Primary);
                Highlight(option);
            }
        }

        private static void Highlight(Plaque p)
        {
            bool lit = (p.Hovered || p.Focused) && !p.Clicked;
            bool toy = ChildrenMode.Enabled;
            p.Button.style.scale = new Scale(Vector2.one * (lit ? 1.06f : 1));
            p.Shadow.style.translate = new Translate(0, Length.Percent(lit ? 9 : 5));
            p.Shadow.style.unityBackgroundImageTintColor = (Color)new Color32(8, 17, 32, 171);
            p.Face.style.unityBackgroundImageTintColor = lit ? Color.white :
                toy ? (Color)new Color32(255, 244, 232, 255) : (Color)new Color32(221, 191, 155, 255);
            p.Icon.tintColor = toy || lit ? Color.white : (Color)new Color32(236, 216, 189, 255);
            p.Caption.style.color = p.Primary ? (Color)new Color32(80, 41, 17, 255) : (Color)new Color32(255, 251, 214, 255);
            p.Caption.style.textShadow = new TextShadow
            {
                offset = new Vector2(0, 1), blurRadius = 1,
                color = p.Primary ? (Color)new Color32(255, 252, 195, 195) : (Color)new Color32(10, 31, 62, 235)
            };
            if (p.Detail != null) p.Detail.style.color = (Color)new Color32(96, 47, 10, 255);
        }

        internal void Fit(float width, float height)
        {
            if (!(width > 0 && height > 0)) return;
            // On portrait screens put the options below the title in two reading
            // lines. The road and the walkers always remain clear.
            bool narrow = width < height;
            int split = narrow ? options.Count - 2 : options.Count;
            float top = RowWidth(0, split), bottom = RowWidth(split, options.Count);
            size = Mathf.Min(height * (narrow ? .083f : .113f), width * .91f / Mathf.Max(top, bottom));
            style.width = width;
            style.height = size * (narrow ? 2 + Gap : 1);
            style.left = 0;
            style.top = narrow ? height * .335f : height * .912f - size * .5f;
            LayoutRow(0, split, width, top, 0);
            if (narrow) LayoutRow(split, options.Count, width, bottom, size * (1 + Gap));
            if (previous < 0) previous = Time.unscaledTimeAsDouble;
            Animate();
        }

        private float RowWidth(int first, int end)
        {
            float units = 0;
            for (int i = first; i < end; i++) units += options[i].Units + (i == first ? 0 : Gap);
            return units;
        }

        private void LayoutRow(int first, int end, float width, float units, float top)
        {
            float x = (width - units * size) / 2;
            for (int i = first; i < end; i++)
            {
                var p = options[i];
                var holder = p.Carrier.style;
                holder.left = x;
                holder.top = top;
                holder.width = p.Units * size;
                holder.height = size;
                p.Face.style.unitySliceScale = p.Shadow.style.unitySliceScale = size / 285f;
                float badge = p.Primary ? 1.15f : .94f;
                p.Icon.style.width = p.Icon.style.height = badge * size;
                p.Icon.style.left = -.08f * size;
                p.Icon.style.top = (.46f - badge * .5f) * size;
                var text = p.Caption.style;
                text.left = (p.Primary ? .98f : .84f) * size;
                text.right = .19f * size;
                text.top = 0;
                text.bottom = p.Detail == null ? .03f * size : .24f * size;
                text.fontSize = size * (p.Primary && p.Detail == null ? .402f : .34f);
                if (p.Detail != null)
                {
                    var info = p.Detail.style;
                    info.left = text.left;
                    info.right = text.right;
                    info.top = .535f * size;
                    info.bottom = .15f * size;
                    info.fontSize = size * .177f;
                }
                x += (p.Units + Gap) * size;
            }
        }

        private void Animate()
        {
            if (previous < 0) return;
            // Scene warmup can take longer than the whole entrance. Do not skip
            // multiple plaques when a frame stalls while loading portraits.
            double now = Time.unscaledTimeAsDouble;
            elapsed += Mathf.Clamp((float)(now - previous), 0, .05f);
            previous = now;
            float time = elapsed;
            for (int i = 0; i < options.Count; i++)
            {
                var p = options[i];
                float phase = time * (1.33f + .1f * i) + 1.7f * i;
                p.Button.style.rotate = new Rotate(.7f * Mathf.Sin(phase));
                p.Icon.style.rotate = new Rotate(Mathf.Sin(phase * 1.22f) * (p.Primary ? 4 : 2));
                if (settled) continue;
                float t = Mathf.Clamp01((time - .13f - i * Stagger) / Bounce);
                float f = 1 - t;
                float spring = 1 + f * f * (1.85f - 2.85f * f);
                p.Carrier.style.opacity = Mathf.Min(1, t * 3.6f);
                p.Carrier.style.scale = new Scale(Vector2.one * (.55f + spring * .45f));
                p.Carrier.style.translate = new Translate(-size * .66f * f * f * f, size * .37f * (1 - spring));
                p.Button.pickingMode = t > .2f ? PickingMode.Position : PickingMode.Ignore;
            }
            settled = time >= .13f + (options.Count - 1) * Stagger + Bounce;
        }
    }
}
