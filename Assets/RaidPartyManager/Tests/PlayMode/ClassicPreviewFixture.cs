#if UNITY_EDITOR && !RPM_RETRO_ONLY
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using UnityEngine;

namespace RaidPartyManager.Tests
{
    // These legacy integration tests intentionally exercise both renderers in the
    // editor. The shipping-mode tests live outside this namespace and use the lock.
    [SetUpFixture]
    public sealed class ClassicPreviewFixture
    {
        private const string Pref = "Art.RetroMode";
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
        private static readonly System.Type Mode = typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation.RetroMode");
        private static readonly PropertyInfo Locked = Mode.GetProperty("Locked", Hidden);
        private static readonly PropertyInfo Enabled = Mode.GetProperty("Enabled", Hidden);
        private int? previous;

        [OneTimeSetUp]
        public void AllowEditorPreviews()
        {
            previous = PlayerPrefs.HasKey(Pref) ? PlayerPrefs.GetInt(Pref) : null;
            Locked.SetValue(null, false);
            Enabled.SetValue(null, true);
            Enabled.SetValue(null, false);
        }

        [OneTimeTearDown]
        public void RestoreLock()
        {
            Enabled.SetValue(null, true);
            Locked.SetValue(null, true);
            if (previous.HasValue) PlayerPrefs.SetInt(Pref, previous.Value);
            else PlayerPrefs.DeleteKey(Pref);
            PlayerPrefs.Save();
        }
    }
}
#endif
