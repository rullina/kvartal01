using System;
using System.Collections.Generic;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Typed event bus for Godot signals that crossed module boundaries.
    /// Notify subscribers in subscription order. Changes during Publish take effect on the next publish.
    /// If a subscriber throws, keep notifying the rest and throw one AggregateException after dispatch.
    /// Godot also continues dispatching signals after handler errors.
    /// Use ordinary C# events inside modules. Only events with listeners in other modules go on the bus.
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
            if (errors != null) throw new AggregateException("Subscriber failed for " + typeof(T).Name, errors);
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
    /// Shared game bus. Reset() gives tests and new scenes a clean bus.
    /// Unity adapters publish equivalents of Godot autoload and actor signals here.
    /// </summary>
    public static class GameEvents
    {
        static EventBus bus = new EventBus();

        public static EventBus Bus => bus;
        public static IDisposable Subscribe<T>(Action<T> handler) => bus.Subscribe(handler);
        public static void Publish<T>(T evt) => bus.Publish(evt);
        public static void Reset() => bus = new EventBus();
    }

    // ---- Event catalog. Comments identify Godot source signals. Add new events in small PRs. ----

    /// <summary>Shot fired (ballistics.gd: discharged).</summary>
    public readonly struct ShotFired
    {
        public readonly Vec3 Origin; public readonly string Source;
        public ShotFired(Vec3 origin, string source) { Origin = origin; Source = source; }
    }

    /// <summary>Bullet hit (ballistics.gd: hit_landed). The target has set Zone, IsTarget and Killed.</summary>
    public readonly struct HitLanded
    {
        public readonly BulletHitInfo Info;
        public HitLanded(BulletHitInfo info) { Info = info; }
    }

    /// <summary>Player took damage (player.gd: damaged).</summary>
    public readonly struct PlayerDamaged
    {
        public readonly double Amount;
        public PlayerDamaged(double amount) { Amount = amount; }
    }

    /// <summary>Player went down (player.gd: downed).</summary>
    public readonly struct PlayerDowned { }

    /// <summary>Player changed weapons (player.gd: weapon_changed).</summary>
    public readonly struct WeaponChanged
    {
        public readonly string Id;
        public WeaponChanged(string id) { Id = id; }
    }

    /// <summary>Officer or civilian died (actor.gd: died).</summary>
    public readonly struct ActorDied
    {
        public readonly IActor Actor;
        public ActorDied(IActor actor) { Actor = actor; }
    }

    /// <summary>Actor knocked down (actor.gd: knocked_down).</summary>
    public readonly struct ActorKnockedDown
    {
        public readonly IActor Actor;
        public ActorKnockedDown(IActor actor) { Actor = actor; }
    }

    /// <summary>Actor got up (actor.gd: got_up).</summary>
    public readonly struct ActorGotUp
    {
        public readonly IActor Actor;
        public ActorGotUp(IActor actor) { Actor = actor; }
    }

    /// <summary>Officer hit (actor.gd: hit).</summary>
    public readonly struct ActorHit
    {
        public readonly IActor Actor; public readonly BulletHitInfo Info;
        public ActorHit(IActor actor, BulletHitInfo info) { Actor = actor; Info = info; }
    }

    /// <summary>Blast destroyed part of the school (school.gd: blasted).</summary>
    public readonly struct Blasted
    {
        public readonly Vec3 Position; public readonly float Radius; public readonly int Cells;
        public Blasted(Vec3 position, float radius, int cells) { Position = position; Radius = radius; Cells = cells; }
    }

    /// <summary>Glass shattered (glass.gd: shattered).</summary>
    public readonly struct GlassShattered
    {
        public readonly Vec3 Position;
        public GlassShattered(Vec3 position) { Position = position; }
    }

    /// <summary>Crowd panicked (crowd.gd: panic_started).</summary>
    public readonly struct PanicStarted { }

    /// <summary>Civilian escaped (crowd.gd: escaped).</summary>
    public readonly struct ActorEscaped
    {
        public readonly IActor Actor;
        public ActorEscaped(IActor actor) { Actor = actor; }
    }

    /// <summary>New police or school defense wave (police_ai.gd: wave_spawned, defense.gd/episode.gd: wave_started).</summary>
    public readonly struct WaveStarted
    {
        public readonly int Wave;
        public WaveStarted(int wave) { Wave = wave; }
    }

    /// <summary>School episode stage changed (episode.gd: stage_changed).</summary>
    public readonly struct StageChanged
    {
        public readonly string Stage;
        public StageChanged(string stage) { Stage = stage; }
    }

    /// <summary>Story phase changed (story.gd: phase_changed).</summary>
    public readonly struct PhaseChanged
    {
        public readonly string Phase;
        public PhaseChanged(string phase) { Phase = phase; }
    }

    /// <summary>Player reached a waypoint (route.gd: reached).</summary>
    public readonly struct RouteReached
    {
        public readonly string Id; public readonly int Wave;
        public RouteReached(string id, int wave) { Id = id; Wave = wave; }
    }

    /// <summary>Spoken line for subtitles (yarik.gd: spoken).</summary>
    public readonly struct Spoken
    {
        public readonly string Speaker; public readonly string Text; public readonly float Seconds;
        public Spoken(string speaker, string text, float seconds) { Speaker = speaker; Text = text; Seconds = seconds; }
    }

    /// <summary>Cutscene finished or skipped (timeline.gd: finished).</summary>
    public readonly struct TimelineFinished
    {
        public readonly string Id; public readonly bool Skipped;
        public TimelineFinished(string id, bool skipped) { Id = id; Skipped = skipped; }
    }

    /// <summary>Helicopter destroyed (heli.gd: destroyed) or crashed (crashed).</summary>
    public readonly struct HeliDown
    {
        public readonly Vec3 Position; public readonly bool Crashed;
        public HeliDown(Vec3 position, bool crashed) { Position = position; Crashed = crashed; }
    }

    /// <summary>Fence breach opened (district.gd: breach_opened).</summary>
    public readonly struct BreachOpened { }

    /// <summary>On-screen objective changed (objectives.gd: changed).</summary>
    public readonly struct ObjectiveChanged
    {
        public readonly string Text;
        public ObjectiveChanged(string text) { Text = text; }
    }

    /// <summary>Settings changed (settings.gd: changed).</summary>
    public readonly struct SettingsChanged { }

    /// <summary>Quality level changed (quality.gd: level_changed).</summary>
    public readonly struct QualityLevelChanged
    {
        public readonly int Level;
        public QualityLevelChanged(int level) { Level = level; }
    }
}
