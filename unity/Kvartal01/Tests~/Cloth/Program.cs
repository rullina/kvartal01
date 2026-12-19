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
Require(profile.version == 1 && profile.id == "room203-south-west-tulle", "Профиль западного окна");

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

Require(profile.windowCenterGodotMeters.Length == 3, "Координаты окна");
Require(profile.panelCenterGodotMeters.Length == 3, "Координаты ткани");
Require(profile.tintRgb.Length == 3, "Цвет ткани");
for (var axis = 0; axis < 3; axis++)
{
    Near(profile.windowCenterGodotMeters[axis], opening.GetProperty("pos")[axis].GetSingle(), "Положение окна");
    Near(profile.panelCenterGodotMeters[axis], pose[axis].GetSingle(), "Положение ткани");
    Near(profile.tintRgb[axis], material.GetProperty("tint")[axis].GetSingle(), "Цвет");
}
Near(profile.windowWidthMeters, opening.GetProperty("width").GetSingle(), "Ширина окна");
Near(profile.windowHeightMeters, opening.GetProperty("height").GetSingle(), "Высота окна");
Near(profile.widthMeters, pose[3].GetSingle(), "Ширина ткани");
Near(profile.heightMeters, pose[7].GetSingle(), "Высота ткани");
Require(profile.verticesAcross == 26 && profile.verticesDown == 12, "Размер сетки (24 и 10 подразделений PlaneMesh)");
Require(profile.verticesAcross * profile.verticesDown == mesh.GetProperty("vertices").GetInt32(), "Число вершин");
Require(6 * (profile.verticesAcross - 1) * (profile.verticesDown - 1) == mesh.GetProperty("indices").GetInt32(), "Число индексов");
Near(profile.pleatFrequencyRadians, material.GetProperty("pleats").GetSingle(), "Частота складок");
Near(profile.pleatDepthMeters, material.GetProperty("depth").GetSingle(), "Глубина складок");
Near(profile.sheerness, material.GetProperty("sheer").GetSingle(), "Прозрачность");
Near(profile.phase01, panel.GetProperty("custom")[0].GetSingle(), "Начальная фаза");
Near(profile.windStrength, panel.GetProperty("custom")[1].GetSingle(), "Коэффициент ветра");
using var profileDocument = JsonDocument.Parse(profileJson);
Require(profile.pinTopEdge && profile.doubleSided && !profileDocument.RootElement.GetProperty("castShadows").GetBoolean(), "Подвес, две стороны, тени");

IClothProvider[] providers = { new ClothProviderStub(), new ObiProviderStub(), new MagicaProviderStub() };
Require(providers.Select(provider => provider.Backend).OrderBy(backend => backend)
    .SequenceEqual(Enum.GetValues<ClothBackend>()), "Каждый поставщик представлен одной заглушкой");
foreach (var provider in providers)
{
    Require(!provider.TryCreate(profile, out var instance) && instance == null, $"Результат заглушки {provider.Backend}");
}

int contractChecks = ContractTests.Run(profile);
Console.WriteLine($"Штора 203 совпадает с выгрузкой Godot. Три заглушки и контрактные проверки (checks={contractChecks}) пройдены.");
