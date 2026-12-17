using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Actors.Bodies
{
    /// <summary>Кость-хитбокс рэгдолла (PhysicalBone3D в Godot, Rigidbody на суставе в Unity).</summary>
    public interface IBodyBone
    {
        Vector3 Position { get; set; }
        Vector3 LinearVelocity { get; set; }
        Vector3 AngularVelocity { get; set; }
        double Mass { get; }
        double LinearDamp { set; }
        double AngularDamp { set; }
        /// <summary>Физический движок считает кость спящей.</summary>
        bool Sleeping { get; }
        /// <summary>Слой и маска столкновений (слой «труп» 16, мир 1 | 4).</summary>
        void SetCollision(int layer, int mask);
        /// <summary>Не сталкиваться с костями одного и того же человека.</summary>
        void IgnoreCollisionWith(IBodyBone other);
        /// <summary>Импульс в точке: offset от центра кости.</summary>
        void ApplyImpulse(Vector3 impulse, Vector3 offset);
        void ApplyCentralImpulse(Vector3 impulse);
    }

    /// <summary>Актёр-труп, как его видит менеджер тел.</summary>
    public interface IRagdollActor
    {
        /// <summary>Объект ещё жив в сцене (is_instance_valid).</summary>
        bool Valid { get; }
        IReadOnlyList<IBodyBone> Bones { get; }
        /// <summary>Замороженное тело (флаг frozen у актёра).</summary>
        bool Frozen { set; get; }
        /// <summary>Выключить рэгдолл-симуляцию (physical_bones_stop_simulation).</summary>
        void StopSimulation();
        void StartSimulation();
        /// <summary>Выставить позу скелета по снимку (набор Transform по костям: каждый как массив 7 чисел или иначе — решает хост).</summary>
        void ApplyPose(object pose);
        /// <summary>Включить или выключить обновление эффектов позы (fx, fx_late).</summary>
        void SetPoseEffects(bool active);
        /// <summary>Один раз применить позу и перейти на ручное обновление скелета.</summary>
        void FreezeSkeleton();
        /// <summary>Вернуть автоматическое обновление скелета.</summary>
        void ThawSkeleton();
        /// <summary>Убрать труп из сцены (queue_free).</summary>
        void Remove();
    }

    /// <summary>Вид камеры для удаления лишних трупов.</summary>
    public interface ICameraView
    {
        bool InFrustum(Vector3 point);
        double DistanceTo(Vector3 point);
    }

    /// <summary>Мир для менеджера тел: лучи и камера.</summary>
    public interface IBodyWorld
    {
        /// <summary>
        /// Верх самого высокого трупа под точкой (луч от p+2,2 до p−0,6 по слою трупов, свои кости исключены);
        /// null, если под точкой трупа нет. Исключение своих костей собирается целиком, иначе стоящий поднимался на 1,8 м.
        /// </summary>
        double? CorpseTopBelow(Vector3 point, IRagdollActor self);

        /// <summary>Есть ли опора под тазом (мир или другие тела, луч вниз на 0,7 м), свои кости не считаются.</summary>
        bool HasSupportBelow(Vector3 pelvis, IRagdollActor self);

        /// <summary>Текущая камера или null.</summary>
        ICameraView Camera { get; }
    }
}
