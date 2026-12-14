using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // The service stage uses cards with a centred origin. BattleStage uses a
    // sole pivot. This adapter keeps the registered battle art in that same
    // space while the existing scene code owns all paths, stops and timings.
    internal sealed class SceneTravel : MonoBehaviour
    {
        private MeshRenderer ink;
        private MeshFilter sheet;
        private Mesh original;
        private MaterialPropertyBlock block;
        private RigView view;
        private RigStageMesh stage;

        internal Mesh Card => original;

        internal static SceneTravel For(MeshRenderer ink, string id)
        {
            if (ink == null || string.IsNullOrEmpty(id)) return null;
            ink.TryGetComponent<SceneTravel>(out var actor);
            if (actor != null && actor.view?.Art.Atlas != null && actor.view.Art.Layout.id == id) return actor;
            var art = RigArt.Load(id);
            if (actor != null) actor.Release();
            if (art == null) return null;

            if (actor == null)
            {
                actor = ink.gameObject.AddComponent<SceneTravel>();
                actor.ink = ink;
                actor.sheet = ink.GetComponent<MeshFilter>();
                actor.original = ink.TryGetComponent<ScenePuppet>(out var scene) ? scene.SourceMesh : actor.sheet.sharedMesh;
                actor.block = new MaterialPropertyBlock();
            }
            actor.view = new RigView(art);
            actor.stage = new RigStageMesh(art);
            return actor;
        }

        internal bool Paint(double seconds, bool walk, bool reverse = false, float phase = -1)
        {
            if (view == null || view.Art.Atlas == null || sheet == null) return false;
            var layout = view.Art.Layout;
            if (phase < 0) phase = (float)(seconds / (walk ? layout.walkPeriod : 3.1f) % 1);
            view.Set(new RigSample(walk ? RigAction.Walk : RigAction.Idle, phase, (float)(seconds % 3794.7)));
            stage.UpdateCard(view, reverse);
            if (sheet.sharedMesh != stage.Mesh) sheet.sharedMesh = stage.Mesh;
            ink.GetPropertyBlock(block);
            block.SetTexture("_MainTex", view.Art.Atlas);
            block.SetVector("_MainTex_ST", new Vector4(1, 1, 0, 0));
            block.SetVector("_Walk", Vector4.zero);
            ink.SetPropertyBlock(block);
            return true;
        }

        // The next scene pose supplies its own texture and UV window.
        internal void Finish()
        {
            if (sheet != null && stage != null && sheet.sharedMesh == stage.Mesh) sheet.sharedMesh = original;
        }

        private void Release()
        {
            Finish();
            stage?.Dispose();
            stage = null;
            view = null;
        }

        private void OnDestroy() => Release();
    }
}
