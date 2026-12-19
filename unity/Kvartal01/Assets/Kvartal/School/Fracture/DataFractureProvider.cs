using System;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.School.Fracture
{
    /// <summary>
    /// Базовый поставщик на данных: hp → стадия по набору материала, урон по таблицам, куски (ячейки стены,
    /// доски баррикады). Правила Godot: пуля по таблице × bullet_scale, огонь × fire_scale.
    /// Профиль "parity": взрыв выбивает всё в радиусе, как в Godot. Профиль "staged" (по умолчанию, принят Boo):
    /// ячейки стены у края радиуса только повреждаются, у центра выбиваются; стекло и в нём ломается с одного выстрела.
    /// </summary>
    public sealed class DataFractureProvider : IFractureProvider
    {
        public const string StagedProfile = "staged";
        public const string ParityProfile = "parity";

        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        private readonly FractureCatalog _c;
        private readonly string _profile;

        public DataFractureProvider(FractureCatalog catalog, string profile = StagedProfile)
        {
            _c = catalog; _profile = profile;
        }

        public string Id { get { return "data:" + _profile; } }
        public bool Supports(string materialId) { return _c.Material(materialId) != null; }

        private StageSetDef Stages(MaterialDef m, FurnitureDef item)
        {
            return _c.StageSet(item != null ? item.stage_set : m.stage_set);
        }

        private DamageTableDef Table(MaterialDef m)
        {
            return _c.Table(m.damage_table);
        }

        public FractureResult Apply(FractureRequest r)
        {
            var m = _c.Material(r.MaterialId);
            if (m == null) throw new ArgumentException("unknown material " + r.MaterialId);
            var item = _c.Item(r.ItemId);
            var set = Stages(m, item);
            var res = new FractureResult { Hp = r.Hp, Handled = true };
            double maxHp = item != null && item.max_hp > 0 ? item.max_hp : m.max_hp;
            double before = r.Hp;
            int stageBefore = set == null ? 0 : FractureCatalog.StageIndex(set, before);
            bool unbreakable = item != null && item.max_hp <= 0.0 && (item.breakup == null || item.breakup.pieces <= 0);
            if (before <= 0.0 || unbreakable) { res.Handled = false; Fill(res, set, stageBefore, stageBefore, r, m, item); return res; }

            double dmg = 0.0;
            switch (r.Cause)
            {
                case FractureCause.Bullet:
                    var table = Table(m);
                    double basis = !double.IsNaN(r.Damage) ? r.Damage : (table != null ? table.For(r.Source) : 0.0);
                    dmg = basis * m.bullet_scale / maxHp;
                    break;
                case FractureCause.Fire:
                    dmg = r.Power * m.fire_scale / maxHp;
                    break;
                case FractureCause.Blast:
                    if (r.Distance <= r.Radius)
                    {
                        // стекло разбивается взрывом целиком (решение Boo: ломается сразу)
                        dmg = _profile == StagedProfile && m.kind != "glass"
                            ? Math.Min(1.0, 1.2 * (1.0 - r.Distance / Math.Max(r.Radius, 1e-6)))
                            : 1.0;
                        if (dmg <= 0) dmg = 0.05;
                    }
                    break;
                case FractureCause.Impact:
                case FractureCause.Collapse:
                    dmg = r.Power / maxHp;
                    break;
            }
            double after = Math.Max(0.0, before - dmg);
            if (after < 1e-9) after = 0.0;            // 330 − 11·30 в долях даёт 1e-16, а в Godot ровно 0
            res.Hp = after;
            int stageAfter = set == null ? 0 : FractureCatalog.StageIndex(set, after);
            Fill(res, set, stageBefore, stageAfter, r, m, item);

            if (item != null && item.breakup != null && item.breakup.pieces > 0) ItemHit(res, r, item, after <= 0.0, dmg * maxHp);
            if (after <= 0.0 && m.fracture == "cells") CellPiece(res, r, m);
            return res;
        }

        private static void Fill(FractureResult res, StageSetDef set, int before, int after, FractureRequest r, MaterialDef m, FurnitureDef item)
        {
            res.StageIndex = after;
            res.StageId = set != null ? set.stages[after].id : "";
            res.StageChanged = after != before;
            res.Destroyed = res.Hp <= 0.0;
            res.Collision = set == null || set.stages[after].collision == "full";
            if (!res.StageChanged || set == null) return;
            // события тех стадий, в которые вошли (при скачке через несколько стадий — все)
            for (int i = before + 1; i <= after; i++)
            {
                var st = set.stages[i];
                if (!string.IsNullOrEmpty(st.sound))
                    res.Events.Add(new FractureEvent { Kind = "sound", Name = st.sound, Db = st.sound_db, At = r.HitPoint });
                foreach (var e in st.effects)
                    res.Events.Add(new FractureEvent { Kind = "effect", Name = e.name, Amount = e.amount, Lifetime = e.lifetime, Alpha = e.alpha, At = r.HitPoint });
            }
        }

        private static void ItemHit(FractureResult res, FractureRequest r, FurnitureDef item, bool broke, double appliedDamage)
        {
            var b = item.breakup;
            Vector3 dir = r.Direction.LengthSquared() > 0 ? Vector3.Normalize(r.Direction) : Vector3.UnitZ;
            res.Impulse = dir * (float)(Math.Min(appliedDamage, b.impulse_cap) * b.impulse_factor);
            if (!string.IsNullOrEmpty(b.hit_sound) && r.Cause == FractureCause.Bullet)
                res.Events.Add(new FractureEvent { Kind = "sound", Name = b.hit_sound, Db = b.hit_sound_db, At = r.HitPoint });
            if (!broke)
                res.Events.Add(new FractureEvent { Kind = "effect", Name = "wood_splinters", Amount = b.hit_splinters, Lifetime = 0.9, Alpha = 1.0, At = r.HitPoint });
            if (!broke) return;
            var rng = new FractureRandom(r.Seed);
            for (int i = 0; i < b.pieces; i++)
            {
                var off = new Vector3((float)rng.Range(-0.2, 0.2), (float)(0.5 + rng.Next() * 0.4), (float)rng.Range(-0.5, 0.5));
                var vel = dir * 2f + new Vector3((float)rng.Range(-2, 2), (float)rng.Range(1, 3), (float)rng.Range(-2, 2));
                res.Pieces.Add(new FracturePiece
                {
                    MaterialId = "wood_board", Name = "board", Center = r.Position + off,
                    Size = new Vector3((float)b.piece_size[0], (float)b.piece_size[1], (float)b.piece_size[2]),
                    Mass = b.piece_mass, Velocity = vel, Lifetime = b.piece_lifetime,
                    AngularVelocity = new Vector3((float)(rng.Next() * 3.0), (float)(rng.Next() * 3.0), (float)(rng.Next() * 3.0)),
                    CollisionLayer = FractureLayers.BoardDebrisCollisionLayer,
                    CollisionMask = FractureLayers.BoardDebrisCollisionMask,
                });
            }
        }

        /// <summary>Выбитая ячейка: обломок по spawn_debris (размер ячейки ×0,45..0,85, масса не меньше min_piece_mass).</summary>
        private static void CellPiece(FractureResult res, FractureRequest r, MaterialDef m)
        {
            var rng = new FractureRandom(r.Seed);
            float k = (float)rng.Range(0.45, 0.85);
            var size = r.Size * k;
            Vector3 dir = r.Direction.LengthSquared() > 0 ? Vector3.Normalize(r.Direction) : Vector3.UnitZ;
            double power = r.Cause == FractureCause.Blast ? Math.Max(r.Power, 0.0) : 3.0;
            res.Pieces.Add(new FracturePiece
            {
                MaterialId = m.id, Name = "debris", Center = r.Position, Size = size,
                Mass = Math.Max((double)size.X * size.Y * size.Z * m.density, m.min_piece_mass),
                Velocity = dir * (float)(power * rng.Range(0.4, 1.0)),
                AngularVelocity = new Vector3((float)(rng.Next() - 0.5) * 8f, (float)(rng.Next() - 0.5) * 8f, (float)(rng.Next() - 0.5) * 8f),
                CollisionLayer = FractureLayers.CellDebrisCollisionLayer,
                CollisionMask = FractureLayers.CellDebrisCollisionMask,
            });
        }
    }

    /// <summary>Малый детерминированный генератор (SplitMix64) для кусков: результат зависит только от seed запроса.</summary>
    public sealed class FractureRandom
    {
        private ulong _s;
        public FractureRandom(int seed) { _s = (ulong)(uint)seed * 0x9E3779B97F4A7C15UL + 0x1234567UL; }

        public double Next()
        {
            _s += 0x9E3779B97F4A7C15UL;
            ulong z = _s;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            z ^= z >> 31;
            return (z >> 11) * (1.0 / 9007199254740992.0);
        }

        public double Range(double a, double b) { return a + (b - a) * Next(); }
    }
}
