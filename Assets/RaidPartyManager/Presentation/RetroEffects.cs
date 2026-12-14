using System;
using System.Collections.Generic;
using UnityEngine;
using static RaidPartyManager.Presentation.SoundCue;

namespace RaidPartyManager.Presentation
{
    // A cue is a short score. Pitch changes on discrete ticks; each note
    // has its own phase, gate and envelope. No samples from the normal bank.
    internal sealed class RetroEffects : IDisposable
    {
        internal const int Rate = 24000;
        private enum Voice { Pulse, Thin, Triangle, Noise }
        private readonly Dictionary<SoundCue,AudioClip> clips = new();

        internal AudioClip Clip(SoundCue cue)
        {
            if (clips.TryGetValue(cue, out var clip) && clip != null) return clip;
            var pcm = Render(cue);
            if (pcm == null) return null;
            clip = AudioClip.Create("FC-" + cue, pcm.Length, 1, Rate, false);
            clip.SetData(pcm,0);
            clips[cue] = clip;
            return clip;
        }

        public void Dispose()
        {
            foreach (var clip in clips.Values) UnityEngine.Object.Destroy(clip);
            clips.Clear();
        }

        private static float Hz(int key) => 440f * Mathf.Pow(2, (key-69)/12f);

        // Durations and offsets in milliseconds. Pulse widths 25% and 12.5%,
        // 32-step triangle and a 15-bit feedback shift register for percussion.
        private readonly struct Note
        {
            private readonly Voice voice;
            private readonly int at, size, key, end;
            private readonly float level;
            internal int Length => at + size;

            internal Note(Voice channel, int delay, int ms, int midi, int slide, float gain)
            {
                voice=channel; at=delay*(Rate/1000); size=ms*(Rate/1000);
                key=midi; end=slide; level=gain;
            }

            internal void Mix(float[] pcm)
            {
                float phase=0, step=0;
                int bits=1;
                for (int i=0; i<size; i++)
                {
                    if (i % (Rate/120) == 0)
                        step = Hz(key + (end-key)*i/size) / Rate;
                    phase += step;
                    if (phase >= 1f)
                    {
                        phase -= 1f;
                        if (voice == Voice.Noise)
                            bits = (bits>>1) | (((bits^(bits>>1))&1)<<14);
                    }
                    int p = (int)(phase * 32);
                    float v = voice switch
                    {
                        Voice.Noise => (bits&1)==1 ? 1f : -1f,
                        Voice.Triangle => (p<16?p:31-p)/7.5f-1f,
                        Voice.Thin => p<4 ? 1f : -1f/7,
                        _ => p<8 ? 1f : -1f/3
                    };
                    float fall=1f-(float)i/size;
                    float env=(int)(15.99f * fall)/15f;
                    if (voice == Voice.Noise) env *= env;
                    pcm[at+i] += level*v*env*Math.Min(1f,i/30f);
                }
            }
        }

