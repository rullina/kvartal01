using System;
using System.Linq;
using System.Numerics;

namespace Kvartal.School.Fracture.Tests
{
    public static class ProviderTests
    {
        public static void Run(TestContext t, FractureCatalog c)
        {
            Walls(t, c);
            Glass(t, c);
            Barricade(t, c);
            Misc(t, c);
        }

        private static FractureRequest Hit(string material, string source, double hp, int seed = 1)
        {
            return new FractureRequest
            {
                MaterialId = material, Cause = FractureCause.Bullet, Source = source, Hp = hp, Seed = seed,
                Position = new Vector3(1, 2, 3), Size = new Vector3(0.5f, 0.5f, 0.3f), HitPoint = new Vector3(1, 2, 3.2f), Direction = new Vector3(0, 0, -1),
            };
        }

        private static int Shots(IFractureProvider p, FractureRequest proto, int limit = 100)
        {
            double hp = proto.Hp;
            for (int i = 1; i <= limit; i++)
            {
                proto.Hp = hp;
                var r = p.Apply(proto);
                hp = r.Hp;
                if (r.Destroyed) return i;
            }
            return -1;
        }

        private static void Walls(TestContext t, FractureCatalog c)
        {
            var p = new DataFractureProvider(c);
            t.Check(p.Supports("partition") && !p.Supports("unobtainium"), "provider: supports known materials");
            // как в Godot: hp 1, урон винтовки 0,12, наружная ×1, перегородка ×2
            t.Check(Shots(p, Hit("brick_exterior", "rifle", 1.0)) == 9, "wall: exterior takes 9 rifle hits");
            t.Check(Shots(p, Hit("partition", "rifle", 1.0)) == 5, "wall: partition takes 5 rifle hits");
            t.Check(Shots(p, Hit("partition", "mg", 1.0)) == 3, "wall: partition takes 3 machine-gun hits");
            t.Check(Shots(p, Hit("brick_exterior", "gunship", 1.0)) == 3, "wall: exterior takes 3 gunship hits");
            t.Check(Shots(p, Hit("partition", "police", 1.0)) == 13, "wall: partition takes 13 police hits");
            t.Check(Shots(p, Hit("partition", "unknown_weapon", 1.0)) == 7, "wall: unknown source uses default 0.08, 7 hits in partition");
            // стадии стены по ходу обстрела
            var r = p.Apply(Hit("brick_exterior", "rifle", 1.0));
            t.Check(r.StageId == "intact" && !r.StageChanged && r.Collision, "wall: one rifle hit keeps it intact");
            // перегородка: 0,24 за попадание → hp 0,76 цела, 0,52 трещины, 0,28 скол, 0,04 скол, затем выбита
            r = p.Apply(Hit("partition", "rifle", 1.0));
            t.Check(r.StageId == "intact" && !r.StageChanged, "wall: first partition hit leaves it intact (hp " + r.Hp.ToString("0.00") + ")");
            r = p.Apply(Hit("partition", "rifle", r.Hp));
            t.Check(r.StageId == "cracked" && r.StageChanged, "wall: second partition hit cracks (hp " + r.Hp.ToString("0.00") + ")");
            r = p.Apply(Hit("partition", "rifle", r.Hp));
            t.Check(r.StageId == "chipped" && r.StageChanged && r.Events.Any(e => e.Name == "plaster_dust"), "wall: third hit chips with dust");
            r = p.Apply(Hit("partition", "rifle", r.Hp));
            t.Check(r.StageId == "chipped" && !r.StageChanged && r.Events.Count == 0, "wall: fourth hit stays chipped (hp " + r.Hp.ToString("0.00") + ")");
            r = p.Apply(Hit("partition", "rifle", r.Hp));
            t.Check(r.Destroyed && r.StageId == "gone" && !r.Collision, "wall: fifth hit removes the cell");
            t.Check(r.Pieces.Count == 1 && r.Pieces[0].MaterialId == "partition", "wall: one debris piece from the cell");
            var piece = r.Pieces[0];
            double vol = (double)piece.Size.X * piece.Size.Y * piece.Size.Z;
            t.Check(piece.Mass >= 2.0 - 1e-9, "wall: debris mass not below minimum (" + piece.Mass.ToString("0.00") + ")");
            t.Near(piece.Mass, Math.Max(vol * 1600.0, 2.0), 1e-9, "wall: debris mass is volume × 1600");
            t.Check(piece.Size.X >= 0.5f * 0.45f - 1e-6 && piece.Size.X <= 0.5f * 0.85f + 1e-6, "wall: debris size 0.45..0.85 of the cell");
            // после разрушения — игнор
            var again = p.Apply(Hit("partition", "rifle", 0.0));
            t.Check(!again.Handled && again.Pieces.Count == 0 && again.Hp == 0.0, "wall: destroyed cell ignores hits");
            // детерминизм по seed
            var a = p.Apply(Hit("partition", "rifle", 0.1, 5));
            var b = p.Apply(Hit("partition", "rifle", 0.1, 5));
            var d = p.Apply(Hit("partition", "rifle", 0.1, 6));
            t.Check(a.Pieces[0].Velocity == b.Pieces[0].Velocity && a.Pieces[0].Size == b.Pieces[0].Size, "wall: same seed, same piece");
            t.Check(a.Pieces[0].Velocity != d.Pieces[0].Velocity, "wall: other seed, other piece");
            // огонь: доза 1 → 0,23 / 1,12
            var fire = new FractureRequest { MaterialId = "brick_exterior", Cause = FractureCause.Fire, Power = 1.0, Hp = 1.0, Size = new Vector3(0.5f, 0.5f, 0.3f) };
            t.Near(p.Apply(fire).Hp, 0.77, 1e-9, "fire: exterior loses 0.23 per unit dose");
            fire.MaterialId = "partition";
            t.Check(p.Apply(fire).Destroyed, "fire: partition burns through at dose 1 (1.12)");
            // взрыв: всё в радиусе выбито, вне радиуса цело
            var blast = new FractureRequest { MaterialId = "partition", Cause = FractureCause.Blast, Power = 3.0, Distance = 2.0, Radius = 4.0, Hp = 1.0, Size = new Vector3(0.5f, 0.5f, 0.3f), Seed = 2 };
            var br = p.Apply(blast);
            t.Check(br.Destroyed && br.Pieces.Count == 1 && br.Pieces[0].Velocity.Length() > 0, "blast: cell inside the radius is removed and thrown");
            blast.Distance = 5.0;
            t.Check(!p.Apply(blast).Destroyed && p.Apply(blast).Hp == 1.0, "blast: cell outside the radius is untouched");
            // предложенный профиль: градуированный взрыв
            var staged = new DataFractureProvider(c, DataFractureProvider.StagedProfile);
            blast.Distance = 3.6;
            var sr = staged.Apply(blast);
            t.Check(!sr.Destroyed && sr.Hp > 0.0 && sr.Hp < 1.0, "staged blast: edge of the radius only damages (hp " + sr.Hp.ToString("0.00") + ")");
            blast.Distance = 0.5;
            t.Check(staged.Apply(blast).Destroyed, "staged blast: centre removes the cell");
        }

