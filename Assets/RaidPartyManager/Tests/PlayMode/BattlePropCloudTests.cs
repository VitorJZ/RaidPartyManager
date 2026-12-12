using System;
using System.Collections;
using System.Collections.Generic;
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
        private readonly MaterialPropertyBlock ink = new();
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
            var clearance = root.Q("audience-clearance").worldBound;
            Assert.That(clearance.yMin - apron.worldBound.yMax, Is.EqualTo(99f).Within(1f));
            var apronStyle = apron.resolvedStyle;
            // The top and bottom edges snap independently at fractional panel scales.
            Assert.That(apron.style.height.value.value, Is.EqualTo(66f));
            Assert.That(apronStyle.height, Is.EqualTo(66f).Within(1f / apron.panel.scaledPixelsPerPoint));
            Assert.That(apronStyle.marginTop + apronStyle.height + apronStyle.marginBottom, Is.EqualTo(108f).Within(1.5f));
            var lead = root.Q("party-position-1");
            float healthBottom = lead.Q("health-bar").worldBound.yMax;
            var status = lead.Q(className: "combat-conditions");
            float spaceBelowHealth = status.worldBound.height + status.resolvedStyle.marginTop;
            Assert.That(healthBottom, Is.InRange(clearance.yMin - spaceBelowHealth - 112f,
                clearance.yMin - spaceBelowHealth - 104f), "The apron must keep the lead actor at the original stage height.");
            var page = root.Q<ScrollView>("prototype");
            Assert.That(page.verticalScroller.resolvedStyle.display, Is.EqualTo(DisplayStyle.None));
            Assert.That(page.contentContainer.layout.height, Is.LessThanOrEqualTo(page.contentViewport.layout.height + 1));

            var reference = root.Q("equipment-position-3");
            var referenceSlots = reference.Q("equipment-slots");
            Assert.That(referenceSlots.childCount, Is.EqualTo(3));
            var theatre = scene.transform.Find("Paper Theatre");
            float cloudY = InPanel(theatre.Find("PropClouds/PropCloud-3").position).y;
            for (int position = 1; position <= 4; position++)
            {
                var card = root.Q($"party-position-{position}");
                var equipment = root.Q($"equipment-position-{position}");
                var energy = equipment.Q("equipment-energy");
                var slots = equipment.Q("equipment-slots");
                Assert.That(equipment.worldBound.center.x, Is.EqualTo(card.worldBound.center.x).Within(1));
                Assert.That(energy.worldBound.yMin, Is.GreaterThan(card.Q("health-bar").worldBound.yMax));
                Assert.That(energy.worldBound.height, Is.EqualTo(18).Within(1));
                Assert.That(slots.worldBound.yMin - energy.worldBound.yMax, Is.EqualTo(4).Within(1));
                Assert.That(slots.worldBound.height, Is.EqualTo(44).Within(1));
                Assert.That(energy.worldBound.center.y, Is.EqualTo(reference.Q("equipment-energy").worldBound.center.y).Within(2));
                foreach (var tile in slots.Children().Take(3))
                {
                    if (slots.childCount <= 3)
                        Assert.That(tile.worldBound.center.y, Is.EqualTo(referenceSlots.worldBound.center.y - 4).Within(1));
                    else
                        Assert.That(tile.worldBound.yMax, Is.EqualTo(slots.worldBound.yMax - 2).Within(1));
                }
                var group = theatre.Find($"PropClouds/PropCloud-{position}");
                Assert.That(InPanel(group.position).y, Is.EqualTo(cloudY).Within(2));
                var bank = group.Find("MainBank").GetComponent<MeshRenderer>();
                AssertMistCoverage(bank, slots);
                Assert.That(Outline(bank).Min(point => point.y), Is.GreaterThan(energy.worldBound.yMax),
                    $"The cloud quad at position {position} must clear the footlight row.");
                Assert.That(group.GetComponentsInChildren<MeshRenderer>().SelectMany(Outline).Min(point => point.y),
                    Is.GreaterThan(energy.worldBound.yMax), $"Every mist layer at position {position} must clear the footlights.");
            }

            // Check the actual seated cast, not just the shorter chair backs.
            var audience = Object.FindAnyObjectByType<DockPlayhouse>();
            var patrons = audience.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.sharedMaterial.shader.name == "RaidPartyManager/Auditorium cutout").ToArray();
            Assert.That(patrons, Is.Not.Empty);
            var gear = theatre.Find("StageEquipment").GetComponentsInChildren<MeshRenderer>();
            Assert.That(gear.Length, Is.EqualTo(15));
            float crown = patrons.Min(patron => InPanel(patron.bounds.max).y);
            Assert.That(gear.SelectMany(Outline).Max(p => p.y), Is.LessThan(crown + 2));
            Assert.That(gear.Max(r => r.sharedMaterial.renderQueue), Is.LessThan(patrons.Min(r => r.sharedMaterial.renderQueue)));
            Assert.That(gear.Min(r => r.bounds.min.z), Is.GreaterThan(patrons.Max(r => r.bounds.max.z)));
            Assert.That(apron.Q("equipment-icon").resolvedStyle.opacity, Is.Zero, "No overlay duplicate above the audience.");
            AssertStaggered(root.Q("equipment-position-1"), 5);
            AssertStaggered(root.Q("equipment-position-2"), 4);
            var dense = theatre.Find("PropClouds/PropCloud-1/MainBank").GetComponent<MeshRenderer>();
            Assert.That(dense.sharedMaterial.GetFloat("_Density"), Is.GreaterThan(.90f));
        }

        [UnityTest]
        public IEnumerator CloudsStayFullSizeAcrossModeChangesAndLoadouts()
        {
            InstallParty(staggered: true);
            yield return WaitForOpenStage();
            var mode = typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation.ChildrenMode")
                .GetProperty("Enabled", BindingFlags.Static | BindingFlags.NonPublic);
            const string key = "Art.ChildrenMode";
            bool saved = PlayerPrefs.HasKey(key);
            bool original = (bool)mode.GetValue(null);
            var theatre = scene.transform.Find("Paper Theatre");
            MeshRenderer Bank(int station) => theatre.Find($"PropClouds/PropCloud-{station}/MainBank").GetComponent<MeshRenderer>();
            try
            {
                foreach (bool miniature in new[] { true, false })
                {
                    mode.SetValue(null, miniature);
                    yield return null;
                    yield return null;
                    AssertFullBanks();
                }
            }
            finally
            {
                mode.SetValue(null, original);
                if (!saved) PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }

            void AssertFullBanks()
            {
                var reference = ProjectedSize(Bank(1));
                for (int station = 1; station <= 4; station++)
                {
                    var bank = Bank(station);
                    var size = ProjectedSize(bank);
                    var column = root.Q($"equipment-position-{station}");
                    var slots = column.Q("equipment-slots");
                    Assert.That(size.x, Is.EqualTo(reference.x).Within(2));
                    Assert.That(size.y, Is.EqualTo(reference.y).Within(1));
                    Assert.That(Outline(bank).Min(p => p.y), Is.GreaterThan(column.Q("equipment-energy").worldBound.yMax));
                    Assert.That(Outline(bank).Max(p => p.y), Is.EqualTo(slots.worldBound.yMax + 18).Within(1));
                    AssertMistCoverage(bank, slots);
                    var row = theatre.Find($"Footlights/FootlightRow-{station}");
                    for (int i = 0; i < row.childCount; i++)
                        Assert.That(Read(row.GetChild(i).GetComponent<MeshRenderer>(), "_BulbIndex"), Is.EqualTo(i));
                }
            }
        }

        [UnityTest]
        public IEnumerator ProjectedCloudQuadsHaveDepthAndStayVisibleWithoutEquipment()
        {
            InstallParty(staggered: false);
            yield return WaitForOpenStage();
            var clouds = scene.transform.Find("Paper Theatre/PropClouds");
            Assert.That(clouds, Is.Not.Null);
            Assert.That(clouds.childCount, Is.EqualTo(4));
            var stage = typeof(BattlePrototype).GetField("stage", PrivateInstance).GetValue(scene);
            var house = stage.GetType().GetField("house", PrivateInstance).GetValue(stage);
            Assert.That(house, Is.Not.Null);
            var dock = house.GetType().GetProperty("Set", PrivateInstance).GetValue(house);
            var atmosphere = (HashSet<MeshRenderer>)dock.GetType().GetField("Atmosphere", PrivateInstance).GetValue(dock);
            var names = new[] { "RearMist", "MainBank" }.Concat(Enumerable.Range(1, 6).Select(i => $"Wisp-{i:00}"));
            Mesh sharedQuad = null;
            Material sharedMaterial = null;
            for (int position = 1; position <= 4; position++)
            {
                var group = clouds.Find($"PropCloud-{position}");
                var layers = group.GetComponentsInChildren<MeshRenderer>();
                Assert.That(layers.Select(layer => layer.name), Is.EqualTo(names));
                for (int i = 0; i < layers.Length; i++)
                {
                    var layer = layers[i];
                    var mesh = layer.GetComponent<MeshFilter>().sharedMesh;
                    sharedQuad ??= mesh;
                    sharedMaterial ??= layer.sharedMaterial;
                    Assert.That(mesh, Is.SameAs(sharedQuad));
                    Assert.That(mesh.vertexCount, Is.EqualTo(4));
                    Assert.That(layer.sharedMaterial, Is.SameAs(sharedMaterial));
                    Assert.That(layer.enabled && layer.sharedMaterial.shader.isSupported, Is.True);
                    Assert.That(atmosphere, Does.Contain(layer));
                    Assert.That(Read(layer, "_LayerIndex"), Is.EqualTo(Mathf.Min(i, 2)));
                    Assert.That(layer.sortingOrder, Is.EqualTo(-5 + Mathf.Min(i, 2)));
                }
                Assert.That(layers[0].transform.localPosition.z, Is.GreaterThan(layers[1].transform.localPosition.z));
                Assert.That(layers.Skip(2).Max(layer => layer.transform.localPosition.z),
                    Is.LessThan(layers[1].transform.localPosition.z));

                var bankSize = ProjectedSize(layers[1]);
                Assert.That(Read(layers[1], "_Aspect"), Is.EqualTo(bankSize.x / bankSize.y).Within(.15f),
                    $"MainBank at position {position} must sample at its projected aspect ratio.");
                foreach (var wisp in layers.Skip(2))
                {
                    var size = ProjectedSize(wisp);
                    Assert.That(size.x / size.y, Is.InRange(1.1f, 2.1f),
                        $"{wisp.name} at position {position} must keep a rounded projected shape.");
                }

                var slots = root.Q($"equipment-position-{position}").Q("equipment-slots");
                AssertMistCoverage(layers[1], slots);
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

                var mark = InPanel(group.position);
                Assert.That(mark.x, Is.EqualTo(slots.worldBound.center.x).Within(1));
                Assert.That(mark.y, Is.EqualTo(slots.worldBound.center.y + 8).Within(1));
                Assert.That(sharedMaterial.GetFloat("_Density"), Is.EqualTo(.95f).Within(.001f));
                Assert.That(layers.Select(layer => Read(layer, "_Visibility")), Is.All.GreaterThan(.95f));
                Assert.That(bankSize.x, Is.EqualTo(Mathf.Min(142, slots.parent.worldBound.width + 22)).Within(1));
                Assert.That(bankSize.y, Is.EqualTo(64).Within(1));
            }
        }

        [UnityTest]
        public IEnumerator StageKeepsTheSameArtworkAndSizeAcrossQualityPlates()
        {
            var type = typeof(BattlePrototype);
            var party = (PartyRun)type.GetField("run", PrivateInstance).GetValue(scene);
            var content = (EncounterData)type.GetField("content", PrivateInstance).GetValue(scene);
            var gear = content.StartingEquipment.First(item => item.Effect == EquipmentEffect.StoneArmor);
            var qualities = new[] { ItemQuality.Standard, ItemQuality.Gold, ItemQuality.Diamond };
            string owner = party.Members.Single(member => member.Position == 1).Id;
            for (int i = 0; i < qualities.Length; i++)
                Assert.That(party.TryEquip(owner, i, party.AddEquipment(gear.WithQuality(qualities[i])).Id), Is.True);
            type.GetMethod("ResetDemo", PrivateInstance).Invoke(scene, new object[] { false });
            yield return WaitForOpenStage();

            var props = scene.transform.Find("Paper Theatre/StageEquipment").GetComponentsInChildren<MeshRenderer>();
            var slots = root.Q("equipment-position-1").Q("equipment-slots");
            for (int i = 0; i < qualities.Length; i++)
            {
                var icon = slots[i].Q<Image>();
                var prop = props.Single(r => Mathf.Abs(InPanel(r.transform.position).x - icon.worldBound.center.x) < 1);
                prop.GetPropertyBlock(ink);
                Assert.That(ink.GetTexture("_MainTex"), Is.SameAs(content.IconFor(gear.Id)));
                Assert.That(ink.GetTexture("_Plate"), Is.SameAs(icon.resolvedStyle.backgroundImage.texture));
                Assert.That(ink.GetFloat("_HasPlate"), Is.EqualTo(i == 0 ? 0f : 1f));
                Assert.That(Vector2.Distance(ProjectedSize(prop), slots[0].worldBound.size), Is.LessThan(.1f));
            }
        }

        [UnityTest]
        public IEnumerator InspectingAPropSettlesTheArtworkWithoutMovingItsSlot()
        {
            InstallParty(staggered: false);
            yield return WaitForOpenStage();
            var slot = root.Q("equipment-position-1").Q("equipment-slot-1");
            var bounds = slot.worldBound;
            var prop = PropAt(slot);
            var mouse = new Event { type = EventType.MouseMove, mousePosition = bounds.center };
            using (var enter = PointerEnterEvent.GetPooled(mouse))
            {
                enter.target = slot;
                slot.SendEvent(enter);
            }
            yield return new WaitForSecondsRealtime(.25f);
            Assert.That(root.Q("equipment-tooltip"), Is.Not.Null);
            prop.GetPropertyBlock(ink);
            var pose = ink.GetVector("_Pose");
            Assert.That(pose.w, Is.EqualTo(1));
            Assert.That(pose.x, Is.Zero);
            Assert.That(pose.y, Is.Zero);
            Assert.That(slot.worldBound, Is.EqualTo(bounds));

            using (var leave = PointerLeaveEvent.GetPooled(mouse))
            {
                leave.target = slot;
                slot.SendEvent(leave);
            }
            yield return new WaitForSecondsRealtime(.25f);
            prop.GetPropertyBlock(ink);
            Assert.That(ink.GetVector("_Pose").w, Is.Zero);
            Assert.That(root.Q("equipment-tooltip"), Is.Null);
        }

        private MeshRenderer PropAt(VisualElement slot) => scene.transform.Find("Paper Theatre/StageEquipment")
            .GetComponentsInChildren<MeshRenderer>()
            .Single(prop => Vector2.Distance(InPanel(prop.transform.position), slot.worldBound.center) < 1);

        [UnityTest]
        public IEnumerator RecessedFootlightsFollowEnergyAndHideWithTheHud()
        {
            InstallParty(staggered: false);
            yield return WaitForOpenStage();
            var theatre = scene.transform.Find("Paper Theatre");
            var lights = theatre.Find("Footlights");
            Assert.That(lights, Is.Not.Null);
            Assert.That(lights.childCount, Is.EqualTo(4));
            for (int position = 1; position <= 4; position++)
            {
                var row = lights.Find($"FootlightRow-{position}");
                var cells = root.Q($"equipment-position-{position}").Q("equipment-energy");
                Assert.That(row.childCount, Is.EqualTo(cells.childCount));
                for (int i = 0; i < row.childCount; i++)
                {
                    var fixture = row.Find($"Footlight-{i + 1}");
                    var lens = fixture.GetComponent<MeshRenderer>();
                    AssertSolidMesh(lens);
                    Assert.That(lens.enabled && lens.sharedMaterial.shader.isSupported, Is.True);
                    Assert.That(Read(lens, "_LampLight"), Is.GreaterThan(.95f));
                    var point = InPanel(fixture.position);
                    Assert.That(point.x, Is.EqualTo(cells[i].worldBound.center.x).Within(1));
                    Assert.That(point.y, Is.InRange(cells[i].worldBound.yMin, cells[i].worldBound.yMax));
                    var floor = theatre.Find("Stage floor").GetComponent<MeshRenderer>();
                    Assert.That(lens.bounds.min.y, Is.EqualTo(floor.bounds.max.y).Within(.01f));
                    Assert.That(ProjectedSize(lens).x, Is.GreaterThan(24));
                    Assert.That(fixture.Find("Deck reflection").forward.y, Is.EqualTo(-1).Within(.001f));
                }
            }

            var first = lights.Find("FootlightRow-1/Footlight-1");
            var socket = first.GetComponent<MeshRenderer>();
            var halo = first.Find("Warm air").GetComponent<MeshRenderer>();
            var props = theatre.Find("StageEquipment").GetComponentsInChildren<MeshRenderer>();
            Assert.That(props.Length, Is.EqualTo(12));
            Assert.That(props.All(prop => prop.enabled && prop.sharedMaterial.shader.isSupported), Is.True);
            var clouds = theatre.Find("PropClouds");
            var cloudLayers = clouds.GetComponentsInChildren<MeshRenderer>();
            var main = clouds.Find("PropCloud-1/MainBank").GetComponent<MeshRenderer>();
            var empty = clouds.Find("PropCloud-2/MainBank").GetComponent<MeshRenderer>();
#if UNITY_EDITOR
            foreach (var renderer in new[] { socket, main, props[0] })
                Assert.That(UnityEditor.ShaderUtil.GetShaderMessages(renderer.sharedMaterial.shader)
                    .Where(message => message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                    .Select(message => message.message), Is.Empty);
#endif
            Assert.That(Read(main, "_LampLight"), Is.GreaterThan(.8f));
            var held = PropAt(root.Q("equipment-position-1").Q("equipment-slot-1"));
            Assert.That(Read(held, "_LampLight"), Is.GreaterThan(.8f));
            var energy = root.Q("equipment-position-1").Q("equipment-energy");
            var paintEnergy = energy.GetType().GetMethod("Paint", new[] { typeof(BattleEnergy) });
            paintEnergy.Invoke(energy, new object[] { new BattleEnergy(2, 0) });
            Assert.That(energy.Children().All(cell => cell.ClassListContains("footlight-out")), Is.True);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(Read(main, "_LampLight"), Is.Zero);
            Assert.That(Read(held, "_LampLight"), Is.Zero);
            Assert.That(Read(empty, "_LampLight"), Is.GreaterThan(.8f));
            Assert.That(Read(socket, "_LampLight"), Is.Zero);
            Assert.That(Read(halo, "_LampLight"), Is.Zero);
            Assert.That(halo.enabled, Is.False);
            Assert.That(socket.enabled && socket.gameObject.activeInHierarchy, Is.True);

            var apron = root.Q("battle-apron");
            apron.style.scale = new Scale(Vector2.zero);
            yield return null;
            yield return null;
            foreach (var layer in cloudLayers) AssertHidden(layer);
            Assert.That(socket.gameObject.activeInHierarchy, Is.False);
            Assert.That(props.All(prop => !prop.enabled), Is.True);
            apron.style.scale = new Scale(Vector2.one);
            yield return null;
            yield return null;
            Assert.That(cloudLayers.Select(layer => layer.enabled), Is.All.True);
            Assert.That(cloudLayers.Select(layer => Read(layer, "_Visibility")), Is.All.GreaterThan(.95f));
            Assert.That(Read(socket, "_Visibility"), Is.GreaterThan(.95f));

            paintEnergy.Invoke(energy, new object[] { new BattleEnergy(5, 5) });
            yield return null;
            yield return null;
            Assert.That(energy.childCount, Is.EqualTo(5));
            Assert.That(lights.Find("FootlightRow-1").childCount, Is.EqualTo(5));
            // UI Toolkit rounds the two edges separately, at the panel's device scale.
            float pixel = 1f / energy.panel.scaledPixelsPerPoint;
            Assert.That(energy.Children().Select(cell => cell.style.width.value.value), Is.All.EqualTo(88f / 5));
            Assert.That(energy.Children().Select(cell => cell.worldBound.width), Is.All.EqualTo(88f / 5).Within(pixel));
            Assert.That(energy.Children().Select(cell => cell.worldBound.height), Is.All.EqualTo(18).Within(pixel));
            Assert.That(energy.Children().All(cell => cell.worldBound.xMin >= energy.parent.worldBound.xMin - 1 &&
                cell.worldBound.xMax <= energy.parent.worldBound.xMax + 1), Is.True);

            paintEnergy.Invoke(energy, new object[] { new BattleEnergy(Rules.MaximumEnergy, 0) });
            yield return null;
            yield return null;
            var maxRow = lights.Find("FootlightRow-1");
            Assert.That(maxRow.childCount, Is.EqualTo(Rules.MaximumEnergy));
            float edge = energy.worldBound.xMin;
            foreach (Transform fixture in maxRow)
            {
                var seat = Outline(fixture.GetComponent<MeshRenderer>()).ToArray();
                Assert.That(seat.Min(p => p.x), Is.GreaterThan(edge));
                edge = seat.Max(p => p.x);
            }
            Assert.That(edge, Is.LessThan(energy.worldBound.xMax));

            var entrance = typeof(BattlePrototype).GetField("entrance", PrivateInstance).GetValue(scene);
            entrance.GetType().GetProperty("HudOpacity").GetSetMethod(true).Invoke(entrance, new object[] { 0f });
            yield return null;
            yield return null;
            foreach (var layer in cloudLayers) AssertHidden(layer);
            Assert.That(socket.gameObject.activeInHierarchy, Is.False);
            Assert.That(props.All(prop => !prop.enabled), Is.True);
        }

        private void AssertMistCoverage(MeshRenderer bank, VisualElement slots)
        {
            // Check the projected bank against the actual slots, including empty markers.
            var size = ProjectedSize(bank);
            var center = InPanel(bank.transform.position);
            float left = center.x - size.x * .5f;
            float right = center.x + size.x * .5f;
            float solidBottom = center.y + size.y * .5f * .76f;
            foreach (var tile in slots.Children())
            {
                Assert.That(tile.worldBound.xMin - left, Is.GreaterThan(8));
                Assert.That(right - tile.worldBound.xMax, Is.GreaterThan(8));
                Assert.That(solidBottom - tile.worldBound.yMax, Is.GreaterThan(5));
            }
        }

        private Vector2 InPanel(Vector3 position)
        {
            var point = Camera.main.WorldToViewportPoint(position);
            var panel = root.worldBound;
            return new Vector2(panel.xMin + point.x * panel.width, panel.yMax - point.y * panel.height);
        }

        // The mesh bounds also include the shader's travelling dispersal.
        private IEnumerable<Vector2> Outline(MeshRenderer renderer) => renderer.GetComponent<MeshFilter>().sharedMesh.vertices
            .Select(vertex => InPanel(renderer.transform.TransformPoint(vertex)));

        private Vector2 ProjectedSize(MeshRenderer renderer)
        {
            var outline = Outline(renderer).ToArray();
            return new Vector2(outline.Max(point => point.x) - outline.Min(point => point.x),
                outline.Max(point => point.y) - outline.Min(point => point.y));
        }

        private float Read(MeshRenderer renderer, string property)
        {
            renderer.GetPropertyBlock(ink);
            return ink.GetFloat(property);
        }

        private static void AssertSolidMesh(MeshRenderer renderer)
        {
            var mesh = renderer.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(mesh.vertexCount, Is.GreaterThan(32));
            Assert.That(mesh.vertices.Max(vertex => vertex.z) - mesh.vertices.Min(vertex => vertex.z), Is.GreaterThan(.05f));
        }

        private void AssertHidden(MeshRenderer layer)
        {
            Assert.That(Read(layer, "_Visibility"), Is.Zero);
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
            var members = roster.Select(unit =>
            {
                var character = staggered && unit.Position == 2
                    ? content.CharacterCatalog.Single(entry => entry.Id == "HeavyBulwark") : unit.Character;
                return new PartyMemberStart(unit.Id, character, unit.Position, character.BaseStats.Health);
            });
            var party = new PartyRun(members, Array.Empty<EquipmentDefinition>(), contractsEnabled: false);
            if (staggered)
            {
                var checkpoint = new AdventureRun(party, content.CharacterCatalog, content.StartingEquipment, false, new System.Random(6)).CheckpointForExit();
                foreach (var member in checkpoint.Party.Members)
                {
                    // Removing the randomly assigned Sturdy trait must also remove its two HP.
                    member.Health = member.StartingHealth;
                    member.Trait = PlayerTrait.None;
                    member.Slots = new string[3];
                }
                var front = checkpoint.Party.Members.Single(member => member.Position == 1);
                front.Super = true;
                front.SuperAttack = roster[0].Character.BaseStats.Attack;
                front.SuperDefense = roster[0].Character.BaseStats.Defense;
                front.SuperSpecialDefense = roster[0].Character.BaseStats.SpecialDefense;
                front.SuperHealth = front.Health;
                front.Trait = PlayerTrait.Warehouse;
                front.Slots = new string[5];
                var second = checkpoint.Party.Members.Single(member => member.Position == 2);
                second.Trait = PlayerTrait.Warehouse;
                second.Slots = new string[4];
                party = AdventureRun.RestoreCheckpoint(checkpoint, content.CharacterCatalog, content.StartingEquipment,
                    contractsEnabled: false).Party;
            }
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
            var art = (BattleStageArt)type.GetField("stageArt", PrivateInstance).GetValue(scene);
            var backgrounds = type.GetField("battleBackgrounds", PrivateInstance);
            var harbour = ((Texture2D[])backgrounds.GetValue(scene)).Single(background => art.For(background)?.moored == true);
            backgrounds.SetValue(scene, new[] { harbour });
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
            foreach (var tile in rear)
                Assert.That(front[0].yMax - tile.yMax, Is.EqualTo(16f).Within(1f));
            float pixel = 1 / card.panel.scaledPixelsPerPoint;
            foreach (var (tile, index) in tiles.Select((tile, index) => (tile, index)))
            {
                Assert.That(tile.style.width.value.value, Is.EqualTo(index < 3 ? 28 : 25.2f).Within(pixel * .5f));
                Assert.That(tile.Q("equipment-icon").worldBound.width, Is.EqualTo(tile.worldBound.width).Within(.05f));
                Assert.That(tile.worldBound.xMin, Is.GreaterThanOrEqualTo(card.worldBound.xMin));
                Assert.That(tile.worldBound.xMax, Is.LessThanOrEqualTo(card.worldBound.xMax));
                Assert.That(tile.worldBound.yMin, Is.GreaterThanOrEqualTo(tile.parent.worldBound.yMin));
                Assert.That(tile.worldBound.yMax, Is.LessThanOrEqualTo(tile.parent.worldBound.yMax));
            }
        }
    }
}
