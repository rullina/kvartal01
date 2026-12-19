using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>
    /// Удержание игровых действий. Действие задаётся исходным кодом клавиши (K.W, K.Space…), как в
    /// <see cref="Settings.Actions"/>; какая физическая клавиша его вызывает, решает <see cref="Settings.Keys"/>.
    /// Перепривязка в настройках действует сразу, даже пока клавиша зажата.
    /// </summary>
    public sealed class ActionState
    {
        readonly Settings _settings;
        readonly HashSet<int> _held = new HashSet<int>();      // физические клавиши
        readonly HashSet<int> _pressed = new HashSet<int>();   // нажатые в этом кадре
        readonly HashSet<int> _released = new HashSet<int>();  // отпущенные в этом кадре

        public ActionState(Settings settings) => _settings = settings ?? throw new System.ArgumentNullException(nameof(settings));

        int Key(int action) => _settings.Keys.TryGetValue(action, out int k) ? k : action;

        /// <summary>Настройки как контрактный <see cref="ISettingsService"/>.</summary>
        public ISettingsService SettingsService => _settings;

        /// <summary>Удерживается ли физическая клавиша (для делегата <see cref="Settings.IsKeyDown"/>).</summary>
        public bool IsPhysicalKeyDown(int physicalKey) => _held.Contains(physicalKey);

        /// <summary>Подключить живое состояние клавиш к <see cref="Settings.IsKeyDown"/> (чтобы работал <see cref="ISettingsService.Held"/>).</summary>
        public void BindToSettings() => _settings.IsKeyDown = IsPhysicalKeyDown;

        /// <summary>Отключить делегат от <see cref="Settings.IsKeyDown"/>, если он указывает на этот экземпляр.</summary>
        public void UnbindFromSettings()
        {
            if (_settings.IsKeyDown == IsPhysicalKeyDown) _settings.IsKeyDown = null;
        }

        public void OnKey(int physicalKey, bool pressed)
        {
            if (physicalKey == 0) return;
            if (pressed)
            {
                if (_held.Add(physicalKey)) _pressed.Add(physicalKey);
            }
            else if (_held.Remove(physicalKey)) _released.Add(physicalKey);
        }

        public bool IsDown(int action) => _held.Contains(Key(action));
        public bool JustPressed(int action) => _pressed.Contains(Key(action));
        public bool JustReleased(int action) => _released.Contains(Key(action));

        /// <summary>−1, 0 или 1 по паре действий (например, A и D). Обе зажаты — 0.</summary>
        public int Axis(int negative, int positive) => (IsDown(positive) ? 1 : 0) - (IsDown(negative) ? 1 : 0);

        /// <summary>Вектор ввода движения в осях ядра (Godot): X = A(−1)..D(+1), Z = W(−1)..S(+1).</summary>
        public Kvartal.Contracts.Vec3 MoveInputContract() => new Kvartal.Contracts.Vec3(Axis(K.A, K.D), 0f, Axis(K.W, K.S));

        /// <summary>Конец кадра: сбросить «нажато/отпущено в этом кадре» (Unity: LateUpdate).</summary>
        public void EndFrame() { _pressed.Clear(); _released.Clear(); }

        /// <summary>Пауза, потеря фокуса: всё отпущено (как release_action в menu.gd), нажатые в кадре забыты.</summary>
        public void ReleaseAll()
        {
            foreach (int k in _held) _released.Add(k);
            _held.Clear();
            _pressed.Clear();
        }

        public int HeldCount => _held.Count;
    }
}
