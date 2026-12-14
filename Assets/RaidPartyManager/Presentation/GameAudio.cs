using System.Collections.Generic;
using RaidPartyManager.Run;
using RaidPartyManager.Domain;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RaidPartyManager.Presentation
{
    internal enum VolumeChannel { Master, Ambience, Effects }

    internal sealed class GameAudio : MonoBehaviour
    {
        private enum MusicRegion { Dock, Graveyard, Capital }
        private enum MusicSetting { Exploration, Battle, Town, Shop, TalentMarket, Camp, Tavern, RecruitmentWheel, Elite }

        private static GameAudio instance;
        private static bool volumePrefsDirty;
        private SoundBank bank;
        private AudioSource effects, atmosphere;
        private SoundCue environment;
        private MusicRegion region;
        private MusicSetting? sceneSetting;
        private AudioClip sceneMusic, battleMusic;
        private BattlePrototype battleMusicOwner;
        private float ambienceFade, ambienceGain;
        private readonly Dictionary<SoundCue, double> lastPlayed = new();
        private readonly RetroEffects chipEffects = new();
        private bool retro, bloodMoon;
        private string bossTheme;
        private (MusicRegion region, bool hunt, MusicSetting? setting, string boss) scoreKey;
        private AudioClip chipScore, retiringScore;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Boot()
        {
            if (instance != null) return;
            var player = new GameObject("Game audio");
            DontDestroyOnLoad(player);
            instance = player.AddComponent<GameAudio>();
            if (!RetroMode.Locked) instance.bank = Resources.Load<SoundBank>("MistboundSounds");
            instance.effects = instance.Source(false);
            instance.atmosphere = instance.Source(true);
            instance.ApplyVolumes();
            instance.retro = RetroMode.Enabled;
            RetroMode.Changed += instance.ArtModeChanged;
            SceneManager.sceneLoaded += instance.SceneLoaded;
        }

        internal static int Volume(VolumeChannel channel) =>
            Mathf.Clamp(PlayerPrefs.GetInt("Audio.Volume." + channel, 100), 0, 100);

        internal static void SetVolume(VolumeChannel channel, int percent)
        {
            percent = Mathf.Clamp(percent, 0, 100);
            if (Volume(channel) == percent) return;
            PlayerPrefs.SetInt("Audio.Volume." + channel, percent);
            volumePrefsDirty = true;
            if (instance != null) instance.ApplyVolumes();
        }

        private void ApplyVolumes()
        {
            float master = Volume(VolumeChannel.Master) / 100f;
            effects.volume = master * (Volume(VolumeChannel.Effects) / 100f);
            ambienceGain = master * (Volume(VolumeChannel.Ambience) / 100f);
            atmosphere.volume = ambienceFade * ambienceGain;
        }

        internal static void SaveVolumes()
        {
            if (!volumePrefsDirty) return;
            PlayerPrefs.Save();
            volumePrefsDirty = false;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) SaveVolumes();
        }

        private AudioSource Source(bool loop)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = loop;
            source.spatialBlend = 0;
            source.priority = loop ? 160 : 64;
            return source;
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= SceneLoaded;
            RetroMode.Changed -= ArtModeChanged;
            chipEffects.Dispose();
            if (chipScore != null) Destroy(chipScore);
            if (retiringScore != null) Destroy(retiringScore);
            if (instance == this) instance = null;
        }

        private void ArtModeChanged()
        {
            retro = RetroMode.Enabled;
            effects.Stop();
            lastPlayed.Clear();
            if (!retro && bank == null) bank = Resources.Load<SoundBank>("MistboundSounds");
            SwitchAtmosphere(CurrentTrack());
            if (!retro)
            {
                chipEffects.Dispose();
                if (chipScore != null) Destroy(chipScore);
                chipScore = null;
            }
            Play(SoundCue.UiConfirm, .46f);
        }

        private AudioClip CurrentTrack()
        {
            if (!retro)
                return battleMusic != null ? battleMusic : sceneMusic != null ? sceneMusic : bank?.Clip(environment);
            if (sceneSetting == null && environment == SoundCue.None && battleMusicOwner == null) return null;
            var key = (region, bloodMoon, battleMusicOwner != null
                           ? battleMusicOwner.EliteScore ? MusicSetting.Elite : MusicSetting.Battle
                           : sceneSetting,
                       battleMusicOwner != null ? bossTheme : null);
            if (chipScore == null || scoreKey != key)
            {
                // Keep at most the playing loop and one incoming loop, even on a fast route change.
                if (chipScore != null)
                {
                    if (chipScore == atmosphere.clip) retiringScore = chipScore;
                    else Destroy(chipScore);
                }
                scoreKey = key;
                chipScore = RetroMusic.Compose(bloodMoon ? "BloodMoon" : region.ToString(),
                    scoreKey.setting?.ToString() ?? "MainMenu", scoreKey.boss);
            }
            return chipScore;
        }

        private void SceneLoaded(Scene scene, LoadSceneMode mode) =>
            SetScene(scene.name, AdventureFlow.ForScene(scene.name));

        internal static void BeginBattleMusic(BattlePrototype battle, string bossId)
        {
            if (instance == null) return;
            instance.battleMusicOwner = battle;
            instance.bossTheme = bossId;
            if (RetroMode.Locked)
            {
                instance.SwitchAtmosphere(instance.CurrentTrack());
                return;
            }
            var boss = bossId == null ? null : Resources.Load<AudioClip>("BossMusic/" + bossId);
            if (boss == null && BloodMoonHunt.IsBoss(bossId))
            {
                string theme = bossId switch
                {
                    BloodMoonHunt.Wolf or BloodMoonHunt.Knight => "EnemyBlockadeAdmiral",
                    BloodMoonHunt.Bear => "EnemyCrucibleRegent",
                    BloodMoonHunt.Spider => "EnemySepulchralMatron",
                    BloodMoonHunt.Bat => "EnemyDrownedLanternRay",
                    BloodMoonHunt.Twins => "EnemyRoyalEngine",
                    BloodMoonHunt.Prophet => "EnemyAstralGovernor",
                    _ => "EnemyNamelessKing"
                };
                boss = Resources.Load<AudioClip>("BossMusic/" + theme);
            }
            instance.battleMusic = boss != null ? boss : LoadRegionalMusic(instance.region, MusicSetting.Battle);
            if (boss != null || instance.retro)
                instance.SwitchAtmosphere(instance.CurrentTrack());
        }

        // Follow the displayed hit. The simulator can be many actions ahead.
        internal static void BattleRefrain(BattlePrototype battle, string action)
        {
            if (instance == null || !instance.retro || instance.battleMusicOwner != battle) return;
            string coda = (instance.bossTheme, action) switch
            {
                (BloodMoonHunt.King, "王冠碎裂") => RetroMusic.BrokenCrown,
                (BloodMoonHunt.Twins, "双生断契") => RetroMusic.SeveredTwins,
                _ => null
            };
            if (coda == null) return;
            instance.bossTheme = coda;
            instance.SwitchAtmosphere(instance.CurrentTrack());
        }

        internal static void EndBattleMusic(BattlePrototype battle)
        {
            if (instance == null || instance.battleMusicOwner != battle) return;
            instance.battleMusic = null;
            instance.battleMusicOwner = null;
            instance.bossTheme = null;
        }

        internal static void SetScene(string scene, AdventureRun run)
        {
            if (instance == null) return;
            bool capital = run?.InCapital == true || CapitalStories.Contains(run?.Current?.Event);
            bool cemetery = run?.InBloodMoon == true || run?.InGraveyard == true || GraveStories.Contains(run?.Current?.Event);
            var region = scene switch
            {
                "WhisperingGraveyard" => MusicRegion.Graveyard,
                "BloodMoonHunt" => MusicRegion.Graveyard,
                "ClockworkCapital" => MusicRegion.Capital,
                _ => capital ? MusicRegion.Capital : cemetery ? MusicRegion.Graveyard : MusicRegion.Dock
            };
            bool wheel = scene == "DockShop" && run?.AtRecruitmentWheel == true;
            var setting = wheel ? MusicSetting.RecruitmentWheel : SettingFor(scene);
            instance.bloodMoon = scene == "BloodMoonHunt" || run?.InBloodMoon == true;
            if (instance.region != region || instance.sceneSetting != setting)
            {
                instance.region = region;
                instance.sceneSetting = setting;
                instance.sceneMusic = !RetroMode.Locked && setting.HasValue ? LoadRegionalMusic(region, setting.Value) : null;
            }
            instance.environment = SceneCue(wheel ? "EventSelect" : scene, region == MusicRegion.Capital, region == MusicRegion.Graveyard);
        }

        private static MusicSetting? SettingFor(string scene) => scene switch
        {
            "EventSelect" or "BattlePrototype" or "WhisperingGraveyard" or "ClockworkCapital" or "BloodMoonHunt" => MusicSetting.Exploration,
            "Town" => MusicSetting.Town,
            "Tavern" => MusicSetting.Tavern,
            "DockShop" => MusicSetting.Shop,
            "TalentMarket" => MusicSetting.TalentMarket,
            "Camp" => MusicSetting.Camp,
            _ => null
        };

        private static AudioClip LoadRegionalMusic(MusicRegion region, MusicSetting setting)
        {
            // The recorded soundtrack shares these two arrangements. The tracker has separate scores.
            var recording = setting switch
            {
                MusicSetting.Tavern => MusicSetting.Town,
                MusicSetting.RecruitmentWheel => MusicSetting.Exploration,
                _ => setting
            };
            return Resources.Load<AudioClip>($"RegionalMusic/{region}-{recording}");
        }

        private static SoundCue SceneCue(string scene, bool capital, bool cemetery) => scene switch
        {
            "MainMenu" => SoundCue.AmbMainMenuMarch,
            "Camp" => SoundCue.AmbCampfire,
            "WhisperingGraveyard" => SoundCue.AmbGraveyardExterior,
            "ClockworkCapital" => SoundCue.AmbCapitalExterior,
            "EventSelect" or "BattlePrototype" => capital
                ? SoundCue.AmbCapitalExterior : cemetery ? SoundCue.AmbGraveyardExterior : SoundCue.AmbMistboundDocks,
            "Town" => capital ? SoundCue.AmbCapitalTown : cemetery ? SoundCue.AmbGraveyardTown : SoundCue.AmbDocksideTown,
            "TalentMarket" => capital ? SoundCue.AmbCapitalMarket : cemetery ? SoundCue.AmbGraveyardMarket : SoundCue.AmbDocksideTown,
            "Tavern" => SoundCue.AmbShopInterior,
            "DockShop" => capital ? SoundCue.AmbCapitalShop : cemetery ? SoundCue.AmbGraveyardShop : SoundCue.AmbShopInterior,
            _ => SoundCue.None
        };

        private void Update()
        {
            var next = CurrentTrack();
            if (atmosphere.clip != next)
            {
                ambienceFade = Mathf.MoveTowards(ambienceFade, 0, Time.unscaledDeltaTime * .9f);
                atmosphere.volume = ambienceFade * ambienceGain;
                if (ambienceFade > 0 && atmosphere.isPlaying) return;
                SwitchAtmosphere(next);
            }
            if (next != null)
                ambienceFade = Mathf.MoveTowards(ambienceFade, battleMusic != null || (retro && battleMusicOwner != null) ? .34f : .44f,
                    Time.unscaledDeltaTime * (retro && battleMusicOwner != null ? 2.6f : .65f));
            atmosphere.volume = ambienceFade * ambienceGain;
        }

        private void SwitchAtmosphere(AudioClip clip)
        {
            atmosphere.Stop();
            ambienceFade = 0;
            atmosphere.volume = 0;
            atmosphere.clip = clip;
            if (retiringScore != null)
            {
                Destroy(retiringScore);
                retiringScore = null;
            }
            if (clip != null) atmosphere.Play();
        }

        internal static void Play(SoundCue cue, float gain = .64f)
        {
            if (instance == null || cue == SoundCue.None) return;
            var clip = instance.retro ? instance.chipEffects.Clip(cue) : instance.bank?.Clip(cue);
            if (clip == null) return;
            double now = Time.unscaledTimeAsDouble;
            // Simultaneous hits, group statuses and overlapping UI events share one transient.
            double interval = cue == SoundCue.UiHover ? .12 : .065;
            if (instance.lastPlayed.TryGetValue(cue, out double previous) && now - previous < interval) return;
            instance.lastPlayed[cue] = now;
            instance.effects.PlayOneShot(clip, gain);
        }
    }
}
