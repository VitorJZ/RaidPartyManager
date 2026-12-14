using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RaidPartyManager.Battle;
using RaidPartyManager.Content;
using RaidPartyManager.Domain;
using RaidPartyManager.Run;
using UnityEditor;

namespace RaidPartyManager.Tests
{
    public sealed class CharacterSyncTests
    {
        [Test]
        public void PassiveDescriptionsUseTheRightProgressionValues()
        {
            CharacterDefinition Character(string id) => AssetDatabase.LoadAssetAtPath<CharacterAsset>(
                $"Assets/RaidPartyManager/PrototypeData/{id}.asset").ToDefinition();
            var archer = Character("EclipseArcher");
            Assert.That(archer.CanSuperTrain, Is.True);
            var superArcher = SuperTraining.Form(archer, archer.BaseStats);
            Assert.That(archer.TraitText, Does.Contain($"{archer.TraitPower}层中毒"));
            Assert.That(superArcher.TraitText, Does.Contain($"{superArcher.TraitPower}层中毒"));
            var weaver = Character("VoidWeaver");
            Assert.That(weaver.TraitText, Does.Contain("魔法伤害"));
            Assert.That(SuperTraining.Form(weaver, weaver.BaseStats).TraitText, Does.Contain("2段为魔法伤害"));
            Assert.That(StatusRules.For(StatusKind.Doom).Description, Does.Contain("每层").And.Contain("10%"));
        }

