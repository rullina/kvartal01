// Поставщик разрушения на RayFire 2 (U-23c): реализует IFractureProvider поверх RayfireRigid.
// Собирается только при символе KVARTAL_RAYFIRE (его ставит First-Run.ps1 -RayFire после импорта пакета в КОПИЮ проекта),
// поэтому без пакета основной проект и CI этот код не видят.
//
// Что поставщик делает и чем отличается от DataFractureProvider:
//   - состояния не хранит: цель (RayfireRigid) ищется по регистрации (Register) и по точке попадания, hp цели берётся из rigid.damage;
//   - пуля или взрыв = rigid.ApplyDamage(...); когда накопленный урон доходит до max, RayFire сам режет меш и создаёт тела;
//   - RayFire разрушает объект ЦЕЛИКОМ (нет локальных пробоин по ячейкам), поэтому стадии скола и частичное разрушение тут не воспроизводятся;
//   - звук, пыль, копоть и огонь не переносятся (у RayFire свои RayfireDust и RayfireSound, в пробу не входят).
using System;
using System.Collections.Generic;
using Kvartal.School.Destruction;
using Kvartal.School.Destruction.UnityAdapters;
using Kvartal.School.Fracture;
using RayFire;
using UnityEngine;
using NumVec3 = System.Numerics.Vector3;
using Mathf = UnityEngine.Mathf;

namespace Kvartal.School.Fracture.SpikeRayFire
{
    public sealed class RayFireFractureProvider : IFractureProvider
    {
        sealed class Target
        {
            public RayfireRigid Rigid;
            public string MaterialId;
            public double BulletScale;
        }

        readonly List<Target> targets = new List<Target>();

        public string Id => "rayfire";

        /// <summary>Прицепить RayFire-объект к материалу из materials.json. bulletScale: 1 для наружной стены, 2 для перегородки (как в Godot).</summary>
        public void Register(RayfireRigid rigid, string materialId, double bulletScale = 1.0)
        {
            if (rigid == null) throw new ArgumentNullException(nameof(rigid));
            targets.Add(new Target { Rigid = rigid, MaterialId = materialId, BulletScale = bulletScale });
        }

        public void Clear() { targets.Clear(); }

        public bool Supports(string materialId)
        {
            for (int i = 0; i < targets.Count; i++)
                if (targets[i].MaterialId == materialId && targets[i].Rigid != null) return true;
            return false;
        }

        public FractureResult Apply(FractureRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            var result = new FractureResult { Hp = request.Hp };
            Vector3 point = DestructionAxes.ToUnity(request.HitPoint == NumVec3.Zero ? request.Position : request.HitPoint);
            Target t = Find(request.MaterialId, point, request.Radius);
            if (t == null) return result;   // Handled=false: пусть решает другой поставщик

            RayfireRigid rigid = t.Rigid;
            if (!rigid.damage.en)
            {
                rigid.damage.en = true;
                if (rigid.damage.max <= 0f) rigid.damage.max = 100f;
            }
            float max = rigid.damage.max;
            float dmg = Damage(request, t, max);
            bool wasDemolished = rigid.lim.demolished;
            if (!wasDemolished) rigid.ApplyDamage(dmg, point, Mathf.Max((float)request.Radius, 0.05f));

            // Демолиция в RayFire идёт через очередь менеджера (квота времени кадра): куски могут появиться в одном из ближайших кадров.
            bool demolished = rigid.lim.demolished || rigid.lim.demolitionShould;
            double hp = demolished ? 0.0 : Math.Max(0.0, 1.0 - rigid.damage.cur / max);
            result.Hp = hp;
            result.Handled = true;
            result.Destroyed = demolished;
            result.StageChanged = demolished && !wasDemolished;
            result.StageId = demolished ? "demolished" : "intact";
            result.StageIndex = demolished ? 1 : 0;
            result.Collision = !demolished;
            CollectPieces(rigid, result.Pieces);
            return result;
        }

        /// <summary>Урон в единицах RayFire: доля hp запроса (0..1) от rigid.damage.max.</summary>
        static float Damage(FractureRequest r, Target t, float max)
        {
            double share;
            if (!double.IsNaN(r.Damage)) share = r.Damage;
            else if (r.Cause == FractureCause.Bullet)
            {
                float f;
                share = SchoolWall.BulletDamage.TryGetValue(r.Source ?? "", out f) ? f : SchoolWall.DefaultBullet;
            }
            else if (r.Cause == FractureCause.Blast) share = 1.0;      // взрыв выбивает объект целиком (как профиль parity)
            else share = 0.0;
            if (r.Cause == FractureCause.Bullet) share *= t.BulletScale;
            return (float)(share * max);
        }

        Target Find(string materialId, Vector3 point, double radius)
        {
            Target best = null;
            float bestD = float.MaxValue;
            for (int i = 0; i < targets.Count; i++)
            {
                Target t = targets[i];
                if (t.Rigid == null || (materialId != null && t.MaterialId != materialId)) continue;
                var col = t.Rigid.GetComponent<Collider>();
                Bounds b = col != null ? col.bounds : new Bounds(t.Rigid.transform.position, Vector3.one);
                b.Expand(Mathf.Max((float)radius, 0.05f) * 2f);
                if (!b.Contains(point)) continue;
                float d = (b.center - point).sqrMagnitude;
                if (d < bestD) { bestD = d; best = t; }
            }
            return best;
        }

        static void CollectPieces(RayfireRigid rigid, List<FracturePiece> into)
        {
            if (rigid.fragments == null) return;
            for (int i = 0; i < rigid.fragments.Count; i++)
            {
                RayfireRigid f = rigid.fragments[i];
                if (f == null) continue;
                Rigidbody rb = f.physics != null ? f.physics.rb : null;
                var mr = f.GetComponent<MeshRenderer>();
                Vector3 size = mr != null ? mr.bounds.size : Vector3.one * 0.2f;
                Vector3 pos = f.transform.position;
                into.Add(new FracturePiece
                {
                    MaterialId = "rayfire",
                    Name = f.name,
                    Center = new NumVec3(pos.x, pos.y, -pos.z),     // обратно в оси Godot, как у DataFractureProvider
                    Size = new NumVec3(size.x, size.y, size.z),
                    Mass = rb != null ? rb.mass : 0.0,
                    Lifetime = f.fading != null ? f.fading.ltm : 0.0,
                });
            }
        }
    }
}
