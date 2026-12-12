using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RaidPartyManager.Tests
{
    public sealed class MiniatureStageTests
    {
        private const string Preference = "Art.ChildrenMode";
        private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly PropertyInfo Enabled = typeof(PrototypeSceneMenu).Assembly
            .GetType("RaidPartyManager.Presentation.ChildrenMode").GetProperty("Enabled", PrivateStatic);
        private int? previous;

        [SetUp]
        public void SetUp()
        {
            previous = PlayerPrefs.HasKey(Preference) ? PlayerPrefs.GetInt(Preference) : null;
            Enabled.SetValue(null, false);
            PlayerPrefs.DeleteKey(Preference);
        }

        [TearDown]
        public void TearDown()
        {
            Enabled.SetValue(null, previous.GetValueOrDefault() != 0);
            if (previous.HasValue) PlayerPrefs.SetInt(Preference, previous.Value);
            else PlayerPrefs.DeleteKey(Preference);
            PlayerPrefs.Save();
        }

        private static Toggle OpenSettings(Component owner)
        {
            var root = owner.GetComponent<UIDocument>().rootVisualElement;
            var button = root.Q<Button>("open-settings");
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
            var toggle = root.Q<Toggle>("settings-children-mode");
            Assert.That(toggle, Is.Not.Null);
            Assert.That(toggle.text, Is.EqualTo("儿童模式"));
            return toggle;
        }

        [UnityTest]
        public IEnumerator MenuSwitchesTheMovingBackdropWithoutReloading()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            var menu = Object.FindAnyObjectByType<PrototypeSceneMenu>();
            var strip = menu.GetComponent<UIDocument>().rootVisualElement.Q("menu-promenade-strip");
            float deadline = Time.realtimeSinceStartup + 4;
            while (strip.childCount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            var tile = strip.Q<Image>();
            var original = tile.image;
            var painting = Resources.Load<Texture2D>("Miniatures/Sky/MistboundPromenade");
            Assert.That(painting, Is.Not.Null.And.Not.SameAs(original));
            var toggle = OpenSettings(menu);
            Assert.That(toggle.value, Is.False);
            foreach (bool on in new[] { true, false })
            {
                toggle.value = on;
                Assert.That(PlayerPrefs.GetInt(Preference, -1), Is.EqualTo(on ? 1 : 0));
                Assert.That(Shader.GetGlobalFloat("_RPMChildrenMode"), Is.EqualTo(on ? 1f : 0f));
                var expected = on ? painting : original;
                deadline = Time.realtimeSinceStartup + 4;
                while (tile.image != expected && Time.realtimeSinceStartup < deadline) yield return null;
                Assert.That(tile.image, Is.SameAs(expected));
                var title = menu.GetComponent<UIDocument>().rootVisualElement.Q("menu-harbour-title");
                Assert.That(title.style.display.value, Is.EqualTo(on ? DisplayStyle.Flex : DisplayStyle.None));
                Assert.That(title.style.backgroundImage.value.texture, Is.Not.Null);
                var sky = strip.parent.Q("menu-miniature-sky");
                Assert.That(sky != null, Is.EqualTo(on));
                if (on) Assert.That(sky.Q<Image>("menu-balloon-basket").image, Is.Not.Null);
            }
        }

        private static Texture Artwork(MeshRenderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetTexture("_MainTex");
        }

        [UnityTest]
        public IEnumerator TownRepaintsTheSceneryAndShopKeepsMerchandise()
        {
            typeof(DockTown).Assembly.GetType("RaidPartyManager.Presentation.AdventureFlow")
                .GetMethod("Reset", PrivateStatic).Invoke(null, null);
            yield return SceneManager.LoadSceneAsync("Town");
            yield return null;
            var town = Object.FindAnyObjectByType<DockTown>();
            var stage = town.transform.Find("Service theatre");
            var sky = stage.Find("Distant harbour").GetComponent<MeshRenderer>();
            var facility = stage.Find("Facility 0").GetComponent<MeshRenderer>();
            var actor = stage.Find("Resident 0").GetComponent<MeshRenderer>();
            var original = Artwork(facility);
            var cast = Artwork(actor);
            var toggle = OpenSettings(town);
            toggle.value = true;
            Assert.That(Artwork(sky), Is.Not.Null.And.SameAs(Resources.Load<Texture2D>("Miniatures/Sky/Town")));
            Assert.That(Artwork(facility), Is.Not.Null.And.SameAs(Resources.Load<Texture2D>("Miniatures/Set/Recruit-Flat")));
            Assert.That(Artwork(facility), Is.Not.SameAs(original));
            Assert.That(Artwork(actor), Is.Not.Null.And.SameAs(cast));
            var layers = stage.Find("Miniature scenery");
            Assert.That(layers, Is.Not.Null);
            var vessel = layers.Find("Harbour skiff");
            var sail = vessel.Find("Sail");
            var wake = layers.Find("Wake");
            var lamp = layers.Find("Pendulum");
            var start = vessel.position;
            var firstSail = sail.localRotation;
            var firstWake = wake.localScale;
            var firstAngle = lamp.localRotation;
            yield return new WaitForSecondsRealtime(.32f);
            var heading = town.GetComponent<UIDocument>().rootVisualElement.Q(className: "adventure-place");
            var name = heading.Q<Label>();
            Assert.That(name.worldBound.width, Is.GreaterThan(name.worldBound.height * 2));
            Assert.That(vessel.position, Is.Not.EqualTo(start));
            Assert.That(sail.localRotation, Is.Not.EqualTo(firstSail));
            Assert.That(wake.localScale, Is.Not.EqualTo(firstWake));
            Assert.That(lamp.localRotation, Is.Not.EqualTo(firstAngle));
            Assert.That(layers.GetComponentsInChildren<Collider>(), Is.Empty);
            toggle.value = false;
            Assert.That(layers.gameObject.activeSelf, Is.False);
            Assert.That(Artwork(facility), Is.SameAs(original));
            toggle.value = true;
            Assert.That(layers.gameObject.activeSelf, Is.True);
            Assert.That(stage.GetComponentsInChildren<MeshRenderer>().Count(r => r.name == "Sail"), Is.EqualTo(1));

            yield return SceneManager.LoadSceneAsync("DockShop");
            yield return null;
            var shop = Object.FindAnyObjectByType<DockShop>();
            var lantern = shop.transform.Find("Service theatre/Miniature scenery/Pendulum/Lamp");
            Assert.That(Artwork(lantern.GetComponent<MeshRenderer>()), Is.Not.Null);
            var stock = shop.GetComponentsInChildren<MeshRenderer>()
                .Where(r => r.name is "Stock artwork" or "Scroll emblem").ToArray();
            Assert.That(stock, Is.Not.Empty);
            var textures = stock.Select(Artwork).ToArray();
            var shopToggle = OpenSettings(shop);
            Assert.That(shopToggle.value, Is.True);
            shopToggle.value = false;
            Assert.That(stock.Select(Artwork), Is.EqualTo(textures));
        }
    }
}
