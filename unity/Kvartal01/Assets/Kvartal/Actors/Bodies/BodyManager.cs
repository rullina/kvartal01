using System;
using System.Collections.Generic;
using System.Numerics;
using Kvartal.Contracts;

namespace Kvartal.Actors.Bodies
{
    /// <summary>Настройки менеджера тел (static var в body_manager.gd). Значения по умолчанию взяты оттуда.</summary>
    public sealed class BodySettings
    {
        /// <summary>false — старое поведение: рэгдолл вечно, тела не сталкиваются.</summary>
        public bool Enabled = true;
        public int MaxActive = 12;
        public int MaxCorpses = 140;
        public double CalmSpeed = 0.10;
        public double CalmAng = 0.8;
        public double CalmTime = 0.35;
        public double MinAge = 0.9;
        public double MaxAge = 8.0;
        public double HardAge = 16.0;
        public double PressureAge = 1.0;
        public double PressureHard = 3.0;
        public double VmaxLimit = 45.0;
        public double WmaxLimit = 80.0;
        public double LimitTime = 4.0;
        public int WakeMax = 6;
    }

    /// <summary>
    /// Менеджер тел (порт body_manager.gd без движка): трупы сталкиваются между собой, успокоившийся труп замораживается
    /// в позе, активных не больше MaxActive (самые старые сверх лимита замораживаются раньше), заморозку будят
    /// попадание, взрыв или обломок, трупов не больше MaxCorpses (лишние вне поля зрения удаляются).
    /// Хост зовёт <see cref="Tick"/> каждый физический шаг и <see cref="Track"/> при смерти.
    /// </summary>
    public sealed class BodyManager
    {
        /// <summary>Слой «труп» и маска мира (1 | 4), как в Godot.</summary>
        public static readonly int Layer = CollisionLayers.Bit(CollisionLayers.Debris);
        public static readonly int WorldMask = LayerMasks.WorldAndVehicle;

        /// <summary>Мост на границе модуля: System.Numerics.Vector3 <-> Kvartal.Contracts.Vec3.</summary>
        public static Vec3 ToContract(Vector3 v) => new Vec3(v.X, v.Y, v.Z);
        public static Vector3 FromContract(Vec3 v) => new Vector3(v.X, v.Y, v.Z);

        public sealed class Entry
        {
            public IRagdollActor Actor;
            public double T0;
            public double Calm;
            public bool Frozen;
            public bool Freezing;
            public double PressureT = -1.0;
            public RagdollFreezer Freezer;
            public double MidAir;
        }

        public readonly BodySettings Settings;
        public readonly Dictionary<IRagdollActor, Entry> Entries = new Dictionary<IRagdollActor, Entry>();
        /// <summary>Актёры по времени смерти (самый старый первым).</summary>
        public readonly List<IRagdollActor> Order = new List<IRagdollActor>();
        public int ActiveN { get; private set; }
        public int FrozenN { get; private set; }
        public int RemovedN { get; private set; }
        public int WokeN { get; private set; }
        public int MadeRoomN { get; private set; }
        public int PeakActive { get; private set; }
        /// <summary>Макс. смещение кости при заморозке (м): контроль точности позы.</summary>
        public double FreezeDevMax { get; private set; }

        private readonly IBodyWorld _world;
        private readonly List<Action> _deferred = new List<Action>();
        private double _acc;
        private double _now;
        private double _camCheck;

        public BodyManager(IBodyWorld world, BodySettings settings = null)
        {
            _world = world;
            Settings = settings ?? new BodySettings();
        }

        public double Now => _now;

        /// <summary>
        /// Рэгдолл начался внутри лежащих тел: поднимаем все кости над самым высоким трупом под ними (не выше 2,5 м).
        /// Вызывать сразу после старта симуляции, до первого шага физики.
        /// </summary>
        public void MakeRoom(IRagdollActor a)
        {
            double lift = 0.0;
            foreach (var bone in a.Bones)
            {
                Vector3 p = bone.Position;
                double? top = _world.CorpseTopBelow(p, a);
                if (top == null) continue;
                lift = Math.Max(lift, top.Value + 0.14 - p.Y);
            }
            if (lift > 0.02)
            {
                lift = Math.Min(lift, 2.5);
                foreach (var bone in a.Bones) bone.Position += new Vector3(0, (float)lift, 0);
                MadeRoomN++;
            }
        }

