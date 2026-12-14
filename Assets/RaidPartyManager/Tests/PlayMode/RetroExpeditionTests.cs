#if UNITY_EDITOR && !RPM_RETRO_ONLY
using System.Collections;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Presentation;
using RaidPartyManager.Run;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RaidPartyManager.ShippingTests
{
    public sealed class RetroExpeditionTests
    {
        private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.NonPublic;
        private static System.Type Find(string name) =>
            typeof(BattlePrototype).Assembly.GetType("RaidPartyManager.Presentation." + name);

        [Test]
        public void UpdatedRecordingsUseTheirFullLoopLengths()
        {
            var compose = Find("RetroMusic").GetMethod("Compose", Hidden);
            int count = 0;
            foreach (string folder in new[] { "RegionalMusic", "BossMusic" })
            foreach (var recording in Resources.LoadAll<AudioClip>(folder))
            {
                var parts = recording.name.Split('-');
                object[] key = folder == "BossMusic" ? new object[] { "Dock", "Battle", recording.name }
                    : new object[] { parts[0], parts[1], null };
                var clip = (AudioClip)compose.Invoke(null, key);
                try
                {
                    Assert.That(clip.name, Is.EqualTo("FC-" + recording.name));
                    Assert.That(clip.length, Is.EqualTo(recording.length).Within(.002f), recording.name);
                    count++;
                }
                finally { Object.DestroyImmediate(clip); }
            }
            Assert.That(count, Is.EqualTo(25));
        }

        [UnityTest]
        public IEnumerator NormalPreferenceAndSaveCannotSwitchTheLockedTitle()
        {
            const string pref = "Art.RetroMode";
            int? previous = PlayerPrefs.HasKey(pref) ? PlayerPrefs.GetInt(pref) : null;
            var path = Find("AdventureFlow").GetField("checkpointPathOverride", Hidden);
            var oldPath = path.GetValue(null);
            string temp = Path.GetTempFileName();
            try
            {
                path.SetValue(null, temp);
                var save = new AdventureCheckpoint { Mode = CampaignMode.Normal, Floor = 1,
                    Party = new PartyCheckpoint { Day = 2, Members = new CheckpointMember[0] } };
                string json = JsonUtility.ToJson(save);
                File.WriteAllText(temp, json);
                PlayerPrefs.SetInt(pref, 0);
                yield return SceneManager.LoadSceneAsync("MainMenu");
                yield return null;
                var root = Object.FindAnyObjectByType<PrototypeSceneMenu>().GetComponent<UIDocument>().rootVisualElement;
                var mode = Find("RetroMode");
                Assert.That(mode.GetProperty("Locked", Hidden).GetValue(null), Is.True);
                mode.GetMethod("ChooseFromMenu", Hidden).Invoke(null, new object[] { false });
                Assert.That(mode.GetProperty("Enabled", Hidden).GetValue(null), Is.True);
                Assert.That(root.Q("menu-switch-mode"), Is.Null);
                Assert.That(root.Q("open-route"), Is.Null);
                Assert.That(root.Q("new-route"), Is.Not.Null);
                Assert.That(File.ReadAllText(temp), Is.EqualTo(json));
            }
            finally
            {
                path.SetValue(null, oldPath);
                File.Delete(temp);
                if (previous.HasValue) PlayerPrefs.SetInt(pref, previous.Value);
                else PlayerPrefs.DeleteKey(pref);
            }
        }
    }
}
#endif
