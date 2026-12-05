using System;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    internal sealed class StagePropCloud : IDisposable
    {
        private readonly struct Puff
        {
            internal readonly Vector3 Center, Size;
            internal readonly int Layer;

            internal Puff(int layer, float x, float y, float z, float width, float height, float depth)
            {
                Layer = layer;
                Center = new Vector3(x, y, z);
                Size = new Vector3(width, height, depth);
            }
        }

        private static readonly Puff[] Puffs =
        {
            // Rear bank, broad and low.
            new(0, -.34f, -.15f, .33f, .32f, .43f, .56f),
            new(0, -.13f, -.22f, .35f, .43f, .48f, .68f),
            new(0,  .12f, -.23f, .30f, .40f, .49f, .63f),
            new(0,  .34f, -.16f, .28f, .30f, .42f, .50f),
            // Five overlapping globes form the arched body.
            new(1, -.28f,  .00f, .03f, .37f, .53f, .60f),
            new(1, -.15f,  .10f, .04f, .37f, .64f, .64f),
            new(1,  .03f,  .12f, .00f, .42f, .72f, .69f),
            new(1,  .23f,  .04f, .02f, .37f, .62f, .58f),
            new(1,  .34f, -.08f, .03f, .32f, .45f, .51f),
            // Front curls and a small crown roll through the body independently.
            new(2, -.34f, -.13f, -.28f, .28f, .43f, .41f),
            new(2,  .035f, .24f, -.19f, .27f, .48f, .49f),
            new(2,  .27f, -.12f, -.27f, .33f, .43f, .45f)
        };

        private static readonly int TimeOffset = Shader.PropertyToID("_TimeOffset");
        private static readonly int LampLight = Shader.PropertyToID("_LampLight");
        private static readonly int Density = Shader.PropertyToID("_Density");
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int LayerIndex = Shader.PropertyToID("_LayerIndex");
        private static readonly int PuffProfile = Shader.PropertyToID("_PuffProfile");
        private static readonly int LastUpdate = Shader.PropertyToID("_LastUpdate");
        private readonly MeshRenderer[][] stations = new MeshRenderer[Rules.Positions][];
        private readonly Transform root;
        private readonly Material material;
        private readonly Mesh sphere;
        private readonly MaterialPropertyBlock ink = new();
        private readonly DockSet dock;

        internal StagePropCloud(Transform parent, DockSet dock)
        {
            this.dock = dock;
            root = new GameObject("PropClouds").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("StagePropCloud");
            if (shader == null || !shader.isSupported) return;
            sphere = MakeSphere();
            material = new Material(shader) { name = "Stage prop cloud" };
            if (dock != null) material.SetInt("_PortalTest", (int)CompareFunction.NotEqual);
        }

        internal static float LoadScale(int equipped) => equipped == 0 ? .78f : equipped <= 3 ? .94f : 1.08f;

        internal void Draw(int position, Vector3 center, Camera camera, float width, float height,
            int equipped, float lampLight, float visibility)
        {
            if (material == null) return;
            var puffs = stations[position - 1];
            if (puffs == null)
            {
                if (visibility <= 0) return;
                puffs = stations[position - 1] = CreatePuffs(position);
            }

            float density = equipped == 0 ? .80f : equipped <= 3 ? .88f : .94f;
            ink.SetFloat(LampLight, lampLight);
            ink.SetFloat(Density, density);
            ink.SetFloat(Visibility, visibility);
            ink.SetFloat(LastUpdate, Time.time);
            var cloud = puffs[0].transform.parent;
            float time = Time.unscaledTime;
            Vector3 eye = default;
            if (visibility > 0)
            {
                cloud.SetPositionAndRotation(center, camera.transform.rotation);
                cloud.localScale = new Vector3(width, height, height);
                eye = cloud.InverseTransformPoint(camera.transform.position);
            }
            for (int i = 0; i < puffs.Length; i++)
            {
                var puff = Puffs[i];
                var renderer = puffs[i];
                float phase = position * 2.37f + i * 1.61f;
                ink.SetFloat(TimeOffset, phase);
                ink.SetFloat(LayerIndex, puff.Layer);
                ink.SetVector(PuffProfile, new Vector4(puff.Center.y, puff.Size.y, Mathf.Clamp(puff.Center.x * 3, -1, 1), 0));
                renderer.SetPropertyBlock(ink);
                renderer.enabled = visibility > 0;
                if (!renderer.enabled) continue;

                float roll = time * (.62f + .13f * puff.Layer) + phase;
                float drift = .008f + .006f * puff.Layer;
                var mark = puff.Center + new Vector3(Mathf.Sin(roll) * drift,
                    Mathf.Cos(roll * 1.19f) * drift, Mathf.Sin(roll * .78f) * .014f);
                // Preserve the projected silhouette as the globes move towards and away from the camera.
                float perspective = 1 - mark.z / eye.z;
                mark.x = eye.x + (mark.x - eye.x) * perspective;
                mark.y = eye.y + (mark.y - eye.y) * perspective;
                renderer.transform.localPosition = mark;
                float breath = 1 + .044f * Mathf.Sin(roll * .85f);
                renderer.transform.localScale = new Vector3(puff.Size.x * perspective, puff.Size.y * perspective, puff.Size.z) * breath;
            }
        }

        private MeshRenderer[] CreatePuffs(int position)
        {
            var cloud = new GameObject($"PropCloud-{position}").transform;
            cloud.SetParent(root, false);
            var group = new MeshRenderer[Puffs.Length];
            for (int i = 0; i < group.Length; i++)
            {
                var child = new GameObject($"Puff-{i + 1:00}", typeof(MeshFilter), typeof(MeshRenderer));
                child.transform.SetParent(cloud, false);
                child.GetComponent<MeshFilter>().sharedMesh = sphere;
                var renderer = child.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.sortingOrder = -5 + Puffs[i].Layer;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                dock?.Atmosphere.Add(renderer);
                group[i] = renderer;
            }
            return group;
        }

        private static Mesh MakeSphere()
        {
            const int segments = 24, rings = 12, stride = segments + 1;
            var points = new Vector3[stride * (rings + 1)];
            var normals = new Vector3[points.Length];
            var indices = new int[6 * segments * rings];
            int triangle = 0;
            for (int ring = 0; ring <= rings; ring++)
            {
                float latitude = Mathf.PI * ring / rings;
                float radius = Mathf.Sin(latitude);
                for (int segment = 0; segment <= segments; segment++)
                {
                    int i = ring * stride + segment;
                    float angle = 2 * Mathf.PI * segment / segments;
                    var normal = new Vector3(radius * Mathf.Sin(angle), -Mathf.Cos(latitude), radius * Mathf.Cos(angle));
                    points[i] = normal * .5f;
                    normals[i] = normal;
                    if (ring == rings || segment == segments) continue;
                    indices[triangle++] = i;
                    indices[triangle++] = i + 1;
                    indices[triangle++] = i + stride;
                    indices[triangle++] = i + 1;
                    indices[triangle++] = i + stride + 1;
                    indices[triangle++] = i + stride;
                }
            }
            var mesh = new Mesh { name = "Stage cloud globe", vertices = points, normals = normals, triangles = indices };
            // The vertex shader disperses travelling snapshots beyond the resting globe's bounds.
            mesh.bounds = new Bounds(new Vector3(0, .2f, 0), new Vector3(3.8f, 2.8f, 1.4f));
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
            Object.Destroy(sphere);
        }
    }
}
