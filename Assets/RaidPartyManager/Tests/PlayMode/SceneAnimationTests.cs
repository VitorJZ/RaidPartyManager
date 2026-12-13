#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Tests
{
    public sealed class SceneAnimationTests
    {
        private const string Art = "Assets/RaidPartyManager/Art/";
        private const string ResourcesRoot = "DockPlayhouse/Resources/";
        private const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        private static Type Class(string name) =>
            typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation." + name, true);

        private static IEnumerable<(string Role, string Path)> Models()
        {
            foreach (var pair in new[]
            {
                ("Patient", ResourcesRoot + "WardPatients"),
                ("Recruit", "Shop/Resources/RecruitmentFront"),
                ("Seated", "Camp/Seated"),
                ("Audience", ResourcesRoot + "Audience"),
                ("Teller", ResourcesRoot + "BattleCommentator"),
                ("Teller", ResourcesRoot + "StoryEvents/Cast")
            })
            foreach (string path in Directory.EnumerateFiles(Art + pair.Item2, "*.png", SearchOption.AllDirectories))
            {
                string role = Path.GetFileNameWithoutExtension(path) switch
                {
                    "BrokerIdle" => "Town",
                    "BrokerPortraits" => "Counter",
                    _ => pair.Item1
                };
                yield return (role, path.Replace('\\', '/'));
            }
            foreach (string key in new[] { "Recruit", "Keeper", "Clerk" })
                yield return ("Town", Art + "ServiceStages/" + key + "-Motion.png");
            yield return ("Teller", Art + "ServiceStages/Resources/Tavern/StorytellerDealer.png");
            yield return ("Flower", Art + ResourcesRoot + "StoryEvents/GraveSeed/PickFlower.png");
            foreach (string key in new[] { "ClaimDesk", "ClinicQueue", "SpareHands", "HoundWalk", "Ravens", "FoundCoins" })
                yield return ("Event", Art + ResourcesRoot + "StoryEvents/" + key + ".png");
        }

        [UnityTest]
        public IEnumerator EveryScenePerformerRetainsItsTextureAndHasMovingGeometry()
        {
            var models = Models().ToArray();
            Assert.That(models.Count(x => x.Role == "Patient"), Is.EqualTo(41));
            Assert.That(models.Count(x => x.Role == "Recruit"), Is.EqualTo(39));
            Assert.That(models.Count(x => x.Role == "Seated"), Is.EqualTo(41));
            Assert.That(models.Count(x => x.Role == "Audience"), Is.EqualTo(20));
            Assert.That(models.Select(x => x.Path).Distinct().Count(), Is.EqualTo(172));
            var bind = Class("ScenePuppet").GetMethod("Bind", BindingFlags.NonPublic | BindingFlags.Static);
            var sample = Class("ScenePuppet").GetMethod("Sample", Hidden);
            var roleType = Class("SceneRole");
            var find = Class("SceneMotion").GetMethod("Find", BindingFlags.NonPublic | BindingFlags.Static);
            var match = Class("SceneMotion").GetMethod("Matches", Hidden);
            var mismatches = new List<string>();
            foreach (var (role, path) in models)
            {
                var art = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(art, Is.Not.Null, path);
                if (role == "Counter")
                    Assert.That((art.width, art.height), Is.EqualTo((3584, 3920)), "Merchant gestures must retain their authored texels.");
                var data = find.Invoke(null, new[] { Enum.Parse(roleType, role), art.name });
                if (data == null || !(bool)match.Invoke(data, new object[] { art }))
                {
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    mismatches.Add($"{path} role {role}, {art.width}x{art.height}, max {importer.maxTextureSize}, found {data != null}");
                }
            }
            Assert.IsEmpty(mismatches, string.Join("\n", mismatches));
            var card = GameObject.CreatePrimitive(PrimitiveType.Quad);
            var actor = card.GetComponent<MeshRenderer>();
            var filter = card.GetComponent<MeshFilter>();
            var neutral = filter.sharedMesh;
            var paint = new MaterialPropertyBlock();
            int id = 0;
            try
            {
                foreach (var (role, path) in models)
                {
                    var art = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                    Assert.That(art, Is.Not.Null, path);
                    bool single = (role == "Patient" && !path.Contains("/Animated/")) || art.name == "StorytellerDealer";
                    int dimension = single ? 1 : role == "Counter" ? 8 : 4;
                    paint.Clear();
                    paint.SetTexture("_MainTex", art);
                    paint.SetVector("_MainTex_ST", new Vector4(1f / dimension, 1f / dimension, 0, 1f - 1f / dimension));
                    actor.SetPropertyBlock(paint);
                    var puppet = (Behaviour)bind.Invoke(null, new object[]
                    {
                        actor, Enum.Parse(roleType, role), false, false, null
                    });
                    var mesh = filter.sharedMesh;
                    Assert.That(mesh, Is.Not.SameAs(neutral), path);
                    Assert.That(mesh.name, Does.StartWith("Scene Rig2D "), path);
                    Assert.That(mesh.vertexCount, Is.GreaterThan(100), path);
                    var start = mesh.vertices;
                    int[] order = mesh.triangles;
                    bool layered = role is "Town" or "Teller" or "Counter" or "Event" or "Audience";
                    var physical = new MaterialPropertyBlock();
                    if (layered)
                    {
                        actor.GetPropertyBlock(physical, 0);
                        Assert.That(physical.GetTexture("_MainTex"), Is.Not.Null, path);
                        Assert.That(physical.GetTexture("_MainTex"), Is.Not.SameAs(art), path);
                        Assert.That(physical.GetTexture("_MainTex").name, Is.EqualTo("atlas"), path);
                        Assert.That(physical.GetVector("_MainTex_ST"), Is.EqualTo(new Vector4(1, 1, 0, 0)), path);
                    }
                    float maxDelta = 0;
                    for (int j = 0; j < dimension * dimension + (single ? 5 : 0); ++j)
                    {
                        int cel = single ? 0 : j;
                        float size = 1f / dimension;
                        paint.SetVector("_MainTex_ST", new Vector4(size, size, cel % dimension * size,
                            1f - (cel / dimension + 1f) * size));
                        actor.SetPropertyBlock(paint);
                        sample.Invoke(puppet, new object[] { (j + .27) * .163 });
                        var v = mesh.vertices;
                        var tex = mesh.uv;
                        // Some cues expose a new piece (a stamped mark, or a set
                        // of legs on entering the aisle). Validate its own indices.
                        if (start.Length != v.Length)
                        {
                            Assert.That(layered, Is.True, path);
                            start = v;
                            order = mesh.triangles;
                        }
                        Assert.That(order.Length, Is.GreaterThan(50), path);
                        Assert.That(tex.Length, Is.EqualTo(v.Length), path);
                        for (int k = 0; k < v.Length; ++k)
                        {
                            maxDelta = Mathf.Max(maxDelta, (v[k] - start[k]).sqrMagnitude);
                            if (!(tex[k].x >= -.0001f && tex[k].x <= 1.0001f &&
                                tex[k].y >= -.0001f && tex[k].y <= 1.0001f))
                                Assert.Fail($"{path}, bad texture position {k} in {cel}");
                        }
                        for (int k = 0; k < order.Length; k += 3)
                        {
                            var p = v[order[k]];
                            var a = v[order[k + 1]] - p;
                            var b = v[order[k + 2]] - p;
                            if (!(a.x * b.y - a.y * b.x < -1e-6f))
                                Assert.Fail($"{path}, reversed or invalid triangle at {k / 3} in {cel}");
                        }
                    }
                    Assert.That(maxDelta, Is.GreaterThan(1e-8f), path);
                    actor.GetPropertyBlock(paint);
                    Assert.That(paint.GetTexture("_MainTex"), Is.SameAs(art), path);
                    if (++id % 12 == 0) yield return null;
                }

                // An unrelated texture must not acquire the last actor's old UV grid.
                paint.SetTexture("_MainTex", Texture2D.whiteTexture);
                actor.SetPropertyBlock(paint);
                var component = card.GetComponent(Class("ScenePuppet"));
                sample.Invoke(component, new object[] { 1.25 });
                sample.Invoke(component, new object[] { 1.42 });
                Assert.That(filter.sharedMesh, Is.SameAs(neutral));
                actor.GetPropertyBlock(paint, 0);
                Assert.That(paint.GetTexture("_MainTex"), Is.Null);
            }
            finally
            {
                Object.Destroy(card);
            }
        }
    }
}
#endif
