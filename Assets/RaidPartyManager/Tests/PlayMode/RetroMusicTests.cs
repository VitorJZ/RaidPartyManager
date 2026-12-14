using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using RaidPartyManager.Domain;
using RaidPartyManager.Presentation;
using RaidPartyManager.Run;
using UnityEngine;

namespace RaidPartyManager.Tests
{
    public sealed class RetroMusicTests
    {
        [Test]
        public void EachDistrictFacilityAndBossHasADistinctAudibleOpening()
        {
            const BindingFlags hidden = BindingFlags.Static | BindingFlags.NonPublic;
            var assembly = typeof(BattlePrototype).Assembly;
            var audio = assembly.GetType("RaidPartyManager.Presentation.GameAudio");
            var compose = assembly.GetType("RaidPartyManager.Presentation.RetroMusic").GetMethod("Compose", hidden);
            var settings = new[] { "EventSelect", "Town", "Tavern", "DockShop", "TalentMarket", "Camp" }
                .Select(scene => audio.GetMethod("SettingFor", hidden).Invoke(null, new object[] { scene }).ToString())
                .Concat(new[] { "Battle", "Elite", "RecruitmentWheel" }).ToArray();
            var recorded = Resources.LoadAll<AudioClip>("BossMusic").Select(c => c.name);
            var hunt = Enumerable.Range(1, DockRoute.Stages).Select(BloodMoonHunt.BossAt).Where(id => id != null);
            var openings = new HashSet<int>();

            Check("Dock", "MainMenu");
            foreach (string region in new[] { "Dock", "Graveyard", "Capital", "BloodMoon" })
                foreach (string setting in settings)
                    Check(region, setting);
            foreach (string boss in recorded.Union(hunt).Union(new[] { "EnemyBlockadeAdmiral", "EnemyDrownedLanternRay",
                "EnemyNamelessKing", "EnemySepulchralMatron", "EnemyRoyalEngine", "EnemyAstralGovernor",
                "EnemyCrucibleRegent", BloodMoonHunt.King + "-Coda", BloodMoonHunt.Twins + "-Solo" }))
                Check("Dock", "Battle", boss);

            void Check(string region, string setting, string boss = null)
            {
                var clip = (AudioClip)compose.Invoke(null, new object[] { region, setting, boss });
                try
                {
                    // Compare actual PCM, so renaming a shared clip cannot satisfy this check.
                    var samples = new float[clip.frequency];
                    Assert.That(clip.GetData(samples, 0), Is.True, clip.name);
                    Assert.That(samples.Any(s => Mathf.Abs(s) > .05f), Is.True, clip.name);
                    int hash = 17;
                    foreach (float sample in samples)
                        hash = unchecked(hash * 31 + Mathf.RoundToInt(sample * 32767));
                    Assert.That(openings.Add(hash), Is.True, clip.name);
                    Assert.That(clip.length, Is.GreaterThan(12), clip.name);
                    var edge = new float[64];
                    Assert.That(samples[0], Is.Zero, clip.name);
                    Assert.That(clip.GetData(edge, clip.samples - edge.Length), Is.True);
                    Assert.That(edge.All(sample => Mathf.Abs(sample) < .0001f), Is.True, clip.name);
                }
                finally { Object.DestroyImmediate(clip); }
            }
        }
    }
}
