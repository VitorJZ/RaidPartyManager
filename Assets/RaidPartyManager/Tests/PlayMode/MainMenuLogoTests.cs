using System.Collections;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RaidPartyManager.Tests
{
    public sealed class MainMenuLogoTests
    {
        [UnityTest]
        public IEnumerator EnglishSubtitleUsesArtworkAndSettlesAtItsTextureAspectRatio()
        {
            yield return SceneManager.LoadSceneAsync("MainMenu");
            yield return new WaitForSecondsRealtime(2.3f);

            var menu = Object.FindAnyObjectByType<PrototypeSceneMenu>();
            Assert.That(menu, Is.Not.Null);
            var root = menu.GetComponent<UIDocument>().rootVisualElement;
            var subtitle = root.Q("logo-subtitle");
            Assert.That(subtitle, Is.Not.Null);
            Assert.That(subtitle, Is.Not.InstanceOf<Label>());

            var texture = subtitle.resolvedStyle.backgroundImage.texture;
            Assert.That(texture, Is.Not.Null);
            Assert.That(texture.name, Is.EqualTo("LogoSubtitle"));
            Assert.That(texture.width, Is.EqualTo(1500));
            Assert.That(texture.height, Is.EqualTo(180));

            var shine = Resources.Load<Texture2D>("MainMenu/Logo/LogoSubtitleShine");
            Assert.That(shine, Is.Not.Null);
            Assert.That(shine.width, Is.EqualTo(1500));
            Assert.That(shine.height, Is.EqualTo(180));

            Assert.That(subtitle.parent.resolvedStyle.opacity, Is.GreaterThan(.9f));
            Assert.That(subtitle.layout.width, Is.GreaterThan(0));
            Assert.That(subtitle.layout.height, Is.GreaterThan(0));
            Assert.That(subtitle.style.width.value.value / subtitle.style.height.value.value, Is.EqualTo(1500f / 180f).Within(.01f));
            Assert.That(subtitle.layout.height, Is.EqualTo(subtitle.layout.width * (180f / 1500f)).Within(1.5f));
        }
    }
}
