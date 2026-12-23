using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;

namespace Kvartal.School.Fracture.Tests
{
    /// <summary>
    /// Сверка данных с исходниками GDScript в этом же репозитории: числа с пометкой godot: в JSON должны
    /// совпадать с литералами в scripts/school/*.gd. Если кто-то поправит число в Godot, тест напомнит поправить данные.
    /// </summary>
    public static class GodotSourceTests
    {
        private static string _root;

        public static void Run(TestContext t, FractureCatalog c, string[] args)
        {
            _root = Loader.RepoRoot(args);
            if (_root == null) { t.Check(false, "repo root with scripts/school not found"); return; }
            Walls(t, c);
            Glass(t, c);
            Furniture(t, c);
            Props(t, c);
        }

        private static string Src(string rel) { return File.ReadAllText(Path.Combine(_root, "tests", "reference", "scripts", "school", rel + ".txt")); }
        private static double D(string s) { return double.Parse(s, CultureInfo.InvariantCulture); }

        private static void Walls(TestContext t, FractureCatalog c)
        {
            string dwall = Src("dwall.gd");
            var bullet = Regex.Match(dwall, "const BULLET := \\{([^}]*)\\}");
            t.Check(bullet.Success, "dwall.gd: BULLET found");
            var table = c.Table("bullet_wall");
            int pairs = 0;
            foreach (Match m in Regex.Matches(bullet.Groups[1].Value, "\"(\\w+)\"\\s*:\\s*([0-9.]+)"))
            {
                pairs++;
                t.Near(table.For(m.Groups[1].Value), D(m.Groups[2].Value), 1e-12, "dwall.gd BULLET " + m.Groups[1].Value);
            }
            t.Check(pairs == table.entries.Length, "dwall.gd: BULLET has " + pairs + " entries, data has " + table.entries.Length);
            var def = Regex.Match(dwall, "BULLET\\.get\\(info\\.get\\(\"source\", \"\"\\), ([0-9.]+)\\)");
            t.Check(def.Success && Math.Abs(D(def.Groups[1].Value) - table.default_damage) < 1e-12, "dwall.gd: default bullet damage");
            var scale = Regex.Match(dwall, "\\* \\(([0-9.]+) if exterior else ([0-9.]+)\\)\\s*\\r?\\n\\s*hp\\[k\\] -= dmg");
            t.Check(scale.Success, "dwall.gd: bullet exterior scale found");
            if (scale.Success)
            {
                t.Near(c.Material("brick_exterior").bullet_scale, D(scale.Groups[1].Value), 1e-12, "dwall.gd: exterior bullet scale");
                t.Near(c.Material("partition").bullet_scale, D(scale.Groups[2].Value), 1e-12, "dwall.gd: partition bullet scale");
            }
            var fire = Regex.Match(dwall, "dose \\* \\(([0-9.]+) if exterior else ([0-9.]+)\\)");
            t.Check(fire.Success, "dwall.gd: fire dose scale found");
            if (fire.Success)
            {
                t.Near(c.Material("brick_exterior").fire_scale, D(fire.Groups[1].Value), 1e-12, "dwall.gd: exterior fire scale");
                t.Near(c.Material("partition").fire_scale, D(fire.Groups[2].Value), 1e-12, "dwall.gd: partition fire scale");
            }
            var cell = Regex.Match(dwall, "const CELL := ([0-9.]+)");
            t.Check(cell.Success && Math.Abs(D(cell.Groups[1].Value) - c.Material("brick_exterior").cell_size) < 1e-12, "dwall.gd: CELL");
            t.Near(c.Material("partition").cell_size, c.Material("brick_exterior").cell_size, 1e-12, "partition has the same cell size");

            string school = Src("school.gd");
            var debris = Regex.Match(school, "max\\(size\\.x \\* size\\.y \\* size\\.z \\* ([0-9.]+), ([0-9.]+)\\)");
            var chunk = Regex.Match(school, "max\\(vol \\* ([0-9.]+), ([0-9.]+)\\)");
            t.Check(debris.Success && chunk.Success, "school.gd: debris and chunk mass formulas found");
            foreach (var id in new[] { "brick_exterior", "partition", "concrete_slab" })
            {
                var m = c.Material(id);
                t.Near(m.density, D(debris.Groups[1].Value), 1e-9, id + ": density = spawn_debris");
                t.Near(m.density, D(chunk.Groups[1].Value), 1e-9, id + ": density = spawn_chunk");
            }
            t.Near(c.Material("brick_exterior").min_piece_mass, D(debris.Groups[2].Value), 1e-12, "school.gd: spawn_debris minimum mass");
            t.Near(c.Material("brick_exterior").min_chunk_mass, D(chunk.Groups[2].Value), 1e-12, "school.gd: spawn_chunk minimum mass");
            t.Near(c.Material("concrete_slab").min_chunk_mass, D(chunk.Groups[2].Value), 1e-12, "school.gd: slab chunk minimum mass");
        }

