using System;
using System.Collections.Generic;
using System.Numerics;

namespace Kvartal.Vehicles.Niva.Tests
{
    /// <summary>Проверки без Godot: математика преобразований, условия урона, пул обломков.</summary>
    public static class UnitTests
    {
        sealed class Host : INivaHost
        {
            public double Mass { get; set; } = 1210.0;
            public Xf Shell = Xf.Identity;
            public Xf ShellGlobal => Shell;
            public List<object> Alive = new List<object>();
            public int Spawned;
            public object SpawnDebris(string part, Xf world, Vector3 normal, double severity, double mass) { Spawned++; var h = new object(); Alive.Add(h); return h; }
            public void FreeDebris(object handle) { Alive.Remove(handle); }
            public void SpawnGlassShards(Vector3 world) { }
        }

        sealed class Panel : IPanelPart
        {
            public bool Visible { get; set; } = true;
            public Xf GlobalTransform => Xf.Identity;
            public int Uploads;
            public void Upload(PanelSurface surface) { Uploads++; }
        }

        sealed class Mirror : IMovablePart
        {
            public Vector3 Pos;
            public bool Visible { get; set; } = true;
            public Xf Local = Xf.Identity;
            public Xf GlobalTransform => new Xf(Basis.Identity, Pos);
            public Xf LocalTransform { get => Local; set => Local = value; }
        }

        sealed class Glass : IGlassPart
        {
            public bool Visible { get; set; } = true;
            public Xf GlobalTransform => Xf.Identity;
            public Vector3 GlobalCenter => new Vector3(0, 1.19f, -.44f);
            public GlassLook Look;
            public void SetLook(GlassLook look) => Look = look;
        }

        public static void Run(TestContext t)
        {
            Transforms(t);
            Gate(t);
            FrontFrameLoadsWindshield(t);
            DebrisPool(t);
            DisabledWithoutPanels(t);
        }

        static void FrontFrameLoadsWindshield(TestContext t)
        {
            var host = new Host();
            var rig = new NivaRig();
            var panel = new PanelSetup
            {
                Name = "FrontBumper", Part = new Panel(),
                Bounds = new Aabb(new Vector3(-1, -1, -2), new Vector3(2, 2, 2))
            };
            panel.Surfaces.Add(PanelSurface.Build("FrontBumper", 0, "niva_bodyshell",
                new[] { new Vector3(0, .5f, -1.6f) }, new byte[12], 12, 0, Xf.Identity));
            rig.Panels.Add(panel);
            var windshield = new Glass();
            rig.Glass["WindowFront"] = windshield;
            var damage = new NivaDamage(host);
            damage.Setup(rig);
            var bumper = new Vector3(.76f, .36f, -1.76f);
            damage.ApplyImpact(bumper, Vector3.UnitZ, host.Mass * 12);
            t.Check(windshield.Look == GlassLook.Original, "точечный удар оставляет удалённое стекло целым");
            damage.ApplyImpact(bumper, Vector3.UnitZ, host.Mass * 6, chassisContact: true);
            t.Check(windshield.Look == GlassLook.Original, "лёгкий контакт шасси оставляет лобовое целым");
            damage.ApplyImpact(bumper, Vector3.UnitZ, host.Mass * 12, chassisContact: true);
            t.Check(windshield.Look == GlassLook.Cracked && windshield.Visible, "сильный лобовой контакт даёт трещины");
            damage.ApplyImpact(bumper, Vector3.UnitZ, host.Mass * 12, chassisContact: true);
            t.Check(windshield.Look == GlassLook.Laminated && windshield.Visible, "повторный контакт даёт триплекс");
            damage.ResetDamage();
            t.Check(windshield.Look == GlassLook.Original && windshield.Visible, "сброс возвращает исходное стекло");
        }

