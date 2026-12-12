using System;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal static class ChildrenMode
    {
        private const string Preference = "Art.ChildrenMode";

        internal static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplyPaint() => Shader.SetGlobalFloat("_RPMChildrenMode", Enabled ? 1f : 0f);

        internal static bool Enabled
        {
            get => PlayerPrefs.GetInt(Preference, 0) != 0;
            set
            {
                if (Enabled == value) return;
                PlayerPrefs.SetInt(Preference, value ? 1 : 0);
                PlayerPrefs.Save();
                ApplyPaint();
                Changed?.Invoke();
            }
        }
    }
}