        private static void Glass(TestContext t, FractureCatalog c)
        {
            string gd = Src("glass.gd");
            var specs = Regex.Matches(gd, "\\[(\\d+), ([0-9.]+), ([0-9.]+), ([0-9.]+), ([0-9.]+), ([0-9.]+), ([0-9.]+), ([0-9.]+)\\],");
            t.Check(specs.Count == 2, "glass.gd: two particle specs");
            string[] names = { "glass_shards_large", "glass_shards_small" };
            foreach (var setId in new[] { "glass_parity" })
            {
                var last = c.StageSet(setId).stages[c.StageSet(setId).stages.Length - 1];
                t.Check(last.id == "shattered" && last.sound == "glass", setId + ": last stage is shattered with the glass sound");
                for (int i = 0; i < Math.Min(2, specs.Count); i++)
                {
                    var g = specs[i].Groups;
                    EffectDef e = null;
                    foreach (var ef in last.effects) if (ef.name == names[i]) e = ef;
                    t.Check(e != null, setId + ": effect " + names[i]);
                    if (e == null) continue;
                    t.Check(e.amount == int.Parse(g[1].Value), setId + " " + names[i] + ": amount");
                    t.Near(e.lifetime, D(g[2].Value), 1e-12, setId + " " + names[i] + ": lifetime");
                    t.Near(e.size_a, D(g[3].Value), 1e-12, setId + " " + names[i] + ": quad width");
                    t.Near(e.size_b, D(g[4].Value), 1e-12, setId + " " + names[i] + ": quad height");
                    t.Near(e.vel_min, D(g[5].Value) * 0.4, 1e-12, setId + " " + names[i] + ": min velocity is 0.4 of base");
                    t.Near(e.vel_max, D(g[6].Value), 1e-12, setId + " " + names[i] + ": max velocity");
                    t.Near(e.spread, D(g[7].Value), 1e-12, setId + " " + names[i] + ": spread");
                    t.Near(e.alpha, D(g[8].Value), 1e-12, setId + " " + names[i] + ": alpha");
                }
                var dust = Array.Find(last.effects, x => x.name == "glass_dust");
                var dm = Regex.Match(gd, "dust\\.amount = (\\d+); dust\\.lifetime = ([0-9.]+)");
                t.Check(dm.Success && dust != null && dust.amount == int.Parse(dm.Groups[1].Value) && Math.Abs(dust.lifetime - D(dm.Groups[2].Value)) < 1e-12, setId + ": dust amount and lifetime");
                var shards = Array.Find(last.effects, x => x.name == "glass_floor_shards");
                t.Check(shards != null && shards.amount == c.Glass.floor_shards.count, setId + ": floor shard count in both places");
            }
            var snd = Regex.Match(gd, "play_at\\(\"(\\w+)\", global_position, (-?[0-9.]+)\\)");
            t.Check(snd.Success, "glass.gd: break sound found");
            if (snd.Success)
            {
                var last = c.StageSet("glass_parity").stages[1];
                t.Check(last.sound == snd.Groups[1].Value && Math.Abs(last.sound_db - D(snd.Groups[2].Value)) < 1e-12, "glass.gd: break sound and volume");
                t.Check(c.Material("glass_window").break_sound == snd.Groups[1].Value, "glass_window.break_sound");
            }
            var size = Regex.Match(gd, "var size := Vector2\\(([0-9.]+), ([0-9.]+)\\)");
            t.Check(size.Success && Math.Abs(D(size.Groups[1].Value) - c.Glass.default_width) < 1e-12 && Math.Abs(D(size.Groups[2].Value) - c.Glass.default_height) < 1e-12, "glass.gd: default size");
            var cleanup = Regex.Match(gd, "create_timer\\(([0-9.]+)\\)");
            t.Check(cleanup.Success && Math.Abs(D(cleanup.Groups[1].Value) - c.Glass.particle_cleanup_s) < 1e-12, "glass.gd: particle cleanup time");
            var fl = c.Glass.floor_shards;
            t.Check(Regex.IsMatch(gd, "var n := " + fl.count + "\\b"), "glass.gd: floor shard count");
            t.Check(Regex.IsMatch(gd, "randf_range\\(" + fl.radius_min.ToString(CultureInfo.InvariantCulture) + ", " + fl.radius_max.ToString("0.0#", CultureInfo.InvariantCulture) + "\\)"), "glass.gd: shard radius range");
            t.Check(Regex.IsMatch(gd, "pow\\(rng\\.randf\\(\\), " + fl.depth_pow.ToString("0.0", CultureInfo.InvariantCulture) + "\\) \\* " + fl.depth_scale.ToString("0.0", CultureInfo.InvariantCulture) + " \\+ " + fl.depth_min.ToString("0.00", CultureInfo.InvariantCulture)), "glass.gd: shard depth formula");
            t.Check(Regex.IsMatch(gd, "floor_y \\+ " + fl.lift.ToString("0.000", CultureInfo.InvariantCulture)), "glass.gd: shard lift");
            t.Near(c.Table("bullet_glass_parity").default_damage, 1.0, 1e-12, "glass parity: one hit breaks");
            t.Check(c.Table("bullet_glass_parity").default_damage >= c.Material("glass_window").max_hp, "glass parity: damage covers all hp");
        }

