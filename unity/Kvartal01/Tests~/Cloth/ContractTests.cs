using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using Kvartal.Cloth;
using Kvartal.Contracts;

internal static class ContractTests
{
    private static int _checks;

    private static void Require(bool condition, string subject)
    {
        _checks++;
        if (!condition)
            throw new InvalidDataException("[cloth_contract] FAIL: " + subject);
    }

    private static void Near(float actual, float expected, string subject)
    {
        Require(MathF.Abs(actual - expected) <= 1e-5f, $"{subject}: {actual} != {expected}");
    }

    public static int Run(CurtainProfile profile)
    {
        _checks = 0;
        CheckProfileContracts(profile);
        CheckStylePresets(profile);
        CheckTearSpec();
        CheckGodotParity();
        return _checks;
    }

    private static void CheckProfileContracts(CurtainProfile profile)
    {
        var errors = profile.Validate();
        Require(errors.Count == 0, "curtain-203 profile validates cleanly");

        Vec3 win = profile.WindowCenterContract;
        Vec3 panel = profile.PanelCenterContract;
        Vec3 tint = profile.TintContract;
        Near(win.X, profile.windowCenterGodotMeters[0], "WindowCenterContract.X");
        Near(win.Y, profile.windowCenterGodotMeters[1], "WindowCenterContract.Y");
        Near(win.Z, profile.windowCenterGodotMeters[2], "WindowCenterContract.Z");
        Near(panel.X, profile.panelCenterGodotMeters[0], "PanelCenterContract.X");
        Near(panel.Y, profile.panelCenterGodotMeters[1], "PanelCenterContract.Y");
        Near(panel.Z, profile.panelCenterGodotMeters[2], "PanelCenterContract.Z");
        Near(tint.X, profile.tintRgb[0], "TintContract.X");
        Near(tint.Y, profile.tintRgb[1], "TintContract.Y");
        Near(tint.Z, profile.tintRgb[2], "TintContract.Z");

        // Оси Unity: смена знака Z (как в Kvartal.Contracts.UnityAxes)
        Vec3 winUnity = profile.WindowCenterUnityAxes;
        Vec3 panelUnity = profile.PanelCenterUnityAxes;
        Near(winUnity.X, win.X, "WindowCenterUnityAxes.X");
        Near(winUnity.Y, win.Y, "WindowCenterUnityAxes.Y");
        Near(winUnity.Z, -win.Z, "WindowCenterUnityAxes.Z flips sign");
        Near(panelUnity.Z, -panel.Z, "PanelCenterUnityAxes.Z flips sign");

        // IPositionSource
        IPositionSource source = profile;
        Require(source.IsValid, "IPositionSource.IsValid true for valid profile");
        Require(source.Position.Equals(panel), "IPositionSource.Position equals PanelCenterContract");

        var invalid = new CurtainProfile();
        IPositionSource invalidSource = invalid;
        Require(!invalidSource.IsValid, "IPositionSource.IsValid false for empty profile");
        Require(invalid.Validate().Count >= 5, "Validate() catches missing fields on empty profile");

        var badTint = new CurtainProfile
        {
            version = 1, id = "bad-tint",
            windowCenterGodotMeters = new[] { 0f, 0f, 0f },
            panelCenterGodotMeters = new[] { 0f, 0f, 0f },
            windowWidthMeters = 1f, windowHeightMeters = 1f,
            widthMeters = 1f, heightMeters = 1f,
            verticesAcross = 4, verticesDown = 4,
            tintRgb = new[] { 0.5f, 1.2f, -0.1f },
        };
        var tintErrors = badTint.Validate();
        Require(tintErrors.Exists(e => e.Contains("tintRgb[1]")) && tintErrors.Exists(e => e.Contains("tintRgb[2]")), "Validate() catches tintRgb outside [0, 1]");
    }

