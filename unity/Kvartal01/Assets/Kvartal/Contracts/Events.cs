using System;
using System.Collections.Generic;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Типизированная шина событий вместо сигналов Godot, которые пересекали границы модулей.
    /// Подписчики вызываются в порядке подписки. Подписка и отписка во время Publish действуют со следующей публикации.
    /// Исключение подписчика не мешает остальным: после обхода все исключения пробрасываются одним AggregateException
    /// (в Godot ошибка в одном обработчике сигнала тоже не останавливает остальные).
    /// Внутренние события модуля остаются обычными C# event: в шину идёт только то, что слушают чужие модули.
    /// </summary>
    public sealed class EventBus
    {
        readonly Dictionary<Type, object[]> handlers = new Dictionary<Type, object[]>();

        public IDisposable Subscribe<T>(Action<T> handler)
        {
            if (handler == null) throw new ArgumentNullException(nameof(handler));
            var key = typeof(T);
            handlers.TryGetValue(key, out var old);
            var next = new object[(old?.Length ?? 0) + 1];
            old?.CopyTo(next, 0);
            next[next.Length - 1] = handler;
            handlers[key] = next;
            return new Subscription(this, key, handler);
        }

        public void Publish<T>(T evt)
        {
            if (!handlers.TryGetValue(typeof(T), out var list)) return;
            List<Exception> errors = null;
            foreach (var h in list)
            {
                try { ((Action<T>)h)(evt); }
                catch (Exception e) { (errors ??= new List<Exception>()).Add(e); }
            }
            if (errors != null) throw new AggregateException("Ошибка в подписчике " + typeof(T).Name, errors);
        }

        public int SubscriberCount<T>() => handlers.TryGetValue(typeof(T), out var l) ? l.Length : 0;

        public void Clear() => handlers.Clear();

        void Remove(Type key, object handler)
        {
            if (!handlers.TryGetValue(key, out var old)) return;
            int i = Array.IndexOf(old, handler);
            if (i < 0) return;
            if (old.Length == 1) { handlers.Remove(key); return; }
            var next = new object[old.Length - 1];
            Array.Copy(old, 0, next, 0, i);
            Array.Copy(old, i + 1, next, i, old.Length - i - 1);
            handlers[key] = next;
        }

        sealed class Subscription : IDisposable
        {
            EventBus bus; readonly Type key; readonly object handler;
            public Subscription(EventBus bus, Type key, object handler) { this.bus = bus; this.key = key; this.handler = handler; }
            public void Dispose() { bus?.Remove(key, handler); bus = null; }
        }
    }

    /// <summary>
    /// Общая шина игры. В тестах и при смене сцены Reset() даёт чистую шину.
    /// Unity-адаптеры публикуют сюда то, что в Godot было сигналами автозагрузок и актёров.
    /// </summary>
    public static class GameEvents
    {
        static EventBus bus = new EventBus();

        public static EventBus Bus => bus;
        public static IDisposable Subscribe<T>(Action<T> handler) => bus.Subscribe(handler);
        public static void Publish<T>(T evt) => bus.Publish(evt);
        public static void Reset() => bus = new EventBus();
    }

    // ---- Каталог событий. Источник — сигнал Godot, имя в комментарии. Новые события добавляйте мелкими PR. ----

    /// <summary>Выстрел (ballistics.gd: discharged).</summary>
    public readonly struct ShotFired
    {
        public readonly Vec3 Origin; public readonly string Source;
        public ShotFired(Vec3 origin, string source) { Origin = origin; Source = source; }
    }

    /// <summary>Попадание пули (ballistics.gd: hit_landed). Zone, IsTarget, Killed уже заполнены целью.</summary>
    public readonly struct HitLanded
    {
        public readonly BulletHitInfo Info;
        public HitLanded(BulletHitInfo info) { Info = info; }
    }

    /// <summary>Игрок получил урон (player.gd: damaged).</summary>
    public readonly struct PlayerDamaged
    {
        public readonly double Amount;
        public PlayerDamaged(double amount) { Amount = amount; }
    }

    /// <summary>Игрок упал (player.gd: downed).</summary>
    public readonly struct PlayerDowned { }

    /// <summary>Игрок сменил оружие (player.gd: weapon_changed).</summary>
    public readonly struct WeaponChanged
    {
        public readonly string Id;
        public WeaponChanged(string id) { Id = id; }
    }

    /// <summary>Боец или гражданский погиб (actor.gd: died).</summary>
    public readonly struct ActorDied
    {
        public readonly IActor Actor;
        public ActorDied(IActor actor) { Actor = actor; }
    }

    /// <summary>Сбит с ног (actor.gd: knocked_down).</summary>
    public readonly struct ActorKnockedDown
    {
        public readonly IActor Actor;
        public ActorKnockedDown(IActor actor) { Actor = actor; }
    }

    /// <summary>Поднялся после падения (actor.gd: got_up).</summary>
    public readonly struct ActorGotUp
    {
        public readonly IActor Actor;
        public ActorGotUp(IActor actor) { Actor = actor; }
    }

    /// <summary>В бойца попали (actor.gd: hit).</summary>
    public readonly struct ActorHit
    {
        public readonly IActor Actor; public readonly BulletHitInfo Info;
        public ActorHit(IActor actor, BulletHitInfo info) { Actor = actor; Info = info; }
    }

    /// <summary>Взрыв разрушил часть школы (school.gd: blasted).</summary>
    public readonly struct Blasted
    {
        public readonly Vec3 Position; public readonly float Radius; public readonly int Cells;
        public Blasted(Vec3 position, float radius, int cells) { Position = position; Radius = radius; Cells = cells; }
    }

    /// <summary>Стекло разбито (glass.gd: shattered).</summary>
    public readonly struct GlassShattered
    {
        public readonly Vec3 Position;
        public GlassShattered(Vec3 position) { Position = position; }
    }

    /// <summary>Толпа запаниковала (crowd.gd: panic_started).</summary>
    public readonly struct PanicStarted { }

    /// <summary>Гражданский сбежал (crowd.gd: escaped).</summary>
    public readonly struct ActorEscaped
    {
        public readonly IActor Actor;
        public ActorEscaped(IActor actor) { Actor = actor; }
    }

    /// <summary>Новая волна полиции или защиты школы (police_ai.gd: wave_spawned, defense.gd/episode.gd: wave_started).</summary>
    public readonly struct WaveStarted
    {
        public readonly int Wave;
        public WaveStarted(int wave) { Wave = wave; }
    }

    /// <summary>Сменилась стадия эпизода школы (episode.gd: stage_changed).</summary>
    public readonly struct StageChanged
    {
        public readonly string Stage;
        public StageChanged(string stage) { Stage = stage; }
    }

    /// <summary>Сменилась фаза сюжета (story.gd: phase_changed).</summary>
    public readonly struct PhaseChanged
    {
        public readonly string Phase;
        public PhaseChanged(string phase) { Phase = phase; }
    }

    /// <summary>Игрок дошёл до точки маршрута (route.gd: reached).</summary>
    public readonly struct RouteReached
    {
        public readonly string Id; public readonly int Wave;
        public RouteReached(string id, int wave) { Id = id; Wave = wave; }
    }

    /// <summary>Кто-то говорит реплику: для субтитров (yarik.gd: spoken).</summary>
    public readonly struct Spoken
    {
        public readonly string Speaker; public readonly string Text; public readonly float Seconds;
        public Spoken(string speaker, string text, float seconds) { Speaker = speaker; Text = text; Seconds = seconds; }
    }

    /// <summary>Сцена закончилась или пропущена (timeline.gd: finished).</summary>
    public readonly struct TimelineFinished
    {
        public readonly string Id; public readonly bool Skipped;
        public TimelineFinished(string id, bool skipped) { Id = id; Skipped = skipped; }
    }

    /// <summary>Вертолёт уничтожен (heli.gd: destroyed) или упал (crashed).</summary>
    public readonly struct HeliDown
    {
        public readonly Vec3 Position; public readonly bool Crashed;
        public HeliDown(Vec3 position, bool crashed) { Position = position; Crashed = crashed; }
    }

    /// <summary>Пролом в заборе открылся (district.gd: breach_opened).</summary>
    public readonly struct BreachOpened { }

    /// <summary>Изменилась цель на экране (objectives.gd: changed).</summary>
    public readonly struct ObjectiveChanged
    {
        public readonly string Text;
        public ObjectiveChanged(string text) { Text = text; }
    }

    /// <summary>Изменились настройки (settings.gd: changed).</summary>
    public readonly struct SettingsChanged { }

    /// <summary>Изменился уровень качества (quality.gd: level_changed).</summary>
    public readonly struct QualityLevelChanged
    {
        public readonly int Level;
        public QualityLevelChanged(int level) { Level = level; }
    }
}
