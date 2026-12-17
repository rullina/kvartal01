using System;
using System.Collections.Generic;

namespace Kvartal.Sound
{
    // Данные Data/sfx_profiles.json. Классы совместимы с JsonUtility (публичные поля, имена как в JSON).
    // Поля именованы по JSON, поэтому snake_case.

    [Serializable]
    public class SfxProfile
    {
        public string name;
        public string bus;       // шина Godot: World, Guns, FarShots, Booms, Heli, ...
        public float unit;       // unit_size 3D-плеера, м
        public float max;        // max_distance, м
        public float filter;     // attenuation_filter_db
        public int limit;        // сколько голосов одного звука одновременно
        public float pv;         // разброс высоты тона (±pv)
        public bool tail;        // есть ли эхо-хвост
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
