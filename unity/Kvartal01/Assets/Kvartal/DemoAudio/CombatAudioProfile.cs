using UnityEngine;
using UnityEngine.Audio;

namespace Kvartal.DemoAudio
{
    [CreateAssetMenu(menuName = "Kvartal/Demo Audio/Combat")]
    public sealed class CombatAudioProfile : ScriptableObject
    {
        public const string ResourceKey = "Kvartal/DemoAudio/Combat";

        public AudioMixerGroup gunsGroup, yardGroup, impactsGroup, foleyGroup;
        [Range(0f, 1f)] public float master = 1f;

        [Header("Optional overrides. Empty slots use the verified bank or procedural audio.")]
        public AudioClip pistol, mechanism, reflection, reload, magOut, magIn, slide, casing;
        public AudioClip wood, metal, stone, glass, step, gear, reply, playerHit, vehicleDamage;

        internal AudioMixerGroup Group(CombatBus bus)
        {
            switch (bus)
            {
                case CombatBus.Guns: return gunsGroup;
                case CombatBus.YardShots: return yardGroup;
                case CombatBus.Impacts: return impactsGroup;
                default: return foleyGroup;
            }
        }

        internal AudioClip Assigned(CombatCue cue)
        {
            switch (cue)
            {
                case CombatCue.Pistol: return pistol;
                case CombatCue.Mechanism: return mechanism;
                case CombatCue.Reflection: return reflection;
                case CombatCue.Reload: return reload;
                case CombatCue.MagOut: return magOut;
                case CombatCue.MagIn: return magIn;
                case CombatCue.Slide: return slide;
                case CombatCue.Casing: return casing;
                case CombatCue.Wood: return wood;
                case CombatCue.Metal: return metal;
                case CombatCue.Stone: return stone;
                case CombatCue.Glass: return glass;
                case CombatCue.Step: return step;
                case CombatCue.Gear: return gear;
                case CombatCue.Reply: return reply;
                case CombatCue.PlayerHit: return playerHit;
                case CombatCue.VehicleDamage: return vehicleDamage;
                default: throw new System.ArgumentOutOfRangeException(nameof(cue));
            }
        }
    }
}