        /// <summary>Новый труп: включаем столкновения тело–тело и ставим на учёт.</summary>
        public void Track(IRagdollActor a)
        {
            if (Entries.ContainsKey(a)) return;
            var e = new Entry { Actor = a, T0 = _now, Freezer = new RagdollFreezer() };
            if (Settings.Enabled) SetupCollisions(a);
            // Поза снимается в обновлении скелета, применяем её после него, до следующего шага физики.
            e.Freezer.Captured += () => _deferred.Add(() => ApplyFreeze(e));
            Entries[a] = e;
            Order.Add(a);
            ActiveN++;
            PeakActive = Math.Max(PeakActive, ActiveN);
        }

        private static void SetupCollisions(IRagdollActor a)
        {
            var bones = a.Bones;
            for (int i = 0; i < bones.Count; i++)
            {
                bones[i].SetCollision(Layer, WorldMask | Layer);
                for (int j = i + 1; j < bones.Count; j++) bones[i].IgnoreCollisionWith(bones[j]);
            }
        }

        /// <summary>Актёр ушёл из сцены (tree_exiting).</summary>
        public void OnActorGone(IRagdollActor a)
        {
            if (!Entries.TryGetValue(a, out var e)) return;
            if (e.Frozen) FrozenN--; else ActiveN--;
            Entries.Remove(a);
            Order.Remove(a);
        }

        public bool IsFrozen(IRagdollActor a) => Entries.TryGetValue(a, out var e) && e.Frozen;

        /// <summary>Хост передаёт снимок позы при обновлении скелета (если труп ждёт заморозки).</summary>
        public void OnSkeletonUpdated(IRagdollActor a, object pose)
        {
            if (Entries.TryGetValue(a, out var e)) e.Freezer.OnSkeletonUpdated(pose);
        }

        private void RunDeferred()
        {
            if (_deferred.Count == 0) return;
            var list = _deferred.ToArray();
            _deferred.Clear();
            foreach (var action in list) action();
        }

        /// <summary>Один физический шаг (порт _physics_process).</summary>
        public void Tick(double dt)
        {
            RunDeferred();
            _now += dt;
            ClampYoung();
            _acc += dt;
            if (_acc < 0.1) return;
            double step = _acc;
            _acc = 0.0;
            int over = Math.Max(0, ActiveN - Settings.MaxActive);
            int activeIdx = 0;
            foreach (var a in Order.ToArray())
            {
                var e = Entries[a];
                if (e.Frozen) continue;
                int tier = 0; // давление лимита: 1 — самые старые сверх лимита, 2 — сверх двойного
                if (activeIdx < over) tier = over > Settings.MaxActive ? 2 : 1;
                activeIdx++;
                if (e.Freezing) continue;
                Judge(e, step, tier);
            }
            if (Order.Count > Settings.MaxCorpses)
            {
                _camCheck += step;
                if (_camCheck > 0.5)
                {
                    _camCheck = 0.0;
                    Cull();
                }
            }
        }

        /// <summary>Молодые тела: защита от выброса из кучи (скорости ограничены 45 м/с и 80 рад/с).</summary>
        private void ClampYoung()
        {
            double v2 = Settings.VmaxLimit * Settings.VmaxLimit;
            double w2 = Settings.WmaxLimit * Settings.WmaxLimit;
            foreach (var a in Order)
            {
                var e = Entries[a];
                if (e.Frozen || _now - e.T0 > Settings.LimitTime || !a.Valid) continue;
                foreach (var bone in a.Bones)
                {
                    Vector3 lv = bone.LinearVelocity;
                    if (Geo.LengthSquared(lv) > v2) bone.LinearVelocity = Geo.LimitLength(lv, (float)Settings.VmaxLimit);
                    Vector3 av = bone.AngularVelocity;
                    if (Geo.LengthSquared(av) > w2) bone.AngularVelocity = Geo.LimitLength(av, (float)Settings.WmaxLimit);
                }
            }
        }