        [Test]
        public void CodexUsesAuthoredArtAndBiographiesAcrossAllThreeRegions()
        {
            var codex = UnityEngine.Resources.Load<CharacterCodexAsset>("CharacterCodex");
            Assert.That(codex, Is.Not.Null);
            Assert.That(codex.Paper, Is.Not.Null);
            var regions = new[] { "Roadside", "WhisperingGraveyard", "ClockworkCapital" }.Select(region =>
                AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                    $"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData()).ToArray();
            var characters = regions.SelectMany(region => region.CharacterCatalog).Select(character => character.Id).Distinct().ToArray();
            var entries = codex.Entries(characters).ToArray();
            Assert.That(entries.Select(entry => entry.Character.Id), Is.EquivalentTo(characters));
            foreach (var entry in entries)
            {
                Assert.That(entry.Portrait != null || entry.BattleSheet != null, Is.True, entry.Character.Id);
                Assert.That(entry.Biography, Is.Not.Null.And.Not.Empty, entry.Character.Id);
            }
            Assert.That(entries.Where(entry => entry.IsEnemy).Select(entry => entry.Region).Distinct().Count(), Is.EqualTo(3));
            Assert.That(codex.Entries(Array.Empty<string>()), Is.Empty);

            var ids = regions.SelectMany(region => region.StartingEquipment.Concat(region.SkillBooks).Append(region.VictoryReward))
                .Where(item => item != null).Select(item => item.Id).Distinct().ToArray();
            var items = codex.Items(ids).ToArray();
            Assert.That(items.Select(entry => entry.Item.Id), Is.EquivalentTo(ids));
            foreach (var entry in items)
            {
                Assert.That(entry.Icon, Is.Not.Null, entry.Item.Id);
                Assert.That(entry.Biography, Is.Not.Null.And.Not.Empty, entry.Item.Id);
            }
        }

        [Test]
        public void CampAndTavernSeatedSheetsContainSixteenVisiblePoses()
        {
            var scene = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();
            foreach (var actor in scene.CharacterCatalog.Where(c => c.RosterNumber > 0))
            {
                var art = scene.CampSpriteFor(actor.Id);
                Assert.That(art, Is.Not.Null, actor.Id);
                // Decode a temporary copy so the imported textures can stay GPU-only.
                var image = new UnityEngine.Texture2D(2, 2, UnityEngine.TextureFormat.RGBA32, false);
                try
                {
                    var source = System.IO.File.ReadAllBytes(AssetDatabase.GetAssetPath(art));
                    Assert.That(UnityEngine.ImageConversion.LoadImage(image, source), Is.True, actor.Id);
                    Assert.That(image.width % 4 == 0 && image.height % 4 == 0, Is.True, actor.Id);
                    var pixels = image.GetPixels32();
                    int w = image.width / 4, h = image.height / 4;
                    for (int cell = 0; cell < 16; ++cell)
                    {
                        int left = cell % 4 * w, bottom = (3 - cell / 4) * h;
                        int visible = 0;
                        for (int y = bottom; y < bottom + h; ++y)
                            for (int x = left; x < left + w; ++x)
                                if (pixels[y * image.width + x].a >= 64) ++visible;
                        Assert.That(visible, Is.GreaterThan(w * h / 50), $"{actor.Id}, seated cel {cell + 1}");
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(image);
                }
            }
        }

        [Test]
        public void EveryPartyMemberCanLieDownInTheSoulWard()
        {
            var scene = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();
            foreach (var actor in scene.CharacterCatalog.Where(c => c.RosterNumber > 0))
            {
                var clip = UnityEngine.Resources.Load<UnityEngine.Texture2D>(
                    $"WardPatients/Animated/{actor.RosterNumber}");
                var pose = clip ?? UnityEngine.Resources.Load<UnityEngine.Texture2D>(
                    $"WardPatients/{actor.RosterNumber}");
                Assert.That(pose, Is.Not.Null, actor.Id);
                Assert.That(pose.width, Is.GreaterThan(pose.height), actor.Id);
            }
        }

        [Test]
        public void EveryRecruitHasAnExplicitPriceAndEvolutionPremiumIsAtMostOneQuarter()
        {
            var scene = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();
            var recruits = scene.CharacterCatalog.Where(c => c.RosterNumber > 0).ToArray();
            Assert.That(recruits.Length, Is.EqualTo(41));
            foreach (var character in recruits)
            {
                int price = PlayerMarket.BaseValue(character);
                Assert.That(price, Is.InRange(60, 115), character.Name);
                foreach (var form in recruits.Where(c => character.EvolutionIds.Contains(c.Id)))
                {
                    int evolvedPrice = PlayerMarket.BaseValue(form);
                    Assert.That(evolvedPrice, Is.GreaterThanOrEqualTo(price), form.Name);
                    Assert.That(4 * evolvedPrice, Is.LessThanOrEqualTo(5 * price),
                        character.Name + " → " + form.Name);
                }
            }
        }

        [Test]
        public void EncounterIncludesSyncedStatsRecruitsPortraitsAndEvolutions()
        {
            var scene = AssetDatabase.LoadAssetAtPath<EncounterAsset>(
                "Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();

            Assert.That(scene.Party.Select(unit => unit.Stats.Health), Is.EqualTo(new[] { 10, 7, 9, 8 }));
            Assert.That(scene.CharacterCatalog.Single(character => character.Id == "DawnHealer").BaseStats,
                Is.EqualTo(new Stats(2, 1, 2, 9)));
            Assert.That(scene.CharacterCatalog.Single(character => character.Id == "DivinePriest").BaseStats,
                Is.EqualTo(new Stats(4, 2, 2, 12)));
            Assert.That(scene.CharacterCatalog.Single(character => character.Id == "ValiantSoldier").BaseStats,
                Is.EqualTo(new Stats(6, 2, 2, 11)));
            Assert.That(scene.CharacterCatalog.Single(character => character.Id == "TwilightKnight").BaseStats,
                Is.EqualTo(new Stats(8, 2, 3, 12)));
            Assert.That(scene.CharacterCatalog.Where(character => character.RosterNumber > 0)
                .Select(character => character.RosterNumber), Is.EquivalentTo(Enumerable.Range(1, 41)));
            Assert.That(scene.CharacterCatalog.Where(character => character.RosterNumber > 0).Select(character => character.Skill),
                Is.All.Null);
            var singer = scene.CharacterCatalog.Single(character => character.RosterNumber == 36);
            Assert.That(singer.Trait, Is.EqualTo(CharacterTrait.SoakEnemyEachRound));
            Assert.That(scene.RecruitmentPool.Select(c => c.Id), Does.Not.Contain(singer.Id));
            Assert.That(scene.ProjectileFor(singer).name, Is.EqualTo("DeepSeaWhisper-WaveBlade"));
            Assert.That(scene.StatusIcon(StatusKind.Wet), Is.Not.Null);
            Assert.That(scene.StatusIcon(StatusKind.Evaporation), Is.Not.Null);
            Assert.That(scene.StatusIcon(StatusKind.ForestMark)?.name, Is.EqualTo("19-森之印"));
            var result = new BattleSimulator(random: new Random(11)).Simulate(new BattleRequest("tide",
                new[] { new Combatant("singer", singer, Side.Party, 1, singer.BaseStats, 15),
                    Fighter("front", Side.Enemy, 1, health: 100), Fighter("rear", Side.Enemy, 2, health: 100) }, singer.ActionInterval));
            Assert.That(result.Events.Count(e => e.ActorId == "singer" && e.TargetStatuses?.Contains("潮湿 1") == true &&
                e.ActionName == "深海轻语"), Is.EqualTo(1));
            var officer = scene.RecruitmentPool.Single(character => character.RosterNumber == 33);
            var archer = scene.RecruitmentPool.Single(character => character.RosterNumber == 34);
            var diSha = scene.RecruitmentPool.Single(character => character.RosterNumber == 35);
            var whiteFeather = scene.RecruitmentPool.Single(character => character.RosterNumber == 37);
            Assert.That(officer.Trait, Is.EqualTo(CharacterTrait.RevealEnemies));
            Assert.That(archer.Stage, Is.EqualTo(2));
            Assert.That(archer.BaseStats, Is.EqualTo(new Stats(8, 2, 1, 11)));
            Assert.That(archer.BattleFormId, Is.Null);
            Assert.That(diSha.Stage, Is.EqualTo(2));
            Assert.That(diSha.Profession, Is.EqualTo(Profession.Warrior));
            Assert.That(diSha.Reach, Is.EqualTo(AttackReach.Melee));
            Assert.That(diSha.BaseStats, Is.EqualTo(new Stats(5, 3, 2, 11)));
            Assert.That(diSha.Trait, Is.EqualTo(CharacterTrait.BorrowAllyAttack));
            Assert.That(diSha.BattleFormId, Is.Null);
            Assert.That(whiteFeather.Stage, Is.EqualTo(1));
            Assert.That(whiteFeather.Profession, Is.EqualTo(Profession.Archer));
            Assert.That(whiteFeather.Reach, Is.EqualTo(AttackReach.Ranged));
            Assert.That(whiteFeather.BaseStats, Is.EqualTo(new Stats(7, 1, 0, 9)));
            Assert.That(whiteFeather.Trait, Is.EqualTo(CharacterTrait.DoubleShot));
            var abyss = scene.CharacterCatalog.Single(c => c.RosterNumber == 40);
            var star = scene.CharacterCatalog.Single(c => c.RosterNumber == 41);
            Assert.That((abyss.Name, abyss.Stage, abyss.Profession, abyss.Reach, abyss.BaseStats),
                Is.EqualTo(("冥渊", 2, Profession.Support, AttackReach.Ranged, new Stats(4, 0, 0, 20))));
            Assert.That((star.Name, star.Stage, star.Profession, star.Reach, star.BaseStats),
                Is.EqualTo(("星罗", 2, Profession.Mage, AttackReach.Melee, new Stats(5, 1, 1, 14))));
            var branches = new[] { archer.Id, diSha.Id, abyss.Id, star.Id };
            Assert.That(whiteFeather.EvolutionIds, Is.EqualTo(branches));
            Assert.That(PlayerMarket.BaseValue(whiteFeather), Is.EqualTo(95));
            Assert.That(PlayerMarket.BaseValue(archer), Is.EqualTo(115));

            foreach (string branch in branches)
            {
                var party = new PartyRun(new[] { new PartyMemberStart("archer", whiteFeather, 1, whiteFeather.BaseStats.Health) },
                    Array.Empty<EquipmentDefinition>());
                var run = new AdventureRun(party, scene.CharacterCatalog, scene.StartingEquipment, true, new Random(19));
                Assert.That(run.Inspect(NodeKind.Camp), Is.True);
                Assert.That(run.EvolutionForms("archer").Select(form => form.Id), Is.EqualTo(branches));
                Assert.That(run.EvolveAtCamp("archer", branch), Is.True);
                Assert.That(party.Members.Single().Character.Id, Is.EqualTo(branch));
            }

            foreach (var entry in scene.CharacterCatalog.Where(character => character.RosterNumber > 0))
            {
                var portrait = scene.PortraitFor(entry.Id);
                Assert.That(portrait, Is.Not.Null, $"Missing party portrait for {entry.Name}.");
                Assert.That(portrait.name, Is.EqualTo(entry.Id + "-Expressive"), $"Wrong party portrait for {entry.Name}.");
                Assert.That((float)portrait.width / portrait.height, Is.InRange(0.625f, 0.71f), entry.Name);
                var seated = scene.CampSpriteFor(entry.Id);
                Assert.That(seated, Is.Not.Null, $"Missing camp seated artwork for {entry.Name}.");
                Assert.That(seated.width, Is.EqualTo(seated.height), entry.Name);
                var sprite = scene.BattleSpriteFor(entry.Id);
                var attack = scene.BattleAttackFor(entry.Id);
                var walk = scene.BattleWalkFor(entry.Id);
                Assert.That(sprite != null && sprite.width % 16 == 0 && sprite.width / 16 == sprite.height / 4, Is.True,
                    $"Missing or invalid idle and hit atlas for {entry.Name}.");
                Assert.That(attack != null && attack.width % 4 == 0 && attack.height % 4 == 0, Is.True,
                    $"Missing or invalid attack atlas for {entry.Name}.");
                Assert.That(walk != null && walk.width % 4 == 0 && walk.height == walk.width, Is.True,
                    $"Missing or invalid sixteen-frame walk atlas for {entry.Name}.");
            }
        }

        [Test]
        public void AbyssWardRedirectsLethalDamageAndSkipsDirectTargetSelection()
        {
            var definition = Load("AbyssKeeper");
            var guardian = new Combatant("guardian", definition, Side.Party, 2, definition.BaseStats, 15);
            var ally = Fighter("ally", Side.Party, 1, health: 10);
            var rearShot = new ActionDefinition("rear", "后排打击", ActionKind.Attack, TargetRule.RearEnemy, 0);
            var hunter = new CharacterDefinition("rear-hunter", "rear-hunter", Profession.Archer, Personality.Frank,
                new Stats(10, 0, 0, 100), 1, rearShot, reach: AttackReach.Ranged);
            var enemy = new Combatant("hunter", hunter, Side.Enemy, 1, hunter.BaseStats, 100);
            var simulator = new BattleSimulator(random: new FixedOrder());
            var result = simulator.Simulate(new BattleRequest("ward", new[] { ally, guardian, enemy }, 36));

            var strikes = result.Events.Where(e => e.ActorId == enemy.Id && e.Kind == BattleEventKind.Action).ToArray();
            Assert.That(strikes.Select(e => e.TargetId), Is.All.EqualTo(ally.Id));
            Assert.That(strikes.Select(e => e.TargetHealth), Is.EqualTo(new[] { 10, 10, 0 }));
            var transfers = result.Events.Where(e => e.Kind == BattleEventKind.Effect && e.ActionName == "冥渊代伤").ToArray();
            Assert.That(transfers.Select(e => (e.TargetId, e.Amount, e.TargetHealth)),
                Is.EqualTo(new[] { (guardian.Id, 10, 5), (guardian.Id, 5, 0) }));
            var rating = result.Ratings.Single(row => row.UnitId == guardian.Id);
            Assert.That((rating.Saves, rating.DamageTaken), Is.EqualTo((2, 15L)));
        }

        [Test]
        public void AbyssWardBlocksBattleHealingButAllowsCampRest()
        {
            var definition = Load("AbyssKeeper");
            var pendant = LoadEncounter().StartingEquipment.First(item => item.Effect == EquipmentEffect.LifePendant);
            var guardian = new Combatant("guardian", definition, Side.Party, 1, definition.BaseStats, 5, new[] { pendant });
            var enemy = Fighter("enemy", Side.Enemy, 1, attack: 30, trait: CharacterTrait.EnemyRearAmbush);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(
                new BattleRequest("untargetable", new[] { guardian, enemy }, 24));

            Assert.That(result.HealthById[guardian.Id], Is.EqualTo(5));
            Assert.That(result.Events.Any(e => e.ActorId == enemy.Id && e.TargetId == guardian.Id), Is.False);
            var party = new PartyRun(new[] { new PartyMemberStart(guardian.Id, definition, 1, 5) }, Array.Empty<EquipmentDefinition>());
            int maximum = party.Members.Single().EffectiveStats.Health;
            Assert.That(party.Rest(1), Is.EqualTo(maximum - 5));
            Assert.That(party.Members.Single().Health, Is.EqualTo(maximum));
        }

        [Test]
        public void AbyssWardIsSkippedByConfiguredGroupAttacks()
        {
            var guardian = Unit(Load("AbyssKeeper"), "guardian", 1);
            var ally = Fighter("ally", Side.Party, 2);
            var action = new EnemyActionDefinition("群攻", 1, EnemyActionKind.Attack, EnemyTargetRule.AllEnemies, 0);
            var stats = new Stats(10, 0, 0, 100);
            var basic = new ActionDefinition("basic", "普攻", ActionKind.Attack, TargetRule.AnyEnemy, 0);
            var attacker = new CharacterDefinition("sweeper", "sweeper", Profession.Warrior, Personality.Frank, stats, 1, basic,
                enemyBehavior: new EnemyBehaviorDefinition(new[] { action }));
            var enemy = new Combatant("enemy", attacker, Side.Enemy, 1, stats, stats.Health);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("ward-group-attack", new[] { guardian, ally, enemy }, 24));
            var attacks = battle.AdvanceRound().Where(e => e.ActorId == enemy.Id && e.ActionName == action.Name).ToArray();

            Assert.That(attacks.Select(e => (e.Kind, e.TargetId, e.Amount)),
                Is.EqualTo(new[] { (BattleEventKind.Action, ally.Id, 10) }));
        }

        [Test]
        public void AbyssWardIsSkippedByCeramicSplash()
        {
            var ally = Fighter("ally", Side.Party, 1, defense: 3);
            var guardian = Unit(Load("AbyssKeeper"), "guardian", 2);
            var enemy = DockEnemy(LoadEncounter(), "CrackedPotter");
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("ward-splash", new[] { ally, guardian, enemy }, 24));
            var events = battle.AdvanceRound();

            Assert.That(events.Any(e => e.ActorId == enemy.Id && e.TargetId == ally.Id && e.ActionName == "裂陶穿击"), Is.True);
            Assert.That(events.Any(e => e.ActorId == enemy.Id && e.TargetId == guardian.Id), Is.False);
        }

        [Test]
        public void StarWeaverCastsDifferentMageSpellsForOneEnergyThenUsesABasicAttack()
        {
            var star = Unit(Load("StarWeaver"), "star", 1);
            var enemy = Fighter("enemy", Side.Enemy, 1, health: 200);
            var spells = star.Character.InnateSpells.ToDictionary(book => book.Id);
            Assert.That(spells.Values.All(book => book.Requirement == SkillRequirement.Mage), Is.True);
            var seen = new HashSet<string>();
            for (int seed = 0; seed < 12; seed++)
            {
                var battle = new BattleSimulator(random: new Random(seed)).Start(
                    new BattleRequest("stars", new[] { star, enemy }, 4 * star.Character.ActionInterval));
                for (int remaining = 1; remaining >= 0; remaining--)
                {
                    var cast = battle.AdvanceRound().Single(e => e.Kind == BattleEventKind.Action && e.ActorId == star.Id);
                    Assert.That(cast.SkillBookId, Is.Not.Null);
                    Assert.That(spells.ContainsKey(cast.SkillBookId), Is.True);
                    seen.Add(cast.SkillBookId);
                    Assert.That(cast.ActorEnergy.Value.Remaining, Is.EqualTo(remaining));
                }
                var strike = battle.AdvanceRound().First(e => e.Kind == BattleEventKind.Action && e.ActorId == star.Id);
                Assert.That(strike.ActionKind, Is.EqualTo(ActionKind.Attack));
            }
            Assert.That(seen.Count, Is.GreaterThan(1));
            Assert.That(seen.Any(id => spells[id].Cost > 1), Is.True);
        }

        [Test]
        public void GravePollenPunishesEnemyAttacksAndWitchTransfersOnlyToTheClosestEnemy()
        {
            var gardener = Load("GraveGardener");
            var witch = Load("RotBloomWitch");
            Assert.That(gardener.BaseStats, Is.EqualTo(new Stats(5, 0, 0, 13)));
            Assert.That(witch.BaseStats, Is.EqualTo(new Stats(7, 0, 0, 13)));

            var tank = Fighter("tank", Side.Party, 1);
            var attacker = Fighter("attacker", Side.Enemy, 1);
            var pollenFight = new BattleSimulator(random: new FixedOrder()).Simulate(new BattleRequest("pollen",
                new[] { tank, Unit(gardener, "gardener", 2), attacker }, 10));
            Assert.That(pollenFight.Events.Any(e => e.ActorId == "attacker" && e.TargetId == "tank" && e.Kind == BattleEventKind.Action), Is.True);
            Assert.That(pollenFight.Events.Any(e => e.ActorId == "gardener" && e.TargetId == "attacker" &&
                e.StatusStacks?.Any(status => status.Kind == StatusKind.Poison && status.Layers == 2) == true), Is.True);

            var victim = Fighter("victim", Side.Enemy, 1, health: 1);
            var poisoned = new Combatant(victim.Id, victim.Character, Side.Enemy, 1, victim.Stats, 1,
                startingStatuses: new Dictionary<StatusKind, int> { [StatusKind.Poison] = 3 });
            var spread = new BattleSimulator(random: new FixedOrder()).Simulate(new BattleRequest("spread",
                new[] { Fighter("breaker", Side.Party, 1, attack: 100), Unit(witch, "witch", 2), poisoned,
                    Fighter("near", Side.Enemy, 2, health: 200), Fighter("far", Side.Enemy, 4) }, witch.ActionInterval));
            var transfer = spread.Events.Single(e => e.ActionName == "腐花传毒");
            Assert.That(transfer.TargetId, Is.EqualTo("near"));
            Assert.That(transfer.StatusStacks.Single(status => status.Kind == StatusKind.Poison).Layers, Is.EqualTo(3));
        }

        [Test]
        public void EveryRegionalCombatantHasAnImportedSixteenFrameAttackAtlas()
        {
            const string artwork = "Assets/RaidPartyManager/Art/BattleEffects/Resources/AttackEffects";
            var regions = new[] { "Roadside", "WhisperingGraveyard", "ClockworkCapital" }.Select(region =>
                AssetDatabase.LoadAssetAtPath<EncounterAsset>($"Assets/RaidPartyManager/PrototypeData/{region}Encounter.asset").ToData());
            var characters = regions.SelectMany(region => region.CharacterCatalog.Where(unit => unit.RosterNumber > 0)
                .Concat(region.EnemyRoster)).GroupBy(unit => unit.Id).Select(group => group.First());
            foreach (var character in characters)
            {
                string path = $"{artwork}/{character.Id}.png";
                var atlas = AssetDatabase.LoadAssetAtPath<UnityEngine.Texture2D>(path);
                Assert.That(atlas, Is.Not.Null, character.Name);
                Assert.That((atlas.width, atlas.height), Is.EqualTo((512, 512)), character.Name);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Assert.That(importer.DoesSourceTextureHaveAlpha(), Is.True, character.Name);
            }
        }

        [Test]
        public void DefaultDraftsUseFourDistinctUnitsFromEachIllustratedRoster()
        {
            var encounter = LoadEncounter();
            Assert.That(encounter.EnemyRoster.Select(unit => unit.Name), Is.EquivalentTo(new[]
            {
                "拨线枪手", "灰灯术徒", "拦路蛮兵", "裂陶术士", "敲钟判官", "绕后猎手", "誓线护卫", "收尸弩手", "铜铃庸医",
                "持叉渔夫", "逐潮人", "沉船拾荒者", "甲板水手", "水线泥鳗", "盐壳蟹", "吞灯海蛾", "雾哨火枪手", "补船匠",
                "沉锚寄居蟹", "雾胃灯笼鱼", "缆桩看守长", "封港提督", "沉灯巨魟"
            }));

            foreach (var side in new[] { Side.Party, Side.Enemy })
            {
                var random = new Random(917);
                var draws = Enumerable.Range(0, 6).Select(_ => encounter.Draft(side, random)).ToArray();
                foreach (var lineup in draws)
                {
                    Assert.That(lineup.Select(unit => unit.Position), Is.EqualTo(new[] { 1, 2, 3, 4 }));
                    Assert.That(lineup.Select(unit => unit.Character.Id).Distinct().Count(), Is.EqualTo(4));
                    Assert.That(lineup.All(unit => unit.Side == side && unit.Health == unit.Stats.Health), Is.True);
                    Assert.That(lineup.All(unit => unit.Character.Rank != EnemyRank.Boss), Is.True);
                }
                Assert.That(draws.Select(lineup => string.Join(",", lineup.Select(unit => unit.Character.Id)))
                    .Distinct().Count(), Is.GreaterThan(1));
            }

            var animated = encounter.EnemyRoster.Where(enemy => enemy.Rank != EnemyRank.Unspecified &&
                encounter.BattleWalkFor(enemy.Id) != null && encounter.PortraitFor(enemy.Id)?.name.EndsWith("-Portrait") == true)
                .ToArray();
            foreach (var enemy in encounter.EnemyRoster)
            {
                Assert.That(encounter.PortraitFor(enemy.Id), Is.Not.Null, enemy.Name);
                Assert.That(encounter.BattleSpriteFor(enemy.Id), Is.Not.Null, enemy.Name);
                Assert.That(encounter.BattleAttackFor(enemy.Id), Is.Not.Null, enemy.Name);
                if (enemy.Reach == AttackReach.Melee)
                    Assert.That(encounter.BattleWalkFor(enemy.Id), Is.Not.Null, enemy.Name);
            }
            Assert.That(animated.Count(enemy => enemy.Trait is >= CharacterTrait.EnemyTideFollower ||
                enemy.Id == "EnemyForkFisher"), Is.EqualTo(14));
            Assert.That(encounter.EnemyRoster.Count(enemy => enemy.Profession == Profession.Monster), Is.EqualTo(6));
            Assert.That(encounter.RecruitmentPool.All(character => character.Rank == EnemyRank.Unspecified), Is.True);
        }

        [TestCase(NodeKind.NormalBattle, EnemyRank.Normal, 17)]
        [TestCase(NodeKind.EliteBattle, EnemyRank.Elite, 4)]
        [TestCase(NodeKind.Boss, EnemyRank.Boss, 2)]
        public void DockEncountersSelectAuthoredRanksAndKeepWorkbookStats(NodeKind node, EnemyRank rank, int expected)
        {
            var encounter = LoadEncounter();
            Assert.That(encounter.EnemyRoster.Count(enemy => enemy.Rank == rank), Is.EqualTo(expected));
            var seen = new System.Collections.Generic.HashSet<string>();
            for (int seed = 0; seed < 100; seed++)
            {
                var members = encounter.Party.Select(ally => new PartyMemberStart(ally.Id, ally.Character, ally.Position, ally.Health));
                var party = new PartyRun(members, Array.Empty<EquipmentDefinition>());
                var run = new AdventureRun(party, encounter.CharacterCatalog, encounter.StartingEquipment, true, new Random(seed));
                Assert.That(run.Inspect(node), Is.True);
                var enemies = run.PrepareEnemies(encounter.EnemyRoster, encounter.EnemyFormations);
                Assert.That(run.PrepareEnemies(encounter.EnemyRoster, encounter.EnemyFormations), Is.SameAs(enemies));
                Assert.That(encounter.EnemyFormations.Where(group => group.Rank == rank).Any(group =>
                    group.Members.Take(enemies.Count).Select(member => member.Id)
                        .SequenceEqual(enemies.Select(enemy => enemy.Character.Id))), Is.True);
                Assert.That(run.Current.Battle.EliteIds,
                    Is.EquivalentTo(rank == EnemyRank.Normal ? Array.Empty<string>() : new[] { enemies[0].Id }));
                var primary = enemies.First();
                Assert.That(primary.Character.Rank, Is.EqualTo(rank));
                Assert.That(primary.Character.PositionSlots, Is.EqualTo((int)rank));
                Assert.That(enemies.Skip(1).All(enemy => enemy.Character.Rank == EnemyRank.Normal), Is.True);
                Assert.That(primary.Stats, Is.EqualTo(primary.Character.BaseStats));
                var slots = enemies.SelectMany(enemy => Enumerable.Range(enemy.Position, enemy.Character.PositionSlots)).ToArray();
                Assert.That(slots, Is.EqualTo(Enumerable.Range(1, slots.Length)));
                Assert.That(slots.Length, Is.LessThanOrEqualTo(Rules.Positions));
                foreach (var enemy in enemies.Where(enemy => enemy.Character.Rank == rank))
                    seen.Add(enemy.Character.Id);
            }
            Assert.That(seen, Has.Count.EqualTo(expected));
        }

        [TestCase(NodeKind.NormalBattle, 2)]
        [TestCase(NodeKind.EliteBattle, 1)]
        [TestCase(NodeKind.Boss, 1)]
        public void DockFormationsScaleToAStartingPair(NodeKind node, int expectedCount)
        {
            var encounter = LoadEncounter();
            var party = new PartyRun(encounter.Party.Take(2).Select(unit =>
                new PartyMemberStart(unit.Id, unit.Character, unit.Position, unit.Health)), Array.Empty<EquipmentDefinition>());
            var run = new AdventureRun(party, encounter.CharacterCatalog, encounter.StartingEquipment, true, new Random(19));
            Assert.That(run.Inspect(node), Is.True);
            var enemies = run.PrepareEnemies(encounter.EnemyRoster, encounter.EnemyFormations);
            Assert.That(enemies, Has.Count.EqualTo(expectedCount));
            Assert.That(encounter.EnemyFormations.Any(group => group.Rank == enemies[0].Character.Rank &&
                group.Members.Take(expectedCount).Select(member => member.Id).SequenceEqual(enemies.Select(enemy => enemy.Character.Id))),
                Is.True);
        }

        [Test]
        public void OversizedEnemyUsesContiguousPositionsInEditorAndBattleValidation()
        {
            var encounter = LoadEncounter();
            var starts = encounter.Draft(Side.Enemy, new Random(37)).Select(
                enemy => new PartyMemberStart(enemy.Id, enemy.Character, enemy.Position, enemy.Health)).ToArray();
            var editor = new PartyRun(starts, Array.Empty<EquipmentDefinition>());
            var boss = DockEnemy(encounter, "DrownedLanternRay");
            Assert.That(editor.TryReplaceMember(starts[0].Id, boss.Character), Is.True);
            Assert.That(editor.Members.Count(member => member.Position == null), Is.EqualTo(2));
            Assert.That(editor.CaptureFormation(Side.Enemy).Select(enemy => enemy.Position), Is.EqualTo(new[] { 1, 4 }));
            Assert.That(editor.TryPlace(starts[0].Id, 3), Is.False);
            Assert.That(editor.TryPlace(starts[0].Id, 2), Is.True);
            Assert.That(editor.CaptureFormation(Side.Enemy).Select(enemy => enemy.Position), Is.EquivalentTo(new[] { 1, 2 }));

            var ally = Fighter("hero", Side.Party, 1);
            var overlapping = Fighter("overlap", Side.Enemy, 2);
            Assert.Throws<ArgumentException>(() => new BattleRequest("overlap", new[] { ally, boss, overlapping }, 30));
        }

        [TestCase(1, true)]
        [TestCase(6, false)]
        public void ScavengerOnlyKeepsTheStolenItemWhenItEscapes(int attack, bool escapes)
        {
            var encounter = LoadEncounter();
            var hero = Fighter("hero", Side.Party, 1, attack);
            var item = new EquipmentDefinition("supply", "测试圣杯", new Stats(0, 1, 0, 0), effect: EquipmentEffect.EchoChalice);
            var party = new PartyRun(new[] { new PartyMemberStart(hero.Id, hero.Character, 1, 100) }, new[] { item });
            var instance = party.Inventory.Single();
            Assert.That(party.TryEquip(hero.Id, 0, instance.Id), Is.True);
            var thief = DockEnemy(encounter, "WreckScavenger");
            var request = party.BeginBattle(new[] { thief }, 80, null);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(request);
            var theft = result.Events.Single(entry => entry.ActionName == "顺手牵羊");
            Assert.That(theft.Loadout.Stolen, Is.EqualTo(new[] { instance.Id }));
            Assert.That(theft.TargetEnergy.Value.Capacity, Is.EqualTo(2));
            var escapeTimer = result.Events.Where(entry => entry.Countdown?.Kind == BattleCountdownKind.ScavengerEscape)
                .Select(entry => entry.Countdown.Value.Remaining).ToArray();
            Assert.That(escapeTimer.First(), Is.EqualTo(3));
            Assert.That(escapeTimer.Last(), Is.Zero);
            if (escapes)
                Assert.That(escapeTimer, Is.EqualTo(new[] { 3, 2, 1, 0 }));
            Assert.That(party.TryApplyBattleLoadout(request.Id, theft.Loadout), Is.True);
            Assert.That(party.Inventory, Is.Empty);
            Assert.That(result.Outcome, Is.EqualTo(BattleOutcome.Victory));
            Assert.That(result.Events.Any(entry => entry.ActionName == "拿回装备"), Is.EqualTo(!escapes));
            var thiefRating = result.Ratings.Single(row => row.UnitId == thief.Id);
            Assert.That((thiefRating.Retreated, thiefRating.Fallen), Is.EqualTo((escapes, !escapes)));
            if (escapes)
                Assert.That(result.Events.Single(entry => entry.Kind == BattleEventKind.Retreated).Tick, Is.EqualTo(40));
            else
                Assert.That(result.Events.Single(entry => entry.ActionName == "拿回装备").TargetEnergy.Value.Capacity, Is.EqualTo(4));
            Assert.That(AdventureRun.RollBattleGold(result.Outcome, NodeKind.NormalBattle, new Random(0), 1), Is.InRange(4, 6));
            Assert.That(party.TrySettle(result, out _), Is.True);
            Assert.That(party.Inventory.Count, Is.EqualTo(escapes ? 0 : 1));
        }

        [Test]
        public void LanternMothWeakensTheNextPlayerAttack()
        {
            var moth = DockEnemy(LoadEncounter(), "LanternMoth");
            var hero = Fighter("hero", Side.Party, 1, attack: 4);
            var result = new BattleSimulator(random: new FixedOrder(0.8))
                .Simulate(new BattleRequest("moth", new[] { hero, moth }, 20));
            Assert.That(result.Events.Where(entry => entry.ActorId == hero.Id && entry.ActionKind == ActionKind.Attack)
                .Select(entry => entry.Amount), Is.EqualTo(new[] { 4, 2 }));
        }

        [Test]
        public void AnchorArmorBreaksAfterSixShieldAndLowersDefenseForRemainingHits()
        {
            var crab = DockEnemy(LoadEncounter(), "AnchorHermit");
            var hero = Fighter("hero", Side.Party, 1, attack: 9);
            var result = new BattleSimulator(random: new FixedOrder())
                .Simulate(new BattleRequest("anchor-armor", new[] { hero, crab }, 30));
            Assert.That(result.Events.Single(entry => entry.ActionName == "沉锚护甲").TargetShield, Is.EqualTo(6));
            Assert.That(result.Events.Count(entry => entry.ActionName == "沉锚护甲碎裂"), Is.EqualTo(1));
            Assert.That(result.Events.Single(entry => entry.ActionName == "沉锚护甲碎裂").VisualCue,
                Is.EqualTo(BattleVisualCue.AnchorShatter));
            Assert.That(result.Events.Where(entry => entry.ActorId == hero.Id && entry.ActionKind == ActionKind.Attack)
                .Select(entry => entry.Amount), Is.EqualTo(new[] { 0, 4, 7 }));
        }

        [TestCase("AnchorHermit", BattleVisualCue.AnchorExpose)]
        [TestCase("FogAngler", BattleVisualCue.AnglerCurse)]
        [TestCase("MooringWarden", BattleVisualCue.WardenBrace)]
        [TestCase("BlockadeAdmiral", BattleVisualCue.AdmiralWhistle)]
        [TestCase("DrownedLanternRay", BattleVisualCue.RayMist)]
        [TestCase("DrownedLanternRay", BattleVisualCue.RaySurge)]
        public void EliteAndBossAbilitiesUseTheirOwnBodyAnimation(string enemy, BattleVisualCue cue)
        {
            var encounter = LoadEncounter();
            var special = encounter.BattleSpecialFor("Enemy" + enemy, cue);
            Assert.That(special, Is.Not.Null);
            Assert.That(special.name, Is.EqualTo(enemy + "-Special"));
            Assert.That(special, Is.Not.SameAs(encounter.BattleAttackFor("Enemy" + enemy)));
        }

        [TestCase("BlockadeAdmiral", .1, 3)]
        [TestCase("BellMagistrate", .9, 2)]
        [TestCase("DrownedLanternRay", .1, 3)]
        public void DockBasicAttacksUseAllSlotsEvenWhenAnAreaMoveIsAvailable(string id, double roll, int expected)
        {
            var enemy = DockEnemy(LoadEncounter(), id);
            var party = Fighter("front", Side.Party, 1);
            var fight = new BattleSimulator(random: new FixedOrder(roll))
                .Start(new BattleRequest("dock", new[] { party, enemy }, 100));
            Assert.That(fight.AdvanceRound().Count(e => e.ActorId == enemy.Id &&
                e.Kind == BattleEventKind.Action && e.TargetId == party.Id), Is.EqualTo(expected));
        }

        [Test]
        public void AdmiralWhistlesThenBombardsTheLastTwoLivingHeroes()
        {
            var admiral = DockEnemy(LoadEncounter(), "BlockadeAdmiral");
            var heroes = new[] { Fighter("front", Side.Party, 1), Fighter("middle", Side.Party, 2), Fighter("rear", Side.Party, 4) };
            var result = new BattleSimulator(random: new FixedOrder(0.8))
                .Simulate(new BattleRequest("blockade", heroes.Append(admiral), 20));
            Assert.That(result.Events.Single(entry => entry.ActionName == "鸣笛预警").Tick, Is.EqualTo(10));
            Assert.That(result.Events.Where(entry => entry.VisualCue == BattleVisualCue.AdmiralWarning).Select(entry => entry.TargetId),
                Is.EqualTo(new[] { "rear", "middle" }));
            var shots = result.Events.Where(entry => entry.ActionName == "封港炮击").ToArray();
            Assert.That(shots.Select(entry => entry.TargetId), Is.EqualTo(new[] { "rear", "middle" }));
            Assert.That(shots.Count(entry => entry.Kind == BattleEventKind.Action), Is.EqualTo(1));
            Assert.That(shots.All(entry => entry.Tick == 20 && entry.Amount == 6), Is.True);
            Assert.That(shots.All(entry => entry.VisualCue == BattleVisualCue.AdmiralBroadside), Is.True);
            Assert.That(result.Events.Where(e => e.ActorId == admiral.Id && e.Kind == BattleEventKind.Action)
                .Select(e => (e.Tick, e.ActionName)), Is.EqualTo(new[] { (10, "鸣笛预警"), (20, "封港炮击"), (20, "普攻"), (20, "普攻") }));
            Assert.That(result.Events.Where(entry => entry.Countdown?.Kind == BattleCountdownKind.AdmiralBroadside)
                .Select(entry => (entry.Tick, entry.Countdown.Value.Remaining)), Is.EqualTo(new[] { (10, 1), (20, 0) }));
        }

        [Test]
        public void OnlyTheDamagingBellGrantsAnExtraStrike()
        {
            var bell = DockEnemy(LoadEncounter(), "BellMagistrate");
            var party = new[] { Fighter("front", Side.Party, 1, attack: 3), Fighter("rear", Side.Party, 2) };
            var fight = new BattleSimulator(random: new FixedOrder()).Start(new BattleRequest("bell", party.Append(bell), 100));
            for (int turn = 1; turn <= 3; turn++)
            {
                var log = fight.AdvanceRound().Where(e => e.ActorId == bell.Id).ToArray();
                Assert.That(log.Count(e => e.ActionName == "敲钟"), Is.EqualTo(1));
                Assert.That(log.Count(e => e.ActionName == "第三声钟波"), Is.EqualTo(turn == 3 ? 2 : 0));
                Assert.That(log.Count(e => e.ActionName == "普攻"), Is.EqualTo(turn == 3 ? 1 : 0));
            }
        }

        [TestCase(Side.Party, 5, 2)]
        [TestCase(Side.Enemy, 5, 2)]
        [TestCase(Side.Party, 6, 1)]
        [TestCase(Side.Enemy, 6, 1)]
        public void MeleeCanBypassSlotOneAtHalfHealthOnEitherTeam(Side side, int frontHealth, int expected)
        {
            var basic = new ActionDefinition("melee", "测试近战", ActionKind.Attack, TargetRule.FrontEnemy, 0);
            var stats = new Stats(1, 0, 0, 10);
            var fighter = new CharacterDefinition("melee", "近战", Profession.Warrior, Personality.Frank,
                stats, 1, basic, reach: AttackReach.Melee);
            var opposite = side == Side.Party ? Side.Enemy : Side.Party;
            var units = new[] {
                new Combatant("actor", fighter, side, 1, stats, 10),
                new Combatant("target1", fighter, opposite, 1, stats, frontHealth),
                new Combatant("target2", fighter, opposite, 2, stats, 10)
            };
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(new BattleRequest("front", units, 10));
            Assert.That(result.Events.First(e => e.ActorId == "actor" && e.Kind == BattleEventKind.Action).TargetId,
                Is.EqualTo("target" + expected));
        }

        [Test]
        public void RayFreezesHeroesWhenCrossingHalfHealthAndUpgradesItsFog()
        {
            var ray = DockEnemy(LoadEncounter(), "DrownedLanternRay");
            var front = Fighter("front", Side.Party, 1, attack: 30);
            var rear = Fighter("rear", Side.Party, 4);
            var result = new BattleSimulator(random: new FixedOrder(0.8))
                .Simulate(new BattleRequest("lantern-ray", new[] { front, rear, ray }, 10));
            Assert.That(result.Events.Count(entry => entry.ActionName == "沉灯翻涌"), Is.EqualTo(1));
            Assert.That(result.Events.Where(entry => entry.Kind == BattleEventKind.EnemyVisual && entry.VisualCue == BattleVisualCue.RaySurge)
                .Select(entry => entry.TargetId), Is.EquivalentTo(new[] { "front", "rear" }));
            Assert.That(result.Events.Single(entry => entry.ActionName == "沉灯寒雾").Detail, Does.Contain("2 层寒冷"));
            Assert.That(result.Events.Where(entry => entry.ActionName == "冰冻").Select(entry => entry.TargetId),
                Is.EquivalentTo(new[] { "front", "rear" }));
        }

        [Test]
        public void ThirdBellRingUsesMissingHealthAndHasWaveArtForEveryTarget()
        {
            var encounter = LoadEncounter();
            var bell = encounter.EnemyRoster.Single(unit => unit.Id == "EnemyBellMagistrate");
            Assert.That(encounter.BattleSpecialFor(bell.Id, BattleVisualCue.BellRing), Is.Not.Null);
            Assert.That(encounter.BattleEffectFor(bell.Id, BattleVisualCue.BellWave), Is.Not.Null);
            var enemy = new Combatant("bell", bell, Side.Enemy, 1, bell.BaseStats, bell.BaseStats.Health);
            var front = Fighter("front", Side.Party, 1);
            var rear = Fighter("rear", Side.Party, 4);
            var result = new BattleSimulator(random: new FixedOrder())
                .Simulate(new BattleRequest("bells", new[] { front, rear, enemy }, bell.ActionInterval * 4));

            Assert.That(result.Events.Count(entry => entry.VisualCue == BattleVisualCue.BellRing), Is.EqualTo(3));
            var wave = result.Events.Where(entry => entry.VisualCue == BattleVisualCue.BellWave).ToArray();
            Assert.That(wave.Select(entry => entry.TargetId), Is.EqualTo(new[] { front.Id, rear.Id }));
            Assert.That(wave.Select(entry => entry.Amount), Is.EqualTo(new[] { 6, 6 }));
            Assert.That(wave.All(entry => entry.Tick == bell.ActionInterval * 3), Is.True);
        }

        [Test]
        public void StarterFamiliesAddFirstHitDamageAndDrawSingleTargetAttacks()
        {
            var soldier = Unit(Load("ValiantSoldier"), "soldier", 1);
            var defender = Unit(Load("HeavyBulwark"), "defender", 2);
            var enemy = Fighter("enemy", Side.Enemy, 1, attack: 4);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(
                new BattleRequest("frontline", new[] { soldier, defender, enemy }, 20));

            var actions = result.Events.Where(entry => entry.Kind == BattleEventKind.Action).ToArray();
            Assert.That(actions.Where(entry => entry.ActorId == soldier.Id).Select(entry => entry.Amount),
                Is.EqualTo(new[] { 8, 6 }));
            Assert.That(actions.Where(entry => entry.ActorId == enemy.Id).Select(entry => entry.TargetId),
                Is.EqualTo(new[] { defender.Id, defender.Id }));
        }

        [Test]
        public void HeavyBulwarkStopsDrawingAttacksAsSoonAsHealthFallsBelowFive()
        {
            var definition = Load("HeavyBulwark");
            var guard = new Combatant("guard", definition, Side.Party, 2, definition.BaseStats, 5);
            var front = Fighter("front", Side.Party, 1);
            var first = Fighter("first", Side.Enemy, 1, attack: 6);
            var second = Fighter("second", Side.Enemy, 2);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("wounded-bulwark", new[] { front, guard, first, second }, 10));

            var actions = battle.AdvanceRound().Where(entry => entry.Kind == BattleEventKind.Action).ToArray();
            var firstHit = actions.Single(entry => entry.ActorId == first.Id);
            Assert.That((firstHit.TargetId, firstHit.TargetHealth), Is.EqualTo((guard.Id, 4)));
            Assert.That(actions.Single(entry => entry.ActorId == second.Id).TargetId, Is.EqualTo(front.Id));
        }

