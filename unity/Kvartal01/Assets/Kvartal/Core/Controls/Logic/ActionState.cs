using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.State;

namespace Kvartal.Core.Controls
{
    /// <summary>
    /// Held game actions use the original key code (K.W, K.Space, etc.) from
    /// <see cref="Settings.Actions"/>. <see cref="Settings.Keys"/> maps actions to physical keys.
    /// Rebinding takes effect immediately, even while the key is held.
    /// </summary>
    public sealed class ActionState
    {
        readonly Settings _settings;
        readonly HashSet<int> _held = new HashSet<int>();      // physical keys
        readonly HashSet<int> _pressed = new HashSet<int>();   // pressed this frame
        readonly HashSet<int> _released = new HashSet<int>();  // released this frame

        public ActionState(Settings settings) => _settings = settings ?? throw new System.ArgumentNullException(nameof(settings));

        int Key(int action) => _settings.Keys.TryGetValue(action, out int k) ? k : action;

        /// <summary>Settings exposed as <see cref="ISettingsService"/>.</summary>
        public ISettingsService SettingsService => _settings;

        /// <summary>Check whether a physical key is held (for the <see cref="Settings.IsKeyDown"/> delegate).</summary>
        public bool IsPhysicalKeyDown(int physicalKey) => _held.Contains(physicalKey);

        /// <summary>Bind live key state to <see cref="Settings.IsKeyDown"/> for <see cref="ISettingsService.Held"/>.</summary>
        public void BindToSettings() => _settings.IsKeyDown = IsPhysicalKeyDown;

        /// <summary>Detach <see cref="Settings.IsKeyDown"/> only if it points to this instance.</summary>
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

        /// <summary>Return −1, 0 or 1 for an action pair (e.g. A and D). Both held gives 0.</summary>
        public int Axis(int negative, int positive) => (IsDown(positive) ? 1 : 0) - (IsDown(negative) ? 1 : 0);

        /// <summary>Movement input in core (Godot) axes. X = A(−1)..D(+1), Z = W(−1)..S(+1).</summary>
        public Kvartal.Contracts.Vec3 MoveInputContract() => new Kvartal.Contracts.Vec3(Axis(K.A, K.D), 0f, Axis(K.W, K.S));

        /// <summary>Clear this frame's press and release flags at frame end (Unity LateUpdate).</summary>
        public void EndFrame() { _pressed.Clear(); _released.Clear(); }

        /// <summary>On pause or focus loss, release everything as in menu.gd release_action and clear this frame's presses.</summary>
        public void ReleaseAll()
        {
            foreach (int k in _held) _released.Add(k);
            _held.Clear();
            _pressed.Clear();
        }

        public int HeldCount => _held.Count;
    }
}
