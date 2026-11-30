using System;
using System.Collections.Generic;
using System.Linq;
using RaidPartyManager.Domain;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal static class CharacterCodexProgress
    {
        private const string Preference = "RaidPartyManager.CharacterCodex.v1";
        private const string ItemPrefix = "item:";
        private static HashSet<string> discovered;

        public static IReadOnlyCollection<string> Characters => Read().Where(id => !id.StartsWith(ItemPrefix, StringComparison.Ordinal)).ToArray();
        public static IReadOnlyCollection<string> Items => Read().Where(id => id.StartsWith(ItemPrefix, StringComparison.Ordinal))
            .Select(id => id.Substring(ItemPrefix.Length)).ToArray();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetCache() => discovered = null;

        public static void Record(IEnumerable<CharacterDefinition> characters) =>
            RecordIds(characters.Select(character => character?.Id));

        public static void Record(CharacterDefinition character)
        {
            if (character != null && Read().Add(character.Id)) Save();
        }

        public static void RecordItems(IEnumerable<EquipmentDefinition> items) =>
            RecordIds(items.Where(item => item != null).Select(item => ItemPrefix + item.CatalogId));

        public static void RecordItem(EquipmentDefinition item)
        {
            if (item != null && Read().Add(ItemPrefix + item.CatalogId)) Save();
        }

        public static void RecordIds(IEnumerable<string> ids)
        {
            if (ids == null) return;
            var current = Read();
            int before = current.Count;
            foreach (string id in ids)
                if (!string.IsNullOrEmpty(id)) current.Add(id);
            if (current.Count != before) Save();
        }

        private static HashSet<string> Read() => discovered ??= new HashSet<string>(
            PlayerPrefs.GetString(Preference, "").Split('\n', StringSplitOptions.RemoveEmptyEntries),
            StringComparer.Ordinal);

        private static void Save()
        {
            PlayerPrefs.SetString(Preference, string.Join("\n", discovered.OrderBy(id => id, StringComparer.Ordinal)));
            PlayerPrefs.Save();
        }
    }
}
