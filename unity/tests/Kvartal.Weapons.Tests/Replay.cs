using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Kvartal.Core.Ballistics;
using Xunit;

namespace Kvartal.Weapons.Tests
{
    /// <summary>
    /// Прокрутка сценария из weapons.json: те же действия по тем же тактам, что делал Godot
    /// (ввод, hold() игрока, физика оружия, процесс). Сверяются состояния оружия и все выстрелы.
    /// </summary>
    sealed class Replay
    {
        public readonly FakePlayer Player = new FakePlayer();
        public readonly Sink Sink = new Sink();
        public readonly IRandom Random;
        public WeaponBase Weapon;
        public readonly List<int> ShotTicks = new List<int>();
        public int Tick;
        public readonly List<(string name, double db)> Sfx = new List<(string, double)>();

        public Replay(string weapon, IRandom random = null)
        {
            Random = random ?? new CountingRandom();
            Weapon = Make(weapon, Player, Sink, Random);
            Weapon.DrawT = 1.0;
            Weapon.SfxPlayed += (n, db) => Sfx.Add((n, db));
        }

        /// <summary>Длины клипов перезарядки из векторов Godot: ammo.length = клип × 0,92.</summary>
        public static WeaponOptions OptionsFor(string weapon)
        {
            var o = new WeaponOptions { HasViewModel = true };
            if (weapon == "ak")
            {
                o.ReloadClipSeconds = Vectors.D(Vectors.Run("ak_burst").GetProperty("ammo_length")) / WeaponBase.ReloadFraction;
                o.ReloadFullClipSeconds = Vectors.D(Vectors.Run("ak_auto_reload").GetProperty("ammo_length")) / WeaponBase.ReloadFraction;
            }
            else if (weapon == "pm")
            {
                o.ReloadClipSeconds = Vectors.D(Vectors.Run("pm_taps").GetProperty("ammo_length")) / WeaponBase.ReloadFraction;
                o.ReloadFullClipSeconds = Vectors.D(Vectors.Run("pm_auto_reload").GetProperty("ammo_length")) / WeaponBase.ReloadFraction;
            }
            return o;
        }

        public static WeaponBase Make(string weapon, FakePlayer p, Sink sink, IRandom r)
        {
            var o = OptionsFor(weapon);
            switch (weapon)
            {
                case "ak": return new AkWeapon(p, sink, r, o);
                case "pm": return new PmWeapon(p, sink, r, o);
                case "mg": return new MachineGun(p, sink, r, o);
                case "rifle": return new RifleWeapon(p, sink, r, o);
                case "rpg": return new RpgWeapon(p, sink, r, o);
            }
            throw new ArgumentException(weapon);
        }

        public void Apply(JsonElement a)
        {
            foreach (var kv in a.EnumerateObject())
            {
                switch (kv.Name)
                {
                    case "crouch": Player.Crouch = kv.Value.GetDouble(); break;
                    case "zoom": Player.Zoom = kv.Value.GetDouble(); break;
                    case "draw_t": Weapon.DrawT = kv.Value.GetDouble(); break;
                    case "mag": ((MagazineWeapon)Weapon).Ammo.Mag = kv.Value.GetInt32(); break;
                    case "reserve": ((MagazineWeapon)Weapon).Ammo.Reserve = kv.Value.GetInt32(); break;
                    case "holster": if (kv.Value.GetBoolean()) Weapon.OnHolster(); break;
                }
            }
        }

        /// <summary>Один такт движка.</summary>
        public void Step(bool held, JsonElement actions)
        {
            Apply(actions);
            Player.Held = held;
            if (actions.TryGetProperty("trigger", out var t) && t.GetBoolean()) Weapon.Trigger();
            if (actions.TryGetProperty("reload", out var r) && r.GetBoolean()) ((MagazineWeapon)Weapon).Reload();
            if (held) Weapon.Hold();
            Weapon.PhysicsStep(1.0 / 60.0);
            Weapon.Process(1.0 / 60.0);
            Tick++;
            while (ShotTicks.Count < Sink.Shots.Count) ShotTicks.Add(Tick - 1);
        }

        public double Field(string f)
        {
            switch (f)
            {
                case "kick": return Weapon.Kick;
                case "view_pitch_kick": return Weapon.ViewPitchKick;
                case "draw_t": return Weapon.DrawT;
                case "ammo:mag": return ((MagazineWeapon)Weapon).Ammo.Mag;
                case "ammo:reserve": return ((MagazineWeapon)Weapon).Ammo.Reserve;
                case "ammo:t": return ((MagazineWeapon)Weapon).Ammo.T;
            }
            switch (Weapon)
            {
                case AkWeapon a when f == "cooldown": return a.Cooldown;
                case AkWeapon a when f == "spread": return a.Spread;
                case AkWeapon a when f == "shots": return a.Shots;
                case PmWeapon p when f == "delay": return p.Delay;
                case RifleWeapon r when f == "delay": return r.Delay;
                case MachineGun m when f == "cooldown": return m.Cooldown;
                case MachineGun m when f == "spread": return m.Spread;
                case MachineGun m when f == "heat": return m.Heat;
                case MachineGun m when f == "overheat": return m.Overheat;
                case MachineGun m when f == "since_shot": return m.SinceShot;
                case MachineGun m when f == "shots": return m.Shots;
            }
            throw new ArgumentException($"{Weapon.Id}: поле {f}");
        }

        /// <summary>Выполнить сценарий целиком, сверяя каждый такт с Godot.</summary>
        public static Replay Run(string id)
        {
            JsonElement run = Vectors.Run(id);
            var rp = new Replay(run.GetProperty("weapon").GetString());
            rp.Apply(run.GetProperty("setup"));
            string[] fields = run.GetProperty("fields").EnumerateArray().Select(x => x.GetString()).ToArray();
            JsonElement rows = run.GetProperty("rows");
            int row = 0;
            var none = JsonDocument.Parse("{}").RootElement;
            foreach (JsonElement step in run.GetProperty("plan").EnumerateArray())
            {
                int n = step[0].GetInt32();
                bool held = step[1].GetBoolean();
                JsonElement actions = step.GetArrayLength() > 2 ? step[2] : none;
                for (int i = 0; i < n; i++)
                {
                    rp.Step(held, i == 0 ? actions : none);
                    for (int f = 0; f < fields.Length; f++)
                    {
                        double want = rows[row][f].GetDouble();
                        double got = rp.Field(fields[f]);
                        Assert.True(Math.Abs(want - got) <= Vectors.Tol,
                            $"{id}: такт {row}, поле {fields[f]}: Godot {want}, C# {got}");
                    }
                    row++;
                }
            }
            Assert.Equal(rows.GetArrayLength(), row);
            return rp;
        }
    }
}