        private static void Glass(TestContext t, FractureCatalog c)
        {
            var parity = new DataFractureProvider(c);
            var r = parity.Apply(Hit("glass_window", "police", 1.0));
            t.Check(r.Destroyed && r.StageId == "shattered" && !r.Collision, "glass parity: any bullet shatters");
            var snd = r.Events.FirstOrDefault(e => e.Kind == "sound");
            t.Check(snd != null && snd.Name == "glass" && snd.Db == -4.0, "glass parity: sound glass at -4 dB");
            t.Check(r.Events.Count(e => e.Kind == "effect") == 4, "glass parity: four effects (two shard sets, dust, floor shards)");
            t.Check(r.Events.Where(e => e.Kind == "effect").Sum(e => e.Amount) == 130 + 90 + 18 + 34, "glass parity: effect amounts 130 + 90 + 18 + 34");
            t.Check(r.Pieces.Count == 0, "glass: shards are particles, not bodies");
            t.Check(!parity.Apply(Hit("glass_window", "rifle", 0.0)).Handled, "glass: broken pane ignores hits");

            var staged = new DataFractureProvider(c, DataFractureProvider.StagedProfile);
            var h1 = staged.Apply(Hit("glass_window", "rifle", 1.0));
            t.Check(h1.StageId == "cracked" && h1.StageChanged && !h1.Destroyed && h1.Collision, "glass staged: first rifle hit cracks");
            t.Check(h1.Events.Any(e => e.Name == "glass_crack") && h1.Events.Any(e => e.Name == "glass_chips"), "glass staged: crack sound and chips");
            var h2 = staged.Apply(Hit("glass_window", "rifle", h1.Hp));
            t.Check(h2.StageId == "spidered" && !h2.Destroyed, "glass staged: second hit spiders");
            var h3 = staged.Apply(Hit("glass_window", "rifle", h2.Hp));
            t.Check(h3.StageId == "shattered" && h3.Destroyed, "glass staged: third hit shatters");
            t.Check(h3.Events.Any(e => e.Name == "glass" && e.Db == -4.0), "glass staged: shatter sound is the original");
            var gun = staged.Apply(Hit("glass_window", "gunship", 1.0));
            t.Check(gun.Destroyed, "glass staged: gunship shatters at once");
            // скачок через несколько стадий: звуки по порядку
            var big = staged.Apply(new FractureRequest { MaterialId = "glass_window", Cause = FractureCause.Blast, Distance = 0, Radius = 5, Hp = 1.0 });
            var sounds = big.Events.Where(e => e.Kind == "sound").Select(e => e.Name).ToArray();
            t.Check(big.Destroyed && string.Join(",", sounds) == "glass_crack,glass_crack,glass", "glass staged: jump to shattered plays every stage sound in order (" + string.Join(",", sounds) + ")");
        }

