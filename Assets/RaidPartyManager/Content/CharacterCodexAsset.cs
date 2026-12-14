using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using UnityEngine;

namespace RaidPartyManager.Content
{
    public readonly struct CharacterCodexEntry
    {
        public CharacterDefinition Character { get; }
        public Texture2D Portrait { get; }
        public Texture2D BattleSheet { get; }
        public string Region { get; }
        public string Biography { get; }
        public bool IsEnemy => Character.RosterNumber <= 0;

        internal CharacterCodexEntry(CharacterAsset source, CharacterAsset art, string region, string biography, bool retro)
        {
            Character = retro ? RetroBalance.Character(source.ToDefinition()) : source.ToDefinition();
            Portrait = art.Portrait;
            BattleSheet = art.BattleSpriteSheet;
            Region = region;
            Biography = biography;
        }
    }

    public readonly struct ItemCodexEntry
    {
        public EquipmentDefinition Item { get; }
        public Texture2D Icon { get; }
        public string Biography { get; }

        internal ItemCodexEntry(EquipmentDefinition item, Texture2D icon, string biography = null)
        {
            Item = item;
            Icon = icon;
            Biography = biography;
        }
    }

    [CreateAssetMenu(menuName = "Raid Party Manager/Character Codex")]
    public sealed class CharacterCodexAsset : ScriptableObject
    {
        [Serializable]
        private sealed class Region
        {
            public string name;
            public EncounterAsset encounter;
        }

        [Serializable]
        private sealed class Stories
        {
            public Story[] entries = Array.Empty<Story>();
        }

        [Serializable]
        private sealed class Story
        {
            public string id;
            public string text;
        }

        [SerializeField] private Region[] regions = Array.Empty<Region>();
        [SerializeField] private TextAsset biographies;
        [SerializeField] private Texture2D paper;

        public Texture2D Paper => paper;

        /// <summary>Everything the ledger can ever hold, for the "N / total" progress marks.</summary>
        public int TotalCharacters => CountCharacters(character => character.ToDefinition().RosterNumber > 0);
        public int TotalEnemies => CountCharacters(character => character.ToDefinition().RosterNumber <= 0);
        public int TotalEquipment => CountItems(item => item.Item is not SkillBookDefinition);
        public int TotalSkills => CountItems(item => item.Item is SkillBookDefinition);

        private int CountCharacters(Func<CharacterAsset, bool> predicate)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int count = 0;
            foreach (var region in regions)
            {
                if (region.encounter == null) continue;
                foreach (var character in region.encounter.CodexCharacters())
                    if (character != null && seen.Add(character.Id) && predicate(character)) count++;
            }
            return count;
        }

