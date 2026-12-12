using System;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    // A line of low, domed glass lenses set into the boards. Each casting, reflection
    // and halo shares the same contact point; only the halo faces the audience.
    internal sealed class StageFootlightRig : IDisposable
    {
        private enum Part { Spill, Halo, Lens }
        private static readonly int PartId = Shader.PropertyToID("_Part");
        private static readonly int BulbIndex = Shader.PropertyToID("_BulbIndex");
        private static readonly int LampLight = Shader.PropertyToID("_LampLight");
        private static readonly int Flicker = Shader.PropertyToID("_Flicker");
        private static readonly int Relight = Shader.PropertyToID("_Relight");
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int LastUpdate = Shader.PropertyToID("_LastUpdate");
        private readonly Transform root;
        private readonly Transform[] rows = new Transform[Rules.Positions];
        private readonly Fixture[,] fixtures = new Fixture[Rules.Positions, Rules.MaximumEnergy];
        private readonly Mesh sheet, lens;
        private readonly Material material;
        private readonly MaterialPropertyBlock ink = new();
        private readonly DockSet dock;

        private sealed class Fixture
        {
            internal MeshRenderer lens, halo, spill;
        }

        internal StageFootlightRig(Transform parent, DockSet dock)
        {
            this.dock = dock;
            root = new GameObject("Footlights").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("StageFootlight");
            if (shader == null || !shader.isSupported) return;
            material = new Material(shader) { name = "Recessed amber footlights" };
            if (dock != null) material.SetInt("_PortalTest", (int)CompareFunction.NotEqual);
            sheet = BattleStage.MakeSheet(1, 1);
            lens = MakeLens();
        }

        internal void DrawRow(int position, Vector3 contact, float width, float visibility, FootlightRow row)
        {
            if (material == null) return;
            int station = position - 1;
            var track = rows[station];
            if (visibility <= 0 || width <= 0)
            {
                if (track != null) track.gameObject.SetActive(false);
                return;
            }
            if (track == null)
            {
                track = rows[station] = new GameObject($"FootlightRow-{position}").transform;
                track.SetParent(root, false);
            }
            if (!track.gameObject.activeSelf) track.gameObject.SetActive(true);
            track.position = contact;
            ink.SetFloat(Visibility, visibility);
            ink.SetFloat(LastUpdate, Time.time);
            var bounds = row.worldBound;
            float scale = width / bounds.width;
            for (int i = 0; i < Rules.MaximumEnergy; i++)
            {
                var lamp = fixtures[station, i];
                if (i >= row.childCount)
                {
                    if (lamp != null && lamp.lens.gameObject.activeSelf) lamp.lens.gameObject.SetActive(false);
                    continue;
                }
                if (lamp == null)
                    lamp = fixtures[station, i] = Create(track, i);
                var cell = row[i].worldBound;
                var frame = row.FrameAt(i);
                var body = lamp.lens.transform;
                if (!body.gameObject.activeSelf) body.gameObject.SetActive(true);
                body.localPosition = Vector3.right * ((cell.center.x - bounds.center.x) * scale);
                float diameter = cell.width * scale * .81f;
                body.localScale = new Vector3(diameter, Mathf.Max(diameter, bounds.height * scale * .62f), diameter);
                ink.SetFloat(BulbIndex, i);
                ink.SetFloat(LampLight, frame.Light);
                ink.SetFloat(Flicker, frame.Flicker);
                ink.SetFloat(Relight, frame.Relight);
                Paint(lamp.lens, Part.Lens);
                Paint(lamp.spill, Part.Spill);
                lamp.halo.enabled = frame.Light > .001f;
                Paint(lamp.halo, Part.Halo);
            }
        }

        private void Paint(MeshRenderer renderer, Part part)
        {
            ink.SetFloat(PartId, (int)part);
            renderer.SetPropertyBlock(ink);
        }

        private Fixture Create(Transform parent, int index)
        {
            var body = AddPart($"Footlight-{index + 1}", lens, parent, Part.Lens);
            var spill = AddPart("Deck reflection", sheet, body.transform, Part.Spill);
            spill.transform.localRotation = Quaternion.Euler(90, 0, 0);
            spill.transform.localPosition = Vector3.back * 3;
            spill.transform.localScale = new Vector3(4, 6, 1);
            var halo = AddPart("Warm air", sheet, body.transform, Part.Halo);
            halo.transform.localPosition = Vector3.down * .44f;
            halo.transform.localScale = new Vector3(2.4f, 1.6f, 1);
            return new Fixture { lens = body, spill = spill, halo = halo };
        }

        private MeshRenderer AddPart(string name, Mesh mesh, Transform parent, Part part)
        {
            var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(parent, false);
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.sortingOrder = (int)part;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            dock?.Atmosphere.Add(renderer);
            return renderer;
        }

        private static Mesh MakeLens()
        {
            const int sides = 24, stride = sides + 1;
            // Radius and elevation, from the outer flange through the collar to the glass crown.
            var profile = new Vector2[]
            {
                new(.50f, 0), new(.50f, .065f), new(.45f, .105f), new(.39f, .11f),
                new(.36f, .085f), new(.34f, .16f), new(.29f, .27f), new(.19f, .34f), new(0, .37f)
            };
            var points = new Vector3[profile.Length * stride];
            var uv = new Vector2[points.Length];
            var indices = new int[(profile.Length - 1) * sides * 6];
            int k = 0;
            for (int ring = 0; ring < profile.Length; ring++)
                for (int side = 0; side <= sides; side++)
                {
                    int i = ring * stride + side;
                    float u = side / (float)sides;
                    float angle = u * Mathf.PI * 2;
                    var section = profile[ring];
                    points[i] = new Vector3(Mathf.Sin(angle) * section.x, section.y, Mathf.Cos(angle) * section.x);
                    uv[i] = new Vector2(u, ring);
                    if (ring == 0 || side == sides) continue;
                    indices[k++] = i - stride;
                    indices[k++] = i - stride + 1;
                    indices[k++] = i;
                    indices[k++] = i;
                    indices[k++] = i - stride + 1;
                    indices[k++] = i + 1;
                }
            var mesh = new Mesh { name = "Brass socket and lens", vertices = points, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                dock?.Atmosphere.Remove(renderer);
            Object.Destroy(root.gameObject);
            Object.Destroy(material);
            Object.Destroy(sheet);
            Object.Destroy(lens);
        }
    }
}
