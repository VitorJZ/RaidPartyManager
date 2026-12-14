using System;
using UnityEngine;

namespace RaidPartyManager.Presentation
{
    internal static partial class RetroMusic
    {
        // Temporary replacement for exact matches from the December Expedition Suite.
        // Switching this off restores the original tracker, including the seven bosses.
        private static readonly bool UseExpeditionSuite = true;

        // A score contains two pulse lines, triangle bass and a noise channel.
        // All times are absolute 22,050 Hz sample offsets to preserve tempo changes.
        private enum Timbre { Reed, Chime, Pluck, Pipe, Triangle, Kick, Snare, Hat }
        private enum PitchEffect { None, Drop, Scoop, Vibrato }

#pragma warning disable CS0649 // Filled by JsonUtility.
        [Serializable]
        private struct Note
        {
            public int start, length, midi;
            public Timbre voice;
            public int gain, sustain;
            public PitchEffect effect;
        }

        [Serializable]
        private sealed class Transcription
        {
            public int samples;
            public Note[] notes;
        }
#pragma warning restore CS0649

        private static float[] RenderExpedition(string cue)
        {
            if (!UseExpeditionSuite) return null;
            var asset = Resources.Load<TextAsset>("RetroExpedition/" + cue);
            if (asset == null) return null;
            var score = JsonUtility.FromJson<Transcription>(asset.text);
            var pcm = new float[score.samples];
            int register = 1;
            foreach (var note in score.notes)
            {
                float volume = note.gain * .001f;
                var wave = note.voice switch
                {
                    Timbre.Reed => Reed, Timbre.Chime => Chime, Timbre.Pluck => Pluck,
                    Timbre.Pipe => Pipe, Timbre.Triangle => Bass, _ => null
                };
                if (wave == null)
                {
                    char hit = note.voice == Timbre.Snare ? 's' : note.voice == Timbre.Hat ? 'h' : 'k';
                    Noise(pcm, note.start, hit, volume, ref register);
                }
                else
                {
                    Tone(pcm, note.start, note.length, note.midi, wave, volume, note.sustain * .01f,
                        kick: note.effect == PitchEffect.Drop, slide: note.effect == PitchEffect.Scoop,
                        vibrato: note.effect == PitchEffect.Vibrato);
                }
            }
            return pcm;
        }
    }
}