        private void Judge(Entry e, double step, int tier)
        {
            var a = e.Actor;
            if (!a.Valid || a.Bones.Count == 0) return;
            double age = _now - e.T0;
            bool pressured = tier > 0;
            if (pressured && e.PressureT < 0.0)
            {
                e.PressureT = _now;
                foreach (var bone in a.Bones) // успокоить: быстрее гасим движение
                {
                    bone.LinearDamp = 1.2;
                    bone.AngularDamp = 5.0;
                }
            }
            double vmax = 0.0, wmax = 0.0;
            bool asleep = true;
            foreach (var bone in a.Bones)
            {
                vmax = Math.Max(vmax, Geo.Length(bone.LinearVelocity));
                wmax = Math.Max(wmax, Geo.Length(bone.AngularVelocity));
                if (asleep && !bone.Sleeping) asleep = false;
            }
            double cs = Settings.CalmSpeed, cw = Settings.CalmAng, needT = Settings.CalmTime, minA = Settings.MinAge;
            if (pressured)
            {
                cs = 0.6; cw = 2.5; needT = 0.15; minA = Settings.PressureAge;
                if (tier == 2) // лавина смертей: дольше ждать нельзя, замораживаем «на лету», но с опорой
                {
                    cs = 1.5; cw = 5.0; needT = 0.05; minA = 0.5;
                }
            }
            if (asleep || (vmax < cs && wmax < cw)) e.Calm += step;
            else e.Calm = 0.0;
            bool go = false;
            if (age >= minA && e.Calm >= needT) go = true;
            else if (age >= Settings.MaxAge && vmax < 1.0) go = true;
            else if (age >= Settings.HardAge) go = true;
            else if (pressured && _now - e.PressureT >= Settings.PressureHard
                     && (vmax < 2.0 || _now - e.PressureT >= Settings.PressureHard + 2.0)) go = true;
            if (!go) return;
            // В воздухе не замораживаем (падает с лестницы, с люка), пока не упадёт, но недолго.
            if (InAir(a) && e.MidAir < 12.0)
            {
                e.MidAir += step;
                return;
            }
            BeginFreeze(e);
        }

        private bool InAir(IRagdollActor a) => !_world.HasSupportBelow(a.Bones[0].Position, a);

        private void BeginFreeze(Entry e)
        {
            e.Freezing = true;
            e.Freezer.Watch = e.Actor.Bones;
            e.Freezer.Arm();
        }

        private void ApplyFreeze(Entry e)
        {
            var a = e.Actor;
            e.Freezing = false;
            if (!a.Valid || e.Frozen || e.Freezer.Pose == null) return;
            a.StopSimulation();
            a.ApplyPose(e.Freezer.Pose);
            a.SetPoseEffects(false);
            e.Freezer.Active = false;
            a.FreezeSkeleton();
            foreach (var bone in a.Bones)
                bone.SetCollision(Layer, Layer); // кинематика: на неё ложатся новые тела, выпавшее оружие и обломки
            double dev = 0.0;
            for (int i = 0; i < a.Bones.Count && i < e.Freezer.WatchPos.Count; i++) // кости должны встать туда, где их оставила физика
                dev = Math.Max(dev, Geo.Length(a.Bones[i].Position - e.Freezer.WatchPos[i]));
            FreezeDevMax = Math.Max(FreezeDevMax, dev);
            e.Frozen = true;
            e.Calm = 0.0;
            FrozenN++;
            ActiveN--;
            a.Frozen = true;
        }

        /// <summary>
        /// Обломок стены ударил по замороженному телу сверху: контакты (нормаль вверх, скорость точки вниз быстрее 0,5 м/с)
        /// будят тело обычным <see cref="Wake"/> с лимитом WakeMax, после обработки контактов.
        /// </summary>
        public void OnDebrisContact(IRagdollActor body, IEnumerable<(double normalY, double velocityY)> contacts)
        {
            if (!Settings.Enabled || !IsFrozen(body)) return;
            foreach (var c in contacts)
            {
                if (c.normalY <= 0.0) continue;
                if (c.velocityY < -0.5)
                {
                    _deferred.Add(() => Wake(body));
                    return;
                }
            }
        }

        /// <summary>
        /// Будит замороженное тело (попадание, взрыв, обломок). impulse приложен к кости at; возвращает false,
        /// если будить нельзя (лимит): считайте тело «твёрдым».
        /// </summary>
        /// <summary>Контрактная перегрузка Wake поверх Kvartal.Contracts.Vec3.</summary>
        public bool WakeAt(IRagdollActor a, IBodyBone bone, Vec3 impulse, Vec3 atPos, bool force = false) =>
            Wake(a, bone, FromContract(impulse), FromContract(atPos), force);

