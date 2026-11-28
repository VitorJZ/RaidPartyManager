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

        internal ItemCodexEntry(EquipmentDefinition item, Texture2D icon)
        {
            Item = item;
            Icon = icon;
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

        public IEnumerable<CharacterCodexEntry> Entries(IReadOnlyCollection<string> discovered)
        {
            if (discovered.Count == 0) yield break;
            var seen = new HashSet<string>(discovered, StringComparer.Ordinal);
            var stories = biographies != null ? JsonUtility.FromJson<Stories>(biographies.text) : new Stories();
            var text = stories.entries.ToDictionary(entry => entry.id, entry => entry.text, StringComparer.Ordinal);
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
            foreach (var region in regions)
            {
                if (region.encounter == null || seen.Count == 0) continue;
                foreach (var entry in region.encounter.CodexItems())
                    if (seen.Remove(entry.Item.Id))
                        yield return entry;
            }
        }
    }
}