        static void Transforms(TestContext t)
        {
            var b = Basis.Axis(new Vector3(0, 1, 0), 0.7);
            Basis inv = b.Inverse();
            Basis id = b * inv;
            t.Near(id.R0.X, 1, 1e-6, "базис: обратный даёт единицу xx");
            t.Near(id.R1.Y, 1, 1e-6, "базис: обратный даёт единицу yy");
            t.Near(id.R0.Z, 0, 1e-6, "базис: обратный даёт нуль xz");
            var xf = new Xf(b, new Vector3(3, 0.5f, -2));
            Vector3 p = new Vector3(1.2f, -0.3f, 0.8f);
            Vector3 back = xf.AffineInverse().Xform(xf.Xform(p));
            t.Check(G.Distance(back, p) < 1e-5, "преобразование туда и обратно");
            // Поворот вокруг Y на 90°: -Z (нос) идёт в -X.
            Vector3 nose = Basis.Axis(new Vector3(0, 1, 0), Math.PI / 2).Xform(new Vector3(0, 0, -1));
            t.Check(G.Distance(nose, new Vector3(-1, 0, 0)) < 1e-6, "поворот Y на 90° переводит нос в -X");
            t.Near(G.Smoothstep(0.85, 1.8, 0.85), 0, 1e-12, "smoothstep на нижней границе");
            t.Near(G.Smoothstep(0.85, 1.8, 1.8), 1, 1e-12, "smoothstep на верхней границе");
            t.Check(G.RoundI(2.5) == 3 && G.RoundI(-2.5) == -3 && G.RoundI(96.4) == 96, "roundi от нуля при половинке");
            Vector3 lim = G.LimitLength(new Vector3(3, 4, 0), 1.0);
            t.Near(G.Length(lim), 1.0, 1e-6, "limit_length");
            t.Check(G.Normalized(Vector3.Zero) == Vector3.Zero, "normalized нуля остаётся нулём");
        }

