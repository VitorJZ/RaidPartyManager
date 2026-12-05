using System;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    internal sealed class StagePropCloud : IDisposable
    {
        private const int LayerCount = 3;
        private static readonly int TimeOffset = Shader.PropertyToID("_TimeOffset");
        private static readonly int LampLight = Shader.PropertyToID("_LampLight");
        private static readonly int Density = Shader.PropertyToID("_Density");
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int LayerIndex = Shader.PropertyToID("_LayerIndex");
        private static readonly int LastUpdate = Shader.PropertyToID("_LastUpdate");
        private static readonly int PortalTest = Shader.PropertyToID("_PortalTest");
        private static readonly string[] LayerNames = { "Rear", "Main", "Front" };
        private readonly MeshRenderer[][] stations = new MeshRenderer[Rules.Positions][];
        private readonly Transform root;
        private readonly Shader shader;
        private readonly Mesh mesh;
        private readonly DockSet dock;

        internal StagePropCloud(Transform parent, DockSet dock)
        {
            this.dock = dock;
            root = new GameObject("PropClouds").transform;
            root.SetParent(parent, false);
            shader = Resources.Load<Shader>("StagePropCloud");
            mesh = BattleStage.MakeSheet(1, 1);
            mesh.name = "Stage prop cloud quad";
            // Include the shader's dispersal in camera culling.
            mesh.bounds = new Bounds(new Vector3(0, .5f, 0), new Vector3(3.2f, 3.6f, .1f));
        }

        internal void Draw(int position, Vector3 foot, Vector3 across, Vector3 up, Camera camera,
            int equipped, float lampLight, float visibility)
        {
            if (shader == null) return;
            var layers = stations[position - 1];
            if (layers == null)
            {
                if (visibility <= 0) return;
                layers = stations[position - 1] = CreateLayers(position);
            }

            float density = equipped == 0 ? .35f : equipped <= 3 ? .85f : 1;
            var eye = camera.transform.position;
            var sightline = foot - eye;
            float distance = Vector3.Dot(sightline, camera.transform.forward);
            float width = across.magnitude, height = up.magnitude;
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = layers[i];
                var ink = layer.sharedMaterial;
                ink.SetFloat(LampLight, lampLight);
                ink.SetFloat(Density, density);
                ink.SetFloat(Visibility, visibility);
                ink.SetFloat(LastUpdate, Time.time);
                layer.enabled = visibility > 0;
                if (!layer.enabled) continue;

                // Keep the three veils overlapping in the resting lens while giving each real depth.
                float order = i - 1;
                float depthScale = 1 - order * .24f / distance;
                Vector3 mark = eye + depthScale * (sightline - order * (.05f * across + .09f * up));
                layer.transform.SetPositionAndRotation(mark, camera.transform.rotation);
                layer.transform.localScale = new Vector3(width * (1 - .06f * order) * depthScale,
                    height * (1 - .22f * order) * depthScale, 1);
            }
        }

        private MeshRenderer[] CreateLayers(int position)
        {
            var cloud = new GameObject($"PropCloud-{position}").transform;
            cloud.SetParent(root, false);
            var layers = new MeshRenderer[LayerCount];
            for (int i = 0; i < layers.Length; i++)
            {
                var layer = new GameObject(LayerNames[i], typeof(MeshFilter), typeof(MeshRenderer));
                layer.transform.SetParent(cloud, false);
                layer.GetComponent<MeshFilter>().sharedMesh = mesh;
                var ink = new Material(shader) { name = $"Prop cloud {position} {LayerNames[i]}" };
                ink.SetFloat(TimeOffset, position * 2.37f);
                ink.SetFloat(LayerIndex, i);
                if (dock != null) ink.SetInt(PortalTest, (int)CompareFunction.NotEqual);

                MeshRenderer renderer = layer.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = ink;
                renderer.sortingOrder = -5 + i;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                dock?.Atmosphere.Add(renderer);
                layers[i] = renderer;
            }
            return layers;
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            foreach (var layers in stations)
            {
                if (layers == null) continue;
                foreach (var renderer in layers)
                {
                    dock?.Atmosphere.Remove(renderer);
                    Object.Destroy(renderer.sharedMaterial);
                }
            }
            Object.Destroy(root.gameObject);
            Object.Destroy(mesh);
        }
    }
}
