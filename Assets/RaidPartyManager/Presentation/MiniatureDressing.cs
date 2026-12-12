using System.Collections.Generic;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed class MiniatureDressing
    {
        private static readonly int Painted = Shader.PropertyToID("_MiniaturePainted");
        private static readonly int InkTexel = Shader.PropertyToID("_InkTexelSize");
        private readonly Dictionary<Texture, bool> authored = new();

        // Only mark hand-painted set pieces. Shared character, item and animation
        // sheets retain their own texture and use the normal ink treatment.
        internal void Bind(MaterialPropertyBlock block, Texture source)
        {
            if (source == null || source == Texture2D.whiteTexture) return;
            if (!authored.TryGetValue(source, out bool painted))
            {
                painted = Resources.Load<Texture2D>("Miniatures/Set/" + source.name) == source;
                authored[source] = painted;
            }
            if (!painted) return;
            block.SetFloat(Painted, 1);
            block.SetVector(InkTexel, new Vector4(1f/source.width, 1f/source.height, source.width, source.height));
        }

        internal static void UseFrames(MaterialPropertyBlock block) => block.SetFloat(Painted, 0);
    }
}
