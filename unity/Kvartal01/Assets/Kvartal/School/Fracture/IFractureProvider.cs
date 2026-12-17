using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.School.Fracture
{
    public enum FractureCause { Bullet, Blast, Fire, Impact, Collapse }

    /// <summary>
    /// Запрос к поставщику разрушения. Поставщик не хранит состояние: текущее hp цели (доля 0..1)
    /// приходит в запросе, новое возвращается в результате. Так одну и ту же логику можно подставить
    /// под ячейки стены, префрактурные куски или обломки на PhysX, а результат зависит только от запроса и seed.
    /// </summary>
    public sealed class FractureRequest
    {
        public string MaterialId;
        public string ItemId;                       // предмет мебели или null
        public FractureCause Cause;
        public double Hp = 1.0;
        public string Source = "";                  // rifle, mg, heli, gunship, police
        public double Damage = double.NaN;          // явный урон в абсолютных hp (info.damage), иначе по таблице
        public double Power = 1.0;                  // взрыв: сила; огонь: доза
        public double Distance, Radius;             // взрыв: расстояние до цели и радиус
        public Vector3 Position;                    // центр цели в мире
        public Vector3 Size;                        // размер цели (ячейки), м
        public Vector3 HitPoint;
        public Vector3 Direction = Vector3.UnitZ;   // куда летит пуля или откуда бьёт взрыв
        public bool Exterior;
        public int Seed;
    }

    public sealed class FracturePiece
    {
        public string MaterialId;
        public string Name;
        public Vector3 Center, Size, Velocity, AngularVelocity;
        public double Mass;
        public double Lifetime;                     // 0: до замораживания менеджером тел
    }

    public sealed class FractureEvent
    {
        public string Kind;                         // sound | effect
        public string Name;
        public double Db;
        public int Amount;
        public double Lifetime, Alpha;
        public Vector3 At;
    }

    public sealed class FractureResult
    {
        public double Hp;
        public int StageIndex;
        public string StageId;
        public bool StageChanged;
        public bool Destroyed;
        public bool Handled;
        public bool Collision = true;
        public Vector3 Impulse;                     // толчок по уцелевшему телу (мебель)
        public List<FracturePiece> Pieces = new List<FracturePiece>();
        public List<FractureEvent> Events = new List<FractureEvent>();
    }

    /// <summary>Поставщик разрушения (ячейки Godot, префрактурные куски, обломки PhysX).</summary>
    public interface IFractureProvider
    {
        string Id { get; }
        bool Supports(string materialId);
        FractureResult Apply(FractureRequest request);
    }
}
