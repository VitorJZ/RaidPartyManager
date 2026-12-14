using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class AttackSignatureImage : Image
    {
        private readonly Texture2D atlas;
        private readonly int lastCel;
        private readonly int grid;
        private int frame = -1;

        internal AttackSignatureImage(string name, Texture2D atlas, bool inFlight)
        {
            this.name = name;
            // A cast has its own nine travelling frames. Old characters can still
            // fly with the first nine cells of their original impact sheet.
            var flight = inFlight ? Resources.Load<Texture2D>("FlightEffects/" + atlas.name) : null;
            this.atlas = flight != null ? flight : atlas;
            grid = flight != null ? 3 : 4;
            image = this.atlas;
            scaleMode = ScaleMode.StretchToFill;
            lastCel = inFlight ? 8 : AnimationCels.Count - 1;
            MiniatureEffects.Accent(this, lastCel);
            pickingMode = PickingMode.Ignore;
            style.position = Position.Absolute;
            AddToClassList(atlas.name);
            ShowFrame(0f);
        }

        internal void ShowFrame(float progress)
        {
            int next = Mathf.Min(lastCel, Mathf.FloorToInt(progress * (lastCel + 1)));
            if (next == frame) return;
            frame = next;
            sourceRect = AnimationCels.RectFor(atlas, frame, grid, grid);
            MarkDirtyRepaint();
        }
    }
}
