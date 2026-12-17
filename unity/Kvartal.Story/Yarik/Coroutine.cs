using System;
using System.Collections;
using System.Collections.Generic;

namespace Kvartal.Story.Yarik
{
    /// <summary>Подождать секунды (сумма dt шагов, как _frames в yarik_actions.gd: проверка после шага).</summary>
    public sealed class Wait
    {
        public readonly float Seconds;
        internal float Elapsed;
        public Wait(float seconds) { Seconds = seconds; }
    }

    /// <summary>
    /// Мини-планировщик корутин без движка. Корутина — обычный <see cref="IEnumerator"/>:
    /// <c>yield return null</c> ждёт следующий шаг (аналог <c>await physics_frame</c>),
    /// <c>yield return new Wait(sec)</c> ждёт секунды, <c>yield return другойIEnumerator</c> вкладывает
    /// корутину (она стартует сразу, родитель продолжается, когда вложенная закончилась).
    /// Хост вызывает <see cref="Tick"/> раз за физический шаг. В Unity тот же IEnumerator можно отдать
    /// StartCoroutine, но Tick проще проверять и он детерминирован.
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

        /// <summary>Выполнить до следующей точки ожидания. dt — длина шага (нужна только Wait).</summary>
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
                    if (w.Seconds <= 0f) return;   // как цикл while t < 0 в Godot: один шаг не ждём дольше
                    _wait = w;
                    return;
                }
                throw new InvalidOperationException("Неизвестный yield: " + y.GetType().Name);
            }
        }
    }

    /// <summary>Твины (линейные, как tween_property по умолчанию в Godot 4).</summary>
    public static class Tweens
    {
        /// <summary>Плавно менять значение от текущего (get) к to за seconds; в конце ставит ровно to.</summary>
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

        /// <summary>Пауза tween_interval.</summary>
        public static IEnumerator Interval(float seconds)
        {
            yield return new Wait(seconds);
        }

        /// <summary>Несколько корутин одновременно (set_parallel): заканчивается, когда закончились все.</summary>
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

        /// <summary>Подряд (цепочка tween_property → tween_interval → …).</summary>
        public static IEnumerator Sequence(params IEnumerator[] routines)
        {
            foreach (var r in routines) yield return r;
        }
    }

    /// <summary>Математика Godot, которая нужна ИИ Ярика.</summary>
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

        /// <summary>atan2(x, z): угол поворота «лицом» в плоскости XZ, как в Godot-коде Ярика.</summary>
        public static float YawTo(float dx, float dz) => (float)Math.Atan2(dx, dz);

        /// <summary>fmod Godot: знак как у делимого.</summary>
        public static float FMod(float a, float b) => a % b;
    }
}