        [Test]
        public void HeavyWarriorGainsTwoArmorAfterEachRound()
        {
            var front = Fighter("front", Side.Party, 1);
            var warrior = Unit(Load("HeavyWarrior"), "warrior", 2);
            var enemy = Fighter("enemy", Side.Enemy, 1);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("heavy-warrior", new[] { front, warrior, enemy }, 20));

            for (int round = 1; round <= 2; round++)
            {
                var events = battle.AdvanceRound();
                var hit = events.Single(entry => entry.ActorId == enemy.Id && entry.Kind == BattleEventKind.Action);
                Assert.That(hit.TargetId, Is.EqualTo(front.Id));
                var armor = events.Last(entry => entry.Kind != BattleEventKind.Finished);
                Assert.That((armor.ActionName, armor.ActorId, armor.TargetId, armor.Amount, armor.TargetShield),
                    Is.EqualTo(("重甲护甲", warrior.Id, warrior.Id, 2, 2 * round)));
            }
        }

        [Test]
        public void SurvivingTreasureHuntersSettleTheirGoldAndEquipment()
        {
            var goldHunter = Load("GoldHunter");
            var relicHunter = Load("RelicHunter");
            var accessory = new EquipmentDefinition("ring", "ring", default);
            var run = new PartyRun(new[]
            {
                new PartyMemberStart("gold", goldHunter, 1, goldHunter.BaseStats.Health),
                new PartyMemberStart("relic", relicHunter, 2, relicHunter.BaseStats.Health)
            }, new[] { accessory });
            var enemy = Fighter("enemy", Side.Enemy, 1, health: 40);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(run.BeginBattle(new[] { enemy }, 10, null));

            Assert.That(run.TrySettle(result, out _), Is.True);
            Assert.That(run.Gold, Is.EqualTo(5));
            Assert.That(run.Inventory.Select(item => item.Definition.Id), Is.EqualTo(new[] { accessory.Id, accessory.Id }));
        }

