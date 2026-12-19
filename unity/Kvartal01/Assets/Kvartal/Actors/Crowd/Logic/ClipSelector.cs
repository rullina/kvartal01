using System;
using Kvartal.Contracts;

namespace Kvartal.Crowd
{
    /// <summary>Ввод выбора клипа актёром (поля actor.gd, которые читает _process).</summary>
    public sealed class ActorMotion
    {
        public string Kind = "civilian";     // civilian | police | swat
        public string Variant = "Male_Adult_01";
        public string State = "idle";        // idle | move | rising | dying | down | knocked
        public bool Fleeing, CrouchWanted, Cover, KneelPref, HasWeapon;
        public bool Combat = true;           // библиотека cb подключена
        public double AimWeight, ShotT, RiseT, ReactT, HorizontalSpeed;
        public string ReactAnim = "";
        public bool Female { get { return AudienceData.IsFemale(Variant); } }
    }

    public readonly struct ClipChoice
    {
        public readonly string Clip;   // "rb/…" или "cb/…"; null — клип не меняется
        public readonly double Rate;   // anim.speed_scale
        public ClipChoice(string clip, double rate) { Clip = clip; Rate = rate; }
    }

    /// <summary>Выбор клипа: актёр (actor.gd), тело игрока (weapons/body.gd), смерть и реакция на попадание, толпа вступления.</summary>
    public static class ClipSelector
    {
        /// <summary>_idle_anim: стоячая поза по типу, полу и тому, убегает ли актёр.</summary>
        public static string Idle(ActorMotion m)
        {
            if (m.Fleeing)
                return m.Female ? "rb/f_idle_nervous_01" : "rb/m_idle_nervous_01";
            if (m.Kind == "civilian")
                return m.Female ? "rb/f_idle_neutral_01" : (GdMath.Hash(m.Variant) % 2 == 0 ? "rb/m_idle_look_around_01" : "rb/m_idle_neutral_01");
            return "rb/m_idle_neutral_01";
        }

        /// <summary>_process: какой клип играть сейчас и с какой скоростью (по скорости мета "speed" клипа).</summary>
        public static ClipChoice Choose(ActorMotion m)
        {
            if (m.State == "dying" || m.State == "down" || m.State == "knocked")
                return new ClipChoice(null, 1.0);
            double hs = m.HorizontalSpeed;
            bool aiming = m.AimWeight > 0.3;
            string a;
            if (m.State == "rising")
                a = m.RiseT > 0.6 ? "rb/m_crouch_idle" : Idle(m);
            else if (m.ReactT > 0.0)
                a = m.ReactAnim;
            else if (m.Combat && m.HasWeapon && aiming && hs < 1.0)
            {
                string stance = !m.CrouchWanted ? "ar" : (m.KneelPref ? "kneel" : "crouch");
                a = "cb/" + stance + "_" + (m.ShotT > 0.0 ? "shoot" : "aim");
            }
            else if (hs < 0.25)
                a = m.CrouchWanted && !aiming ? "rb/m_crouch_idle" : Idle(m);
            else if (hs < 2.4)
                a = m.Female ? "rb/f_walk_neutral" : (m.Kind != "civilian" ? "rb/m_walk_fast_01" : "rb/m_walk_neutral");
            else if (m.Combat && m.Cover && m.Kind != "civilian")
                a = "cb/run_forward";
            else if (hs < 4.4)
                a = m.Female ? "rb/f_run_neutral" : "rb/m_run_neutral";
            else if (m.Combat && m.Fleeing && m.Kind == "civilian")
                a = "cb/sprint";
            else
                a = m.Female ? "rb/f_run_fast_01" : "rb/m_run_fast_01";
            double rate = 1.0;
            ClipInfo info = Find(a);
            if (info != null && info.Speed > 0.1 && hs > 0.25)
                rate = GdMath.Clampf(hs / info.Speed, 0.6, 1.6);
            return new ClipChoice(a, rate);
        }