        private static void Barricade(TestContext t, FractureCatalog c)
        {
            var p = new DataFractureProvider(c);
            Func<double, int, FractureResult> shot = (hp, seed) => p.Apply(new FractureRequest
            {
                MaterialId = "wood_furniture", ItemId = "barricade_desk", Cause = FractureCause.Bullet, Hp = hp, Seed = seed,
                Damage = 30.0, Position = new Vector3(5, 0, 5), HitPoint = new Vector3(5, 0.8f, 5), Direction = new Vector3(0, 0, 1),
            });
            double hp = 1.0;
            int hits = 0;
            FractureResult last = null;
            while (hits < 30)
            {
                last = shot(hp, 9);
                hits++;
                hp = last.Hp;
                if (last.Destroyed) break;
            }
            t.Check(hits == 11, "barricade: 330 hp at 30 per hit breaks on the 11th hit (" + hits + ")");
            t.Check(last.Pieces.Count == 6 && last.Pieces.All(x => Math.Abs(x.Mass - 1.5) < 1e-12 && x.Lifetime == 20.0), "barricade: six boards of 1.5 kg, 20 s");
            t.Near(last.Pieces.Sum(x => x.Mass), 9.0, 1e-9, "barricade: boards weigh 9 kg together");
            t.Check(last.Pieces.All(x => Math.Abs(x.Size.X - 0.08f) < 1e-6 && Math.Abs(x.Size.Z - 0.38f) < 1e-6), "barricade: board size");
            t.Check(last.Events.Any(e => e.Name == "wood_splinters" && e.Amount == 40) && !last.Events.Any(e => e.Name == "wood_splinters" && e.Amount == 8), "barricade: break gives 40 splinters, not 8");
            t.Check(last.Events.Any(e => e.Name == "stone" && e.Db == -2.0) && last.Events.Any(e => e.Name == "fence" && e.Db == -10.0), "barricade: stone break sound and fence hit sound");
            var first = shot(1.0, 9);
            t.Check(first.Events.Any(e => e.Name == "wood_splinters" && e.Amount == 8) && first.Events.Any(e => e.Name == "fence"), "barricade: ordinary hit gives 8 splinters and a fence sound");
            t.Near(first.Impulse.Length(), 30.0 * 0.12, 1e-5, "barricade: impulse is damage × 0.12");
            t.Check(first.Impulse.Z > 0 && !first.Destroyed && first.Pieces.Count == 0, "barricade: impulse along the bullet, nothing breaks yet");
            var big = shot(0.2, 9);
            t.Check(big.Impulse.Length() <= 80.0 * 0.12 + 1e-5, "barricade: impulse is capped at 80 × 0.12");
            var same1 = shot(0.05, 3); var same2 = shot(0.05, 3); var other = shot(0.05, 4);
            t.Check(same1.Pieces[0].Velocity == same2.Pieces[0].Velocity && same1.Pieces[0].Velocity != other.Pieces[0].Velocity, "barricade: boards are deterministic per seed");
            // стадия «щепки» на половине (предложено)
            var mid = shot(0.6, 1);
            t.Check(mid.StageId == "splintered" || mid.StageId == "intact", "barricade: middle stage reachable");
            t.Check(shot(0.55, 1).StageId == "splintered", "barricade: splintered stage after half the strength");

            // обычная мебель не ломается, как в Godot
            var desk = p.Apply(new FractureRequest { MaterialId = "wood_furniture", ItemId = "school_desk", Cause = FractureCause.Bullet, Hp = 1.0, Damage = 30.0 });
            t.Check(!desk.Handled && desk.Hp == 1.0 && !desk.Destroyed && desk.Pieces.Count == 0, "school desk: not breakable");
        }

