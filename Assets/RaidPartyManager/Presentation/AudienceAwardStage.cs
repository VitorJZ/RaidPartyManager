using System;
using System.Linq;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    // The travelling curtain is real scenery. Build the rostrum behind it after it has met at the seam.
    internal sealed class AudienceAwardStage : IDisposable
    {
        const int GroupSize = 4;
        const float ShowSeconds = 7.4f;
        readonly AudienceContest.Viewer[] winners;
        readonly GameObject set;
        readonly Material ink, scenery;
        readonly MaterialPropertyBlock paint = new();
        readonly Transform[] cast = new Transform[GroupSize], medals = new Transform[GroupSize];
        readonly Texture2D[] sheets = new Texture2D[GroupSize];
        readonly Label title, credits;
        readonly VisualElement caption;
        readonly Texture2D gold;
        readonly float startX;
        float elapsed;
        int page = -1;

        internal AudienceAwardStage(DockPlayhouse house, Camera camera, VisualElement overlay, AudienceContest.Viewer[] winners)
        {
            this.winners = winners;
            set = new GameObject("观众领奖台");
            set.transform.SetParent(house.transform, true);
            var deck = house.DeckBounds;
            float depth = Mathf.Max(house.DownstageLimit, deck.min.z) + 1.25f;
            set.transform.position = new Vector3(deck.center.x, deck.max.y + .015f, depth);
            float half = Mathf.Abs(camera.ViewportToWorldPoint(new Vector3(0, .5f, depth - camera.transform.position.z)).x - deck.center.x);
            float unit = Mathf.Min(half / 5f, 1.25f);
            set.transform.localScale = Vector3.Scale(set.transform.localScale, Vector3.one * unit);
            startX = -half / unit - 1.25f;
            ink = new Material(Resources.Load<Shader>("AudienceInk")) { renderQueue = 3100 };
            scenery = new Material(Resources.Load<Shader>("AwardScenery")) { renderQueue = 3060 };
            gold = Resources.Load<Texture2D>("Settlement/MedalGold");
            var cloth = Prop("聚光灯下的丝绒背幕", PrimitiveType.Quad, new Vector3(0, 4.5f, 3.5f),
                new Vector3(half / unit * 3.5f, 9, 1), new Color32(54, 87, 89, 255));
            var backdrop = cloth.GetComponent<MeshRenderer>();
            backdrop.sharedMaterial = scenery;
            backdrop.GetPropertyBlock(paint);
            paint.SetFloat("_Curtain", 1);
            backdrop.SetPropertyBlock(paint);
            var burgundy = new Color32(115, 40, 52, 255);
            var brass = new Color32(215, 162, 75, 255);

            // Three real treads let the actors climb from the wing onto the top, all on the same walking line.
            for (int i = 0; i < 3; i++)
            {
                float h = .22f * (i + 1), width = 7.1f - i * .85f, z = .03f + .12f * i;
                Prop("领奖台阶 " + (i + 1), PrimitiveType.Cube, new Vector3(0, h / 2, z),
                    new Vector3(width, h, 1.42f - i * .16f), burgundy);
                Prop("镶金踏沿", PrimitiveType.Cube, new Vector3(0, h - .026f, z),
                    new Vector3(width + .03f, .052f, 1.45f - i * .16f), brass);
            }
            var laurel = Resources.Load<Texture2D>("Settlement/Laurel");
            var pennant = Resources.Load<Texture2D>("Settlement/PennantAlly");
            foreach (int side in new[] { -1, 1 })
            {
                float x = 4.2f * side;
                Prop("颁奖旗杆", PrimitiveType.Cube, new Vector3(x, 1.72f, 1.2f), new Vector3(.07f, 3.44f, .07f), brass);
                Prop("庆典垂旗", PrimitiveType.Quad, new Vector3(x - side * .42f, 2.64f, 1.1f), new Vector3(.86f, 1.58f, 1), Color.white, pennant);
            }
            Prop("舞台荣誉章", PrimitiveType.Quad, new Vector3(0, 3.18f, 2f), new Vector3(1.85f, 1.45f, 1), Color.white, laurel);
            for (int i = 0; i < Mathf.Min(GroupSize, winners.Length); i++)
            {
                cast[i] = Prop("获奖观众", PrimitiveType.Quad, Vector3.zero, Vector3.one, Color.white);
                medals[i] = Prop("颁发金章", PrimitiveType.Quad, Vector3.zero, Vector3.one * .42f, Color.white, gold);
            }

            caption = new VisualElement { name = "audience-award-caption", pickingMode = PickingMode.Ignore };
            caption.style.position = Position.Absolute;
            caption.style.left = caption.style.right = 0;
            caption.style.top = Length.Percent(14);
            caption.style.alignItems = Align.Center;
            overlay.Add(caption);
            title = PrototypeStyle.Text(winners.Length == 1 ? "剧场竞猜冠军" : "剧场竞猜 · 并列冠军", 28, PrototypeStyle.Accent);
            credits = PrototypeStyle.Text("", 18);
            foreach (var label in new[] { title, credits })
            {
                label.enableRichText = false;
                label.pickingMode = PickingMode.Ignore;
                label.style.unityTextOutlineColor = new Color(.12f, .065f, .045f);
                label.style.unityTextOutlineWidth = 1.4f;
                caption.Add(label);
            }
            Tick(0, 0);
        }

        Transform Prop(string name, PrimitiveType form, Vector3 at, Vector3 size, Color color, Texture texture = null)
        {
            var obj = GameObject.CreatePrimitive(form);
            obj.name = name;
            var collider = obj.GetComponent<Collider>();
            collider.enabled = false;
            Object.Destroy(collider);
            obj.transform.SetParent(set.transform, false);
            obj.transform.localPosition = at;
            obj.transform.localScale = size;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = form == PrimitiveType.Cube ? scenery : ink;
            paint.Clear();
            paint.SetColor("_Color", color);
            paint.SetTexture("_MainTex", texture != null ? texture : Texture2D.whiteTexture);
            renderer.SetPropertyBlock(paint);
            return obj.transform;
        }

        internal bool Tick(float delta, float curtain)
        {
            elapsed += delta;
            int group = (int)(elapsed / ShowSeconds), first = group * GroupSize;
            if (first >= winners.Length) return true;
            if (page != group)
            {
                page = group;
                for (int i = 0; i < cast.Length && cast[i] != null; i++)
                {
                    bool visible = first + i < winners.Length;
                    cast[i].gameObject.SetActive(visible);
                    medals[i].gameObject.SetActive(false);
                    if (!visible) continue;
                    var winner = winners[first + i];
                    cast[i].name = "领奖 · " + winner.Name;
                    sheets[i] = Resources.Load<Texture2D>("Audience/" + winner.Avatar);
                }
                credits.text = string.Join("、", winners.Skip(first).Take(GroupSize).Select(w => w.Name)) +
                    "   ·   " + winners[first].Prizes.ToString("N0") + " 彩币";
            }
            float at = elapsed - group * ShowSeconds;
            int count = Mathf.Min(GroupSize, winners.Length - first);
            caption.style.opacity = Mathf.InverseLerp(.66f, 1, curtain);
            for (int i = 0; i < count; i++)
            {
                float time = Mathf.Max(0, at - .38f - i * .22f);
                float target = (count - 1 - 2 * i) * .68f;
                float x = Mathf.Lerp(startX, target, Mathf.SmoothStep(0, 1, Mathf.Clamp01(time / 3.05f)));
                float feet = 0;
                for (int step = 0; step < 3; step++)
                    feet += .22f * Mathf.InverseLerp(-3.62f + step * .425f, -3.48f + step * .425f, x);
                float receivedAt = time - 3.05f;
                bool receiving = receivedAt >= 0;
                // The first three atlas rows are seated busts. Plant the feet in a full-body passing pose and bow.
                int frame = receiving ? 13 : 12 + (int)(time * 6) % 4;
                float bow = Mathf.Sin(Mathf.PI * Mathf.Clamp01(receivedAt / 1.2f));
                var pose = Quaternion.Euler(0, 0, -8f * bow);
                cast[i].localRotation = pose;
                cast[i].localPosition = new Vector3(x, feet, .02f + i * .01f) + pose * Vector3.up;
                cast[i].localScale = new Vector3(-2f, 2f, 1);
                paint.Clear();
                paint.SetColor("_Color", Color.white);
                if (sheets[i] != null) paint.SetTexture("_MainTex", sheets[i]);
                paint.SetVector("_MainTex_ST", new Vector4(.25f, .25f, frame % 4 * .25f, (3 - frame / 4) * .25f));
                cast[i].GetComponent<MeshRenderer>().SetPropertyBlock(paint);
                if (receiving && !medals[i].gameObject.activeSelf)
                {
                    medals[i].gameObject.SetActive(true);
                    if (i == 0) GameAudio.Play(SoundCue.RewardGold, .65f);
                }
                float pin = Mathf.SmoothStep(0, 1, Mathf.Clamp01(receivedAt / 1.1f));
                medals[i].localPosition = new Vector3(x + Mathf.Lerp(.62f, .13f, pin),
                    feet + Mathf.Lerp(2.16f, 1.30f, pin), -.14f);
                medals[i].localScale = Vector3.one * Mathf.Lerp(.45f, .32f, pin);
            }
            return false;
        }

        public void Dispose()
        {
            caption.RemoveFromHierarchy();
            Object.Destroy(set);
            Object.Destroy(ink);
            Object.Destroy(scenery);
        }
    }
}
