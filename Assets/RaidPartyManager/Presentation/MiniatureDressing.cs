using System;
using System.Collections.Generic;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // The scene owns these bindings. Keep the meshes, animation UVs and hit targets of
    // the original set. Only explicitly scenic surfaces can opt into this lookup.
    internal sealed class MiniatureDressing : IDisposable
    {
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int Painted = Shader.PropertyToID("_MiniaturePainted");
        private static readonly int InkTexel = Shader.PropertyToID("_InkTexelSize");
        private readonly Dictionary<MeshRenderer, Piece> pieces = new();
        private readonly MaterialPropertyBlock scratch = new();
        private SceneryFlipbook sky;
        private MeshRenderer cloth;
        private MiniatureLayers layers;
        private DockSet dressing;

        internal MiniatureDressing() => ChildrenMode.Changed += Refresh;
        public void Dispose() => ChildrenMode.Changed -= Refresh;

        internal void UseFrames(MeshRenderer target, MaterialPropertyBlock block)
        {
            if (pieces.Remove(target)) block.SetFloat(Painted, 0);
        }

        internal void Backdrop(MeshRenderer target, SceneryFlipbook scenery, DockSet set)
        {
            cloth = target;
            sky = scenery;
            dressing = set;
            ShowLayers(ChildrenMode.Enabled);
        }

        private void ShowLayers(bool enabled)
        {
            if (layers == null && enabled)
                layers = MiniatureLayers.Create(cloth, sky.Place, dressing);
            if (layers != null) layers.gameObject.SetActive(enabled);
        }

        internal void Bind(MeshRenderer target, MaterialPropertyBlock block, Texture source, BossRoomArt room = null)
        {
            if (source == null || source == Texture2D.whiteTexture) return;
            if (!pieces.TryGetValue(target, out var piece))
            {
                string key = source.name;
                if (key == "Floor" && room != null && room.leftWing == null && room.rightWing == null)
                    key = "Hunt-Floor";
                else if (key is "Left" or "Right" or "Floor")
                    key = (room != null ? room.name : "Hunt") + "-" + key;
                piece = new Piece(source, key);
                pieces.Add(target, piece);
            }
            if (ChildrenMode.Enabled) piece.Apply(block, true);
        }

        private void Refresh()
        {
            bool enabled = ChildrenMode.Enabled;
            if (cloth != null)
            {
                sky.Apply(cloth, scratch);
                ShowLayers(enabled);
            }
            foreach (var pair in pieces)
            {
                var target = pair.Key;
                if (target == null) continue;
                target.GetPropertyBlock(scratch);
                pair.Value.Apply(scratch, enabled);
                target.SetPropertyBlock(scratch);
            }
        }

        private sealed class Piece
        {
            private readonly Texture original;
            private readonly string key;
            private Texture replacement;
            private bool resolved;

            internal Piece(Texture original, string key)
            {
                this.original = original;
                this.key = key;
            }

            internal void Apply(MaterialPropertyBlock block, bool enabled)
            {
                if (enabled && !resolved)
                {
                    replacement = Resources.Load<Texture2D>("Miniatures/Set/" + key);
                    resolved = true;
                }
                // Unlisted and animated pieces retain their UV sheet and use the
                // miniature paint shader. Never overwrite an animator's current frame.
                if (replacement == null) return;
                var texture = enabled ? replacement : original;
                block.SetTexture(MainTex, texture);
                block.SetFloat(Painted, enabled ? 1 : 0);
                block.SetVector(InkTexel, new Vector4(1f / texture.width, 1f / texture.height, texture.width, texture.height));
            }
        }
    }
}
