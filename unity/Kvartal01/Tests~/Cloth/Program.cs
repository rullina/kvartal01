using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using Kvartal.Cloth;

static void Require(bool condition, string subject)
{
    if (!condition)
        throw new InvalidDataException(subject);
}

static void Near(float actual, float expected, string subject)
{
    Require(MathF.Abs(actual - expected) <= 0.00001f, $"{subject}: {actual} != {expected}");
}

var loadOptions = new JsonSerializerOptions
{
    IncludeFields = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
};
var profileFile = Path.Combine(AppContext.BaseDirectory, "curtain-203.json");
var profileJson = File.ReadAllText(profileFile);
var profile = JsonSerializer.Deserialize<CurtainProfile>(profileJson, loadOptions);
Require(profile.version == 1 && profile.id == "room203-south-west-tulle", "west window profile");

using var reference = JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "slice.json")));
var slice = reference.RootElement;
var opening = slice.GetProperty("holes").EnumerateArray()
    .Where(hole => hole.GetProperty("tag").GetString() == "South")
    .OrderBy(hole => hole.GetProperty("pos")[0].GetSingle()).First();
var panel = slice.GetProperty("draws").EnumerateArray()
    .Where(draw => draw.GetProperty("tag").GetString() == "tulle")
    .OrderBy(draw => draw.GetProperty("pose")[0].GetSingle()).First();
var pose = panel.GetProperty("pose");
var material = slice.GetProperty("materials")[panel.GetProperty("mat").GetInt32()];
var mesh = slice.GetProperty("meshes")[panel.GetProperty("mesh").GetInt32()];

Require(profile.windowCenterGodotMeters.Length == 3, "window coordinates");
Require(profile.panelCenterGodotMeters.Length == 3, "cloth coordinates");
Require(profile.tintRgb.Length == 3, "cloth color");
for (var axis = 0; axis < 3; axis++)
{
    Near(profile.windowCenterGodotMeters[axis], opening.GetProperty("pos")[axis].GetSingle(), "window position");
    Near(profile.panelCenterGodotMeters[axis], pose[axis].GetSingle(), "cloth position");
    Near(profile.tintRgb[axis], material.GetProperty("tint")[axis].GetSingle(), "color");
}
Near(profile.windowWidthMeters, opening.GetProperty("width").GetSingle(), "window width");
Near(profile.windowHeightMeters, opening.GetProperty("height").GetSingle(), "window height");
Near(profile.widthMeters, pose[3].GetSingle(), "cloth width");
Near(profile.heightMeters, pose[7].GetSingle(), "cloth height");
Require(profile.verticesAcross == 26 && profile.verticesDown == 12, "grid size (24 and 10 PlaneMesh subdivisions)");
Require(profile.verticesAcross * profile.verticesDown == mesh.GetProperty("vertices").GetInt32(), "vertex count");
Require(6 * (profile.verticesAcross - 1) * (profile.verticesDown - 1) == mesh.GetProperty("indices").GetInt32(), "index count");
Near(profile.pleatFrequencyRadians, material.GetProperty("pleats").GetSingle(), "pleat frequency");
Near(profile.pleatDepthMeters, material.GetProperty("depth").GetSingle(), "pleat depth");
Near(profile.sheerness, material.GetProperty("sheer").GetSingle(), "sheerness");
Near(profile.phase01, panel.GetProperty("custom")[0].GetSingle(), "initial phase");
Near(profile.windStrength, panel.GetProperty("custom")[1].GetSingle(), "wind factor");
using var profileDocument = JsonDocument.Parse(profileJson);
Require(profile.pinTopEdge && profile.doubleSided && !profileDocument.RootElement.GetProperty("castShadows").GetBoolean(), "suspension, double-sided rendering and shadows");

IClothProvider[] providers = { new ClothProviderStub(), new ObiProviderStub(), new MagicaProviderStub() };
Require(providers.Select(provider => provider.Backend).OrderBy(backend => backend)
    .SequenceEqual(Enum.GetValues<ClothBackend>()), "one stub per provider");
foreach (var provider in providers)
{
    Require(!provider.TryCreate(profile, out var instance) && instance == null, $"stub result for {provider.Backend}");
}

int contractChecks = ContractTests.Run(profile);
Console.WriteLine($"Curtain 203 matches the Godot export. All three stubs and contract checks passed (checks={contractChecks}).");
