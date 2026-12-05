using System;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    internal sealed class StagePropCloud : IDisposable
    {
        private const int Rear = 0, Main = 1, FirstWisp = 2, WispCount = 6;
        private static readonly int TimeOffset = Shader.PropertyToID("_TimeOffset");
        private static readonly int LampLight = Shader.PropertyToID("_LampLight");
        private static readonly int Density = Shader.PropertyToID("_Density");
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int LayerIndex = Shader.PropertyToID("_LayerIndex");
        private static readonly int Drift = Shader.PropertyToID("_Drift");
        private static readonly int LifeFade = Shader.PropertyToID("_LifeFade");
        private static readonly int LastUpdate = Shader.PropertyToID("_LastUpdate");
        private readonly MeshRenderer[][] stations = new MeshRenderer[Rules.Positions][];
        private readonly Transform root;
        private readonly Material material;
        private readonly Mesh quad;
        private readonly MaterialPropertyBlock ink = new();
        private readonly DockSet dock;

        internal StagePropCloud(Transform parent, DockSet dock)
        {
            this.dock = dock;
            root = new GameObject("PropClouds").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("StagePropCloud");
            if (shader == null || !shader.isSupported) return;
            quad = MakeQuad();
            material = new Material(shader) { name = "Stage prop cloud" };
            if (dock != null) material.SetInt("_PortalTest", (int)CompareFunction.NotEqual);
        }

        internal static float LoadScale(int equipped) => equipped == 0 ? .80f : equipped <= 3 ? .95f : 1.08f;

        internal void Draw(int position, Vector3 center, Camera camera, float width, float height,
            int equipped, float lampLight, float visibility)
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
            ink.SetFloat(Visibility, visible ? visibility : 0);
            ink.SetFloat(LastUpdate, Time.time);
            var cloud = layers[Main].transform.parent;
            Vector3 eye = default;
            if (visible)
            {
                cloud.SetPositionAndRotation(center, camera.transform.rotation);
                cloud.localScale = new Vector3(width, height, 1);
                eye = cloud.InverseTransformPoint(camera.transform.position);
                Place(layers[Rear].transform, eye, 0, -.12f, .12f, 1.05f, .78f);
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
                if (visible && i >= FirstWisp)
                {
                    int wisp = i - FirstWisp;
                    float period = Mathf.Lerp(3.8f, 5.2f, wisp / (WispCount - 1f));
                    float life = Mathf.Repeat(time / period + wisp / (float)WispCount + position * .137f, 1);
                    fade = Mathf.Sin(life * Mathf.PI);
                    int pair = wisp / 2;
                    float track = pair / (WispCount / 2 - 1f);
                    float x = direction * Mathf.Lerp(.26f + .08f * track, .66f + .08f * track, life) +
                        .04f * Mathf.Sin(life * 5.2f + wisp);
                    float y = Mathf.Lerp(-.14f, -.02f, track) + Mathf.Lerp(.20f, .38f, track) * life +
                        .035f * Mathf.Cos(life * 4.1f + wisp);
                    float span = Mathf.Lerp(.24f, .42f, life);
                    float thickness = Mathf.Lerp(.20f, .14f, life);
                    // At its highest the wisp quad stays below the top edge of the bank quad.
                    Place(layer.transform, eye, x, y, -.10f, span, thickness);
                }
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
            Object.Destroy(material);
            Object.Destroy(quad);
        }
    }
}