    private static void CheckStylePresets(CurtainProfile profile)
    {
        Require(CurtainStylePreset.TryGet("tulle", out var tulle), "TryGet tulle");
        Require(CurtainStylePreset.TryGet("heavy", out var heavy), "TryGet heavy");
        Require(CurtainStylePreset.TryGet("drape", out var drape), "TryGet drape");
        Require(!CurtainStylePreset.TryGet("unknown", out _), "TryGet rejects unknown style");

        // curtain-203.json — это тюль (tulle)
        Near(profile.TintContract.X, tulle.TintRgb.X, "tulle tint R matches curtain-203");
        Near(profile.TintContract.Y, tulle.TintRgb.Y, "tulle tint G matches curtain-203");
        Near(profile.TintContract.Z, tulle.TintRgb.Z, "tulle tint B matches curtain-203");
        Near(profile.pleatFrequencyRadians, tulle.PleatFrequencyRadians, "tulle pleats match curtain-203");
        Near(profile.pleatDepthMeters, tulle.PleatDepthMeters, "tulle depth matches curtain-203");
        Near(profile.sheerness, tulle.Sheerness, "tulle sheerness matches curtain-203");
        Near(profile.windStrength, tulle.WindStrength, "tulle wind matches curtain-203");
        Require(profile.castShadows == tulle.CastShadows, "tulle castShadows matches curtain-203");

        Require(heavy.CastShadows && drape.CastShadows && !tulle.CastShadows, "only tulle disables shadow casting");
    }

    private static void CheckTearSpec()
    {
        var winPos = new Vec3(-6.17f, 6.12f, 13.81f);
        var winOut = new Vec3(0f, 0f, 1f);
        Vec3 origin = CurtainTearSpec.EmitOrigin(winPos, winOut);
        Vec3 dir = CurtainTearSpec.TearDirection(winOut);
        Vec3 ext = CurtainTearSpec.EmissionExtents(1.62f, 1.94f);

        Near(origin.Z, 13.81f - 0.4f, "EmitOrigin shifts inward by 0.4m");
        Near(dir.Z, -1f, "TearDirection points opposite to windowOut");
        Near(ext.X, 1.62f * 0.4f, "EmissionExtents.X");
        Near(ext.Y, 1.94f * 0.45f, "EmissionExtents.Y");
        Near(ext.Z, 0.1f, "EmissionExtents.Z");
    }

    private static void CheckGodotParity()
    {
        string root = FindRepoRoot();
        Require(root != null, "repo root with scripts/school found for GDScript parity");
        string furnish = File.ReadAllText(Path.Combine(root, "tests", "reference", "scripts", "school", "furnish.gd.txt"));
        string school = File.ReadAllText(Path.Combine(root, "tests", "reference", "scripts", "school", "school.gd.txt"));

        // furnish.gd: tints, pleats, depth, sheer, wind
        Require(furnish.Contains("\"heavy\": Color(0.55, 0.16, 0.12)"), "furnish.gd heavy tint");
        Require(furnish.Contains("\"tulle\": Color(0.93, 0.92, 0.86)"), "furnish.gd tulle tint");
        Require(furnish.Contains("\"drape\": Color(0.75, 0.55, 0.25)"), "furnish.gd drape tint");
        Require(furnish.Contains("30.0 if style != \"tulle\" else 60.0"), "furnish.gd pleats");
        Require(furnish.Contains("0.04 if style != \"tulle\" else 0.015"), "furnish.gd depth");
        Require(furnish.Contains("0.0 if style != \"tulle\" else 0.6"), "furnish.gd sheer");
        Require(furnish.Contains("0.4 if style == \"heavy\" else 0.7"), "furnish.gd wind");

        // school.gd: tear_curtains
        Require(Regex.IsMatch(school, @"0\.0,\s*1\.0,\s*0\.45"), "school.gd tear tween 0.45s");
        Require(Regex.IsMatch(school, @"ps\.amount\s*=\s*22;\s*ps\.lifetime\s*=\s*2\.6;\s*ps\.explosiveness\s*=\s*0\.9"), "school.gd scrap amount/lifetime/explosiveness");
        Require(Regex.IsMatch(school, @"ps\.spread\s*=\s*50;\s*ps\.initial_velocity_min\s*=\s*1\.0;\s*ps\.initial_velocity_max\s*=\s*4\.5"), "school.gd scrap spread/velocity");
        Require(Regex.IsMatch(school, @"ps\.gravity\s*=\s*Vector3\(0,\s*-1\.6,\s*0\)"), "school.gd scrap gravity -1.6");
        Require(Regex.IsMatch(school, @"q\.size\s*=\s*Vector2\(0\.11,\s*0\.17\)"), "school.gd scrap quad 0.11x0.17");
        Require(Regex.IsMatch(school, @"win\.pos\s*-\s*\(win\.out as Vector3\)\s*\*\s*0\.4"), "school.gd scrap emit offset 0.4m");
        Require(Regex.IsMatch(school, @"create_timer\(3\.2\)"), "school.gd scrap cleanup 3.2s");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        for (int i = 0; i < 12 && dir != null; i++, dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "tests", "reference", "scripts", "school", "furnish.gd.txt")))
                return dir.FullName;
        }
        return null;
    }
}
