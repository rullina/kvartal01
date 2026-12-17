using System;

namespace Kvartal.Actors.AI
{
    /// <summary>Цель, по которой целится ИИ (игрок). В Godot это Node3D из группы "player".</summary>
    public interface IAimTarget
    {
        V3 Position { get; }
    }

    /// <summary>Что ИИ полиции требует от бойца. Godot: scripts/actors/actor.gd.</summary>
    public interface IPoliceActor
    {
        /// <summary>is_instance_valid(): узел ещё существует.</summary>
        bool IsValid { get; }
        bool Alive { get; }
        /// <summary>state == "down" или "knocked".</summary>
        bool IsDown { get; }
        /// <summary>state == "rising" (встаёт после падения).</summary>
        bool IsRising { get; }
        /// <summary>У бойца есть незавершённая цель движения.</summary>
        bool HasGoal { get; }
        /// <summary>"police" или "swat".</summary>
        string Kind { get; }
        V3 Position { get; set; }
        bool CrouchWanted { get; set; }
        void AimAt(IAimTarget target, bool hold);
        void ShootAt(IAimTarget target);
        /// <summary>Бежать в точку и присесть по прибытии (actor.take_cover).</summary>
        void TakeCover(V3 position);
        /// <summary>Боец поднялся после падения (сигнал got_up). Адаптер вызывает NotifyGotUp у ИИ.</summary>
        event Action GotUp;
    }

    /// <summary>Укрытие: узел группы "cover". Godot: Node3D с метой cover_radius.</summary>
    public interface ICoverPoint
    {
        V3 Position { get; }
        /// <summary>get_meta("cover_radius", 0.9).</summary>
        float Radius { get; }
        /// <summary>Узел жив, не помечен на удаление и всё ещё в группе "cover" (WorldBreaker убирает объект из группы сразу).</summary>
        bool IsValid { get; }
    }

    /// <summary>Прямая видимость для очереди: луч от груди бойца до точки прицеливания по слою мира.</summary>
    public interface ILineOfSight
    {
        /// <summary>true, если на линии нет препятствий дальше метра от цели.</summary>
        bool ClearShot(IPoliceActor shooter, IAimTarget target);
    }

    /// <summary>Маркеры карты по имени (find_child), например PoliceEntry, SwatStop1, CrowdCenter.</summary>
    public interface IMapMarkers
    {
        bool TryFind(string name, out V3 position);
    }

    /// <summary>Выдаёт бойца нужного вида (в Godot ActorPool.take).</summary>
    public interface IPoliceSpawner
    {
        IPoliceActor Take(string kind);
    }

    /// <summary>Что ИИ толпы требует от гражданского. Godot: actor.gd с kind "civilian".</summary>
    public interface ICrowdActor
    {
        bool IsValid { get; }
        bool Alive { get; }
        bool IsDown { get; }
        bool HasGoal { get; }
        /// <summary>state == "idle".</summary>
        bool IsIdle { get; }
        V3 Position { get; }
        bool Fleeing { get; set; }
        /// <summary>Поставить на землю и повернуть (global_position, yaw, rotation.y).</summary>
        void Place(V3 position, float yaw);
        void Panic(V3 from);
        void RunTo(V3 position);
        /// <summary>queue_free(): убрать из мира.</summary>
        void Free();
    }

    public interface ICrowdSpawner
    {
        ICrowdActor CreateCivilian();
    }

    /// <summary>Фоновый гул паники. Godot: AudioStreamPlayer из Sfx.play("panic", -60, true).</summary>
    public interface IPanicBed
    {
        void SetVolumeDb(float db);
    }
}
