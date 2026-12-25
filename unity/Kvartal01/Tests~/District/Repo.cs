using System;
using System.IO;
using System.Text.Json;

namespace Kvartal.World.District.Tests
{
    /// <summary>Файлы репозитория: корень ищем вверх от папки тестов по Unity ProjectVersion.txt.</summary>
    static class Repo
    {
        static string root;

        public static string Root
        {
            get
            {
                if (root != null) return root;
                var dir = new DirectoryInfo(AppContext.BaseDirectory);
                while (dir != null && !File.Exists(Path.Combine(dir.FullName, "unity", "Kvartal01", "ProjectSettings", "ProjectVersion.txt"))) dir = dir.Parent;
                if (dir == null) throw new InvalidOperationException("Не найден корень репозитория (Unity ProjectVersion.txt)");
                return root = dir.FullName;
            }
        }

        public static string Read(string rel) => File.ReadAllText(Path.Combine(Root, rel));

        public const string DataJson = "unity/Kvartal01/Assets/Kvartal/World/District/Data/district_data.json";
        public const string BlocksGd = "tests/reference/scripts/district/blocks_data.gd.txt";
        public const string ColorsGd = "tests/reference/scripts/district/house_colors.gd.txt";

        public const string GeometryJson = "unity/Kvartal01/Assets/Kvartal/World/District/Data/district_geometry.json";
        static JsonDocument geo;
        /// <summary>Эталон геометрии (tools/unity-export/district/export_geometry.gd).</summary>
        public static JsonElement Geometry => (geo ??= JsonDocument.Parse(Read(GeometryJson))).RootElement;

        static JsonDocument doc;
        /// <summary>Выгрузка из Godot (tools/unity-export/district/export_district.gd).</summary>
        public static JsonElement Golden => (doc ??= JsonDocument.Parse(Read(DataJson))).RootElement;
    }
}
