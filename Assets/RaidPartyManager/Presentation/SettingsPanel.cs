using System;
using System.Collections.Generic;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // The settings sheet unfolds in place without pausing the game.
    internal sealed class SettingsPanel : VisualElement
    {
        private const string ArtRoot = "Settings/";
        private const float UnrollSeconds = .52f, RollUpSeconds = .26f;
        private static readonly Color Ink = new Color32(34, 26, 22, 255);
        private static readonly Color InkSoft = new Color32(34, 26, 22, 150);
        private static readonly Color Cinnabar = new Color32(146, 26, 32, 255);
        private readonly VisualElement scroll, sheet, content;
        private readonly ScrollView options;
        private readonly Button close;
        private readonly Toggle retro;
        private readonly Action dismissed;
        private bool closing;

        internal SettingsPanel(Action dismissed, PartyRun party = null, Action<bool> codexChanged = null)
        {
            this.dismissed = dismissed;
            name = "run-settings";
            PrototypeStyle.Fill(this);
            style.backgroundColor = new Color(.02f, .03f, .05f, 0);
            style.alignItems = Align.Center;
            style.justifyContent = Justify.Center;
            Animate(this, 300, "background-color");

            scroll = new VisualElement { name = "settings-scroll", pickingMode = PickingMode.Ignore };
            scroll.style.width = Length.Percent(88);
            scroll.style.maxWidth = 420;
            scroll.style.alignItems = Align.Stretch;
            Add(scroll);

            sheet = new VisualElement { name = "settings-sheet" };
            sheet.style.overflow = Overflow.Hidden;
            sheet.style.marginLeft = sheet.style.marginRight = Length.Percent(4.5f);
            sheet.style.height = 0;
            sheet.style.flexShrink = 0;
            sheet.AddToClassList("toy-paper");
            scroll.Add(sheet);

            content = new VisualElement { name = "settings-content" };
            content.style.flexShrink = 0;
            content.style.paddingTop = 26;
            content.style.paddingBottom = 24;
            content.style.paddingLeft = content.style.paddingRight = 34;
            content.style.alignItems = Align.Stretch;
            sheet.Add(content);

            var header = PrototypeStyle.Row();
            header.style.alignSelf = Align.Center;
            header.style.alignItems = Align.Center;
            header.style.marginBottom = 4;
            var cog = new VisualElement { pickingMode = PickingMode.Ignore };
            cog.AddToClassList("settings-cog");
            header.Add(cog);
            header.Add(Word("设置", 46, Ink));
            content.Add(header);
            var rule = Art("Underline");
            if (rule != null)
            {
                var stroke = new VisualElement { pickingMode = PickingMode.Ignore };
                stroke.style.alignSelf = Align.Center;
                stroke.style.width = 120;
                stroke.style.height = 20;
                ChildrenInterface.Paint(stroke, rule);
                stroke.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain);
                stroke.style.unityBackgroundImageTintColor = new Color(Cinnabar.r, Cinnabar.g, Cinnabar.b, .8f);
                stroke.style.marginBottom = 12;
                content.Add(stroke);
            }

            options = new ScrollView(ScrollViewMode.Vertical) { name = "settings-options" };
            options.style.minHeight = 0;
            options.style.flexShrink = 1;
            options.verticalScrollerVisibility = ScrollerVisibility.Hidden;
            content.Add(options);
            AddVolume("主音量", "master-volume", VolumeChannel.Master);
            AddVolume("背景声", "ambience-volume", VolumeChannel.Ambience);
            AddVolume("音效", "effects-volume", VolumeChannel.Effects);
            retro = AddMode("复古模式", "settings-retro-mode", "256×240 像素画面 · WASD 选择，Q 确认，E 返回",
                RetroMode.Enabled, on => RetroMode.Enabled = on);
            options.Add(retro);
            #if UNITY_STANDALONE || UNITY_EDITOR
            if (!ImmersiveRoom.InteractiveActive)
                AddOption("沉浸模式", "settings-immersive", () => ImmersiveRoom.Pair(this));
            AddOption(ImmersiveRoom.InteractiveActive ? "互动模式设置" : "互动模式", "settings-interactive",
                () => ImmersiveRoom.Pair(this, interactive: true));
#endif
            var codex = AddOption("图鉴", "settings-open-codex", null);
            codex.clicked += () =>
            {
                if (parent is not { } host) return;
                SetEnabled(false);
                codexChanged?.Invoke(true);
                CharacterCodexView.Open(host, () =>
                {
                    codexChanged?.Invoke(false);
                    SetEnabled(true);
                    codex.Focus();
                }, party);
            };

            var footer = PrototypeStyle.Row("settings-actions");
            footer.style.marginTop = 14;
            footer.style.justifyContent = Justify.SpaceBetween;
            footer.style.flexShrink = 0;
            var quit = Entry("退出游戏", "settings-quit-game", null, 30);
            quit.clicked += () => PrototypeSceneMenu.ConfirmQuit(this, quit, party);
            MarkDanger(quit);
            close = Entry("收起", "close-settings", Close, 30);
            quit.style.width = Length.Percent(52);
            close.style.width = Length.Percent(44);
            footer.Add(quit);
            footer.Add(close);
            content.Add(footer);

            schedule.Execute(Roll).Every(16);
            RegisterCallback<AttachToPanelEvent>(evt =>
            {
                if (evt.target != this) return;
                RetroMode.Changed += RefreshStyle;
                RefreshStyle();
            });
            scroll.RegisterCallback<GeometryChangedEvent>(_ => FitMounting());
            RegisterCallback<GeometryChangedEvent>(_ => FitToScreen());
            RegisterCallback<KeyDownEvent>(evt =>
            {
                if (evt.keyCode != KeyCode.Escape) return;
                evt.StopPropagation();
                Close();
            });
            RegisterCallback<DetachFromPanelEvent>(evt =>
            {
                if (evt.target != this) return;
                RetroMode.Changed -= RefreshStyle;
                GameAudio.SaveVolumes();
            });
        }

        private Toggle AddMode(string label, string id, string hint, bool current, Action<bool> change)
        {
            var toggle = new Toggle
            {
                name = id, text = label, tooltip = hint, value = current
            };
            toggle.style.alignSelf = Align.Center;
            toggle.style.minHeight = 35;
            toggle.AddToClassList("settings-art-mode");
            toggle.AddToClassList("toy-gold");
            var caption = toggle.Q<Label>();
            caption.style.color = Ink;
            caption.style.fontSize = 17;
            caption.style.unityFontStyleAndWeight = FontStyle.Bold;
            var check = toggle.Q(className: Toggle.checkmarkUssClassName);
            check.style.width = check.style.height = 20;
            check.style.marginRight = 6;
            check.AddToClassList("settings-mode-check");
            toggle.RegisterValueChangedCallback(evt => change(evt.newValue));
            return toggle;
        }

        private void RefreshStyle() => retro.SetValueWithoutNotify(RetroMode.Enabled);

        private void AddVolume(string label, string id, VolumeChannel channel)
        {
            var row = PrototypeStyle.Row();
            row.AddToClassList("settings-volume-row");
            row.style.alignItems = Align.Center;
            row.style.minHeight = 46;
            row.Add(Word(label, 26, Ink, 84));

            var slider = new SliderInt(0, 100) { name = id, value = GameAudio.Volume(channel) };
            slider.style.flexGrow = 1;
            slider.style.minWidth = 0;
            slider.style.marginLeft = 6;
            slider.style.marginRight = 6;
            DressSlider(slider);
            row.Add(slider);

            var value = PrototypeStyle.Text($"{slider.value}%", 15, Ink);
            value.name = id + "-value";
            value.style.width = 46;
            value.style.unityTextAlign = TextAnchor.MiddleRight;
            value.style.unityFontStyleAndWeight = FontStyle.Bold;
            row.Add(value);
            options.Add(row);

            bool previewPending = false;
            slider.RegisterValueChangedCallback(evt =>
            {
                GameAudio.SetVolume(channel, evt.newValue);
                value.text = $"{evt.newValue}%";
                previewPending = channel != VolumeChannel.Ambience;
            });
            slider.RegisterCallback<PointerCaptureOutEvent>(_ => Preview(), TrickleDown.TrickleDown);
            slider.RegisterCallback<KeyUpEvent>(_ => Preview());
            void Preview()
            {
                if (!previewPending) return;
                previewPending = false;
                GameAudio.Play(SoundCue.UiConfirm, .50f);
            }
        }

        /// <summary>Replaces the stock slider look with an ink stroke, a cinnabar fill and a bronze coin.</summary>
        private static void DressSlider(SliderInt slider)
        {
            var track = slider.Q("unity-tracker");
            var dragger = slider.Q("unity-dragger");
            var border = slider.Q("unity-dragger-border");
            var drag = slider.Q("unity-drag-container");
            if (track == null || dragger == null || drag == null) return;

            var stroke = Art("Track");
            track.style.backgroundColor = Color.clear;
            track.style.borderTopWidth = track.style.borderBottomWidth = track.style.borderLeftWidth = track.style.borderRightWidth = 0;
            track.style.height = 10;
            track.style.marginTop = -5;
            if (stroke != null)
            {
                ChildrenInterface.Paint(track, stroke);
                track.style.unityBackgroundImageTintColor = InkSoft;
            }
            else
                track.style.backgroundColor = InkSoft;

            var fill = new VisualElement { name = slider.name + "-fill", pickingMode = PickingMode.Ignore };
            fill.style.position = Position.Absolute;
            fill.style.left = 0;
            fill.style.overflow = Overflow.Hidden;
            var wash = new VisualElement { pickingMode = PickingMode.Ignore };
            wash.style.position = Position.Absolute;
            wash.style.left = wash.style.top = 0;
            if (stroke != null)
            {
                ChildrenInterface.Paint(wash, stroke);
                wash.style.unityBackgroundImageTintColor = Cinnabar;
            }
            else
                wash.style.backgroundColor = Cinnabar;
            fill.Add(wash);
            track.parent.Insert(track.parent.IndexOf(track) + 1, fill);

            float coinSize = 30;
            dragger.style.width = dragger.style.height = coinSize;
            dragger.style.marginTop = -coinSize / 2;
            dragger.style.top = Length.Percent(50);
            dragger.style.backgroundColor = Color.clear;
            dragger.style.borderTopWidth = dragger.style.borderBottomWidth = dragger.style.borderLeftWidth = dragger.style.borderRightWidth = 0;
            var coin = Art("Coin");
            if (coin != null) ChildrenInterface.Paint(dragger, coin);
            else
            {
                dragger.style.backgroundColor = (Color)new Color32(150, 110, 52, 255);
                dragger.style.borderTopLeftRadius = dragger.style.borderTopRightRadius =
                    dragger.style.borderBottomLeftRadius = dragger.style.borderBottomRightRadius = coinSize / 2;
            }
            dragger.style.transformOrigin = new TransformOrigin(Length.Percent(50), Length.Percent(50));
            Animate(dragger, 140, "scale");
            if (border != null) border.style.display = DisplayStyle.None;
            slider.style.height = 34;

            slider.RegisterCallback<PointerEnterEvent>(_ => dragger.style.scale = new Scale(Vector2.one * 1.15f));
            slider.RegisterCallback<PointerLeaveEvent>(_ => dragger.style.scale = new Scale(Vector2.one));
            slider.RegisterCallback<FocusInEvent>(_ => dragger.style.scale = new Scale(Vector2.one * 1.15f));
            slider.RegisterCallback<FocusOutEvent>(_ => dragger.style.scale = new Scale(Vector2.one));
            slider.RegisterValueChangedCallback(_ => Sync());
            drag.RegisterCallback<GeometryChangedEvent>(_ => Sync());

            void Sync()
            {
                var area = track.layout;
                if (float.IsNaN(area.width) || area.width <= 0) return;
                float knob = dragger.layout.width;
                if (float.IsNaN(knob)) knob = 0;
                float centre = area.x + knob / 2 + (area.width - knob) * (slider.value - slider.lowValue) /
                    Mathf.Max(1f, slider.highValue - slider.lowValue);
                fill.style.left = area.x;
                fill.style.top = area.y;
                fill.style.height = area.height;
                fill.style.width = Mathf.Clamp(centre - area.x, 0, area.width);
                wash.style.width = area.width;
                wash.style.height = area.height;
            }
            dragger.RegisterCallback<GeometryChangedEvent>(_ => Sync());
        }

        internal Button AddOption(string text, string id, Action action)
        {
            var button = Entry(text, id, action, 28);
            button.style.marginTop = 2;
            options.Add(button);
            return button;
        }

        internal static void MarkDanger(Button button)
        {
            button.AddToClassList("settings-danger");
            button.RemoveFromClassList("toy-button");
            button.AddToClassList("toy-coral");
            var word = button.Q<Label>("settings-lettering");
            if (word != null) word.style.color = Color.white;
        }

        internal void AddFeedback(Label message)
        {
            message.style.color = Cinnabar;
            message.style.unityTextAlign = TextAnchor.MiddleCenter;
            message.style.marginTop = 4;
            options.Add(message);
        }

        internal void Show(VisualElement parent)
        {
            parent.Add(this);
            GameAudio.Play(SoundCue.UiParchmentOpen, .35f);
            schedule.Execute(() => style.backgroundColor = new Color(.02f, .03f, .05f, .66f)).StartingIn(16);
            close.Focus();
        }

        internal void Close()
        {
            if (closing) return;
            closing = true;
            GameAudio.SaveVolumes();
            name = "run-settings-closing";
            pickingMode = PickingMode.Ignore;
            // While it rolls up, the old scroll is scenery only: nothing in it can be picked or found by name.
            foreach (var element in this.Query<VisualElement>().ToList())
            {
                element.pickingMode = PickingMode.Ignore;
                if (element != this) element.name = null;
            }
            style.backgroundColor = new Color(.02f, .03f, .05f, 0);
            dismissed();
        }

        private bool mounted;
        private float unrolled;
        private double lastRoll = -1;

        /// <summary>
        /// Drives the unroll and roll-up by hand: the sheet height is the eased progress times the content's
        /// current height, so content that settles mid-animation only retargets the motion instead of restarting it.
        /// </summary>
        private void Roll()
        {
            double now = Time.unscaledTimeAsDouble;
            float step = lastRoll < 0 ? 0 : (float)(now - lastRoll);
            lastRoll = now;
            if (closing && (!mounted || unrolled <= 0)) { RemoveFromHierarchy(); return; }
            // Wait until the mounting margins are known so the scroll opens in one movement.
            if (!mounted) return;
            float full = content.layout.height;
            if (float.IsNaN(full) || full <= 0) return;
            unrolled = closing
                ? Mathf.Max(0, unrolled - step / RollUpSeconds)
                : Mathf.Min(1, unrolled + step / UnrollSeconds);
            float eased = closing ? unrolled * unrolled : 1 - Mathf.Pow(1 - unrolled, 3);
            sheet.style.height = eased * full;
            if (closing && unrolled <= 0) RemoveFromHierarchy();
        }

        private void FitMounting()
        {
            float width = scroll.layout.width;
            if (float.IsNaN(width) || width <= 0) return;
            content.style.paddingLeft = content.style.paddingRight = Mathf.Max(24, width * .91f * .09f);
            mounted = true;
        }

        private void FitToScreen()
        {
            float available = layout.height;
            if (float.IsNaN(available) || available <= 0) return;
            options.style.maxHeight = Mathf.Max(72, available - 228);
        }

        private Button Entry(string text, string id, Action action, float letteringHeight)
        {
            var button = new Button(action) { name = id, text = text };
            button.AddToClassList(id == "close-settings" ? "toy-gold" : "toy-button");
            var style = button.style;
            style.backgroundColor = Color.clear;
            style.color = Color.clear;
            style.borderTopWidth = style.borderBottomWidth = style.borderLeftWidth = style.borderRightWidth = 0;
            style.marginLeft = style.marginRight = 0;
            style.height = letteringHeight + 14;
            style.flexShrink = 0;
            style.overflow = Overflow.Visible;

            var word = Word(text, letteringHeight, id == "close-settings" ? Ink : Color.white);
            word.name = "settings-lettering";
            word.style.position = Position.Absolute;
            word.style.left = word.style.right = 0;
            word.style.top = 4;
            word.style.width = StyleKeyword.Auto;
            button.Add(word);

            return button;
        }

        private static Label Word(string text, float height, Color ink, float width = 0)
        {
            var label = PrototypeStyle.Text(text, Mathf.RoundToInt(height * .62f), ink);
            label.pickingMode = PickingMode.Ignore;
            label.style.unityTextAlign = TextAnchor.MiddleCenter;
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            label.style.height = height;
            if (width > 0) label.style.width = width;
            return label;
        }

        private static Texture2D Art(string file) => Resources.Load<Texture2D>(ArtRoot + file);

        private static void Animate(VisualElement element, int milliseconds, params string[] properties)
        {
            var names = new List<StylePropertyName>();
            foreach (string property in properties) names.Add(new StylePropertyName(property));
            element.style.transitionProperty = names;
            element.style.transitionDuration = new List<TimeValue> { new(milliseconds, TimeUnit.Millisecond) };
            element.style.transitionTimingFunction = new List<EasingFunction> { new(EasingMode.EaseOutCubic) };
        }
    }
}
