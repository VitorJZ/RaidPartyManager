using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal sealed class StageMixTap : MonoBehaviour
    {
        internal volatile StageEncoder Source;
        void OnAudioFilterRead(float[] data, int channels) => Source?.Audio(data, channels);
    }
}
