using System;
using UnityEngine;
using UnityEngine.UIElements;
using Point = System.Numerics.Vector2;

namespace RaidPartyManager.Presentation
{
    // Read the same registered prop matrix as the posing code. A missing
    // emitter falls back to the original body-based trajectory.
    internal sealed class FlightEmitter
    {
        private readonly RigView rig;
        private readonly RigMotion motion;
        private readonly int index;
        private readonly Point marker;
        private readonly Image light;
        private readonly bool straight;
        private Vector2? launch;
        private float releaseSide;
        internal Vector2? Launch => launch;

        private static (int, Point) Find(RigLayout layout)
        {
            var mark = layout.skeleton;
            if (mark != null && !string.IsNullOrEmpty(mark.propJoint) && mark.emitterX > 0 &&
                mark.emitterX < layout.width && mark.emitterY > 0 && mark.emitterY < layout.height)
            {
                int slot = Array.FindIndex(layout.layers, part => part.joint == mark.propJoint);
                if (slot >= 0)
                    return (slot, new Point(mark.emitterX, mark.emitterY));
            }
            // The first two preview rigs have measured anchors but no skeleton header.
            if (layout.width == 1752 && layout.height == 2336)
            {
                if (layout.id == "StarMage" && layout.ground == 2252)
                    return (Array.FindIndex(layout.layers, l => l.file == "implement"), new Point(1465, 622));
                if (layout.id == "DawnHealer" && layout.ground == 2272)
                    return (Array.FindIndex(layout.layers, l => l.file == "hand_staff"), new Point(1296, 312));
            }
            return (-1, default);
        }

        internal static FlightEmitter Bind(RigView rig, Texture2D signature, bool arrow = false)
        {
            if (rig == null || signature == null || rig.Art.Layout.id != signature.name) return null;
            var layout = rig.Art.Layout;
            if (arrow && (layout.template != "bow" || layout.skeleton == null)) return null;
            var (layer, point) = Find(layout);
            return layer < 0 ? null : new FlightEmitter(rig, layer, point, signature, straight: arrow);
        }

        internal static FlightEmitter BindRecovery(RigView rig)
        {
            if (rig == null || rig.Art.Layout.template is not ("staff" or "support" or "caster")) return null;
            var (layer, point) = Find(rig.Art.Layout);
            if (layer < 0) return null;
            var bloom = Resources.Load<Texture2D>("ReactionEffects/heal");
            // The central leaf in this cel is aligned with the emission point.
            return bloom != null ? new FlightEmitter(rig, layer, point, bloom, 7) : null;
        }

        internal static FlightEmitter BindAuthored(RigView rig)
        {
            if (rig == null || rig.Art.Layout.template != "bow" || rig.Art.Layout.skeleton == null) return null;
            return Bind(rig, Resources.Load<Texture2D>("AttackEffects/" + rig.Art.Layout.id), true);
        }

        private FlightEmitter(RigView rig, int index, Point marker, Texture2D signature, int cel = 0, bool straight = false)
        {
            this.rig = rig;
            this.index = index;
            this.marker = marker;
            this.straight = straight;
            motion = new RigMotion(rig.Art.Layout);
            light = new Image { name = "battle-cast-light", pickingMode = PickingMode.Ignore,
                image = signature, scaleMode = ScaleMode.StretchToFill, sourceRect = AnimationCels.RectFor(signature, cel) };
            light.style.position = Position.Absolute;
        }

        internal void Prepare(VisualElement layer, Rect body, float progress)
        {
            if (launch.HasValue) return;
            var data = rig.Art.Layout;
            motion.Set(rig.Sample);
            var point = motion.Complete != null ? motion.Complete.Prop(marker) : motion.Skin(index, marker);
            float x = (point.X - data.rootX) * data.unitsPerPixel / data.cellWidth;
            float y = ((data.ground - point.Y) * data.unitsPerPixel + data.footInset) / data.cellHeight;
            // The source art already faces its team direction.
            var origin = new Vector2(body.center.x + x * body.width, body.yMax - y * body.height);
            if (progress >= 1f)
            {
                launch = origin;
                releaseSide = x;
                Clear();
                return;
            }
            float gain = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(straight ? .68f : .12f, .98f, progress));
            float size = Mathf.Clamp(body.width * .4f, 26f, 58f) * (.38f + .62f * gain);
            if (straight) size *= .5f;
            light.style.left = origin.x - size * .5f;
            light.style.top = origin.y - size * .5f;
            light.style.width = light.style.height = size;
            light.style.opacity = gain;
            if (light.parent != layer) layer.Add(light);
        }

        internal void Aim(ref Vector2 center, ref Vector2 direction, ref float width, Vector2 end, float progress)
        {
            if (!launch.HasValue) return;
            var start = launch.Value;
            float distance = Vector2.Distance(start, end);
            if (distance < 1f) return;
            float lift = straight ? 0f : Mathf.Min(distance * .06f, 22f);
            var path = end - start;
            // On the far shoulder the first part of the path crosses the caster.
            // Dip past the collar so a travelling core cannot rise into the eyes.
            if (releaseSide * path.x < 0) lift *= -.85f;
            // UI Toolkit's local Y axis increases towards the bottom of the screen.
            direction = (path - Vector2.up * (lift * Mathf.PI * Mathf.Cos(progress * Mathf.PI))).normalized;
            width *= .26f + .74f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(progress / .18f));
            var head = Vector2.Lerp(start, end, progress) - Vector2.up * (lift * Mathf.Sin(progress * Mathf.PI));
            float pivot = straight ? .86f : rig.Art.Layout.id == "StarMage" ? .786f : .68f;
            center = head - direction * ((pivot - .5f) * width);
        }

        internal void Clear() => light.RemoveFromHierarchy();
    }
}
