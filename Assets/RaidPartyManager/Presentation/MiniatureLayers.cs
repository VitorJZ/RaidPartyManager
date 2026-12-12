using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RaidPartyManager.Presentation
{
    // Painted cut-outs in world space. They travel with the scenery and are never
    // attached to the camera or hit-testable. Stage light and stencil come from the set.
    internal sealed class MiniatureLayers : MonoBehaviour
    {
        private MaterialPropertyBlock ink;
        private Material paint;
        // The scene loader can unload a texture held only by a property block.
        // Keep native material references until the set leaves the stage.
        private readonly Dictionary<Texture2D, Material> prints = new();
        private Mesh quad;
        private DockSet set;
        private Transform vessel, sail, wake, largeGear, smallGear, mist;
        private readonly List<Transform> lamps = new();
        private readonly List<Transform> leaves = new();
        private int firstOrder;
        private float started;

        internal static MiniatureLayers Create(MeshRenderer cloth, string place, DockSet dressing)
        {
            var root = new GameObject("Miniature scenery");
            root.transform.SetParent(cloth.transform.parent, false);
            var layers = root.AddComponent<MiniatureLayers>();
            layers.Build(cloth, place, dressing);
            return layers;
        }

        private void Build(MeshRenderer cloth, string place, DockSet dressing)
        {
            set = dressing;
            started = Time.unscaledTime;
            ink = new MaterialPropertyBlock();
            quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            paint = new Material(cloth.sharedMaterial);
            // Depth-test the moving cutouts against the opaque service sets. Battles
            // sort transparent sheets by order, with the sky at -100 and ship at -72.
            if (paint.HasProperty("_DepthWrite"))
            {
                paint.renderQueue = (int)RenderQueue.Transparent - 20;
                paint.SetInt("_DepthWrite", 0);
                paint.SetFloat("_Surface", 9); // ServiceStage.PaperProp
                paint.SetFloat("_MiniaturePainted", 1);
            }
            else firstOrder = -96;

            bool harbour = place is "Harbour" or "Town" or "Camp" or "Alley" or "SailLoft" or
                "Pavilion" or "TrialGate" or "01-MistboundDocks" or "EnemyBlockadeAdmiral";
            bool machinery = place is "Terminus" or "Furnace" or "Meridian" or "Foundry" or
                "07-ClockworkRuinedCapital" or "EnemyAstralGovernor" or "EnemyCrucibleRegent" or "EnemyRoyalEngine";
            bool red = place is "HuntingGround" or "12-BloodMoonHuntingGrounds" or "EnemyRedEyeWolf" or
                "EnemyThornBear" or "EnemySilkMother" or "EnemyMoonBat" or "EnemyHeadlessRider" or
                "EnemyTwinHunter" or "EnemyBloodProphet" or "EnemyRedMoonKing";
            bool cemetery = place is "GraveyardSky" or "04-WhisperingGraveyard" or "MourningSquare" or
                "WatchCloister" or "YewPath" or "EnemyNamelessKing" or "EnemySepulchralMatron";

            if (harbour)
            {
                vessel = Joint("Harbour skiff", Vector3.zero);
                Part("Hull", vessel, new Vector3(0, .62f, 0), 1.72f, 1.42f, 1);
                sail = Part("Sail", vessel, new Vector3(.14f, 1.13f, -.02f), 1.05f, .92f, 2);
                wake = Part("Wake", transform, Vector3.zero, 2.05f, .35f, 3, .88f);
            }
            if (machinery)
            {
                largeGear = Part("Gear", transform, new Vector3(-6.25f, 3.07f, 3.6f), 2.14f, 2.14f, 1);
                smallGear = Part("Pinion", transform, new Vector3(-4.82f, 2.43f, 3.58f), 1.40f, 1.40f, 2);
            }
            if (red || cemetery || harbour || place == "EnemyDrownedLanternRay")
            {
                mist = Part("Mist", transform, Vector3.zero, 8.9f, 1.18f, 4, harbour ? .14f : .25f);
                if (!harbour)
                    for (int i = 0; i < 8; i++)
                    {
                        float size = .13f + (i % 3) * .043f;
                        leaves.Add(Part(red || i % 3 == 1 ? "Maple" : "Leaf", transform,
                            Vector3.zero, size, size, 6, .90f));
                    }
            }
            if ((!red || place == "HuntingGround") && !machinery)
            {
                string lamp = cemetery || place == "EnemyDrownedLanternRay" ? "SpiritLamp" : "Lamp";
                bool town = place is "Town" or "HuntingGround" or "MourningSquare";
                Hang(lamp, town ? -3.36f : -5.35f, 2.28f);
                Hang(lamp, town ? 3.36f : 5.55f, 2.71f);
            }
            LateUpdate();
        }

        private Transform Joint(string label, Vector3 position)
        {
            var joint = new GameObject(label).transform;
            joint.SetParent(transform, false);
            joint.localPosition = position;
            return joint;
        }

        private void Hang(string lamp, float x, float length)
        {
            var suspension = Joint("Pendulum", new Vector3(x, 7.1f, .93f));
            lamps.Add(suspension);
            Part(null, suspension, Vector3.down * (length * .5f), .034f, length, 7);
            Part(lamp, suspension, Vector3.down * (length + .44f), .84f, 1.08f, 8);
        }

        private Transform Part(string key, Transform parent, Vector3 at, float width, float height, int order, float opacity = 1)
        {
            var artwork = key == null ? Texture2D.whiteTexture : Resources.Load<Texture2D>("Miniatures/Motion/" + key);
            var sheet = new GameObject(key ?? "Cord", typeof(MeshFilter), typeof(MeshRenderer));
            sheet.transform.SetParent(parent, false);
            sheet.transform.localPosition = at;
            sheet.transform.localScale = new Vector3(width, height, 1);
            sheet.GetComponent<MeshFilter>().sharedMesh = quad;
            var renderer = sheet.GetComponent<MeshRenderer>();
            if (!prints.TryGetValue(artwork, out var material))
            {
                material = new Material(paint) { mainTexture = artwork };
                prints.Add(artwork, material);
            }
            renderer.sharedMaterial = material;
            renderer.sortingOrder = firstOrder + order;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            ink.Clear();
            ink.SetTexture("_MainTex", artwork);
            ink.SetVector("_MainTex_ST", new Vector4(1, 1, 0, 0));
            ink.SetColor("_Color", key == null ? new Color32(89, 49, 24, 255) : new Color(1, 1, 1, opacity));
            renderer.SetPropertyBlock(ink);
            // Disable loose leaves and rigging together when the turntable folds.
            set?.Atmosphere.Add(renderer);
            return sheet.transform;
        }

        private void LateUpdate()
        {
            float t = Time.unscaledTime - started;
            if (vessel != null)
            {
                float x = Mathf.Repeat(6.7f + t * .71f, 20) - 10;
                float heave = Mathf.Sin(2.38f * t);
                vessel.localPosition = new Vector3(-x, 1.43f + .065f * heave, 1.96f);
                vessel.localRotation = Quaternion.Euler(0, 0, 3 * Mathf.Cos(2.38f * t));
                sail.localRotation = Quaternion.Euler(0, 12 * Mathf.Sin(2.53f * t), 4 * Mathf.Sin(t * 1.84f));
                wake.localPosition = new Vector3(.23f - x, 1.40f + .032f * Mathf.Sin(t * 2.38f - .8f), 1.91f);
                wake.localScale = new Vector3(2.15f + .18f * Mathf.Sin(3.3f * t), .36f - .05f * heave, 1);
            }
            if (largeGear != null)
            {
                largeGear.localRotation = Quaternion.Euler(0, 0, 15 * t);
                smallGear.localRotation = Quaternion.Euler(0, 0, 22.5f - 22.5f * t);
            }
            if (mist != null)
                mist.localPosition = new Vector3(5 * Mathf.Sin(.135f * t), 1.20f + .15f * Mathf.Cos(t * .54f), 1.85f);
            for (int i = 0; i < lamps.Count; i++)
            {
                float phase = i * 1.82f + t * (i == 0 ? 1.86f : 1.68f);
                lamps[i].localRotation = Quaternion.Euler(0, 0, 5.8f * Mathf.Sin(phase) + 1.6f * Mathf.Sin(phase * .38f));
            }
            for (int i = 0; i < leaves.Count; i++)
            {
                float fall = Mathf.Repeat(i * .369f + t * (.098f + .011f * (i % 4)), 1);
                float wind = t * 2 + i * 7;
                float x = -7.75f + 1.99f * i + 1.52f * fall + .53f * Mathf.Sin(wind);
                leaves[i].localPosition = new Vector3(x, 7.48f - 7.40f * fall, 1.8f + (i % 3) * .89f);
                leaves[i].localRotation = Quaternion.Euler(0, 65 * Mathf.Sin(wind), 165 * fall + 64 * Mathf.Cos(wind));
                float size = (.13f + (i % 3) * .043f) * Mathf.Clamp01(12 * (1 - fall));
                leaves[i].localScale = new Vector3(size, size, 1);
            }
        }

        private void OnDestroy()
        {
            foreach (var material in prints.Values) Destroy(material);
            if (paint != null) Destroy(paint);
        }
    }
}