        /// <summary>Body.pick: клип тела игрока и масштаб скорости по локальной скорости, приседу и лежанию. cur — текущий клип.</summary>
        public static ClipChoice BodyPick(Vec3 localV, double crouch, double prone, bool onFloor, string cur)
        {
            float sp = new V2(localV.X, localV.Z).Length();
            if (prone > 0.5)
                return new ClipChoice(sp > 0.2 ? "crouch_walk" : "crouch_idle", GdMath.Clampf(sp / 0.9, 0.3, 1.0));
            if (crouch > 0.5)
            {
                if (sp < 0.25)
                    return new ClipChoice("crouch_idle", 1.0);
                return new ClipChoice("crouch_walk", GdMath.Clampf(sp / 1.9, 0.5, 1.6));
            }
            if (!onFloor)
                return new ClipChoice(cur != "" ? cur : "idle", 1.0);
            if (sp < 0.25)
                return new ClipChoice("idle", 1.0);
            float fwd = -localV.Z;
            float side = localV.X;
            string d;
            if (Math.Abs(fwd) >= Math.Abs(side) * 1.6)
                d = fwd > 0.0f ? "forward" : "backward";
            else if (Math.Abs(side) >= Math.Abs(fwd) * 1.6)
                d = side > 0.0f ? "right" : "left";
            else
                d = (fwd > 0.0f ? "forward" : "backward") + (side > 0.0f ? "right" : "left");
            if (sp > 5.2 && d == "forward")
                return new ClipChoice("sprint", GdMath.Clampf(sp / 5.4, 0.8, 1.3));
            if (sp > 2.3)
                return new ClipChoice("run_" + d, GdMath.Clampf(sp / 3.6, 0.7, 1.6));
            return new ClipChoice("walk_" + d, GdMath.Clampf(sp / 1.5, 0.5, 1.7));
        }

        /// <summary>Реакция на несмертельное попадание (_react): "hit_head", "hit_chest", "hit_a" или "hit_b" (по броску randf &lt; 0,5).</summary>
        public static string ReactClip(string zone, Func<float> randf)
        {
            if (zone == "head")
                return "hit_head";
            if (zone == "torso")
                return "hit_chest";
            return randf() < 0.5f ? "hit_a" : "hit_b";
        }

        /// <summary>_pick_death: клип смерти по направлению пули. Возвращает имя клипа в cb и поворот, до которого доворачивается актёр.</summary>
        public static string PickDeath(double yaw, double dirX, double dirZ, Func<float> randf, out double deathYawTo)
        {
            var d = new V2((float)dirX, (float)dirZ);
            if (d.Length() < 0.05)
                d = new V2((float)(-Math.Sin(yaw)), (float)(-Math.Cos(yaw)));
            float len = d.Length();
            d = new V2(d.X / len, d.Y / len);
            string best = "";
            double bestA = 99.0, bestYaw = 0.0;
            foreach (string n in new[] { "death_a", "death_b", "death_c", "death_d" })
            {
                ClipInfo clip = Find("cb/" + n);
                var fall = new V2((float)clip.FallX, (float)clip.FallY);
                // падение в пространстве актёра, затем в мир: Vector2(-fall).rotated(-yaw)
                var neg = new V2(-fall.X, -fall.Y);
                float ang = MathF.Atan2(neg.Y, neg.X) + (float)(-yaw);
                float flen = neg.Length();
                var f = new V2(MathF.Cos(ang) * flen, MathF.Sin(ang) * flen);
                double da = GdMath.Wrapf(Math.Atan2(d.X, d.Y) - Math.Atan2(f.X, f.Y), -Math.PI, Math.PI);
                double pen = randf() * 0.35;
                if (Math.Abs(da) + pen < bestA)
                {
                    bestA = Math.Abs(da) + pen;
                    best = n;
                    bestYaw = da;
                }
            }
            deathYawTo = yaw + GdMath.Clampf(bestYaw, -1.2, 1.2);
            return best;
        }

        /// <summary>Клип толпы вступления: префикс по полу и имя без префикса (idle_nervous_01, run_neutral).</summary>
        public static string Crowd(string variant, string tail)
        {
            return "rb/" + (AudienceData.IsFemale(variant) ? "f_" : "m_") + tail;
        }

        static System.Collections.Generic.Dictionary<string, ClipInfo> _index;

        /// <summary>Клип по имени с префиксом библиотеки ("rb/m_idle_neutral_01", "cb/ar_aim"); null, если нет.</summary>
        public static ClipInfo Find(string full)
        {
            if (_index == null)
            {
                var d = new System.Collections.Generic.Dictionary<string, ClipInfo>();
                foreach (ClipInfo c in ClipTable.All)
                    d[c.Library + "/" + c.Name] = c;
                _index = d;
            }
            ClipInfo r;
            return _index.TryGetValue(full, out r) ? r : null;
        }
    }
}
