using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Presentation;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RaidPartyManager.Tests
{
    public sealed class BattlePropCloudTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
        private BattlePrototype scene;
        private VisualElement root;

        [UnitySetUp]
        public IEnumerator LoadStage()
        {
            var type = typeof(BattlePrototype);
            type.GetMethod("ResetPlaySession", BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, null);
            void FixLineups(Scene loaded, LoadSceneMode mode)
            {
                if (loaded.name == "BattlePrototype")
                    type.GetField("randomizeLineups", PrivateInstance).SetValue(Object.FindAnyObjectByType<BattlePrototype>(), false);
            }
            SceneManager.sceneLoaded += FixLineups;
            try
            {
                yield return SceneManager.LoadSceneAsync("BattlePrototype");
            }
            finally
            {
                SceneManager.sceneLoaded -= FixLineups;
            }
            scene = Object.FindAnyObjectByType<BattlePrototype>();
            root = scene.GetComponent<UIDocument>().rootVisualElement;
            yield return null;
        }

        [UnityTest]
        public IEnumerator ApronClearsTheAudienceAndFourOrFivePropsGetStaggeredRows()
        {
            InstallParty(staggered: true);
            yield return WaitForOpenStage();

            var apron = root.Q("battle-apron");
            Assert.That(apron.parent, Is.SameAs(root.Q("battlefield")));
            float bottom = (root.worldBound.yMax - apron.worldBound.yMax) / root.worldBound.height;
            Assert.That(bottom, Is.InRange(.175f, .19f));
            var page = root.Q<ScrollView>("prototype");
            Assert.That(page.verticalScroller.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(page.contentContainer.layout.height, Is.LessThanOrEqualTo(page.contentViewport.layout.height + 1));

            for (int position = 1; position <= 4; position++)
            {
                var card = root.Q($"party-position-{position}");
                var equipment = root.Q($"equipment-position-{position}");
                var energy = equipment.Q("equipment-energy");
                var slots = equipment.Q("equipment-slots");
                Assert.That(equipment.worldBound.center.x, Is.EqualTo(card.worldBound.center.x).Within(1));
                Assert.That(energy.worldBound.yMin, Is.GreaterThan(card.Q("health-bar").worldBound.yMax));
                Assert.That(slots.worldBound.yMin - energy.worldBound.yMax, Is.EqualTo(8).Within(1));
            }

            AssertStaggered(root.Q("equipment-position-1"), 5);
            AssertStaggered(root.Q("equipment-position-2"), 4);
            var dense = scene.transform.Find("Paper Theatre/PropClouds/PropCloud-1/Main").GetComponent<MeshRenderer>();
            Assert.That(dense.sharedMaterial.GetFloat("_Density"), Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator ThreeProjectedLayersFollowEnergyAndDisperseWithTheHud()
        {
            InstallParty(staggered: false);
            yield return WaitForOpenStage();
            var clouds = scene.transform.Find("Paper Theatre/PropClouds");
            Assert.That(clouds, Is.Not.Null);
            Assert.That(clouds.childCount, Is.EqualTo(4));
            for (int position = 1; position <= 4; position++)
            {
                var group = clouds.Find($"PropCloud-{position}");
                var layers = group.GetComponentsInChildren<MeshRenderer>();
                Assert.That(layers.Length, Is.EqualTo(3));
                Assert.That(layers.Select(layer => layer.GetComponent<MeshFilter>().sharedMesh.vertexCount), Is.All.EqualTo(4));
                Assert.That(layers.Select(layer => layer.transform.position.z), Is.Ordered.Descending);
                Assert.That(layers.Select(layer => layer.sharedMaterial.GetFloat("_LayerIndex")), Is.EqualTo(new[] { 0f, 1f, 2f }));
                Assert.That(layers.All(layer => layer.enabled && layer.sharedMaterial.shader.isSupported), Is.True);

                var slots = root.Q($"equipment-position-{position}").Q("equipment-slots");
                var tiles = slots.Children().ToArray();
                var occupied = tiles.Where(tile => tile.Q("equipment-icon") != null).ToArray();
                float pixel = 1 / slots.panel.scaledPixelsPerPoint;
                for (int slot = 0; slot < tiles.Length; slot++)
                {
                    float nominal = occupied.Contains(tiles[slot]) ? 28 : 12;
                    Assert.That(tiles[slot].worldBound.width, Is.EqualTo(nominal).Within(pixel * .51f));
                    if (slot > 0)
                        Assert.That(tiles[slot].worldBound.center.x, Is.GreaterThan(tiles[slot - 1].worldBound.center.x));
                }
                if (occupied.Length > 0)
                    Assert.That(occupied.Average(tile => tile.worldBound.center.x), Is.EqualTo(slots.worldBound.center.x).Within(pixel));

                var camera = Camera.main;
                var mainLayer = group.Find("Main");
                var mark = camera.WorldToViewportPoint(mainLayer.position);
                var edge = camera.WorldToViewportPoint(mainLayer.TransformPoint(Vector3.right * .5f));
                var panel = root.worldBound;
                Assert.That(panel.xMin + mark.x * panel.width, Is.EqualTo(slots.worldBound.center.x).Within(1));
                Assert.That(panel.yMax - mark.y * panel.height, Is.EqualTo(slots.worldBound.yMax + 4).Within(1));
                float cloudWidth = Mathf.Min(slots.worldBound.width, 12 + tiles.Length * 29) * 1.2f;
                Assert.That(2 * (edge.x - mark.x) * panel.width, Is.EqualTo(cloudWidth).Within(1));
            }

            var main = clouds.Find("PropCloud-1/Main").GetComponent<MeshRenderer>();
            var empty = clouds.Find("PropCloud-2/Main").GetComponent<MeshRenderer>();
#if UNITY_EDITOR
            Assert.That(UnityEditor.ShaderUtil.GetShaderMessages(main.sharedMaterial.shader).Select(message => message.message), Is.Empty);
#endif
            Assert.That(main.sharedMaterial.GetFloat("_Density"), Is.EqualTo(.85f).Within(.001f));
            Assert.That(empty.sharedMaterial.GetFloat("_Density"), Is.EqualTo(.35f).Within(.001f));
            float lit = main.sharedMaterial.GetFloat("_LampLight");
            Assert.That(lit, Is.GreaterThan(.8f));
            var energy = root.Q("equipment-position-1").Q("equipment-energy");
            energy.GetType().GetMethod("Paint", new[] { typeof(BattleEnergy) }).Invoke(energy, new object[] { new BattleEnergy(2, 0) });
            Assert.That(energy.Children().All(cell => cell.ClassListContains("footlight-out")), Is.True);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(main.sharedMaterial.GetFloat("_LampLight"), Is.Zero);
            Assert.That(empty.sharedMaterial.GetFloat("_LampLight"), Is.GreaterThan(.8f));

            var apron = root.Q("battle-apron");
            apron.style.scale = new Scale(Vector2.zero);
            yield return null;
            yield return null;
            AssertHidden(main);
            apron.style.scale = new Scale(Vector2.one);
            yield return null;
            yield return null;
            Assert.That(main.sharedMaterial.GetFloat("_Visibility"), Is.GreaterThan(.95f));

            var entrance = typeof(BattlePrototype).GetField("entrance", PrivateInstance).GetValue(scene);
            entrance.GetType().GetProperty("HudOpacity").GetSetMethod(true).Invoke(entrance, new object[] { 0f });
            yield return null;
            yield return null;
            AssertHidden(main);
        }

        private static void AssertHidden(MeshRenderer layer)
        {
            Assert.That(layer.sharedMaterial.GetFloat("_Visibility"), Is.Zero);
            Assert.That(layer.enabled, Is.False);
        }

        private IEnumerator WaitForOpenStage()
        {
            var entrance = typeof(BattlePrototype).GetField("entrance", PrivateInstance).GetValue(scene);
            var active = entrance.GetType().GetProperty("Active");
            float deadline = Time.realtimeSinceStartup + 10;
            while ((root.Q("curtain-input-shield") != null || (bool)active.GetValue(entrance)) &&
                Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(root.Q("curtain-input-shield"), Is.Null);
            Assert.That(active.GetValue(entrance), Is.False);
            yield return null;
            yield return null;
        }

        private void InstallParty(bool staggered)
        {
            var type = typeof(BattlePrototype);
            var content = (EncounterData)type.GetField("content", PrivateInstance).GetValue(scene);
            var roster = content.Party.OrderBy(unit => unit.Position).ToArray();
            var guard = roster[0].Character;
            var champion = new CharacterDefinition(guard.Id, guard.Name, guard.Profession, guard.Personality,
                guard.BaseStats, guard.ActionInterval, guard.BasicAttack, rosterNumber: guard.RosterNumber, stage: 3);
            var singer = content.CharacterCatalog.Single(character => character.Id == "Chant");
            var members = roster.Select((unit, index) =>
            {
                var character = staggered && index == 0 ? champion : staggered && index == 3 ? singer : unit.Character;
                return new PartyMemberStart(unit.Id, character, unit.Position, character.BaseStats.Health);
            });
            var party = new PartyRun(members, Array.Empty<EquipmentDefinition>());
            var gear = content.StartingEquipment.First(item => item.Effect == EquipmentEffect.StoneArmor);
            foreach (var member in party.Members.Take(staggered ? 2 : 1))
            {
                int count = staggered ? member.EquipmentIds.Count : 1;
                for (int slot = 0; slot < count; slot++)
                    Assert.That(party.TryEquip(member.Id, slot, party.AddEquipment(gear).Id), Is.True);
            }
            if (!staggered)
            {
                string member = party.Members.Single(entry => entry.Position == 3).Id;
                for (int slot = 0; slot < 2; slot++)
                    Assert.That(party.TryEquip(member, slot, party.AddEquipment(gear).Id), Is.True);
            }
            type.GetField("run", PrivateInstance).SetValue(scene, party);
            type.GetMethod("ResetDemo", PrivateInstance).Invoke(scene, new object[] { false });
        }

        private static void AssertStaggered(VisualElement card, int expected)
        {
            var tiles = card.Q("equipment-slots").Children().ToArray();
            Assert.That(tiles.Length, Is.EqualTo(expected));
            var front = tiles.Take(3).Select(tile => tile.worldBound).ToArray();
            var rear = tiles.Skip(3).Select(tile => tile.worldBound).ToArray();
            Assert.That(front.Select(tile => tile.center.x), Is.Ordered.Ascending);
            float rearCenter = expected == 5 ? front[1].center.x : (front[0].center.x + front[1].center.x) * .5f;
            Assert.That(rear.Average(tile => tile.center.x), Is.EqualTo(rearCenter).Within(1.5f));
            Assert.That(rear.All(tile => tile.center.y < front[0].center.y - 16), Is.True);
            float pixel = 1 / card.panel.scaledPixelsPerPoint;
            foreach (var (tile, index) in tiles.Select((tile, index) => (tile, index)))
            {
                Assert.That(tile.style.width.value.value, Is.EqualTo(index < 3 ? 28 : 25.2f).Within(pixel * .5f));
                Assert.That(tile.Q("equipment-icon").worldBound.width, Is.EqualTo(tile.worldBound.width).Within(.05f));
                Assert.That(tile.worldBound.xMin, Is.GreaterThanOrEqualTo(card.worldBound.xMin));
                Assert.That(tile.worldBound.xMax, Is.LessThanOrEqualTo(card.worldBound.xMax));
            }
        }
    }
}
