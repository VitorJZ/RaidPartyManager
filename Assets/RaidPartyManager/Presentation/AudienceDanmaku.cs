using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class AudienceDanmaku : VisualElement
    {
        private const int UpperLanes = 2, Lanes = 9, MaxPending = 48;
        private readonly Queue<(string Text, double At)> messages = new();
        private readonly Queue<(string Text, double At)> departures = new();
        private readonly List<(Label Label, int Lane, double Started)> flying = new();
        private readonly System.Random random = new();

        internal AudienceDanmaku()
        {
            name = "audience-danmaku";
            pickingMode = PickingMode.Ignore;
            PrototypeStyle.Fill(this);
            style.overflow = Overflow.Hidden;
        }

        internal void Enqueue(string text, bool departure, double now)
        {
            var queue = departure ? departures : messages;
            if (queue.Count >= MaxPending) queue.Dequeue();
            queue.Enqueue((text, now));
        }

        internal void ClearLines()
        {
            messages.Clear();
            departures.Clear();
            flying.Clear();
            Clear();
        }

        internal void Tick(double now)
        {
            float width = layout.width, height = layout.height;
            if (panel == null || !(width > 0) || !(height > 0)) return;

            float speed = Mathf.Max(100f, width / 7.1f);
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var line = flying[i];
                float left = width - (float)(now - line.Started) * speed;
                if (left + TextWidth(line.Label) < 0)
                {
                    line.Label.RemoveFromHierarchy();
                    flying.RemoveAt(i);
                    continue;
                }
                line.Label.style.left = left;
            }
            Launch(departures, 0, UpperLanes);
            Launch(messages, UpperLanes, Lanes);

            void Launch(Queue<(string Text, double At)> queue, int from, int to)
            {
                while (queue.Count > 0 && now - queue.Peek().At > 18) queue.Dequeue();
                if (queue.Count == 0) return;
                int count = to - from, start = random.Next(count);
                for (int i = 0; i < count; i++)
                {
                    int lane = from + (start + i) % count;
                    if (flying.Exists(line => line.Lane == lane &&
                        (now - line.Started) * speed < TextWidth(line.Label) + 45)) continue;
                    bool system = lane < UpperLanes;
                    var text = PrototypeStyle.Text(queue.Dequeue().Text, system ? 21 : 23,
                        system ? new Color32(255, 214, 130, 255) : new Color32(252, 244, 222, 255));
                    text.name = system ? "audience-departure" : "audience-message";
                    text.enableRichText = false;
                    text.pickingMode = PickingMode.Ignore;
                    text.style.position = Position.Absolute;
                    text.style.whiteSpace = WhiteSpace.NoWrap;
                    text.style.unityFontStyleAndWeight = FontStyle.Bold;
                    text.style.unityTextOutlineColor = (Color)new Color32(30, 21, 18, 235);
                    text.style.unityTextOutlineWidth = 1.15f;
                    text.style.top = Length.Percent(system ? 4 + lane * 6 : 19 + (lane - UpperLanes) * 7);
                    text.style.left = width;
                    Add(text);
                    var measured = text.MeasureTextSize(text.text, 0, MeasureMode.Undefined, 0, MeasureMode.Undefined);
                    text.style.width = measured.x > 0 ? Mathf.Ceil(measured.x + 4) : text.text.Length * 23f;
                    flying.Add((text, lane, now));
                    return;
                }
            }

            static float TextWidth(Label label) => label.layout.width > 0 ? label.layout.width : label.text.Length * 23f;
        }
    }
}