        private static void Furniture(TestContext t, FractureCatalog c)
        {
            string fp = Src("furniture_physics.gd");
            string body = Regex.Match(fp, "static func configure[\\s\\S]*?\\n\\n").Value;
            int ifDesk = body.IndexOf("if desk:", StringComparison.Ordinal);
            int elseChair = body.IndexOf("\telse:", StringComparison.Ordinal);
            t.Check(ifDesk > 0 && elseChair > ifDesk, "furniture_physics.gd: desk and chair branches");
            CompareParts(t, c.Item("school_desk"), body.Substring(ifDesk, elseChair - ifDesk));
            CompareParts(t, c.Item("barricade_desk"), body.Substring(ifDesk, elseChair - ifDesk));
            CompareParts(t, c.Item("school_chair"), body.Substring(elseChair));
            t.Check(Regex.IsMatch(fp, "rb\\.angular_damp = " + c.Material("wood_furniture").angular_damp.ToString("0.00", CultureInfo.InvariantCulture)), "furniture_physics.gd: angular damp");
            t.Check(Regex.IsMatch(fp, "rb\\.linear_damp = " + c.Material("wood_furniture").linear_damp.ToString("0.0", CultureInfo.InvariantCulture)), "furniture_physics.gd: linear damp");
            t.Check(Regex.IsMatch(fp, "surface\\.friction = " + c.Material("wood_furniture").friction.ToString("0.00", CultureInfo.InvariantCulture)), "furniture_physics.gd: friction");
            var com = Regex.Match(fp, "center_of_mass = Vector3\\(0, ([0-9.]+), 0\\) if desk else Vector3\\(([0-9.]+), ([0-9.]+), 0\\)");
            t.Check(com.Success, "furniture_physics.gd: centre of mass found");
            if (com.Success)
            {
                t.Near(c.Item("school_desk").center_of_mass[1], D(com.Groups[1].Value), 1e-12, "desk centre of mass y");
                t.Near(c.Item("school_chair").center_of_mass[0], D(com.Groups[2].Value), 1e-12, "chair centre of mass x");
                t.Near(c.Item("school_chair").center_of_mass[1], D(com.Groups[3].Value), 1e-12, "chair centre of mass y");
            }

            string furnish = Src("furnish.gd");
            t.Check(Regex.IsMatch(furnish, "body\\(desk_mesh, [^\\n]*, " + c.Item("school_desk").mass.ToString("0.0", CultureInfo.InvariantCulture) + "\\)"), "furnish.gd: desk mass");
            t.Check(Regex.IsMatch(furnish, "body\\(chair_mesh, [^\\n]*, " + c.Item("school_chair").mass.ToString("0.0", CultureInfo.InvariantCulture) + "\\)"), "furnish.gd: chair mass");
            t.Check(Regex.IsMatch(furnish, "frame\\.mass = " + c.Prop("picture_frame_per_m2").mass.ToString("0.0", CultureInfo.InvariantCulture) + " \\* w \\* h"), "furnish.gd: picture mass per m2");

            string bd = Src("barricade_desk.gd");
            var item = c.Item("barricade_desk");
            var br = item.breakup;
            t.Check(Regex.IsMatch(bd, "const MAX_HP := " + item.max_hp.ToString("0.0", CultureInfo.InvariantCulture)), "barricade_desk.gd: MAX_HP");
            t.Check(Regex.IsMatch(bd, "d\\.mass = " + item.mass.ToString("0.0", CultureInfo.InvariantCulture)), "barricade_desk.gd: mass");
            t.Check(Regex.IsMatch(bd, "\"cover_radius\", " + item.cover_radius.ToString("0.00", CultureInfo.InvariantCulture)), "barricade_desk.gd: cover radius");
            t.Check(Regex.IsMatch(bd, "for i in " + br.pieces + ":"), "barricade_desk.gd: board count");
            t.Check(Regex.IsMatch(bd, "rb\\.mass = " + br.piece_mass.ToString("0.0", CultureInfo.InvariantCulture)), "barricade_desk.gd: board mass");
            t.Check(Regex.IsMatch(bd, "Vector3\\(" + br.piece_size[0].ToString("0.00", CultureInfo.InvariantCulture) + ", " + br.piece_size[1].ToString("0.00", CultureInfo.InvariantCulture) + ", " + br.piece_size[2].ToString("0.00", CultureInfo.InvariantCulture) + "\\); cs\\.shape"), "barricade_desk.gd: board size");
            t.Check(Regex.IsMatch(bd, "create_timer\\(" + br.piece_lifetime.ToString("0.0", CultureInfo.InvariantCulture) + "\\)\\.timeout\\.connect\\(rb\\.queue_free\\)"), "barricade_desk.gd: board lifetime");
            t.Check(Regex.IsMatch(bd, "_splinters\\(pos, " + br.hit_splinters + "\\)"), "barricade_desk.gd: hit splinters");
            t.Check(Regex.IsMatch(bd, "_splinters\\(global_position \\+ Vector3\\(0, 0\\.7, 0\\), " + br.break_splinters + "\\)"), "barricade_desk.gd: break splinters");
            t.Check(Regex.IsMatch(bd, "play_at\\(\"" + br.hit_sound + "\", pos, " + br.hit_sound_db.ToString("0", CultureInfo.InvariantCulture) + "\\.0\\)"), "barricade_desk.gd: hit sound");
            var brk = c.StageSet("barricade_desk").stages[2];
            t.Check(Regex.IsMatch(bd, "play_at\\(\"" + brk.sound + "\", global_position, " + brk.sound_db.ToString("0", CultureInfo.InvariantCulture) + "\\.0\\)"), "barricade_desk.gd: break sound");
            t.Check(Regex.IsMatch(bd, "minf\\(dmg, " + br.impulse_cap.ToString("0", CultureInfo.InvariantCulture) + "\\.0\\) \\* " + br.impulse_factor.ToString("0.00", CultureInfo.InvariantCulture)), "barricade_desk.gd: impulse");
            t.Near(c.Table("bullet_furniture").default_damage, 30.0, 1e-12, "barricade_desk.gd: default damage in data");
            t.Check(Regex.IsMatch(bd, "info\\.get\\(\"damage\", 30\\.0\\)"), "barricade_desk.gd: default damage 30");
            t.Check(brk.effects[0].amount == br.break_splinters, "barricade_desk: break stage effect uses the break splinter count");
        }

