using System;
using System.Collections.Generic;
using System.Linq;

namespace Kvartal.Core.State
{
    public sealed class ChapterStats
    {
        public double Seconds, Distance, Damage;
        public int Deaths;

        public ChapterStats Clone() => new ChapterStats { Seconds = Seconds, Distance = Distance, Damage = Damage, Deaths = Deaths };

        public override bool Equals(object obj) =>
            obj is ChapterStats s && s.Seconds == Seconds && s.Distance == Distance && s.Damage == Damage && s.Deaths == Deaths;
        public override int GetHashCode() => (Seconds, Distance, Damage, Deaths).GetHashCode();
    }

    /// <summary>Слот главы: только значения, без ссылок на узлы и ресурсы (аналог словаря из snapshot.gd).</summary>
    public sealed class CheckpointData
    {
        public int Version = CheckpointStore.Version;
        public string Id = "";
        public string Phase = "";
        public string Stage = "none";
        public int Wave;
        public ChapterStats Stats = new ChapterStats();
        public double Sky;
        public bool FreeLayout;
        public Vec3 Position;
        public double Yaw, Pitch, Hp = 100, Crouch, Prone;
        public bool ProneWanted;
        /// <summary>Оружие → (магазин, запас).</summary>
        public Dictionary<string, Vec2i> Inventory = new Dictionary<string, Vec2i>();
        public string Selected = "";
        /// <summary>Исходное положение створки → (цель, прочность).</summary>
        public Dictionary<Vec3, Vec2> Doors = new Dictionary<Vec3, Vec2>();
        public bool Hatch, Lid;
        public Xform Yarik = Xform.Identity, Car = Xform.Identity;
        public string Crate = "none";

        public CheckpointData Clone()
        {
            var c = (CheckpointData)MemberwiseClone();
            c.Stats = Stats.Clone();
            c.Inventory = new Dictionary<string, Vec2i>(Inventory);
            c.Doors = new Dictionary<Vec3, Vec2>(Doors);
            return c;
        }

        static bool SameMap<TK, TV>(Dictionary<TK, TV> a, Dictionary<TK, TV> b)
        {
            if (a.Count != b.Count) return false;
            foreach (var kv in a)
                if (!b.TryGetValue(kv.Key, out TV v) || !EqualityComparer<TV>.Default.Equals(kv.Value, v)) return false;
            return true;
        }

        public override bool Equals(object obj) =>
            obj is CheckpointData o && Version == o.Version && Id == o.Id && Phase == o.Phase && Stage == o.Stage &&
            Wave == o.Wave && Stats.Equals(o.Stats) && Sky == o.Sky && FreeLayout == o.FreeLayout &&
            Position == o.Position && Yaw == o.Yaw && Pitch == o.Pitch && Hp == o.Hp && Crouch == o.Crouch &&
            Prone == o.Prone && ProneWanted == o.ProneWanted && SameMap(Inventory, o.Inventory) && Selected == o.Selected &&
            SameMap(Doors, o.Doors) && Hatch == o.Hatch && Lid == o.Lid && Yarik.Equals(o.Yarik) && Car.Equals(o.Car) &&
            Crate == o.Crate;

        public override int GetHashCode() => (Id, Wave, Hp).GetHashCode();
    }
}
