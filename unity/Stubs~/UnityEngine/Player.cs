using System;
using System.Collections.Generic;

namespace UnityEngine
{
    // Заглушки для адаптера игрока (U-11): CharacterController, CapsuleCast, Input, Bounds.
    // Сигнатуры как в Unity 6; поведение — только то, что подкладывает тест через обработчики.

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class TooltipAttribute : Attribute
    {
        public string tooltip { get; }
        public TooltipAttribute(string tooltip) { this.tooltip = tooltip; }
    }

    public struct Bounds
    {
        public Vector3 center, size;
        public Bounds(Vector3 center, Vector3 size) { this.center = center; this.size = size; }
        public Vector3 min => center - size * 0.5f;
        public Vector3 max => center + size * 0.5f;
        public bool Intersects(Bounds o) =>
            min.x <= o.max.x && max.x >= o.min.x && min.y <= o.max.y && max.y >= o.min.y && min.z <= o.max.z && max.z >= o.min.z;
    }

    [Flags]
    public enum CollisionFlags { None = 0, Sides = 1, Above = 2, Below = 4 }

    public class CharacterController : Collider
    {
        /// <summary>Тест подменяет движение: получает смещение, возвращает фактическое смещение и «стою на земле».</summary>
        public static Func<CharacterController, Vector3, (Vector3 applied, bool grounded)> MoveHandler;

        bool grounded;
        public float height { get; set; } = 2f;
        public float radius { get; set; } = 0.5f;
        public Vector3 center { get; set; }
        public float slopeLimit { get; set; } = 45f;
        public float stepOffset { get; set; } = 0.3f;
        public float skinWidth { get; set; } = 0.08f;
        public bool isGrounded => grounded;
        public Vector3 velocity { get; private set; }
        public override Bounds bounds => new Bounds(transform.position + center, new Vector3(radius * 2, height, radius * 2));

        public CollisionFlags Move(Vector3 motion)
        {
            var (applied, g) = MoveHandler != null ? MoveHandler(this, motion) : (motion, grounded);
            transform.position += applied;
            grounded = g;
            velocity = applied;
            return g ? CollisionFlags.Below : CollisionFlags.None;
        }
    }


    public enum KeyCode
    {
        None = 0, Space = 32, A = 97, C = 99, D = 100, S = 115, W = 119, Z = 122,
        UpArrow = 273, DownArrow = 274, RightArrow = 275, LeftArrow = 276, LeftShift = 304, RightShift = 303,
        LeftControl = 306, RightControl = 305,
    }

    public static class Input
    {
        /// <summary>Нажатые клавиши (тест).</summary>
        public static HashSet<KeyCode> Held = new HashSet<KeyCode>();
        public static HashSet<KeyCode> PressedThisFrame = new HashSet<KeyCode>();
        public static HashSet<int> MouseButtons = new HashSet<int>();
        public static Dictionary<string, float> Axes = new Dictionary<string, float>();

        public static bool GetKey(KeyCode key) => Held.Contains(key);
        public static bool GetKeyDown(KeyCode key) => PressedThisFrame.Contains(key);
        public static bool GetMouseButton(int button) => MouseButtons.Contains(button);
        public static float GetAxisRaw(string axisName) => Axes.TryGetValue(axisName, out float v) ? v : 0f;
    }
}
