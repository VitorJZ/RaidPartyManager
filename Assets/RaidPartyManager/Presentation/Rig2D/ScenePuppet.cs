using UnityEngine;

namespace RaidPartyManager.Presentation
{
    // Explicit opt-in on performers only. Props, backgrounds, the battle layer
    // stack and the camera keep their own renderers and their original clocks.
    [DefaultExecutionOrder(120)]
    internal sealed class ScenePuppet : MonoBehaviour
    {
        private static readonly int Map = Shader.PropertyToID("_MainTex");
        private static readonly int Window = Shader.PropertyToID("_MainTex_ST");
        private static readonly int Crop = Shader.PropertyToID("_ScenePaperCrop");
        private MeshRenderer actor;
        private MeshFilter filter;
        private MaterialPropertyBlock paint;
        private SceneRole role;
        private SceneMotion motion;
        private SceneMesh skin;
        private StagePartsView parts;
        private bool partsVisible;
        private Texture bound, openEyes, closedEyes;
        private Mesh original;
        private double offset;
        private float top;
        private bool counter, blinking;

        internal Mesh SourceMesh => original;
        internal SceneMotion Track => motion;
        internal bool PartsVisible => partsVisible;

        internal static ScenePuppet Bind(MeshRenderer target, SceneRole role, bool bottomPivot = false,
            bool shop = false, Texture dealer = null)
        {
            if (target == null || !target.TryGetComponent<MeshFilter>(out var mesh)) return null;
            if (!target.TryGetComponent<ScenePuppet>(out var puppet))
            {
                puppet = target.gameObject.AddComponent<ScenePuppet>();
                puppet.actor = target;
                puppet.filter = mesh;
                puppet.original = mesh.sharedMesh;
                puppet.paint = new MaterialPropertyBlock();
                puppet.offset = (uint)target.GetHashCode() % 1531 * .00231;
            }
            puppet.role = role;
            puppet.top = bottomPivot ? 1 : .5f;
            puppet.counter = shop;
            puppet.openEyes = dealer;
            if (dealer != null)
                puppet.closedEyes = Resources.Load<Texture2D>("Rig2D/DealerBlink");
            puppet.bound = null;
            puppet.Sample(Time.unscaledTimeAsDouble);
            return puppet;
        }

        private void LateUpdate() => Sample(Time.unscaledTimeAsDouble);

        internal void Sample(double seconds)
        {
            if (actor == null || !actor.enabled || actor.forceRenderingOff || filter == null) return;
            // The aisle and vendor use a dedicated walk mesh. Do not take it
            // over, even for a single frame on transitions into the walk.
            var current = filter.sharedMesh;
            if (current != original && current != skin?.Mesh && current != parts?.Mesh)
            {
                ClearParts();
                return;
            }
            actor.GetPropertyBlock(paint);
            Texture sheet = paint.GetTexture(Map);
            double now = seconds + offset;
            if (closedEyes != null && openEyes != null && (sheet == openEyes || sheet == closedEyes))
            {
                bool shut = now % 3.71 < .118;
                if (blinking != shut || sheet != (shut ? closedEyes : openEyes))
                {
                    blinking = shut;
                    paint.SetTexture(Map, shut ? closedEyes : openEyes);
                    actor.SetPropertyBlock(paint);
                }
                sheet = openEyes;
            }
            if (sheet == null)
            {
                Restore();
                bound = null;
                motion = null;
                return;
            }
            if (sheet != bound)
            {
                bound = sheet;
                Restore();
                parts?.Dispose();
                parts = null;
                var key = sheet.name;
                var track = SceneMotion.Find(counter && key == "BrokerPortraits" ? SceneRole.Counter : role, key);
                if (track == null || !track.Matches(sheet))
                {
                    Restore();
                    motion = null;
                    return;
                }
                motion = track;
                var board = StageParts.Find(track);
                if (board != null) parts = new StagePartsView(board);
            }
            if (motion == null) return;
            var info = motion;
            var uv = paint.GetVector(Window);
            int cel = 0;
            float crop = 1f;
            if (info.Cells > 1)
            {
                // Flipped walk strips use a different layout and pivot.
                if (uv.x <= 0 || Mathf.Abs(uv.x * info.SheetX - 1f) > .002f)
                {
                    Restore();
                    return;
                }
                crop = Mathf.Clamp(uv.y * info.SheetY, .05f, 1f);
                int x = Mathf.RoundToInt(uv.z * info.SheetX);
                int y = Mathf.RoundToInt((1 - uv.w - uv.y) * info.SheetY);
                cel = Mathf.Clamp(x + y * info.SheetX, 0, info.Cells - 1);
            }
            if (parts?.Atlas != null)
            {
                parts.Draw(cel, now, top, crop);
                if (filter.sharedMesh != parts.Mesh) filter.sharedMesh = parts.Mesh;
                // Keep the director's property block as the source of cues.
                // Only the render pass for this mesh samples the pieces atlas.
                paint.SetTexture(Map, parts.Atlas);
                paint.SetVector(Window, new Vector4(1, 1, 0, 0));
                paint.SetFloat(Crop, crop < .999f ? 1 : 0);
                paint.SetVector("_InkTexelSize", new Vector4(1f / parts.Atlas.width, 1f / parts.Atlas.height,
                    parts.Atlas.width, parts.Atlas.height));
                actor.SetPropertyBlock(paint, 0);
                partsVisible = true;
                return;
            }
            ClearParts();
            skin ??= new SceneMesh();
            skin.Draw(info, cel, now, top, crop);
            if (filter.sharedMesh != skin.Mesh) filter.sharedMesh = skin.Mesh;
        }

        private void ClearParts()
        {
            if (partsVisible && actor != null) actor.SetPropertyBlock(null, 0);
            partsVisible = false;
        }

        private void Restore()
        {
            ClearParts();
            if (filter != null && ((skin != null && filter.sharedMesh == skin.Mesh) ||
                                   (parts != null && filter.sharedMesh == parts.Mesh)))
                filter.sharedMesh = original;
        }

        private void OnDisable() => Restore();

        private void OnDestroy()
        {
            Restore();
            skin?.Dispose();
            parts?.Dispose();
        }
    }
}
