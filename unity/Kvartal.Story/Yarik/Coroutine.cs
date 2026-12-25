using System;
using System.Collections;
using System.Collections.Generic;

namespace Kvartal.Story.Yarik
{
    /// <summary>Wait in seconds by summing dt and checking after each step, as in _frames in yarik_actions.gd.</summary>
    public sealed class Wait
    {
        public readonly float Seconds;
        internal float Elapsed;
        public Wait(float seconds) { Seconds = seconds; }
    }

    /// <summary>
    /// Engine-independent coroutine scheduler. Each coroutine is a regular <see cref="IEnumerator"/>.
    /// <c>yield return null</c> waits until the next step like <c>await physics_frame</c>.
    /// <c>yield return new Wait(sec)</c> waits for seconds. <c>yield return anotherIEnumerator</c> starts
    /// a nested coroutine immediately and resumes the parent once it finishes.
    /// The host calls <see cref="Tick"/> once per physics step. Unity can pass the same IEnumerator to
    /// StartCoroutine, but Tick is deterministic and easier to test.
    /// </summary>
    public sealed class Coroutine
    {
        readonly Stack<IEnumerator> _stack = new Stack<IEnumerator>();
        Wait _wait;

        public bool Done { get; private set; }

        public Coroutine(IEnumerator routine)
        {
            if (routine == null) throw new ArgumentNullException(nameof(routine));
            _stack.Push(routine);
        }

        /// <summary>Run until the next wait point. Only Wait needs the step duration dt.</summary>
        public void Tick(float dt)
        {
            if (Done) return;
            if (_wait != null)
            {
                _wait.Elapsed += dt;
                if (_wait.Elapsed < _wait.Seconds) return;
                _wait = null;
            }
            while (true)
            {
                if (_stack.Count == 0) { Done = true; return; }
                var top = _stack.Peek();
                if (!top.MoveNext())
                {
                    _stack.Pop();
                    continue;
                }
                object y = top.Current;
                if (y == null) return;
                if (y is IEnumerator nested) { _stack.Push(nested); continue; }
                if (y is Wait w)
                {
                    if (w.Seconds <= 0f) return;   // as in Godot's while t < 0 loop, wait only one step
                    _wait = w;
                    return;
                }
                throw new InvalidOperationException("Неизвестный yield: " + y.GetType().Name);
            }
        }
    }

    /// <summary>Linear tweens matching Godot 4's default tween_property interpolation.</summary>
    public static class Tweens
    {
        /// <summary>Interpolate from the current value (get) to the target (to) over seconds. Set the exact target at the end.</summary>
        public static IEnumerator Property(Func<float> get, Action<float> set, float to, float seconds, Func<float> dt)
        {
            float from = get();
            if (seconds <= 0f) { set(to); yield break; }
            float t = 0f;
            while (true)
            {
                yield return null;
                t += dt();
                if (t >= seconds) break;
                set(from + (to - from) * (t / seconds));
            }
            set(to);
        }

        /// <summary>Pause for tween_interval.</summary>
        public static IEnumerator Interval(float seconds)
        {
            yield return new Wait(seconds);
        }

        /// <summary>Run coroutines concurrently (set_parallel) and finish once all have completed.</summary>
        public static IEnumerator Parallel(float dt, params IEnumerator[] routines)
        {
            var cos = new List<Coroutine>();
            foreach (var r in routines) cos.Add(new Coroutine(r));
            while (true)
            {
                bool all = true;
                foreach (var c in cos)
                {
                    c.Tick(dt);
                    if (!c.Done) all = false;
                }
                if (all) yield break;
                yield return null;
            }
        }

        /// <summary>Run sequentially (tween_property → tween_interval → …).</summary>
        public static IEnumerator Sequence(params IEnumerator[] routines)
        {
            foreach (var r in routines) yield return r;
        }
    }

    /// <summary>Godot math used by Yarik's AI.</summary>
    public static class YMath
    {
        public static float MoveToward(float from, float to, float delta)
        {
            if (Math.Abs(to - from) <= delta) return to;
            return from + Math.Sign(to - from) * delta;
        }

        public static double MoveToward(double from, double to, double delta)
        {
            if (Math.Abs(to - from) <= delta) return to;
            return from + Math.Sign(to - from) * delta;
        }

        public static float Clamp(float v, float lo, float hi) => v < lo ? lo : (v > hi ? hi : v);

        /// <summary>atan2(x, z) gives the facing angle in the XZ plane, as in Yarik's Godot code.</summary>
        public static float YawTo(float dx, float dz) => (float)Math.Atan2(dx, dz);

        /// <summary>Godot's fmod takes the sign of the dividend.</summary>
        public static float FMod(float a, float b) => a % b;
    }
}