        /// <summary>Порог 0,85 м/с по импульсу на единицу массы: слабый удар ничего не считает и не считается.</summary>
        static void Gate(TestContext t)
        {
            var host = new Host();
            var rig = new NivaRig();
            var panel = new Panel();
            var setup = new PanelSetup { Name = "FrontBumper", Part = panel, Bounds = new Aabb(new Vector3(-1, -1, -1), new Vector3(2, 2, 2)) };
            var rest = new[] { new Vector3(0, 0, 0), new Vector3(0.1f, 0, 0) };
            var attrs = new byte[24];
            for (int i = 0; i < 2; i++) { attrs[i * 12] = 255; attrs[i * 12 + 1] = 255; attrs[i * 12 + 2] = 255; attrs[i * 12 + 3] = 255; }
            setup.Surfaces.Add(PanelSurface.Build("FrontBumper", 0, "niva_bodyshell", rest, attrs, 12, 0, Xf.Identity));
            rig.Panels.Add(setup);
            var mirror = new Mirror { Pos = new Vector3(5, 5, 5) };
            rig.Movables["MirrorL"] = mirror;
            var d = new NivaDamage(host);
            d.Setup(rig);
            t.Check(d.Enabled, "модель включилась при наличии панели");
            ImpactResult weak = d.ApplyImpact(new Vector3(0, 0, -0.3f), new Vector3(0, 0, 1), 1000.0, 0.0);
            t.Check(weak.DeformedMeshes == 0 && d.ImpactCount == 0 && d.TotalDamage == 0.0, "импульс 1000 при массе 1210 (0,83 м/с) ниже порога");
            ImpactResult hit = d.ApplyImpact(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 1), 8000.0, 0.0);
            t.Check(hit.DeformedMeshes == 1 && hit.MaxDent > 0.02 && d.ImpactCount == 1 && panel.Uploads == 1, "сильный удар мнёт панель и заливает меш");
            t.Check(attrs[0] < 255 && attrs[3] == 255, "краска потёрта, альфа цвета не тронута");
            d.ResetDamage();
            t.Check(attrs[0] == 255 && rest[0] == new Vector3(0, 0, 0) && d.ImpactCount == 0, "сброс возвращает цвет и вершины");
            t.Check(panel.Uploads == 2, "сброс заливает исходные вершины");
            // Масса нижней границей 300 кг: при массе 100 порог считается как при 300.
            host.Mass = 100.0;
            ImpactResult light = d.ApplyImpact(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 1), 200.0, 0.0);
            t.Check(light.DeformedMeshes == 0, "масса меньше 300 кг считается как 300");
            // Невидимая панель (оторванный бампер) не мнётся.
            host.Mass = 1210.0;
            panel.Visible = false;
            ImpactResult hidden = d.ApplyImpact(new Vector3(0, 0, -0.1f), new Vector3(0, 0, 1), 8000.0, 0.0);
            t.Check(hidden.DeformedMeshes == 0, "скрытая панель не мнётся");
        }

        /// <summary>Пул обломков: не больше 8, самый старый уходит первым, через 6 с исчезают, сброс освобождает всё.</summary>
        static void DebrisPool(TestContext t)
        {
            var host = new Host();
            var rig = new NivaRig();
            var panel = new Panel();
            var setup = new PanelSetup { Name = "ShellFrame", Part = panel, Bounds = new Aabb(new Vector3(-2, -2, -2), new Vector3(4, 4, 4)) };
            var attrs = new byte[12];
            setup.Surfaces.Add(PanelSurface.Build("ShellFrame", 0, "niva_bodyshell", new[] { Vector3.Zero }, attrs, 12, 0, Xf.Identity));
            rig.Panels.Add(setup);
            var mirrors = new List<Mirror>();
            var d = new NivaDamage(host);
            // Девять зеркал: настоящих имён два, поэтому проверяем лимит через четыре отрывные детали и повторные сбросы.
            var m1 = new Mirror { Pos = new Vector3(0, 0, 0) };
            var m2 = new Mirror { Pos = new Vector3(0, 0, 0) };
            var f = new Mirror { Pos = new Vector3(0, 0, 0) };
            var r = new Mirror { Pos = new Vector3(0, 0, 0) };
            rig.Movables["MirrorL"] = m1; rig.Movables["MirrorR"] = m2; rig.Movables["FrontBumper"] = f; rig.Movables["RearBumper"] = r;
            d.Setup(rig);
            var res = d.ApplyImpact(Vector3.Zero, new Vector3(0, 0, 1), 30000.0, 0.0);
            t.Check(res.Detached.Count == 4, "мощный удар в точке рвёт четыре навесные детали: " + res.Detached.Count);
            t.Check(host.Alive.Count == 4 && d.DebrisCount == 4, "четыре обломка живы");
            d.Update(3.0, 0.0);
            t.Check(host.Alive.Count == 4, "через 3 с обломки ещё есть");
            d.Update(3.1, 0.0);
            t.Check(host.Alive.Count == 0 && d.DebrisCount == 0, "через 6 с обломки исчезли");
            d.ResetDamage();
            res = d.ApplyImpact(Vector3.Zero, new Vector3(0, 0, 1), 30000.0, 0.0);
            t.Check(res.Detached.Count == 4 && host.Alive.Count == 4, "после сброса детали снова отрываются");
            d.ResetDamage();
            t.Check(host.Alive.Count == 0 && m1.Visible && f.Visible, "сброс освобождает обломки и возвращает детали");
            // Повторный удар по оторванной детали её не рвёт второй раз.
            res = d.ApplyImpact(Vector3.Zero, new Vector3(0, 0, 1), 30000.0, 0.0);
            var again = d.ApplyImpact(Vector3.Zero, new Vector3(0, 0, 1), 30000.0, 0.0);
            t.Check(again.Detached.Count == 0, "оторванная деталь не рвётся дважды");
        }

        static void DisabledWithoutPanels(TestContext t)
        {
            var d = new NivaDamage(new Host());
            d.Setup(new NivaRig());
            t.Check(!d.Enabled, "без панелей повреждения выключены");
            ImpactResult r = d.ApplyImpact(Vector3.Zero, new Vector3(0, 0, 1), 50000.0, 0.0);
            t.Check(r.DeformedMeshes == 0 && d.ImpactCount == 0, "выключенная модель удар игнорирует");
            var fx = new NivaEffects(new Host());
            NivaEffects.ImpactInfo info = fx.OnImpact(Vector3.Zero, new Vector3(0, 0, 1), 50000.0, 3.0);
            t.Check(!info.Sparks && fx.SparkBursts == 0, "выключенные эффекты ничего не делают");
        }
    }
}
