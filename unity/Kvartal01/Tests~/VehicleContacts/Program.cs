using System;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using Kvartal.Game;

static class Program
{
    sealed class Adult : IActor
    {
        public Vec3 Position => Vec3.Zero;
        public string Kind { get; set; } = "swat";
        public bool IsAlive { get; set; } = true;
        public int Hits;
        public DamageInfo Damage;
        public Action OnHit;

        public void TakeDamage(in DamageInfo damage)
        {
            Hits++;
            Damage = damage;
            OnHit?.Invoke();
        }
    }

    static int checks;
    static void Check(bool condition, string label)
    {
        if (!condition) throw new Exception(label);
        checks++;
    }

    static VehicleImpact Hit(float speed, float target = 0, float mass = 1200) =>
        VehicleImpact.Estimate(mass, Vec3.Back, Vec3.Forward * speed, Vec3.Forward * target, Vec3.Forward);

    static void Main()
    {
        Check(Hit(0, -9).Damage.Amount == 0, "runner into parked car");
        Check(Hit(2.49f).Damage.Amount == 0 && Hit(2.5f).Damage.Amount > 0, "parking threshold");
        Check(Hit(-10).Damage.Amount == 0 && Hit(8, 10).Damage.Amount == 0, "separating");
        Check(Hit(10, 9).Damage.Amount == 0, "moving together");
        Check(Hit(4, -10).Damage.Amount == Hit(4).Damage.Amount, "car speed caps closing");
        Check(Hit(float.NaN).Damage.Amount == 0 && Hit(float.PositiveInfinity).Damage.Amount == 0 &&
            Hit(5, 0, float.NaN).Damage.Amount == 0 && Hit(5, 0, 0).Damage.Amount == 0, "bad samples");
        Check(VehicleImpact.Estimate(1200, Vec3.PositiveInfinity, Vec3.Right * 8,
            default, Vec3.Right).Damage.Amount == 0, "invalid origin");
        Check(VehicleImpact.Estimate(1200, default, Vec3.Right * 30,
            default, Vec3.Forward).Damage.Amount == 0, "tangent");
        var reverse = VehicleImpact.Estimate(1200, default, Vec3.Back * 8 + Vec3.Right * 15,
            default, Vec3.Back * 2);
        Check(reverse.Impulse.Z > 0 && reverse.Impulse.X == 0 &&
            reverse.Damage.Amount == Hit(8).Damage.Amount, "reverse and projection");
        Check(Hit(3).Impulse.Length < 80 && Hit(5).Impulse.Length > 80, "D04 balance threshold");
        Check(Hit(6, 0, 500).Impulse.Length < Hit(6).Impulse.Length, "reduced mass");
        Check(Hit(5).Damage.Amount < 100 && Hit(8).Damage.Amount >= 100 &&
            Hit(13).Damage.Amount >= 300, "player and adult scale");
        Check(Hit(80).Impulse.Length == 220 && Hit(80).Damage.Amount == 350, "caps");

        var car = new VehicleContactBook();
        var a = new Adult();
        var b = new Adult { Kind = "civilian" };
        var hit = Hit(6);
        Check(!car.Strike(new Adult { Kind = "yarik" }, 1, hit), "companion excluded");
        Check(!car.Strike(new Adult { Kind = "unknown" }, 1, hit), "unknown excluded");
        Check(car.Strike(new Adult { Kind = "police" }, 1, hit), "police");
        a.OnHit = () => Check(!car.Strike(a, 1, hit), "re-entry");
        Check(!car.Strike(a, 1, default) && car.Strike(a, 1, hit), "valid after glancing limb");
        a.OnHit = null;
        Check(a.Damage.Kind == DamageKind.Collision && a.Damage.Source == "vehicle" &&
            a.Damage.Zone == null && a.Damage.Origin == Vec3.Back, "damage contract");
        Check(!car.Strike(a, 1, hit) && a.Hits == 1, "another segment");
        Check(car.Strike(b, 1, hit) && b.Hits == 1, "independent adults");
        Check(!car.Strike(a, 1.64, hit), "early re-entry");
        for (int tick = 0; tick < 100; tick++) car.Stay(a, 1.66 + tick * .02);
        Check(!car.Strike(a, 3.66, hit) && a.Hits == 1, "sustained compound contact");
        Check(car.Strike(a, 4, hit) && a.Hits == 2, "separated and cooled");
        Check(new VehicleContactBook().Strike(a, 4, hit), "independent car");
        car.Reset();
        Check(car.Strike(a, 4, hit), "reset");
        a.IsAlive = false;
        Check(!car.Strike(a, 5, hit), "dead actor");

        var player = new PlayerHealth();
        int events = 0;
        player.Damaged += _ => events++;
        Check(!car.Strike(player, true, 5, hit) && player.Hp == 100, "seated driver");
        player.Invulnerable = true;
        Check(!car.Strike(player, false, 5, hit), "invulnerability");
        player.Invulnerable = false;
        Check(car.Strike(player, false, 5, hit) && player.Hp == 100 - hit.Damage.Amount &&
            player.HitDirection == Vec3.Back, "on-foot health and direction");
        Check(!car.Strike(player, false, 5, hit) && events == 1, "receiver plus controller");
        Check(car.Strike(player, false, 6, hit) && player.IsDowned && events == 2, "lethal");
        Check(!car.Strike(player, false, 7, hit) && events == 2, "downed");
        Console.WriteLine($"Vehicle contacts passed {checks} checks.");
    }
}
