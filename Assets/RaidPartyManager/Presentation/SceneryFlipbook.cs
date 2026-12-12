using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class SceneryFlipbook
    {
        internal const int FrameCount = AnimationCels.Count;
        private readonly Texture2D source;
        private readonly string miniatureKey;
        internal string Place => miniatureKey;
        private Texture2D[] frames;
        private Texture2D miniature;
        private readonly double seconds = 1.5;
        private static readonly int MainTex = Shader.PropertyToID("_MainTex");
        private static readonly int UV = Shader.PropertyToID("_MainTex_ST");
        private Vector4? originalCrop;

        internal SceneryFlipbook(Texture2D source)
        {
            this.source = source;
            miniatureKey = source.name;
        }

        internal SceneryFlipbook(BossRoomArt room)
        {
            // Most rooms use the identical frame names 0 or Panorama00.
            miniatureKey = room.name;
            frames = room.backdrop;
            source = frames[0];
            seconds = room.loopSeconds;
        }

        internal static Texture2D Illustration(string key)
        {
            string painting = key switch
            {
                "DockSky" => "01-MistboundDocks",
                "GraveyardSky" => "04-WhisperingGraveyard",
                "HuntingGround" => "12-BloodMoonHuntingGrounds",
                "PineClearing" => "Camp-Background",
                _ => key
            };
            return Resources.Load<Texture2D>("Miniatures/Sky/" + painting);
        }

        internal Texture2D Current
        {
            get
            {
                if (ChildrenMode.Enabled)
                {
                    if (miniature == null) miniature = Illustration(miniatureKey) ?? source;
                    return miniature;
                }
                // Don't allocate sixteen full-size cels for a miniature-only visit.
                if (frames == null)
                {
                    string format = source.width > 2 * source.height ? "Panoramas" : "Backdrops";
                    frames = new Texture2D[FrameCount];
                    for (int i = 0; i < frames.Length; i++)
                        frames[i] = Resources.Load<Texture2D>($"SceneryCels/{format}/{i}/{source.name}") ?? source;
                }
                return frames[(int)(Time.unscaledTimeAsDouble / seconds * frames.Length) % frames.Length];
            }
        }

        internal Vector4 Fit(Vector4 crop)
        {
            originalCrop = crop;
            if (!ChildrenMode.Enabled) return crop;
            // The curved cloth spans 180 degrees, but only its middle is in view.
            // A flat room painting needs a wider field of view than a panoramic strip.
            var painting = Current;
            if (painting.width <= painting.height * 2)
                return new Vector4(1.97f, .78f, -.485f, .14f);
            if (miniatureKey == "MarketHall")
                return new Vector4(1, 1, 0, 0);
            return crop;
        }

        internal void Apply(MeshRenderer renderer, MaterialPropertyBlock block)
        {
            if (renderer == null) return;
            renderer.GetPropertyBlock(block);
            var frame = Current;
            if (block.GetTexture(MainTex) == frame) return;
            if (originalCrop.HasValue) block.SetVector(UV, Fit(originalCrop.Value));
            block.SetTexture(MainTex, frame);
            renderer.SetPropertyBlock(block);
        }

        internal static IVisualElementScheduledItem Animate(VisualElement element, Texture2D source)
        {
            var strip = new SceneryFlipbook(source);
            Texture2D last = null;
            void Draw()
            {
                var cel = strip.Current;
                if (last == cel) return;
                last = cel;
                if (element is Image image) image.image = cel;
                else element.style.backgroundImage = new StyleBackground(cel);
            }
            Draw();
            return element.schedule.Execute(Draw).Every(40);
        }
    }
}