        private int CountItems(Func<ItemCodexEntry, bool> predicate)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            int count = 0;
            foreach (var region in regions)
            {
                if (region.encounter == null) continue;
                foreach (var item in region.encounter.CodexItems())
                    if (seen.Add(item.Item.Id) && predicate(item)) count++;
            }
            return count;
        }

        /// <summary>
        /// Stable catalogue numbers for the card badges. Player characters keep their roster number;
        /// beasts, kit and skills are numbered through the whole catalogue, discovered or not,
        /// so adding a discovery never renumbers the rest of the ledger.
        /// </summary>
        public IReadOnlyDictionary<string, int> StableNumbers(bool retro = false)
        {
            var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
            var characters = new HashSet<string>(StringComparer.Ordinal);
            var items = new HashSet<string>(StringComparer.Ordinal);
            int enemies = 0, equipment = 0, skills = 0;
            foreach (var region in regions)
            {
                if (region.encounter == null) continue;
                foreach (var character in region.encounter.CodexCharacters())
                {
                    if (character == null || !characters.Add(character.Id)) continue;
                    int roster = character.ToDefinition().RosterNumber;
                    numbers[character.Id] = roster > 0 ? roster : ++enemies;
                }
                foreach (var item in region.encounter.CodexItems())
                {
                    if (!items.Add(item.Item.Id)) continue;
                    numbers["item:" + item.Item.Id] = item.Item is SkillBookDefinition ? ++skills : ++equipment;
                }
            }
            if (retro)
            {
                foreach (var item in RetroBalance.Additions)
                    numbers["item:" + item.Id] = ++equipment;
                foreach (var item in RetroBalance.ExtraBooks)
                    numbers["item:" + item.Id] = ++skills;
            }
            return numbers;
        }

        public IEnumerable<CharacterCodexEntry> Entries(IReadOnlyCollection<string> discovered, bool retro = false)
        {
            if (discovered.Count == 0) yield break;
            var seen = new HashSet<string>(discovered, StringComparer.Ordinal);
            var text = ReadBiographies();
            foreach (var region in regions)
            {
                if (region.encounter == null) continue;
                var characters = region.encounter.CodexCharacters().ToDictionary(character => character.Id, StringComparer.Ordinal);
                foreach (var character in characters.Values)
                {
                    if (!seen.Remove(character.Id)) continue;
                    // Older encounter fixtures can share art with the authored enemy of the same name.
                    var art = character.Portrait == null && character.BattleSpriteSheet == null
                        ? characters.GetValueOrDefault("Enemy" + character.Id, character) : character;
                    yield return new CharacterCodexEntry(character, art, region.name, text.GetValueOrDefault(character.Id), retro);
                }
            }
        }

        public IEnumerable<ItemCodexEntry> Items(IReadOnlyCollection<string> discovered, bool retro = false)
        {
            if (discovered.Count == 0) yield break;
            var seen = new HashSet<string>(discovered, StringComparer.Ordinal);
            var text = ReadBiographies();
            foreach (var region in regions)
            {
                if (region.encounter == null || seen.Count == 0) continue;
                foreach (var entry in region.encounter.CodexItems())
                    if (seen.Remove(entry.Item.Id))
                    {
                        var item = entry.Item;
                        if (retro) item = item is SkillBookDefinition book ? RetroBalance.Book(book) : RetroBalance.Gear(item);
                        yield return new ItemCodexEntry(item, entry.Icon, text.GetValueOrDefault(item.Id));
                    }
            }
            if (retro)
            {
                foreach (var item in RetroBalance.Additions)
                    if (seen.Remove(item.Id))
                        yield return new ItemCodexEntry(item, null, item.Effect switch
                        {
                            EquipmentEffect.RainStone => "码头晴了三个月，只有看守它的人还在打伞。",
                            EquipmentEffect.BeePin => "花匠把蜂针别在领口。比起威胁，她更喜欢先提醒一句。",
                            EquipmentEffect.KindlingLamp => "学徒只背下来半句咒语。炉子倒是从此没熄过。",
                            EquipmentEffect.WarmBell => "医师每救回一个人，便轻轻摇一下铃。伤员说，那声音能挡刀。",
                            EquipmentEffect.ThornBuckle => "铁匠嫌盾牌只会挨打，就把园丁的篱笆钉了上去。",
                            EquipmentEffect.FrostHammer => "破冰船退休以后，船匠把它的船头送给了雷神。",
                            EquipmentEffect.TrialCask => "酒馆只许免费试饮一小杯。调和师把杯子换成了桶。",
                            EquipmentEffect.ChorusDrum => "第一声催人上阵。第二声响起时，连最后一排都在跟着唱。",
                            EquipmentEffect.RivetedShield => "造船厂的锅盖。原来那口锅如今是条船。",
                            EquipmentEffect.ShatterChime => "风吹不响。敲碎盾的那一刻，整条街的窗户都跟着震。",
                            EquipmentEffect.StormFork => "乐师把第一声雷校成了标准音。",
                            EquipmentEffect.DuetScore => "每一页的第一小节，都是用不同的笔迹写的。",
                            EquipmentEffect.RelayRing => "指环内侧刻着三道划痕。第三道还在发热。",
                            EquipmentEffect.StarShuttle => "织女说，这梭子只走三针。最后一针缝在了夜空里。",
                            _ => ""
                        });
                foreach (var book in RetroBalance.ExtraBooks)
                    if (seen.Remove(book.Id))
                        yield return new ItemCodexEntry(book, null, book.SkillEffect switch
                        {
                            SkillEffect.ShieldRush => "守门人发明了这一招。从那天起，他又得兼任修门匠了。",
                            SkillEffect.DawnPrelude => "第一声响起，最前排的两个人就不约而同地挺直了腰。",
                            SkillEffect.StarChorus => "他们唱的调子各不相同。星星居然听得懂。",
                            SkillEffect.CometArrow => "箭尾的长光，记着每一位同伴挥过的拳头。",
                            SkillEffect.DoubleTime => "谱子上只有两拍。第二声响起时，第一声还没落下。",
                            _ => ""
                        });
            }
        }

        private Dictionary<string, string> ReadBiographies()
        {
            var stories = biographies != null ? JsonUtility.FromJson<Stories>(biographies.text) : new Stories();
            return stories.entries.ToDictionary(entry => entry.id, entry => entry.text, StringComparer.Ordinal);
        }
    }
}
