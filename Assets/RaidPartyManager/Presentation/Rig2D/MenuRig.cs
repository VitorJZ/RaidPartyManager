using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // Keep the same walker wrapper (and super aura) as the legacy march.
    internal sealed class MenuRig : VisualElement
    {
        private readonly RigView view;
        private readonly bool lead;
        internal bool HasFootContacts => view.Registered;
        private float pixelsPerUnit;
        private float ground;

        internal static MenuRig Create(string id, bool isLead = false)
        {
            var art = RigArt.Load(id);
            return art == null ? null : new MenuRig(art, isLead);
        }
        private MenuRig(RigArt art, bool isLead)
        {
            view = new RigView(art);
            lead = isLead;
            name = "menu-rig-" + art.Layout.id;
            style.position = Position.Absolute;
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        internal void Place(float x, float y, float height)
        {
            var d = view.Art.Layout;
            pixelsPerUnit = height / d.height;
            ground = d.ground * pixelsPerUnit;
            style.width = d.width * pixelsPerUnit;
            style.height = height;
            style.left = x - .5f * d.width * pixelsPerUnit;
            style.top = y - ground;
        }

        internal void Advance(double seconds, float roadPixelsPerSecond)
        {
            var data = view.Art.Layout;
            if (!lead)
            {
                float size = layout.height;
                if (!(size > 0 && layout.width > 0)) return;
                pixelsPerUnit = size * data.unitsPerPixel / data.cellHeight;
                ground = size * (1 - data.footInset / data.cellHeight);
            }
            if (!(pixelsPerUnit > 0)) return;
            float cycle = (float)(seconds % data.walkPeriod / data.walkPeriod);
            float stride = roadPixelsPerSecond * data.walkPeriod / pixelsPerUnit;
            view.Set(new RigSample(RigAction.Walk, cycle, (float)(seconds % 3794.7), stride: stride));
            MarkDirtyRepaint();
        }

        private void Paint(MeshGenerationContext context)
        {
            if (!(pixelsPerUnit > 0 && layout.width > 0)) return;
            float x = lead ? view.Art.Layout.rootX * pixelsPerUnit : layout.width * .5f;
            if (view.Registered)
                view.Ground.Paint(context, x, ground, Vector2.one * pixelsPerUnit);
            else if (lead)
            {
                const int sides = 24;
                var shadow = context.Allocate(sides + 1, sides * 3);
                var centre = new Vector3(x, ground - 12 * pixelsPerUnit, Vertex.nearZ);
                shadow.SetNextVertex(new Vertex { position = centre, tint = new Color32(12, 15, 28, 175) });
                for (int i = 0; i < sides; i++)
                {
                    float a = i * Mathf.PI * 2 / sides;
                    var delta = new Vector3(388 * Mathf.Cos(a), 54 * Mathf.Sin(a), 0) * pixelsPerUnit;
                    shadow.SetNextVertex(new Vertex { position = centre + delta, tint = new Color32(12, 15, 28, 0) });
                }
                for (int i = 0; i < sides; ++i)
                {
                    shadow.SetNextIndex(0);
                    shadow.SetNextIndex((ushort)(i + 1));
                    shadow.SetNextIndex((ushort)(1 + (i + 1) % sides));
                }
            }
            view.Draw(context, x, ground, Vector2.one * pixelsPerUnit, Color.white);
        }
    }
}