        [Test]
        public void ReserveRelicHunterCanBringBackArmorWithoutEnteringBattle()
        {
            var starters = Enumerable.Range(1, 4).Select(position => Fighter($"fighter-{position}", Side.Party, position))
                .Select(fighter => new PartyMemberStart(fighter.Id, fighter.Character, fighter.Position, fighter.Health));
            var armor = new EquipmentDefinition("plate", "板甲", new Stats(0, 2, 0, 0));
            var party = new PartyRun(starters, new[] { armor });
            var relicHunter = Load("RelicHunter");
            Assert.That(party.TryRecruit(relicHunter), Is.True);
            Assert.That(party.Members.Single(m => m.Character.Id == relicHunter.Id).Position, Is.Null);
            var request = party.BeginBattle(new[] { Fighter("enemy", Side.Enemy, 1) }, 10, null);
            Assert.That(request.Combatants.Any(u => u.Character.Id == relicHunter.Id), Is.False);

            var result = new BattleSimulator(random: new FixedOrder()).Simulate(request);

            Assert.That(result.AccessoriesEarned, Is.EqualTo(1));
            Assert.That(party.TryFinishBattle(result, out var loot), Is.True);
            Assert.That(loot, Is.EqualTo(new[] { armor }));
            Assert.That(party.TryFinishBattle(result, out _), Is.False);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void GoldHunterPaysFiveGoldEvenIfBenchedOrDefeated(bool reserve)
        {
            var hunter = Load("GoldHunter");
            var allies = Enumerable.Range(reserve ? 1 : 2, reserve ? 4 : 3)
                .Select(position => Fighter($"ally-{position}", Side.Party, position))
                .Select(ally => new PartyMemberStart(ally.Id, ally.Character, ally.Position, ally.Health));
            var starters = reserve ? allies : allies.Prepend(new PartyMemberStart("hunter", hunter, 1, 1));
            var run = new PartyRun(starters, Array.Empty<EquipmentDefinition>());
            if (reserve) Assert.That(run.TryRecruit(hunter), Is.True);
            string hunterId = run.Members.Single(member => member.Character.Id == hunter.Id).Id;
            var foe = Fighter("enemy", Side.Enemy, 1, attack: 20);
            var request = run.BeginBattle(new[] { foe }, 10, null);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(request);

            if (reserve) Assert.That(result.HealthById.ContainsKey(hunterId), Is.False);
            else Assert.That(result.HealthById[hunterId], Is.Zero);
            Assert.That(result.GoldEarned, Is.EqualTo(5));
            Assert.That(run.TrySettle(result, out _), Is.True);
            Assert.That(run.Gold, Is.EqualTo(5));
        }

        [Test]
        public void FallenRelicHunterDoesNotEarnEquipment()
        {
            var hunter = Load("RelicHunter");
            var ally = Fighter("ally", Side.Party, 2);
            var ring = new EquipmentDefinition("ring", "戒指", default);
            var run = new PartyRun(new[] { new PartyMemberStart("hunter", hunter, 1, 1),
                new PartyMemberStart(ally.Id, ally.Character, ally.Position, ally.Health) }, new[] { ring });
            var foe = Fighter("enemy", Side.Enemy, 1, attack: 20);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(run.BeginBattle(new[] { foe }, 10, null));
            Assert.That(result.HealthById["hunter"], Is.Zero);
            Assert.That(run.TryFinishBattle(result, out var loot), Is.True);
            Assert.That(loot, Is.Empty);
        }

        [Test]
        public void GreenRangerGainsAttackAgainstThePreviousTargetWithoutApplyingForestMark()
        {
            var ranger = Unit(Load("GreenRanger"), "ranger", 1);
            var foe = Fighter("foe", Side.Enemy, 1, attack: 0);
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(
                new BattleRequest("green-ranger", new[] { ranger, foe }, 20));
            Assert.That(result.Events.Where(e => e.ActorId == ranger.Id && e.Kind == BattleEventKind.Action)
                .Select(e => e.Amount), Is.EqualTo(new[] { 6, 8 }));
            Assert.That(result.Events.Any(e => e.ActionName == "森之印"), Is.False);
        }

        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(3, true)]
        public void TianGongPiercesEachEnemyOnceRegardlessOfSize(int slots, bool super)
        {
            var definition = Load("TianGong");
            if (super) definition = SuperTraining.Form(definition, definition.BaseStats);
            var archer = Unit(definition, "archer", 2);
            var ally = Fighter("ally", Side.Party, 1, attack: 0);
            var elite = Fighter("elite", Side.Enemy, 1, attack: 0, slots: slots);
            var rear = Fighter("rear", Side.Enemy, 4, attack: 0);
            var formation = new[] { ally, archer, elite, rear }.Take(slots == 4 ? 3 : 4);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(new BattleRequest("piercing", formation, 24));

            var first = battle.AdvanceRound();
            var arrows = first.Where(entry => entry.ActorId == archer.Id && entry.ActionKind == ActionKind.Attack).ToArray();
            var targets = slots == 4 ? new[] { elite.Id } : new[] { elite.Id, rear.Id };
            Assert.That(arrows.Select(entry => entry.TargetId), Is.EqualTo(targets));
            Assert.That(arrows.Select(entry => entry.Amount),
                Is.EqualTo(new[] { 8, 7 }.Take(targets.Length).Select(amount => amount * (super ? 2 : 1))));
            Assert.That(arrows.Select(entry => entry.VisualCue), Is.All.EqualTo(BattleVisualCue.PiercingArrow));
            Assert.That(arrows[0].Kind, Is.EqualTo(BattleEventKind.Action));
            Assert.That(arrows.Skip(1).Select(entry => entry.Kind), Is.All.EqualTo(BattleEventKind.Effect));
            Assert.That(first.Concat(battle.AdvanceRound()).Select(entry => entry.Kind), Has.None.EqualTo(BattleEventKind.FormChanged));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TianGongOnlyTriggersIceRingOnTheFrontEnemy(bool frontDodges)
        {
            var definition = Load("TianGong");
            var ring = new EquipmentDefinition("ice-ring", "寒冰戒指", default, effect: EquipmentEffect.IceRing);
            var archer = new Combatant("archer", definition, Side.Party, 1, definition.BaseStats,
                definition.BaseStats.Health, new[] { ring });
            var elite = Fighter("elite", Side.Enemy, 1, attack: 0, slots: 2);
            if (frontDodges)
                elite = new Combatant(elite.Id, elite.Character, elite.Side, elite.Position, elite.Stats, elite.Health,
                    startingStatuses: new Dictionary<StatusKind, int> { [StatusKind.Swift] = 1 });
            var neighbor = Fighter("neighbor", Side.Enemy, 3, attack: 0);
            var rear = Fighter("rear", Side.Enemy, 4, attack: 0);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("piercing-ice", new[] { archer, elite, neighbor, rear }, 10));

            var events = battle.AdvanceRound();
            var chills = events.Where(entry => entry.ActorId == archer.Id && entry.Equipment == EquipmentEffect.IceRing).ToArray();
            Assert.That(chills.Select(entry => entry.TargetId),
                Is.EqualTo(frontDodges ? Array.Empty<string>() : new[] { elite.Id, neighbor.Id }));
            Assert.That(chills.Select(entry => entry.TargetStatuses), Is.All.EqualTo("寒冷 1"));
            Assert.That(events.Where(entry => entry.ActorId == archer.Id && entry.VisualCue == BattleVisualCue.PiercingArrow)
                .Select(entry => entry.Amount), Is.EqualTo(frontDodges ? new[] { 0, 8, 7 } : new[] { 8, 7, 6 }));
        }

