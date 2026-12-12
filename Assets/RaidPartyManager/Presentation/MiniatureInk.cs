using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace RaidPartyManager.Presentation
{
    // Opt-in only. Never modify a shared source texture (including non-readable imports).
    internal static class MiniatureInk
    {
        private static readonly Dictionary<Texture2D, Texture2D> Painted = new();
        private static readonly Dictionary<Texture2D, Texture2D> Originals = new();
        private static Material ink;

        internal static Texture2D Original(Texture2D texture) =>
            texture != null && Originals.TryGetValue(texture, out var source) ? source : texture;

        internal static Texture2D Paint(Texture2D original)
        {
            if (original == null) return null;
            if (!ChildrenMode.Enabled) return Original(original);
            if (Originals.ContainsKey(original)) return original;
            if (Painted.TryGetValue(original, out var painted) && painted != null) return painted;
            if (ink == null)
            {
                if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.Null) return original;
                var shader = Resources.Load<Shader>("MiniatureInk");
                if (shader == null || !shader.isSupported) return original;
                ink = new Material(shader) { hideFlags = HideFlags.DontSave };
                SceneManager.sceneUnloaded += Release;
            }

            // Retain the exact atlas layout, including padding and transparent pixels.
            int width = original.width, height = original.height;
            painted = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = original.name + " (Miniature)",
                filterMode = original.filterMode, wrapModeU = original.wrapModeU, wrapModeV = original.wrapModeV,
                hideFlags = HideFlags.DontSave
            };
            var surface = RenderTexture.GetTemporary(width, height, 0, painted.graphicsFormat);
            var previous = RenderTexture.active;
            bool srgb = GL.sRGBWrite;
            try
            {
                GL.sRGBWrite = surface.sRGB;
                Graphics.Blit(original, surface, ink);
                if ((SystemInfo.copyTextureSupport & CopyTextureSupport.RTToTexture) != 0 &&
                    surface.graphicsFormat == painted.graphicsFormat)
                {
                    // Discard the CPU buffer *before* the GPU copy. Apply after copying would erase it.
                    painted.Apply(false, true);
                    Graphics.CopyTexture(surface, painted);
                }
                else
                {
                    RenderTexture.active = surface;
                    painted.ReadPixels(new Rect(0, 0, width, height), 0, 0, false);
                    painted.Apply(false, true);
                }
            }
            finally
            {
                GL.sRGBWrite = srgb;
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(surface);
            }
            Painted[original] = painted;
            Originals[painted] = original;
            return painted;
        }

        // All runtime scenes replace the previous scene. Don't accumulate VFX atlases across a run.
        private static void Release(Scene scene)
        {
            SceneManager.sceneUnloaded -= Release;
            foreach (var texture in Painted.Values) Object.Destroy(texture);
            Painted.Clear();
            Originals.Clear();
            Object.Destroy(ink);
            ink = null;
        }
    }
}
