using System.Numerics;

namespace Kvartal.Core.Player
{
    /// <summary>Результат пробного хода: нормаль контакта и длина пройденного пути до него.</summary>
    public readonly struct StepHit
    {
        public bool Collided { get; }
        public Vector3 Normal { get; }
        public float TravelLength { get; }

        public StepHit(bool collided, Vector3 normal, float travelLength)
        {
            Collided = collided;
            Normal = normal;
            TravelLength = travelLength;
        }

        public static StepHit None => new StepHit(false, Vector3.Zero, 0);
    }

    /// <summary>Пробные ходы капсулы игрока для автоподъёма (аналог test_move в Godot).</summary>
    public interface IStepProbe
    {
        /// <summary>
        /// Двигает капсулу из точки «ноги игрока + offset» на motion без сдвига тела и сообщает о первом контакте.
        /// maxCollisions ограничивает число учитываемых контактов, как параметр Godot.
        /// </summary>
        StepHit TestMove(Vector3 offset, Vector3 motion, int maxCollisions);

        /// <summary>Поднимает игрока по вертикали (метры).</summary>
        void Raise(float meters);
    }

    /// <summary>
    /// Автоподъём (свод §5.3, scripts/player.gd::_step_up): пороги и кромки до 0,3 м проходятся сами.
    /// Порядок и параметры пробных ходов совпадают с Godot.
    /// </summary>
    public static class StepUp
    {
        public const float StepHeight = 0.3f;
        /// <summary>Скорость, с которой камера догоняет подъём, м/с.</summary>
        public const double EaseSpeed = 2.6;
        public const float Lift = 0.004f;
        public const float MinRise = 0.02f;

        /// <summary>Возвращает высоту подъёма (0 — подъёма нет). Если подъём есть, игрок уже поднят через probe.Raise.</summary>
        public static float TryStep(bool grounded, float velocityY, double prone, Vector3 wish, IStepProbe probe)
        {
            if (!grounded || velocityY > 0.5f || prone > 0.2 || wish.Length() < 0.3f)
                return 0;

            Vector3 dir = Vector3.Normalize(wish) * 0.2f;
            var ahead = probe.TestMove(Vector3.Zero, dir, 2);
            if (!ahead.Collided)
                return 0;
            if (ahead.Normal.Y > 0.7f)
                return 0; // пологий склон проходится по floor_max_angle
            if (probe.TestMove(Vector3.Zero, new Vector3(0, StepHeight, 0), 1).Collided)
                return 0; // над головой низкий потолок
            var up = new Vector3(0, StepHeight, 0);
            if (probe.TestMove(up, dir, 1).Collided)
                return 0; // преграда выше StepHeight
            var down = probe.TestMove(up + dir, new Vector3(0, -StepHeight, 0), 1);
            if (!down.Collided)
                return 0; // за кромкой пусто
            if (down.Normal.Y < 0.7f)
                return 0;
            float rise = StepHeight - down.TravelLength;
            if (rise < MinRise)
                return 0;
            probe.Raise(rise + Lift);
            return rise;
        }
    }
}
