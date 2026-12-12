using System;
using System.Collections.Generic;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    internal sealed class StagePropCloud : IDisposable
    {
        private const int Rear = 0, Main = 1, FirstWisp = 2, WispCount = 6;
        private const float RearWidth = 1.04f, RearHeight = .86f;
        private static readonly int Aspect = Shader.PropertyToID("_Aspect");
        private static readonly int Pose = Shader.PropertyToID("_Pose");
        private static readonly int GearSpan = Shader.PropertyToID("_GearSpan");
        private static readonly int TimeOffset = Shader.PropertyToID("_TimeOffset");
        private static readonly int LampLight = Shader.PropertyToID("_LampLight");
        private static readonly int Density = Shader.PropertyToID("_Density");
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int LayerIndex = Shader.PropertyToID("_LayerIndex");
        private static readonly int Drift = Shader.PropertyToID("_Drift");
        private static readonly int LifeFade = Shader.PropertyToID("_LifeFade");
        private static readonly int LastUpdate = Shader.PropertyToID("_LastUpdate");
        private readonly MeshRenderer[][] stations = new MeshRenderer[Rules.Positions][];
        private readonly Transform root, propRoot;
        private readonly Material material, propMaterial;
        private readonly Dictionary<VisualElement, (VisualElement Art, MeshRenderer Ink)> props = new();
        private readonly MaterialPropertyBlock propInk = new();
        private readonly Mesh quad;
        private readonly MaterialPropertyBlock ink = new();
        private readonly DockSet dock;

        internal StagePropCloud(Transform parent, DockSet dock)
        {
            this.dock = dock;
            propRoot = new GameObject("StageEquipment").transform;
            propRoot.SetParent(parent, false);
            root = new GameObject("PropClouds").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("StagePropCloud");
            if (shader == null || !shader.isSupported) return;
            quad = MakeQuad();
            material = new Material(shader) { name = "Stage prop cloud" };
            if (dock != null) material.SetInt("_PortalTest", (int)CompareFunction.NotEqual);
            var propShader = Resources.Load<Shader>("StageEquipment");
            if (propShader == null || !propShader.isSupported) return;
            propMaterial = new Material(propShader) { name = "Stage equipment" };
            if (dock != null) propMaterial.SetInt("_PortalTest", (int)CompareFunction.NotEqual);
        }

        // The original slot still handles hovering and layout. Draw its paint once,
        // in front of the mist but behind the audience, including the quality plate and seal.
        internal bool Mount(VisualElement tile, VisualElement art, Image image, bool disabled)
        {
            if (propMaterial == null || (image != null && image.image == null)) return false;
            art.style.opacity = 0;
            tile.RegisterCallback<AttachToPanelEvent>(_ =>
            {
                if (root == null || props.ContainsKey(tile)) return;
                var obj = new GameObject(tile.name, typeof(MeshFilter), typeof(MeshRenderer));
                obj.transform.SetParent(propRoot, false);
                obj.GetComponent<MeshFilter>().sharedMesh = quad;
                var renderer = obj.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = propMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = false;
                propInk.Clear();
                propInk.SetFloat("_Empty", image == null ? 1 : 0);
                propInk.SetFloat("_Sealed", disabled ? 1 : 0);
                if (image != null)
                {
                    propInk.SetTexture("_MainTex", image.image);
                    var plate = image.style.backgroundImage.value.texture;
                    if (plate != null) propInk.SetTexture("_Plate", plate);
                    propInk.SetFloat("_HasPlate", plate != null ? 1 : 0);
                    propInk.SetFloat("_ImageAspect", (float)image.image.width / image.image.height);
                }
                renderer.SetPropertyBlock(propInk);
                dock?.Atmosphere.Add(renderer);
                props.Add(tile, (art, renderer));
            });
            tile.RegisterCallback<DetachFromPanelEvent>(_ =>
            {
                if (!props.Remove(tile, out var prop)) return;
                dock?.Atmosphere.Remove(prop.Ink);
                prop.Ink.enabled = false;
                Object.Destroy(prop.Ink.gameObject);
            });
            return true;
        }

        internal void DrawProps(VisualElement slots, Camera camera, Rect screen, float depth, float visibility,
            float light, int position, VisualElement hoveredTile)
        {
            for (int i = 0; i < slots.childCount; i++)
            {
                if (!props.TryGetValue(slots[i], out var prop)) continue;
                var renderer = prop.Ink;
                var bounds = prop.Art.worldBound;
                renderer.enabled = visibility > 0 && bounds.width > 0 && bounds.height > 0 && prop.Art.visible;
                if (!renderer.enabled) continue;
                Vector3 Project(Vector2 point) => camera.ViewportToWorldPoint(new Vector3(
                    (point.x - screen.xMin) / screen.width, (screen.yMax - point.y) / screen.height, depth));
                var center = Project(bounds.center);
                var size = Project(bounds.max) - Project(bounds.min);
                renderer.transform.SetPositionAndRotation(center, camera.transform.rotation);
                renderer.transform.localScale = new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), 1);
                renderer.sortingOrder = i < 3 ? -1 : -2;
                renderer.GetPropertyBlock(propInk);
                // Keep the hit target and the shadow stationary. The artwork settles while inspected.
                float phase = position * 2.37f + i * 1.83f;
                float time = Time.unscaledTime;
                float hover = Mathf.MoveTowards(propInk.GetVector(Pose).w,
                    slots[i] == hoveredTile ? 1 : 0, Time.unscaledDeltaTime * 6);
                float motion = (1 - hover) * (slots.childCount > 3 ? .67f : 1);
                float lift = .075f * motion * Mathf.Sin(time * 2.05f + phase);
                float roll = .082f * motion * Mathf.Sin(time * 1.42f + phase + .7f);
                propInk.SetVector(Pose, new Vector4(lift, roll, phase, hover));
                propInk.SetFloat(LampLight, light);
                propInk.SetFloat(Visibility, visibility);
                propInk.SetFloat(LastUpdate, Time.time);
                renderer.SetPropertyBlock(propInk);
            }
        }

        // Use the stationary slots, not the bobbing artwork. The shader measures both axes
        // in half-heights so the mist rolls around the end items without stretching.
        internal static Vector4 PropSpan(VisualElement slots, Vector2 origin, float height)
        {
            var min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            var max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < slots.childCount; i++)
            {
                var slot = slots[i];
                if (slot.ClassListContains("equipment-slot-empty") || !(slot.worldBound.width > 0)) continue;
                min = Vector2.Min(min, slot.worldBound.min);
                max = Vector2.Max(max, slot.worldBound.max);
            }
            if (min.x > max.x) return default;
            var center = min + max - 2 * origin;
            return new Vector4(center.x, -center.y, max.x - min.x, max.y - min.y) / height;
        }

        internal void Draw(int position, Vector3 center, Camera camera, float width, float height,
            int equipped, float lampLight, float visibility, Vector4 propSpan = default)
        {
            if (material == null) return;
            bool visible = visibility > 0;
            var layers = stations[position - 1];
            if (layers == null)
            {
                if (!visible) return;
                layers = stations[position - 1] = CreateLayers(position);
            }

            float density = equipped == 0 ? .78f : equipped <= 3 ? .90f : .95f;
            ink.SetFloat(LampLight, lampLight);
            ink.SetFloat(Density, density);
            ink.SetVector(GearSpan, propSpan);
            ink.SetFloat(Visibility, visible ? visibility : 0);
            ink.SetFloat(LastUpdate, Time.time);
            var cloud = layers[Main].transform.parent;
            float bankAspect = width / Mathf.Max(1e-4f, height);
            Vector3 eye = default;
            if (visible)
            {
                cloud.SetPositionAndRotation(center, camera.transform.rotation);
                cloud.localScale = new Vector3(width, height, 1);
                eye = cloud.InverseTransformPoint(camera.transform.position);
                Place(layers[Rear].transform, eye, 0, -.12f, .12f, RearWidth, RearHeight);
                Place(layers[Main].transform, eye, 0, 0, 0, 1, 1);
            }

            float time = Time.unscaledTime;
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                ink.SetFloat(TimeOffset, position * 4.13f + i * 2.37f);
                ink.SetFloat(LayerIndex, Mathf.Min(i, FirstWisp));
                float direction = i % 2 == 0 ? -1 : 1;
                float fade = 1;
                float aspect = i == Rear ? bankAspect * (RearWidth / RearHeight) : bankAspect;
                if (visible && i >= FirstWisp)
                {
                    int wisp = i - FirstWisp;
                    float period = Mathf.Lerp(3.8f, 5.2f, wisp / (WispCount - 1f));
                    float life = Mathf.Repeat(time / period + wisp / (float)WispCount + position * .137f, 1);
                    fade = Mathf.Sin(life * Mathf.PI);
                    int pair = wisp / 2;
                    float track = pair / (WispCount / 2 - 1f);
                    float x = direction * Mathf.Lerp(.21f + .05f * track, .53f + .06f * track, life) +
                        .035f * Mathf.Sin(life * 4.8f + wisp);
                    float y = Mathf.Lerp(-.14f, -.04f, track) + Mathf.Lerp(.18f, .32f, track) * life +
                        .03f * Mathf.Cos(life * 3.9f + wisp);
                    float wispAspect = Mathf.Lerp(1.68f, 2.04f, life);
                    float thickness = Mathf.Lerp(.43f, .30f, life);
                    float span = thickness * wispAspect / bankAspect;
                    // At its highest the wisp quad stays below the top edge of the bank quad.
                    Place(layer.transform, eye, x, y, -.10f, span, thickness);
                    aspect = wispAspect;
                }
                ink.SetFloat(Aspect, aspect);
                ink.SetFloat(Drift, direction);
                ink.SetFloat(LifeFade, fade);
                layer.SetPropertyBlock(ink);
                layer.enabled = visible;
            }
        }

        private static void Place(Transform layer, Vector3 eye, float x, float y, float depth, float width, float height)
        {
            // Keep the screen-space mark and size when separating the camera-facing layers in depth.
            float perspective = 1 - depth / eye.z;
            layer.localPosition = new Vector3(eye.x + (x - eye.x) * perspective, eye.y + (y - eye.y) * perspective, depth);
            layer.localScale = new Vector3(width * perspective, height * perspective, 1);
        }

        private MeshRenderer[] CreateLayers(int position)
        {
            var cloud = new GameObject($"PropCloud-{position}").transform;
            cloud.SetParent(root, false);
            var group = new MeshRenderer[FirstWisp + WispCount];
            for (int i = 0; i < group.Length; i++)
            {
                string name = i == Rear ? "RearMist" : i == Main ? "MainBank" : $"Wisp-{i - FirstWisp + 1:00}";
                var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
                child.transform.SetParent(cloud, false);
                child.GetComponent<MeshFilter>().sharedMesh = quad;
                var renderer = child.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingOrder = -5 + Mathf.Min(i, FirstWisp);
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                dock?.Atmosphere.Add(renderer);
                group[i] = renderer;
            }
            return group;
        }

        private static Mesh MakeQuad()
        {
            var mesh = new Mesh
            {
                name = "Stage cloud quad",
                vertices = new Vector3[]
                {
                    new(-.5f, -.5f, 0), new(.5f, -.5f, 0), new(-.5f, .5f, 0), new(.5f, .5f, 0)
                },
                uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one },
                triangles = new[] { 0, 2, 1, 1, 2, 3 }
            };
            // Include the vertex displacement used by travelling dock snapshots.
            mesh.bounds = new Bounds(new Vector3(0, .32f, 0), new Vector3(4, 2.6f, .1f));
            return mesh;
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            foreach (var group in stations)
            {
                if (group == null) continue;
                foreach (var renderer in group) dock?.Atmosphere.Remove(renderer);
            }
            Object.Destroy(root.gameObject);
            foreach (var prop in props.Values) dock?.Atmosphere.Remove(prop.Ink);
            props.Clear();
            propRoot.gameObject.SetActive(false);
            Object.Destroy(propRoot.gameObject);
            Object.Destroy(propMaterial);
            Object.Destroy(material);
            Object.Destroy(quad);
        }
    }
}
