using System;
using System.Collections.Generic;

namespace Kvartal.Sound
{
    // Data/sfx_profiles.json uses JsonUtility-compatible classes with public fields matching JSON names.
    // Field names use snake_case to match JSON.

    [Serializable]
    public class SfxProfile
    {
        public string name;
        public string bus;       // Godot bus (World, Guns, FarShots, Booms, Heli, etc.)
        public float unit;       // 3D player unit_size in meters
        public float max;        // max_distance in meters
        public float filter;     // attenuation_filter_db
        public int limit;        // maximum simultaneous voices for one sound
        public float pv;         // pitch variation (±pv)
        public bool tail;        // whether the sound has an echo tail
    }

    [Serializable]
    public class ShotKind
    {
        public string name;
        public float db;
        public float pitch;
        public float tail_db;
    }

    [Serializable]
    public class SfxConstants
    {
        public float SPEED_OF_SOUND;
        public int MAX_VOICES;
        public int MAX_SCREAMS;
        public int WORLD_MASK;
        public float RING_SECONDS;
    }

    [Serializable]
    public class SfxTable
    {
        public SfxProfile @default;
        public List<SfxProfile> profiles = new List<SfxProfile>();
        public List<ShotKind> shot_kinds = new List<ShotKind>();
        public List<string> ui_sounds = new List<string>();
        public List<string> loops = new List<string>();
        public SfxConstants constants;

        public SfxProfile Find(string name)
        {
            for (int i = 0; i < profiles.Count; i++)
                if (profiles[i].name == name) return profiles[i];
            return null;
        }

        public ShotKind FindShot(string name)
        {
            for (int i = 0; i < shot_kinds.Count; i++)
                if (shot_kinds[i].name == name) return shot_kinds[i];
            return null;
        }
    }
}
