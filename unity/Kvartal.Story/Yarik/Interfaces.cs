using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Story.Yarik
{
    // Контракты между логикой Ярика (YarikActions, YarikLeader) и движком. В Godot это поля и методы
    // yarik.gd / yarik_gun.gd / hatch.gd / school.gd; в Unity их реализует тонкий адаптер.
    // Координаты мировые, как в Godot (метры, +Y вверх, вперёд −Z). Отражение оси Z для Unity делает адаптер.

    /// <summary>Тело Ярика (yarik.gd). Логика только пишет цели и позы, анимацию рисует адаптер.</summary>
    public interface IYarikBody
    {
        Vec3 Position { get; set; }
        /// <summary>Куда повернуться (рад, atan2(x, z)); плавный доворот делает адаптер.</summary>
        float TargetYaw { get; set; }
        /// <summary>Скорость, которую задаёт внешний код (от неё зависят бег и наклон).</summary>
        float ExtSpeed { get; set; }
        float Crouch { get; set; }
        /// <summary>Пока true, цель взгляда не разворачивает Ярика.</summary>
        bool YawLock { get; set; }
        bool Flying { get; set; }
        /// <summary>Эйлеры левого и правого крыла и вес позы 0..1.</summary>
        Vec3 PoseL { get; set; }
        float PoseLK { get; set; }
        Vec3 PoseR { get; set; }
        float PoseRK { get; set; }
        /// <summary>Сколько ещё секунд «говорит» (SpeechService.Talking).</summary>
        float Talking { get; }
        /// <summary>Реплика: запись голоса (если есть у владельца) и субтитр. Текст реплик не меняем.</summary>
        void Say(string voiceName, string subtitle, float seconds);
        /// <summary>look_target = null.</summary>
        void ClearLookTarget();
    }

    /// <summary>Пистолет Ярика (yarik_gun.gd): логика только включает, выключает и настраивает.</summary>
    public interface IYarikGun
    {
        bool Enabled { get; set; }
        bool BodyTurn { get; set; }
        bool NeedsLos { get; set; }
        float PauseScale { get; set; }
        /// <summary>Есть ли сейчас цель (gun.target != null).</summary>
        bool HasTarget { get; }
        void SetTargetGroups(params string[] groups);
        /// <summary>Опустить пистолет.</summary>
        void Lower();
    }

    public interface IPlayerRef
    {
        Vec3 Position { get; }
        /// <summary>Положение глаз (player.cam.global_position).</summary>
        Vec3 CameraPosition { get; }
    }

    /// <summary>Запросы к физике мира (лучи Godot).</summary>
    public interface IYarikWorld
    {
        /// <summary>Высота пола под точкой: луч от p + up вниз до p − down по слою 1; null, если пола нет.</summary>
        float? GroundY(Vec3 p, float up, float down);
        /// <summary>Есть ли препятствие на луче from → from + dir·length (слои 1 и 16; стекло и обломки легче 6 кг не считаются).</summary>
        bool Blocked(Vec3 from, Vec3 dir, float length);
    }

    /// <summary>Люк с крыши (hatch.gd) и крышка-щит (yarik_lid.gd).</summary>
    public interface IHatch
    {
        bool IsOpen { get; }
        Vec3 Center { get; }
        Vec3 TopPoint { get; }
        Vec3 LidPivotPosition { get; }
        float RoofHeight(float x, float z);
        IReadOnlyList<Vec3> DescendPath { get; }
        void Open(float seconds);
        /// <summary>Сделать крышку щитом (YarikLid.install): пули по ней искрят, она вздрагивает.</summary>
        void InstallLid();
    }

    /// <summary>Предмет, который Ярик несёт и передаёт (винтовка, ящик).</summary>
    public interface ICarryProp
    {
        bool Visible { get; set; }
        /// <summary>Мировая позиция предмета.</summary>
        Vec3 Position { get; set; }
        /// <summary>Снять с нынешнего родителя и повесить на кисть левого крыла с локальным трансформом carry
        /// (12 чисел: начало и столбцы базиса, как <see cref="YarikActions.CarryTransform"/>).</summary>
        void AttachToLeftHand(float[] carryPose);
    }

    /// <summary>Парта, которую можно толкать (RigidBody3D).</summary>
    public interface IDesk
    {
        bool IsValid { get; }
        Vec3 Position { get; }
        bool Frozen { get; set; }
        Vec3 LinearVelocity { get; set; }
    }

    /// <summary>Любой узел, за которым можно спрятаться (парта, ящик, стена).</summary>
    public interface ICoverObject
    {
        Vec3 Position { get; }
    }

    // ---------------------------------------------------------------- ведущий

    /// <summary>Окно школы (запись school.windows).</summary>
    public sealed class WindowInfo
    {
        public Vec3 Pos;
        /// <summary>Нормаль наружу.</summary>
        public Vec3 Out;
        public float SizeX = 1.62f, SizeY = 1.94f;
        /// <summary>Высота пола этажа окна (по умолчанию pos.y − 1,8, как в find_windows).</summary>
        public float? FloorY;
        public IGlass Glass;
    }

    public interface IGlass
    {
        bool Broken { get; }
        void Shatter(Vec3 impulse);
    }

    /// <summary>Цель снаружи для «есть ли в кого стрелять из окна» (группы swat, police, heli).</summary>
    public interface IThreat
    {
        Vec3 Position { get; }
        bool Alive { get; }
    }

    public interface IThreatSource
    {
        IEnumerable<IThreat> InGroups(params string[] groups);
    }

    /// <summary>Генератор случайных чисел. В тестах подменяется сценарием, в игре — System.Random с сидом.</summary>
    public interface IRandom
    {
        /// <summary>0 ≤ x &lt; 1.</summary>
        float NextFloat();
        /// <summary>0 ≤ x &lt; n.</summary>
        int NextInt(int n);
    }
}
