using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    // The panel supplies the pose, layout and hit target. The camera draws the ink at that position.
    internal sealed class StageActorImage : Image
    {
        private readonly bool drawnOnStage;
        public Color Ink { get; private set; } = Color.white;
        public Vector4 Walk { get; set; }
        internal float RideHeight { get; set; }
        internal float BattleScale { get; set; } = 1f;
        internal DockSet.Player Performer { get; set; }
        internal string AuraId { get; set; }
        public bool InMotion { get; }
        internal RigView Rig { get; private set; }
        internal bool UseRig { get; private set; }
        internal RigView ActiveRig => UseRig && Rig?.Art.Atlas != null ? Rig : null;
        internal SceneMotion SceneTrack { get; private set; }
        internal int SceneCel { get; private set; }
        internal double SceneSeconds { get; private set; }

        internal void StageMotion(SceneMotion track, int cel, double seconds)
        {
            SceneTrack = track;
            SceneCel = cel;
            SceneSeconds = seconds;
        }

        internal void BindRig(RigArt art)
        {
            if (art == null) return;
            Rig = new RigView(art);
            UseRig = true;
            if (drawnOnStage) return;
            tintColor = Color.clear;
            generateVisualContent += context =>
            {
                var view = ActiveRig;
                if (view == null || image == null) return;
                var size = sourceRect.size;
                if (size.x <= 0 || size.y <= 0)
                    size = new Vector2(art.Layout.cellWidth, art.Layout.cellHeight);
                view.Paint(context, view.DisplayRect(this, contentRect), size, Ink);
            };
        }

        internal void SampleRig(RigSample sample, bool enabled = true)
        {
            if (Rig == null) return;
            UseRig = enabled;
            if (enabled) Rig.Set(sample);
            if (drawnOnStage) return;
            tintColor = ActiveRig != null ? Color.clear : Ink;
            MarkDirtyRepaint();
        }

        internal void WalkRig(float phase, double seconds)
        {
            if (Rig != null) SampleRig(new RigSample(RigAction.Walk, phase, (float)(seconds % 390)));
        }
        internal int? SceneryOrder { get; }


        public StageActorImage(BattleStage stage, bool inMotion = false, int? sceneryOrder = null)
        {
            InMotion = inMotion;
            SceneryOrder = sceneryOrder;
            if (stage == null)
                return;
            drawnOnStage = true;
            tintColor = Color.clear;
            RegisterCallback<AttachToPanelEvent>(_ => stage.Attach(this));
            RegisterCallback<DetachFromPanelEvent>(_ => stage.Detach(this));
        }

        public void SetInk(Color color)
        {
            Ink = color;
            if (!drawnOnStage && ActiveRig == null)
                tintColor = color;
        }
    }
}
