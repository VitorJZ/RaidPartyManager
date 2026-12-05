using System;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Presentation
{
    internal sealed class StageFootlightRig : IDisposable
    {
        // These values match the StageFootlight shader's material parts and draw order.
        private enum Part { Glow, Hood, Base, Flame, Glass, Smoke }
        private static readonly int PartId = Shader.PropertyToID("_Part");
        private static readonly int LampLight = Shader.PropertyToID("_LampLight");
        private static readonly int Flicker = Shader.PropertyToID("_Flicker");
        private static readonly int Relight = Shader.PropertyToID("_Relight");
        private static readonly int InkOpacity = Shader.PropertyToID("_InkOpacity");
        private static readonly int Visibility = Shader.PropertyToID("_Visibility");
        private static readonly int LastUpdate = Shader.PropertyToID("_LastUpdate");
        private readonly Transform root;
        private readonly Transform[] stations = new Transform[Rules.Positions];
        private readonly Lamp[,] lamps = new Lamp[Rules.Positions, Rules.MaximumEnergy];
        private readonly Mesh effect, hood, baseMesh, flame, glass;
        private readonly Material[] materials;
        private readonly MaterialPropertyBlock ink = new();
        private readonly DockSet dock;

        private sealed class Lamp
        {
            internal Transform root;
            internal MeshRenderer glow, hood, body, flame, glass, smokeLeft, smokeRight;
        }

        internal bool Available => materials != null;

        internal StageFootlightRig(Transform parent, DockSet dock)
        {
            this.dock = dock;
            root = new GameObject("Footlights").transform;
            root.SetParent(parent, false);
            var shader = Resources.Load<Shader>("StageFootlight");
            if (shader == null || !shader.isSupported) return;

            effect = BattleStage.MakeSheet(1, 1);
            effect.name = "Footlight soft effect quad";
            effect.RecalculateNormals();
            hood = Shell();
            baseMesh = Lathe("Turned brass base and collar", 12, new[]
            {
                new Vector2(0, -.47f), new Vector2(.39f, -.47f), new Vector2(.43f, -.44f),
                new Vector2(.43f, -.38f), new Vector2(.39f, -.35f), new Vector2(.30f, -.33f),
                new Vector2(.24f, -.30f), new Vector2(.24f, -.26f), new Vector2(.30f, -.24f),
                new Vector2(.30f, -.20f), new Vector2(.25f, -.18f), new Vector2(0, -.18f)
            });
            glass = Lathe("Blown glass chimney", 20, new[]
            {
                new Vector2(0, -.21f), new Vector2(.21f, -.21f), new Vector2(.25f, -.16f),
                new Vector2(.26f, -.07f), new Vector2(.24f, .06f), new Vector2(.19f, .16f),
                new Vector2(.15f, .23f), new Vector2(.15f, .30f), new Vector2(.17f, .32f),
                new Vector2(.17f, .35f), new Vector2(.14f, .36f)
            });
            flame = Lathe("Spindle flame", 12, new[]
            {
                new Vector2(0, 0), new Vector2(.076f, .035f), new Vector2(.125f, .10f),
                new Vector2(.12f, .17f), new Vector2(.08f, .25f), new Vector2(.032f, .36f),
                new Vector2(0, .46f)
            }, .06f);
            materials = new Material[(int)Part.Smoke + 1];
            for (int i = 0; i < materials.Length; i++)
            {
                var material = new Material(shader) { name = $"Footlight {(Part)i}" };
                material.SetFloat(PartId, i);
                if (dock != null) material.SetInt("_PortalTest", (int)CompareFunction.NotEqual);
                materials[i] = material;
            }
        }

        internal void Draw(int position, int index, Vector3 center, Quaternion rotation, float width, float height,
            float visibility, FootlightRow.LampFrame frame)
        {
            if (!Available) return;
            int station = position - 1;
            var lamp = lamps[station, index];
            if (visibility <= 0)
            {
                if (lamp != null) lamp.root.gameObject.SetActive(false);
                return;
            }
            if (lamp == null) lamp = lamps[station, index] = CreateLamp(station, index);

            var fixture = lamp.root;
            if (!fixture.gameObject.activeSelf) fixture.gameObject.SetActive(true);
            fixture.SetPositionAndRotation(center, rotation * Quaternion.Euler(9, -12, 0));
            fixture.localScale = new Vector3(width, height, width) * Mathf.Lerp(.65f, 1, visibility);
            float now = Time.unscaledTime;
            float phase = position * 2.37f + index * 1.71f;
            var flameTip = lamp.flame.transform;
            flameTip.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(now * 7.4f + phase) * 8);
            float burn = Mathf.Lerp(.22f, 1, frame.Light);
            flameTip.localScale = new Vector3(burn * (.91f + .14f * frame.Flicker),
                burn * (.84f + .24f * frame.Flicker + .13f * frame.Relight), burn);

            ink.SetFloat(LampLight, frame.Light);
            ink.SetFloat(Flicker, frame.Flicker);
            ink.SetFloat(Relight, frame.Relight);
            ink.SetFloat(Visibility, visibility);
            ink.SetFloat(LastUpdate, Time.time);
            SetInk(lamp.hood, 1);
            SetInk(lamp.body, 1);
            SetInk(lamp.glass, 1);
            SetInk(lamp.glow, frame.Light);
            SetInk(lamp.flame, frame.Light);
            DrawSmoke(lamp.smokeLeft, -.08f, frame.SmokeAge, frame.SmokeStrength, phase);
            DrawSmoke(lamp.smokeRight, .08f, frame.SmokeAge - .09f, frame.SmokeStrength, phase + 1.7f);
        }

        internal void HideFrom(int position, int index)
        {
            for (int i = index; i < Rules.MaximumEnergy; i++)
            {
                var lamp = lamps[position - 1, i];
                if (lamp != null && lamp.root.gameObject.activeSelf) lamp.root.gameObject.SetActive(false);
            }
        }

        private void DrawSmoke(MeshRenderer smoke, float side, float age, float strength, float phase)
        {
            float rise = Mathf.Clamp01(age / .72f);
            float curl = Mathf.Sin(rise * 6 + phase);
            smoke.transform.localPosition = new Vector3(side + .08f * curl * rise, .35f + rise * .42f, -.12f);
            smoke.transform.localRotation = Quaternion.Euler(0, 0, 23 * curl);
            smoke.transform.localScale = new Vector3(.12f + .15f * rise, .23f + .16f * rise, 1);
            SetInk(smoke, strength * Mathf.Sin(rise * Mathf.PI));
        }

        private void SetInk(MeshRenderer renderer, float opacity)
        {
            renderer.enabled = opacity > .001f;
            ink.SetFloat(InkOpacity, opacity);
            renderer.SetPropertyBlock(ink);
        }

        private Lamp CreateLamp(int station, int index)
        {
            var track = stations[station];
            if (track == null)
            {
                track = stations[station] = new GameObject($"FootlightRow-{station + 1}").transform;
                track.SetParent(root, false);
            }
            var fixture = new GameObject($"Footlight-{index + 1}").transform;
            fixture.SetParent(track, false);
            var lamp = new Lamp
            {
                root = fixture,
                glow = AddPart("Amber halo", effect, Part.Glow, fixture),
                hood = AddPart("Scalloped brass hood", hood, Part.Hood, fixture),
                body = AddPart("Turned brass base", baseMesh, Part.Base, fixture),
                flame = AddPart("Flame core", flame, Part.Flame, fixture),
                glass = AddPart("Glass chimney", glass, Part.Glass, fixture),
                smokeLeft = AddPart("Smoke left", effect, Part.Smoke, fixture),
                smokeRight = AddPart("Smoke right", effect, Part.Smoke, fixture)
            };
            lamp.glow.transform.localPosition = new Vector3(0, -.60f, .18f);
            lamp.glow.transform.localScale = new Vector3(1.23f, .37f, 1);
            lamp.flame.transform.localPosition = new Vector3(0, -.18f, -.015f);
            return lamp;
        }

        private MeshRenderer AddPart(string name, Mesh mesh, Part part, Transform parent)
        {
            var child = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            child.transform.SetParent(parent, false);
            child.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = child.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials[(int)part];
            renderer.sortingOrder = (int)part;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            dock?.Atmosphere.Add(renderer);
            return renderer;
        }

        private static Mesh Lathe(string name, int segments, Vector2[] profile, float lean = 0)
        {
            int stride = segments + 1;
            var points = new Vector3[stride * profile.Length];
            var uv = new Vector2[points.Length];
            var indices = new int[6 * segments * (profile.Length - 1)];
            int triangle = 0;
            for (int row = 0; row < profile.Length; row++)
                for (int segment = 0; segment <= segments; segment++)
                {
                    int i = row * stride + segment;
                    float u = (float)segment / segments;
                    float height = Mathf.InverseLerp(profile[0].y, profile[^1].y, profile[row].y);
                    float angle = u * 2 * Mathf.PI;
                    float radius = profile[row].x;
                    points[i] = new Vector3(Mathf.Sin(angle) * radius + lean * height * height, profile[row].y,
                        Mathf.Cos(angle) * radius);
                    uv[i] = new Vector2(u, height);
                    if (row == profile.Length - 1 || segment == segments) continue;
                    indices[triangle++] = i;
                    indices[triangle++] = i + 1;
                    indices[triangle++] = i + stride;
                    indices[triangle++] = i + 1;
                    indices[triangle++] = i + stride + 1;
                    indices[triangle++] = i + stride;
                }
            var mesh = new Mesh { name = name, vertices = points, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        private static Mesh Shell()
        {
            const int ribs = 5, segments = 40, rings = 8, stride = segments + 1;
            var points = new Vector3[stride * (rings + 1)];
            var uv = new Vector2[points.Length];
            var indices = new int[6 * segments * rings];
            int triangle = 0;
            for (int ring = 0; ring <= rings; ring++)
                for (int segment = 0; segment <= segments; segment++)
                {
                    int i = ring * stride + segment;
                    float u = (float)segment / segments;
                    float v = (float)ring / rings;
                    float radial = Mathf.Lerp(.055f, 1, v);
                    float angle = (u - .5f) * 3.12f;
                    float rib = .5f - .5f * Mathf.Cos(ribs * u * 2 * Mathf.PI);
                    float edge = radial * (1 - .105f * Mathf.Pow(radial, 4) * (1 - rib));
                    points[i] = new Vector3(Mathf.Sin(angle) * edge * .51f,
                        -.25f + edge * (.15f + .61f * Mathf.Cos(angle)),
                        .26f - .17f * radial * radial - .048f * rib * radial);
                    uv[i] = new Vector2(u, v);
                    if (ring == rings || segment == segments) continue;
                    indices[triangle++] = i;
                    indices[triangle++] = i + stride;
                    indices[triangle++] = i + 1;
                    indices[triangle++] = i + 1;
                    indices[triangle++] = i + stride;
                    indices[triangle++] = i + stride + 1;
                }
            var mesh = new Mesh { name = "Five-rib scalloped brass reflector", vertices = points, uv = uv, triangles = indices };
            mesh.RecalculateNormals();
            return mesh;
        }

        public void Dispose()
        {
            root.gameObject.SetActive(false);
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
                dock?.Atmosphere.Remove(renderer);
            Object.Destroy(root.gameObject);
            if (!Available) return;
            foreach (var material in materials) Object.Destroy(material);
            Object.Destroy(effect);
            Object.Destroy(hood);
            Object.Destroy(baseMesh);
            Object.Destroy(flame);
            Object.Destroy(glass);
        }
    }
}