        public bool Wake(IRagdollActor a, IBodyBone bone = null, Vector3 impulse = default, Vector3 atPos = default, bool force = false)
        {
            if (!Entries.TryGetValue(a, out var e)) return false;
            if (!e.Frozen)
            {
                if (bone != null && impulse != Vector3.Zero) bone.ApplyImpulse(impulse, atPos - bone.Position);
                return true;
            }
            int woken = 0;
            foreach (var o in Order)
            {
                var oe = Entries[o];
                if (!oe.Frozen && _now - oe.T0 < 2.0) woken++;
            }
            if (woken >= Settings.WakeMax && !force) return false;
            a.ThawSkeleton();
            e.Freezer.Active = true;
            a.SetPoseEffects(true);
            a.StartSimulation();
            foreach (var b in a.Bones)
            {
                b.SetCollision(Layer, WorldMask | Layer);
                b.LinearDamp = 0.15;
                b.AngularDamp = 2.0;
            }
            e.Frozen = false;
            e.Freezing = false;
            e.Calm = 0.0;
            e.T0 = _now;
            e.PressureT = -1.0;
            e.MidAir = 0.0;
            FrozenN--;
            ActiveN++;
            PeakActive = Math.Max(PeakActive, ActiveN);
            WokeN++;
            a.Frozen = false;
            if (bone != null && impulse != Vector3.Zero) bone.ApplyImpulse(impulse, atPos - bone.Position);
            return true;
        }

        /// <summary>Взрыв: будит замороженных рядом и толкает всех в радиусе, даже спящих.</summary>
        /// <summary>Контрактная перегрузка Blast поверх Kvartal.Contracts.Vec3.</summary>
        public void Blast(Vec3 pos, double radius, double strength) => Blast(FromContract(pos), radius, strength);

        public void Blast(Vector3 pos, double radius, double strength)
        {
            foreach (var a in Order.ToArray())
            {
                if (!a.Valid) continue;
                Vector3 p = a.Bones[0].Position;
                double d = Geo.Length(p - pos);
                if (d > radius) continue;
                double k = 1.0 - d / radius;
                Vector3 flat = Geo.Normalized(new Vector3(p.X - pos.X, 0f, p.Z - pos.Z)) + new Vector3(0, 0.6f, 0);
                Vector3 dir = Geo.Normalized(flat);
                Wake(a, null, Vector3.Zero, Vector3.Zero, true);
                foreach (var bone in a.Bones)
                    bone.ApplyCentralImpulse(dir * (float)(strength * k * bone.Mass * 0.6));
            }
        }

        /// <summary>Старейшие замороженные трупы вне поля зрения камеры уходят, пока не сравняется с MaxCorpses.</summary>
        private void Cull()
        {
            var cam = _world.Camera;
            foreach (var a in Order.ToArray())
            {
                if (Order.Count <= Settings.MaxCorpses) break;
                var e = Entries[a];
                if (!e.Frozen) continue;
                if (cam != null)
                {
                    Vector3 p = a.Bones[0].Position;
                    if (cam.InFrustum(p) && cam.DistanceTo(p) < 60.0) continue;
                }
                RemovedN++;
                a.Remove();
                OnActorGone(a);
            }
        }

        public (int active, int frozen, int removed, int woke, int peakActive, int lifted, double freezeDevMm) Stats() =>
            (ActiveN, FrozenN, RemovedN, WokeN, PeakActive, MadeRoomN, Math.Round(FreezeDevMax * 1000.0 * 10) / 10);
    }

    internal static class Geo
    {
        public static float LengthSquared(Vector3 v) => v.X * v.X + v.Y * v.Y + v.Z * v.Z;
        public static float Length(Vector3 v) => (float)Math.Sqrt(LengthSquared(v));

        public static Vector3 Normalized(Vector3 v)
        {
            float l = LengthSquared(v);
            if (l == 0f) return Vector3.Zero;
            float s = (float)Math.Sqrt(l);
            return new Vector3(v.X / s, v.Y / s, v.Z / s);
        }

        public static Vector3 LimitLength(Vector3 v, float limit)
        {
            float l = Length(v);
            if (l > 0f && limit < l) return new Vector3(v.X / l * limit, v.Y / l * limit, v.Z / l * limit);
            return v;
        }
    }
}