        internal static float[] Render(SoundCue cue)
        {
            var notes = new List<Note>(8);
            int n = (int)cue;
            int color = (n*7)%9-4;
            int grain = (n*5)%19;
            void Add(Voice v,int at,int duration,int key,int end,float gain)
                => notes.Add(new Note(v,at,duration,key,end,gain));
            void Tone(int at,int ms,int pitch,int to,float amp=.23f)
                => Add(Voice.Pulse,at,ms,pitch,to,amp);
            void Ping(int at,int ms,int pitch,float amp=.22f)
                => Add(Voice.Thin,at,ms,pitch,pitch,amp);
            void Bass(int at,int ms,int pitch,int to,float amp=.26f)
                => Add(Voice.Triangle,at,ms,pitch,to,amp);
            void Hiss(int at,int ms,int pitch,float amp=.15f)
                => Add(Voice.Noise,at,ms,pitch,Math.Max(48,pitch-17),amp);
            void Song(int beat, int root, params int[] intervals)
            {
                for (int i=0;i<intervals.Length;i++)
                {
                    if (intervals[i] == -100) continue;
                    int key = root + intervals[i];
                    int d = i == intervals.Length-1 ? beat*3 : beat;
                    Tone(i*beat,d,key,key,.20f);
                    if (beat>=70) Bass(i*beat,d,key-12,key-12,.18f);
                }
            }
            switch(cue)
            {
                // Music and looping environments are handled by RetroMusic.
                case None: case AmbMistboundDocks: case AmbDocksideTown: case AmbShopInterior:
                case AmbCampfire: case AmbMainMenuMarch: case AmbGraveyardExterior: case AmbGraveyardTown:
                case AmbGraveyardShop: case AmbGraveyardMarket: case AmbCapitalExterior: case AmbCapitalTown:
                case AmbCapitalShop: case AmbCapitalMarket: return null;
                case UiHover: Tone(0,38,76,79,.18f); break;
                case UiConfirm: Song(42,72,0,7); break;
                case UiCancel: Song(44,64,7,0); break;
                case UiRestricted: Tone(0,78,45,43); Tone(89,75,42,40); break;
                case UiCardSelect:
                    Bass(0,63,62,69,.15f); Ping(0,46,74); Ping(46,76,81); break;
                case RetroLink:
                    Bass(0,102,50,62,.19f); Song(34,69,0,4,7,12); break;
                case RetroFinisher:
                    Bass(0,114,55,36,.23f); Hiss(0,66,105,.12f);
                    Song(42,67,0,7,12,16,19); Ping(168,156,91,.14f); break;
                case UiPageTurn: case UiParchmentOpen: case UiMapReveal:
                    Hiss(0,64+grain,99,.1f); Tone(21,100+grain,60+color,76+color); break;
                case UiTurnAdvance: case UiMapMarker: case UiSwapPositions: case HatSwap:
                    Ping(0,52,75+color); Tone(44,69,63+color,69+color); break;
                case UiBattleStart:
                    Bass(0,74,55,36); Bass(91,93,57,41); Hiss(91,48,100,.11f);
                    Song(56,62,0,7,12,16,19); Ping(224,120,86,.13f); break;
                case UiContractExpiryWarning: Song(85,73,0,1,0); break;
                case StepDampWood: case StepHeavyArmor: case StepWetMonster:
                    Bass(0,77+grain,49+color,31); Hiss(4,59+grain,81+color,.08f); break;
                case SwingLight: case SwingHeavy: case AttackMiss: case ArrowFlight:
                case GearWindGloveFollowup: case SkillFlashStep: case EventGraveRavenWing:
                    Hiss(0,102+grain*4,105+color);
                    Add(Voice.Thin,4,79+grain*3,78+color,43+color,.18f); break;
                case HitPhysical: case ArrowImpact: case HitFixedDamage: case GearRendingMark:
                case StageStoneSignLand: case BossRegentLanding: case SkillIronWallIntercept:
                    Hiss(0,84+grain*3,103+color,.23f);
                    Bass(4,138+grain*2,65+color,27,.35f); Tone(0,39+grain,53+color,37,.16f); break;
                case BowRelease: case SkillHookMoonArrow: case SkillPiercingArrow: case SkillArrowVolley:
                    for(int k=0;k<(cue==SkillArrowVolley?3:1);k++)
                    { Hiss(k*56,92,105); Tone(k*56,101+grain,54+color,86); } break;
                case HitShield: case GearMetalWard: case GearStoneArmor: case SkillGoldenBell:
                case SkillStoneArmor: case SkillBronzeReflect: case SkillPairCover: case BossGovernorAppearLock:
                case EnemyAnchorArmorBreak: case ChestLatchRelease: case BossKingCoffinUnlock:
                    Hiss(0,73+grain,113); Ping(5,160+grain,82+color); Bass(0,107,53+color,42); break;
                case Heal: case GearVitalityRestore: case SkillHealingTouch: case SkillSunshine:
                case SkillLongNightPrayer: case SkillHeroHymn: case GearElvenCharmSave:
                    Song(51+grain,69+color,0,4,7,12); Ping(134,256,88+color,.12f); break;
                case HitLightning:
                    Hiss(0,40,113,.19f); Tone(3,33,88,51,.19f); Tone(43,42,79,41,.17f);
                    Bass(21,100,55,32,.23f); break;
                case SkillLightningWhip: case GearLightningArc:
                case SkillThunderVerdictRelease: case BossGovernorRefract:
                    for(int i=0;i<4;i++)
                    {
                        Hiss(i*40,43+grain,111+color,.13f);
                        Tone(i*40,40,86+color-i*2,42+i*4);
                    }
                    break;
                case GearIceRingSpread: Ping(0,51,86,.15f); Ping(38,70,93,.12f); break;
                case FreezeForm:
                    Ping(0,75,93); Ping(49,81,86); Hiss(76,69,100,.15f);
                    Bass(86,135,62,41,.25f); Tone(90,125,74,74,.13f); break;
                case IceShatter:
                    Hiss(0,61,116,.22f); Bass(0,98,57,31);
                    for (int k=0;k<4;k++) Ping(19+k*34,48,92-k*5,.16f-.025f*k);
                    break;
                case GearFrostRelic:
                case SkillAbsoluteZero: case SkillFrozenHarborTide: case BossMantarayColdMist:
                    for (int k=0; k<5;k++) Ping(k*31,151+grain,78+color+(k*7)%15);
                    Hiss(22,210+grain,109,.13f); break;
                case HitFire: case SkillFieryEye: case SkillWallOfFire: case GearFireEmber:
                case BossRegentFurnaceOpen: case BossRegentHeatBuildup: case EventCapitalBoilerVent:
                    Hiss(0,262+grain*3,102+color,.22f); Hiss(85,154,92,.16f);
                    Bass(2,218,42+color,58); break;
                case ActorDeepSeaWhisperWave: case ActorDeepSeaWhisperWaveLand: case SkillDeepwaterSurge:
                case ActorDeepSeaWhisperWaterBlade: case StatusWetApply: case StatusEvaporationApply:
                case EventCapitalWaterworks: case BossRegentPressureRelease:
                    Hiss(0,311+grain,95+color,.17f); Bass(32,104+grain,43+color,68);
                    Bass(126,132,62+color,43); Ping(135,100,78+color,.13f); break;
                case TickPoison: case SkillToxicCloud: case SkillDrinkVenomAssault:
                case ActorRotBloomPoisonTransfer: case GearPoisonRecipeAmplify: case GearWitchDoctorDoll:
                case EventGraveSoupHandoff: case SkillPurgePoison:
                    Bass(0,90+grain,42+color,70); Tone(80,95+grain,60+color,42);
                    Bass(155,72+grain,50+color,69); break;
                case PotionTrigger: case GearVigorPotion: case GearSwiftPotion: case GearResolvePotion:
                case GearGreedPotion: case GearThornsPotion: case GearPurityPotion: case GearMurkyWaterRepeat:
                case GearPanaceaPreserve: case GearZuixianGourdMight: case EventSeedBounce:
                    Tone(0,43+grain,63+color,76); Bass(53,80,58+color,77);
                    Ping(120,122,81+color); break;
                case BuffApply: case GearMegaphoneBuff: case GearInsightTotem: case GearFacelessCrown:
                case StatusForestMarkApply: case EventSeedBloom: case GearRedCordLink:
                    Song(33+grain,62+color,0,7,12); break;
                case DebuffApply: case SkillUnpaidWages: case EnemyScavengerSteal:
                case BossKingSentenceMark: case BossMatronEmptyBier: case EventGraveSealedName:
                    Song(42+grain,56+color,12,6,3,0); break;
                case Equip: Song(31,67,0,5,12); break;
                case Unequip: Song(28,62,9,5,0); break;
                case SkillLearn: case RewardSkillbook: case EventGardenerPluck: case GearRecruitmentNotice:
                    Song(61+grain,65+color,0,4,7,11,12); break;
                case GearMoneyTreeCoins:
                    Ping(0,50,83,.18f); Ping(47,98,90,.19f); break;
                case ShopCheckout: case RewardGold:
                    Ping(0,75+grain,83+color,.28f); Tone(56,241,90+color,90+color,.17f); break;
                case ShopkeeperChuckle: case EnemyScavengerEscape: case EventGraveMastiffCollar:
                    for (int k=0;k<3;k++) Tone(k*85,68+grain,65+color-3*k,57+color-3*k); break;
                case CampRest: Song(135,60,12,7,4,0,7); break;
                case CompanionJoin: Song(87,62,0,4,7,14,12); break;
                case CharacterEvolve: Song(63,62,0,4,7,12,4,7,12,16,19); break;
                case ChestOpen: case RewardLoot: case ForgeComplete: case EventCapitalSeedVault:
                    Hiss(0,85,88); Song(65+grain,64+color,0,7,12,16); break;
                case ResultVictory:
                    Song(82,62,0,7,12,-100,9,12,16,19);
                    Ping(574,240,86,.12f); Hiss(246,57,103,.12f); break;
                case ResultBossVictory: Song(97,60,0,4,7,12,11,7,12,16,14,16,19); break;
                case ResultPartyWipe: Song(164,57,12,7,3,0,-2,-5); break;
                case FallHumanoid: case FallLargeMonster: case BossEngineStall: case BossMatronAppear:
                case BossKingCoffinRise: case EventGraveCoffinLift: case EventGraveTwinBedsLieDown:
                    Bass(0,312+grain,60+color,24); Tone(12,241+grain,53+color,29,.19f);
                    Hiss(88,210,77+color); break;
                case BossAdmiralCannon: case SkillHarborDoubleCannon: case SkillSiegeBolt: case SkillMeteor:
                case SkillEarthquake: case BossKingBurialSentence: case BossRegentFurnaceBurst:
                case BossCalamity: case SkillFinalBurialEdict: case BossEngineCharge:
                    for (int j=0;j<(cue == SkillHarborDoubleCannon?2:1);j++)
                    { Hiss(142*j,334+grain,96+color,.26f); Bass(142*j,391+grain,61+color,21,.35f); }
                    break;
                case EnemyJudgeBell: case EnemyBellShockwave: case BossMatronCenser: case BossMatronGuardPrayer:
                case GearRitualMaskEcho: case EventGraveBellStrike: case EventCapitalLastNoon: case EventCapitalTimeClock:
                    Tone(0,384+grain,63+color,63+color,.16f); Ping(0,251,82+color); Bass(0,454,51+color,51+color); break;
                case BossAdmiralWarning: case BossEngineArrivalWhistle: case BossEngineChargeWarning:
                case BossGovernorTargetLock: case GearCounterHorn: case SkillWarCry: case SkillStunWave:
                case MegaphoneHandoff: case BossMantarayPhaseShift:
                    Tone(0,128+grain,56+color,63+color); Tone(147,182+grain,62+color,60+color);
                    Bass(147,196,50+color,48+color); break;
                case StageMechanicalTurn: case StageCurtainOpen: case StageCurtainClose:
                case EventCapitalTurnstile: case EventCapitalTrackSwitch: case EventCapitalMechanicalHands:
                case EventCapitalOrchestraWindup: case BossGovernorArmillarySpin: case BossEngineBrakeSkid:
                    for (int i=0;i<4;i++) { Hiss(i*52,51+grain,82+color); Bass(i*52,51,40+color+i*2,36); } break;
                case EventGraveObituary: case EventGraveCompStamp: case EventGraveAuctionLid:
                case EventGraveSponsorEngrave: case EventGraveMisdeliveredLetters: case EventGraveWeepingWall:
                case EventGraveTwinBedsTransfer: case EventGraveGraveMarkerReply: case EventGraveEpitaphChisel:
                case EventCapitalPneumaticMail: case EventCapitalLuggageScale: case EventCapitalClinicZero:
                case EventCapitalStreetLamp: case EventCapitalBallotPress: case EventCapitalHalfGram:
                    Hiss(0,80+grain,97+color); Bass(16,90,46+color,32);
                    Ping(74+grain,104+grain,64+color); break;
                case OrbCast: case HitMagic: case GearArcaneCrystal: case GearBaguaTurn:
                case BossKingSentenceCancel: case BossGovernorAlignment: case SkillNightWatchLantern:
                case SkillClearTrackOrder: case SkillMeridianTransit: case SkillAllHandsAnneal:
                    Song(28+grain,64+color,0,12,7,15); Bass(0,124,62+color,45); break;
                case SkillBroadSweep: case SkillCorpseFeast: case SkillCrimsonReap:
                    Hiss(0,178+grain,109,.21f); Tone(0,131+grain,66+color,35);
                    Bass(93,162,49+color,25); break;
                default: Tone(0,67,65+color,73); break;
            }

            int length=0;
            foreach (var note in notes) length = Math.Max(length, note.Length);
            var pcm = new float[length];
            foreach (var note in notes) note.Mix(pcm);
            for(int i=0; i<length; i++)
                pcm[i]=Mathf.Round(Mathf.Clamp(pcm[i],-.78f,.78f)*127)/127f;
            return pcm;
        }
    }
}