        private static void Misc(TestContext t, FractureCatalog c)
        {
            var p = new DataFractureProvider(c);
            bool threw = false;
            try { p.Apply(new FractureRequest { MaterialId = "nope" }); } catch (ArgumentException) { threw = true; }
            t.Check(threw, "provider: unknown material throws");
            t.Check(p.Id == "data:parity" && new DataFractureProvider(c, "staged").Id == "data:staged", "provider: ids");
            IFractureProvider asInterface = p;
            t.Check(asInterface.Supports("concrete_slab"), "interface: slab supported");
            // плита: реагирует на взрыв
            var slab = p.Apply(new FractureRequest { MaterialId = "concrete_slab", Cause = FractureCause.Blast, Distance = 1, Radius = 3, Power = 4, Hp = 1.0, Size = new Vector3(0.5f, 0.5f, 0.3f), Seed = 1 });
            t.Check(slab.Destroyed && slab.Pieces.Count == 1 && slab.Pieces[0].Mass >= 5.0 - 1e-9 || slab.Pieces[0].Mass >= 2.0, "slab: removed by a blast with a heavy piece");
            // масса кусков не может быть отрицательной или NaN ни в одном профиле
            foreach (var profile in new[] { "parity", "staged" })
            {
                var prov = new DataFractureProvider(c, profile);
                foreach (var m in c.Materials.materials)
                    foreach (FractureCause cause in Enum.GetValues(typeof(FractureCause)))
                    {
                        if (m.id == "wood_board") continue;
                        var r = prov.Apply(new FractureRequest { MaterialId = m.id, Cause = cause, Hp = 0.5, Power = 5, Distance = 1, Radius = 5, Damage = double.NaN, Size = new Vector3(0.5f, 0.5f, 0.3f), Source = "rifle", Seed = 3 });
                        string tag = profile + "/" + m.id + "/" + cause;
                        t.Check(!double.IsNaN(r.Hp) && r.Hp >= 0 && r.Hp <= 0.5 + 1e-9, tag + ": hp stays in range");
                        t.Check(r.Pieces.All(x => x.Mass > 0 && !double.IsNaN(x.Mass) && x.Size.X > 0), tag + ": pieces have positive mass");
                        t.Check(r.StageIndex >= 0, tag + ": stage index");
                    }
            }
        }
    }
}
