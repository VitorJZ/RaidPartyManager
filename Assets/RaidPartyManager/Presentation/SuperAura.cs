using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace RaidPartyManager.Presentation
{
    internal sealed class SuperAura : MonoBehaviour
    {
        private const int Count = 4;
        private static readonly Dictionary<string, Sprite> sprites = new();
        private readonly SpriteRenderer[] motes = new SpriteRenderer[Count];
        private MeshRenderer owner;
        private Sprite original, miniature;
        private string artwork;
        private Vector3 centre;
        private int motif;

        private static Texture2D Load(string id) => Resources.Load<Texture2D>("SuperTraining/" + id);

        internal static void Set(MeshRenderer body, string id)
        {
            var effect = body.GetComponent<SuperAura>();
            if (id == null)
            {
                if (effect != null)
                {
                    effect.artwork = null;
                    effect.enabled = false;
                    foreach (var mote in effect.motes) if (mote != null) mote.enabled = false;
                }
                return;
            }
            if (effect == null) effect = body.gameObject.AddComponent<SuperAura>();
            effect.centre = body.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            if (effect.artwork == id) return;
            if (!sprites.TryGetValue(id, out var sprite))
            {
                var texture = Load(id);
                if (texture == null) return;
                sprite = Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), Vector2.one * .5f, texture.width);
                sprites.Add(id, sprite);
            }
            effect.owner = body;
            effect.artwork = id;
            effect.motif = Motif(id);
            for (int i = 0; i < Count; i++)
            {
                if (effect.motes[i] == null)
                {
                    var child = new GameObject("超级粒子 " + (i + 1));
                    child.layer = body.gameObject.layer;
                    child.transform.SetParent(body.transform, false);
                    effect.motes[i] = child.AddComponent<SpriteRenderer>();
                }
            }
            effect.original = sprite;
            if (effect.enabled) effect.RefreshInk();
            else effect.enabled = true;
        }

        private void OnEnable()
        {
            ChildrenMode.Changed += RefreshInk;
            RefreshInk();
        }

        private void OnDisable()
        {
            ChildrenMode.Changed -= RefreshInk;
            if (miniature != null) Destroy(miniature);
            miniature = null;
        }

        private void RefreshInk()
        {
            if (original == null) return;
            // Only original sprites belong in the global cache. The miniature textures live for one scene.
            if (miniature != null) Destroy(miniature);
            var ink = MiniatureInk.Paint(original.texture);
            miniature = ink == original.texture ? null :
                Sprite.Create(ink, original.rect, Vector2.one * .5f, original.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            foreach (var mote in motes)
                if (mote != null) mote.sprite = miniature != null ? miniature : original;
        }

        private static int Motif(string id)
        {
            int seed = 0;
            foreach (char c in id) seed = (seed * 31 + c) % 997;
            return seed;
        }

        private static Vector3 Motion(int motif, int i, float time, out float glow)
        {
            float cycle = Mathf.Repeat(time * (.21f + motif % 7 * .019f) + (float)i / Count, 1);
            float angle = cycle * 2 * Mathf.PI;
            glow = Mathf.Sin(Mathf.PI * cycle);
            float side = i % 2 == 0 ? -1 : 1;
            return (motif % 3) switch
            {
                0 => new Vector3(.33f * Mathf.Cos(angle), .35f * Mathf.Sin(angle), 0),
                1 => new Vector3(side * (.22f + .09f * Mathf.Sin(angle)), .76f * (cycle - .5f), 0),
                _ => new Vector3(side * (.16f + .22f * cycle), .30f * Mathf.Sin(angle + i), 0)
            };
        }

        private void LateUpdate()
        {
            for (int i = 0; i < Count; i++)
            {
                var mote = motes[i];
                if (mote == null) continue;
                mote.enabled = owner.enabled;
                if (!mote.enabled) continue;
                var motion = Motion(motif, i, Time.unscaledTime, out float glow);
                mote.transform.localPosition = centre + motion + Vector3.back * .025f;
                mote.transform.localScale = Vector3.one * (.075f + .065f * glow);
                mote.sortingLayerID = owner.sortingLayerID;
                mote.sortingOrder = owner.sortingOrder + 1;
                mote.color = new Color(1, 1, 1, .82f * glow);
            }
        }

        internal static Image Preview(string id)
        {
            var texture = Load(id);
            if (texture == null) return null;
            var icon = new Image { image = texture, pickingMode = PickingMode.Ignore };
            icon.style.height = icon.style.width = 48;
            icon.style.alignSelf = Align.Center;
            return ChildrenInterface.Icon(icon);
        }

        internal static void Overlay(VisualElement parent, string id)
        {
            var texture = Load(id);
            if (texture == null) return;
            int motif = Motif(id);
            for (int i = 0; i < Count; i++)
            {
                int index = i;
                var icon = new Image { image = texture, pickingMode = PickingMode.Ignore };
                icon.style.position = Position.Absolute;
                icon.style.width = icon.style.height = Length.Percent(12);
                parent.Add(ChildrenInterface.Icon(icon));
                icon.schedule.Execute(() =>
                {
                    var offset = Motion(motif, index, Time.unscaledTime, out float glow);
                    icon.style.left = Length.Percent(44 + 100 * offset.x);
                    icon.style.top = Length.Percent(44 - 100 * offset.y);
                    icon.style.opacity = glow * .82f;
                }).Every(40);
            }
        }
    }
}
