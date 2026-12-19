using System;
using Kvartal.Contracts;

namespace Kvartal.World.Light.Tests
{
    public static class ContractTests
    {
        public static void Run(TestContext t)
        {
            var types = typeof(SkyCycleModel).Assembly.GetTypes();
            bool hasDup = false;
            foreach (var type in types)
            {
                if (type.Namespace == "Kvartal.World.Light" && (type.Name == "V3" || type.Name == "Vec3"))
                    hasDup = true;
            }
            t.Check(!hasDup, "no duplicate V3/Vec3 in Kvartal.World.Light");

            t.Check(typeof(DayEveningProfile).GetField("SunAzDay").FieldType == typeof(Vec3), "SunAzDay uses Contracts.Vec3");
            t.Check(typeof(DayEveningProfile).GetField("SunAzEvening").FieldType == typeof(Vec3), "SunAzEvening uses Contracts.Vec3");
            t.Check(typeof(SkyCycleModel).GetField("MoonAz").FieldType == typeof(Vec3), "MoonAz uses Contracts.Vec3");

            Vec3 d = DayEveningProfile.DirAt(new Vec3(0.72f, 0f, -0.68f), 0.45);
            t.Check(d.IsFinite, "DayEveningProfile.DirAt returns finite Vec3");
            t.Near(d.Length, 1.0, 1e-5, "DayEveningProfile.DirAt returns unit vector");

            var p = new DayEveningProfile();
            var st = p.Sample(0.5);
            t.Check(st.SunDir.IsFinite && st.LightDir.IsFinite, "Sample returns finite Vec3 directions");
            t.Near(st.SunDir.Length, 1.0, 1e-5, "Sample SunDir is unit length");
        }
    }
}
