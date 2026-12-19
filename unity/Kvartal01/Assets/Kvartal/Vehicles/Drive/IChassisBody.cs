using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Vehicles.Drive
{
    /// <summary>Результат луча по земле или препятствию (переименован из RayHit, чтобы не затенять Kvartal.Contracts.RayHit).</summary>
    public struct GroundRayHit
    {
        public Vector3 Position;
        public Vector3 Normal;

        public RayHit ToContract(IBulletCollider collider = null, int shapeIndex = 0) =>
            new RayHit(Mathf.ToContract(Position), Mathf.ToContract(Normal), collider, shapeIndex);
    }

    /// <summary>Мир для шасси: лучи и покрытие. Хост (Unity: Physics.Raycast, Godot: intersect_ray).</summary>
    public interface IGroundProbe
    {
        /// <summary>Луч от from до to по слоям земли и машин; собственные коллайдеры машины исключены.</summary>
        bool Raycast(Vector3 from, Vector3 to, out GroundRayHit hit);

        /// <summary>Покрытие под точкой: 0 сухо, 1 мокро, 2 газон, 3 грунт.</summary>
        int Surface(Vector3 point);
    }

    /// <summary>
    /// Твёрдое тело шасси. Хост применяет силы к настоящему RigidBody (Unity) или к тестовому стенду.
    /// Оси мировые, Y вверх, нос машины -Z (как в Godot; при переносе в Unity поворот делает хост).
    /// </summary>
    public interface IChassisBody
    {
        double Mass { get; }
        /// <summary>Начало координат тела в мире.</summary>
        Vector3 Position { get; }
        /// <summary>Ориентация тела (локальные оси в мир).</summary>
        Quaternion Rotation { get; }
        Vector3 LinearVelocity { get; set; }
        Vector3 AngularVelocity { get; set; }
        bool Sleeping { get; set; }
        bool Frozen { get; set; }

        /// <summary>Сила в точке: offset — от начала тела до точки в мировых осях (как apply_force в Godot).</summary>
        void ApplyForce(Vector3 force, Vector3 offset);
        void ApplyCentralForce(Vector3 force);
    }

    /// <summary>Контакт кузова с миром за шаг: данные движка (Jolt/PhysX) для урона схождению и звука.</summary>
    public struct BodyContact
    {
        /// <summary>Точка и нормаль в мировых координатах.</summary>
        public Vector3 Point;
        public Vector3 Normal;
        public Vector3 Impulse;
        /// <summary>Скорость кузова в точке относительно коллайдера.</summary>
        public Vector3 RelativeVelocity;
    }
}
