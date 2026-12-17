using System.Collections.Generic;

namespace Kvartal.Sound
{
    /// <summary>Трёхмерная точка без UnityEngine: адаптер переводит в Vector3.</summary>
    public struct V3
    {
        public double X, Y, Z;
        public V3(double x, double y, double z) { X = x; Y = y; Z = z; }
        public static V3 Zero { get { return new V3(0, 0, 0); } }
        public double DistanceTo(V3 o)
        {
            double dx = X - o.X, dy = Y - o.Y, dz = Z - o.Z;
            return System.Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>Играющий голос. Аналог AudioStreamPlayer/AudioStreamPlayer3D из Godot.</summary>
    public interface ISoundHandle
    {
        bool IsPlaying { get; }
        float VolumeDb { get; set; }
        void Stop();
    }

    /// <summary>Узел сцены, к которому крепится петля (Transform в Unity). Контракт не знает про UnityEngine.</summary>
    public interface ISoundAnchor { }

    /// <summary>
    /// Контракт звука для игры: те же вызовы и значения по умолчанию, что у автозагрузки Sfx в Godot
    /// (scripts/sound/sound.gd). Имена методов получены из имён Godot (play_at → PlayAt).
    /// Список реальных вызовов игры лежит в Data/sfx_usage.json; тест проверяет, что каждый есть здесь.
    /// Реализация (адаптер на AudioMixer) пишется отдельно и в облаке не проверялась.
    /// Голос Ярика только записанный: синтетическим голосом Voice не заменяется, субтитры остаются.
    /// </summary>
    public interface ISfx
    {
        // Клипы (Sfx.streams / Sfx.get_stream).
        IEnumerable<string> ClipNames { get; }
        bool HasClip(string name);
        object GetClip(string name);

        // Общие вызовы.
        ISoundHandle Play(string name, float volumeDb = 0f, bool loop = false);
        ISoundHandle PlayAt(string name, V3 pos, float volumeDb = 0f);
        ISoundHandle PlayUi(string name, float volumeDb = 0f);
        ISoundHandle Voice(string name);
        int VoiceCount { get; }

        // Игрок.
        void HitConfirm(string kind = "hit");
        void Hurt(float amount = 10f);

        // События мира.
        void Shot(V3 pos, string kind = "rifle", float volumeDb = 0f);
        void Explosion(V3 pos, float power = 1f);
        void Concussion(float k);
        void Impact(V3 pos, string surface = "stone", float volumeDb = 0f);
        void Whiz(V3 pos);
        /// <summary>Эхо от стен (Sfx._echo_tail): его зовёт вертолёт для очереди пулемёта.</summary>
        void EchoTail(V3 src, float volumeDb, float pitch, string tailName = "far");
        ISoundHandle ScreamAt(V3 pos, float volumeDb = 0f);
        void CrowdPanic(V3 center, float radius = 12f, float seconds = 20f);
        void ResetScene();
        void Calm();

        // Петли на объектах и погода.
        ISoundHandle Attach(string name, ISoundAnchor anchor, float volumeDb = 0f, V3 offset = default(V3));
        object Vehicle(ISoundAnchor anchor, string kind = "car");
        object Heli(ISoundAnchor anchor, string kind = "police");
        void SetRain(float k);
        void SetWind(float k);
    }
}