        [TestCase(100, "front", 2)]
        [TestCase(6, "rear", 3)]
        public void WhiteFeatherFiresAnIndependentHalfAttackAndRetargetsAfterAKill(int health, string secondTarget, int secondDamage)
        {
            var archer = Unit(Load("WhiteFeatherArcher"), "archer", 1);
            var front = Fighter("front", Side.Enemy, 1, attack: 0, health: health, defense: 1, trait: CharacterTrait.DrawAttacks);
            var rear = Fighter("rear", Side.Enemy, 2, attack: 0, defense: 0);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("double-shot", new[] { archer, front, rear }, 12));

            // Front is the sole legal initial target while it draws attacks.
            var attacks = battle.AdvanceRound()
                .Where(e => e.ActorId == archer.Id && e.Kind == BattleEventKind.Action && e.ActionKind == ActionKind.Attack).ToArray();
            Assert.That(attacks.Select(e => e.TargetId), Is.EqualTo(new[] { "front", secondTarget }));
            Assert.That(attacks[1].ActionName, Is.EqualTo("白羽追射"));
            Assert.That(attacks[1].Amount, Is.EqualTo(secondDamage));
        }

        [Test]
        public void DiShaBorrowsFromTheNearestRearAllyAndPreventsTheirAttackEveryRound()
        {
            var diSha = Unit(Load("DiSha"), "di-sha", 1);
            var nearest = Fighter("nearest", Side.Party, 2, attack: 4);
            var farther = Fighter("farther", Side.Party, 4, attack: 7);
            var enemy = Fighter("enemy", Side.Enemy, 1, attack: 0, defense: 3);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("di-sha", new[] { diSha, farther, nearest, enemy }, 33));

            for (int i = 0; i < 2; i++)
            {
                var round = battle.AdvanceRound();
                var loan = round.Single(entry => entry.ActionName == "地煞借力");
                Assert.That(loan.TargetId, Is.EqualTo(diSha.Id));
                Assert.That(loan.Detail, Does.Contain(nearest.Character.Name));
                Assert.That(round.Any(entry => entry.ActorId == nearest.Id && entry.ActionKind == ActionKind.Attack), Is.False);
                Assert.That(round.Any(entry => entry.ActorId == farther.Id && entry.ActionKind == ActionKind.Attack), Is.True);
                Assert.That(round.Single(entry => entry.ActorId == diSha.Id && entry.Kind == BattleEventKind.Action).Amount,
                    Is.EqualTo(12));
            }
        }

        [Test]
        public void DiShaBlocksOffensiveSkillsButLeavesSupportSkillsAvailable()
        {
            var diSha = Unit(Load("DiSha"), "di-sha", 1);
            var fighter = Fighter("nearest", Side.Party, 2);
            var attack = new SkillBookDefinition("attack", "穿云箭", "", SkillRequirement.None, 1, 1, SkillEffect.CloudPiercer);
            var guard = new SkillBookDefinition("guard", "坚石守护", "", SkillRequirement.None, 1, 1, SkillEffect.StoneGuard);
            var ally = new Combatant(fighter.Id, fighter.Character, fighter.Side, fighter.Position, fighter.Stats, fighter.Health,
                learnedSkills: new[] { attack, guard });
            var battle = new BattleSimulator(random: new FixedOrder()).Start(new BattleRequest("di-sha-guard",
                new[] { diSha, ally, Fighter("enemy", Side.Enemy, 1) }, diSha.Character.ActionInterval));

            var round = battle.AdvanceRound();

            Assert.That(round.Single(e => e.ActorId == ally.Id && e.Kind == BattleEventKind.Action).SkillBookId, Is.EqualTo(guard.Id));
            Assert.That(round.Any(e => e.ActorId == ally.Id && e.ActionKind == ActionKind.Attack), Is.False);
        }

        [Test]
        public void DiShaDoublesWeaponDamageEvenWithoutARearAlly()
        {
            var diSha = Unit(Load("DiSha"), "di-sha", 4);
            var ally = Fighter("front-ally", Side.Party, 2, attack: 7);
            var enemy = Fighter("enemy", Side.Enemy, 1, attack: 0, defense: 3);
            var battle = new BattleSimulator(random: new FixedOrder()).Start(
                new BattleRequest("di-sha-solo", new[] { diSha, ally, enemy }, 12));

            var round = battle.AdvanceRound();
            Assert.That(round.Select(entry => entry.ActionName), Does.Not.Contain("地煞借力"));
            Assert.That(round.Single(entry => entry.ActorId == diSha.Id && entry.Kind == BattleEventKind.Action).Amount,
                Is.EqualTo(4));
        }

        [TestCase(0, 7)]
        [TestCase(4, 11)]
        public void CalamityChantHitsEachEnemyThreeTimesOnRoundThree(int bonusAttack, int expectedDamage)
        {
            var mage = Unit(Load("StarMage"), "mage", 1);
            var definition = Load("CalamityChanter");
            Assert.That(definition.BaseStats.Attack, Is.EqualTo(7));
            var bonus = new Stats(bonusAttack, 0, 0, 0);
            var chanter = new Combatant("chanter", definition, Side.Party, 2, definition.BaseStats + bonus,
                definition.BaseStats.Health, new[] { new EquipmentDefinition("chant-bonus", "护符", bonus) });
            var front = Fighter("front", Side.Enemy, 1);
            var rear = Fighter("rear", Side.Enemy, 2);
            var wetRear = new Combatant(rear.Id, rear.Character, rear.Side, rear.Position, rear.Stats, rear.Health,
                startingStatuses: new Dictionary<StatusKind, int> { [StatusKind.Wet] = 1 });
            var result = new BattleSimulator(random: new FixedOrder()).Simulate(
                new BattleRequest("growth", new[] { mage, chanter, front, wetRear }, 33));

            Assert.That(result.Events.Where(entry => entry.ActionName == "星辉增长").Select(entry => entry.Detail),
                Is.EqualTo(new[] { "攻击 +1", "攻击 +2", "攻击 +3" }));
            var lightning = result.Events.Where(entry => entry.ActionName == "灾厄吟唱").ToArray();
            Assert.That(lightning.Select(entry => entry.TargetId),
                Is.EqualTo(new[] { front.Id, rear.Id, front.Id, rear.Id, front.Id, rear.Id }));
            Assert.That(lightning.All(entry => entry.Tick == 33 && entry.Detail == "雷电"), Is.True);
            Assert.That(lightning.Select(entry => entry.Amount),
                Is.EqualTo(Enumerable.Range(0, 3).SelectMany(_ => new[] { expectedDamage, expectedDamage + 2 })));
            Assert.That(result.Events.Where(entry => entry.Countdown?.Kind == BattleCountdownKind.CalamityChant)
                .Select(entry => entry.Countdown.Value.Remaining), Is.EqualTo(new[] { 3, 2, 1, 3 }));
        }

        [Test]
        public void FateWeaverEvolvesForThisBattleAndChronomancerKillBonusSurvivesSettlement()
        {
            var chronomancer = Load("Chronomancer");
            var ally = Load("StarMage");
            var weaver = Load("FateWeaver");
            var enemy = Fighter("enemy", Side.Enemy, 1, health: 4);
            var run = new PartyRun(new[]
            {
                new PartyMemberStart("star", ally, 1, ally.BaseStats.Health),
                new PartyMemberStart("weaver", weaver, 2, weaver.BaseStats.Health)
            }, Array.Empty<EquipmentDefinition>());
            var simulator = new BattleSimulator(random: new Random(1));
            var request = run.BeginBattle(new[] { enemy }, 15, null, characterCatalog: new[] { ally, weaver, chronomancer });
            var result = simulator.Simulate(request);

            Assert.That(result.Events.First(entry => entry.Kind == BattleEventKind.FormChanged).Form.Id, Is.EqualTo(chronomancer.Id));
            Assert.That(result.PermanentAttackGains["star"], Is.EqualTo(1));
            Assert.That(run.TrySettle(result, out _), Is.True);
            var original = run.Members.Single(member => member.Id == "star");
            Assert.That(original.Character.Id, Is.EqualTo(ally.Id));
            Assert.That(original.EffectiveStats.Attack, Is.EqualTo(ally.BaseStats.Attack + 1));
        }

        private static EncounterData LoadEncounter() => AssetDatabase.LoadAssetAtPath<EncounterAsset>(
            "Assets/RaidPartyManager/PrototypeData/RoadsideEncounter.asset").ToData();

        private static CharacterDefinition Load(string asset) => AssetDatabase.LoadAssetAtPath<CharacterAsset>(
            $"Assets/RaidPartyManager/PrototypeData/{asset}.asset").ToDefinition();

        private static Combatant DockEnemy(EncounterData data, string id)
        {
            var enemy = data.EnemyRoster.Single(character => character.Id == "Enemy" + id);
            return new Combatant(id, enemy, Side.Enemy, 1, enemy.BaseStats, enemy.BaseStats.Health);
        }

        private static Combatant Unit(CharacterDefinition character, string id, int position) =>
            new Combatant(id, character, Side.Party, position, character.BaseStats, character.BaseStats.Health);

        private static Combatant Fighter(string id, Side side, int position, int attack = 1, int health = 100,
            int defense = 0, int slots = 1, CharacterTrait trait = CharacterTrait.None)
        {
            var stats = new Stats(attack, defense, 0, health);
            var basic = new ActionDefinition("basic", "普攻", ActionKind.Attack, TargetRule.FrontEnemy, 0);
            var character = new CharacterDefinition(id, id, Profession.Warrior, Personality.Frank, stats, 1, basic,
                positionSlots: slots, trait: trait);
            return new Combatant(id, character, side, position, stats, health);
        }

        private sealed class FixedOrder : Random
        {
            private readonly double roll;
            public FixedOrder(double roll = 0.1) => this.roll = roll;
            public override int Next(int maxValue) => maxValue - 1;
            public override double NextDouble() => roll;
        }
    }
}