        private static void CompareParts(TestContext t, FurnitureDef item, string branch)
        {
            var wanted = new HashSet<string>();
            foreach (Match m in Regex.Matches(branch, "_part\\(rb, Vector3\\([^)]*\\), Vector3\\(([^)]*)\\)\\)"))
                wanted.Add(Norm(m.Groups[1].Value));
            var have = new HashSet<string>();
            foreach (var p in item.parts) have.Add(Norm(p.s[0] + "," + p.s[1] + "," + p.s[2]));
            t.Check(wanted.Count > 0, item.id + ": parts found in furniture_physics.gd");
            t.Check(wanted.SetEquals(have), item.id + ": collider sizes match furniture_physics.gd (" + string.Join(" | ", wanted) + " vs " + string.Join(" | ", have) + ")");
        }

        private static string Norm(string s)
        {
            var parts = s.Split(',');
            for (int i = 0; i < parts.Length; i++) parts[i] = D(parts[i].Trim()).ToString("0.####", CultureInfo.InvariantCulture);
            return string.Join(",", parts);
        }

        private static void Props(TestContext t, FractureCatalog c)
        {
            string wb = Src("world_breaker.gd");
            var m = Regex.Match(wb, "var mass := \\{([^}]*)\\}");
            t.Check(m.Success, "world_breaker.gd: mass table found");
            var map = new Dictionary<string, string> { { "Bench", "bench" }, { "RoofCrate", "roof_crate" }, { "RoofFelt", "roof_felt" }, { "RoofPallet", "roof_pallet" }, { "Dugout", "dugout" }, { "Blocks", "blocks" } };
            int n = 0;
            foreach (Match e in Regex.Matches(m.Groups[1].Value, "\"(\\w+)\": ([0-9.]+)"))
            {
                n++;
                string id;
                t.Check(map.TryGetValue(e.Groups[1].Value, out id), "world_breaker.gd: known kind " + e.Groups[1].Value);
                if (id != null) t.Near(c.Prop(id).mass, D(e.Groups[2].Value), 1e-12, "world_breaker.gd mass " + e.Groups[1].Value);
            }
            t.Check(n == map.Count, "world_breaker.gd: " + n + " kinds");
            t.Check(Regex.IsMatch(Src("door_leaf.gd"), "rb\\.mass = " + c.Prop("door_leaf").mass.ToString("0.0", CultureInfo.InvariantCulture)), "door_leaf.gd: door mass");
            t.Check(Regex.IsMatch(Src("swat_shield.gd"), "rb\\.mass = " + c.Prop("swat_shield").mass.ToString("0.0", CultureInfo.InvariantCulture)), "swat_shield.gd: shield mass");
        }
    }
}
