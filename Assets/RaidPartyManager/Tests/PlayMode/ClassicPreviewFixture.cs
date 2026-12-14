#if UNITY_EDITOR && !RPM_RETRO_ONLY
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using UnityEngine;

namespace RaidPartyManager.Tests
{
    // Start the scene fixtures in normal mode regardless of the editor user's last menu choice.
    [SetUpFixture]
    public sealed class ClassicPreviewFixture
    {
        private const string Pref = "Art.RetroMode";
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly System.Type Mode = typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation.RetroMode");
        private static readonly PropertyInfo Enabled = Mode.GetProperty("Enabled", Hidden);
        private int? previous;

        [OneTimeSetUp]
        public void StartInNormalMode()
        {
            previous = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            Enabled.SetValue(null, false);
        }

        [OneTimeTearDown]
        public void RestoreMenuChoice()
        {
            Enabled.SetValue(null, previous == 1);
            if (!previous.HasValue) PlayerPrefs.DeleteKey(Pref);
            PlayerPrefs.Save();
        }
    }
}
#endif
