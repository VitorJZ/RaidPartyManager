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

        internal CharacterCodexEntry(CharacterAsset source, CharacterAsset art, string region, string biography)
        {
            Character = source.ToDefinition();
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
        public IReadOnlyDictionary<string, int> StableNumbers()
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
            return numbers;
        }

        public IEnumerable<CharacterCodexEntry> Entries(IReadOnlyCollection<string> discovered)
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
                    yield return new CharacterCodexEntry(character, art, region.name, text.GetValueOrDefault(character.Id));
                }
            }
        }

        public IEnumerable<ItemCodexEntry> Items(IReadOnlyCollection<string> discovered)
        {
            if (discovered.Count == 0) yield break;
            var seen = new HashSet<string>(discovered, StringComparer.Ordinal);
            var text = ReadBiographies();
            foreach (var region in regions)
            {
                if (region.encounter == null || seen.Count == 0) continue;
                foreach (var entry in region.encounter.CodexItems())
                    if (seen.Remove(entry.Item.Id))
                        yield return new ItemCodexEntry(entry.Item, entry.Icon, text.GetValueOrDefault(entry.Item.Id));
            }
        }

        private Dictionary<string, string> ReadBiographies()
        {
            var stories = biographies != null ? JsonUtility.FromJson<Stories>(biographies.text) : new Stories();
            return stories.entries.ToDictionary(entry => entry.id, entry => entry.text, StringComparer.Ordinal);
        }
    }
}
