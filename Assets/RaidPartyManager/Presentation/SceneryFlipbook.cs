using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Motion is supplied by MiniatureLayers, so each backdrop needs only one painting.
    internal static class SceneryFlipbook
    {
        internal static Texture2D Illustration(string key) =>
            Resources.Load<Texture2D>("Miniatures/Sky/" + key);

        internal static Vector4 Fit(Texture painting, Vector4 crop)
        {
            // Only the middle of the curved cloth is visible. A flat room painting
            // needs a wider field of view than a panoramic strip.
            if (painting.width <= painting.height * 2)
                return new Vector4(1.97f, .78f, -.485f, .14f);
            if (painting.name == "MarketHall")
                return new Vector4(1, 1, 0, 0);
            return crop;
        }
    }
}
