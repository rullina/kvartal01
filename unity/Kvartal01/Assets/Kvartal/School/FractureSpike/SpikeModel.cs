// Общая модель пробы разрушения (U-23c, замер S1 из docs/unity/physics-cloth.md): сценарии, результат, реестр поставщиков.
// Не зависит от RayFire: код пробы на RayFire лежит в отдельной сборке за флагом KVARTAL_RAYFIRE (School/FractureSpikeRayFire).
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.School.Fracture.Spike
{
    /// <summary>Размеры и параметры сцен пробы. Одни и те же числа берут оба поставщика, чтобы сравнение было честным.</summary>
    public static class SpikeGeometry
    {
        // Стена: наружная кирпичная, 5 x 3 x 0,4 м. Ячейка 0,5 м даёт 10 x 6 = 60 ячеек, как «60 кусков» в S1.
        public const float WallLength = 5f, WallHeight = 3f, WallThickness = 0.4f;
        public const int WallPieces = 60;
        // Окно кабинета 203: проём 1,62 x 1,94 м (docs/unity/physics-cloth.md), стекло 2 см. Число осколков RayFire подобрано мной.
        public const float WindowWidth = 1.62f, WindowHeight = 1.94f, WindowThickness = 0.02f, WindowSillY = 0.9f;
        public const int WindowPieces = 40;
        // Взрыв и выстрелы: радиус, сила и шаг подобраны мной (не из игры), одинаковы у обоих поставщиков.
        public const float BlastRadius = 2.5f, BlastPower = 1f;
        public const int ShotCount = 12, ShotEveryFrames = 5;
        public const string ShotSource = "rifle";
        /// <summary>Центр стены в осях Unity: ось X вдоль стены, Z к камере (камера стоит на -Z).</summary>
        public static Vector3 WallCenter => new Vector3(WallLength * 0.5f, WallHeight * 0.5f, 0f);
        public static Vector3 WindowCenter => new Vector3(WallLength * 0.5f, WindowSillY + WindowHeight * 0.5f, 0f);
        public static Vector3 CameraPosition => new Vector3(WallLength * 0.5f, 1.8f, -7f);
    }

    public static class SpikeScenarios
    {
        public const string WallBlast = "wall_blast";
        public const string WallShots = "wall_shots";
        public const string WindowShot = "window_shot";
        public static readonly string[] All = { WallBlast, WallShots, WindowShot };
    }

    /// <summary>Итог одного прогона (поставщик x сценарий x повтор). Поля публичные, чтобы читал и JsonUtility.</summary>
    [Serializable]
    public sealed class SpikeResult
    {
        public string provider = "";
        public string providerVersion = "";
        public string scenario = "";
        public string run = "";
        public bool ok;
        public string note = "";
        public int frames;
        public double frameMedianMs, frameP95Ms, frameP99Ms, frameMaxMs;
        public double triggerMs;            // сумма времени вызовов Step (синхронная стоимость выстрелов/взрыва в том кадре)
        public double physicsMedianMs;      // медиана Physics.Simulate по кадрам; -1, если счётчика нет (нужна Development Build)
        public double physicsP95Ms;
        public double gcBytesPerFrame;      // среднее выделение GC за кадр; -1, если счётчика нет
        public int bodiesBefore, bodiesPeak, bodiesAfter;
        public int fragmentsAfter;          // число кусков, которые сообщил поставщик
        public double settleSeconds;        // через сколько секунд после триггера число тел перестало расти (по замеру кадров)

        internal void Complete(string stepError, bool producedFragments)
        {
            note = stepError != null ? "ошибка в кадре сценария: " + stepError
                : producedFragments ? "" : "сценарий не создал осколков за окно замера";
            ok = note.Length == 0;
        }
    }

    /// <summary>Один сценарий (стена+взрыв, стена+выстрелы, окно+выстрел) одного поставщика.</summary>
    public interface ISpikeScenario
    {
        /// <summary>Строит объекты под root. dataDir: каталог с materials.json, glass.json, furniture.json (может быть null).</summary>
        void Build(Transform root, string dataDir);
        /// <summary>Вызывается каждый кадр окна замера, frame с нуля. true, если в этом кадре было действие (выстрел, взрыв): оно попадает в triggerMs.</summary>
        bool Step(int frame);
        /// <summary>Число динамических тел-обломков сейчас.</summary>
        int CountBodies();
        /// <summary>Число кусков, о которых сообщил поставщик (для RayFire число фрагментов, для своей нарезки число обломков).</summary>
        int CountFragments();
        void Cleanup();
    }

    /// <summary>Поставщик сценариев: «own» (наша нарезка) или «rayfire».</summary>
    public interface ISpikeScenarioSource
    {
        string ProviderId { get; }
        string Version { get; }
        /// <summary>null, если сценарий не поддерживается.</summary>
        ISpikeScenario Create(string scenarioId);
    }

    public static class SpikeRegistry
    {
        static readonly List<ISpikeScenarioSource> sources = new List<ISpikeScenarioSource>();
        public static IReadOnlyList<ISpikeScenarioSource> Sources => sources;

        public static void Register(ISpikeScenarioSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            for (int i = 0; i < sources.Count; i++)
                if (sources[i].ProviderId == source.ProviderId) { sources[i] = source; return; }
            sources.Add(source);
        }

        public static ISpikeScenarioSource Find(string providerId)
        {
            for (int i = 0; i < sources.Count; i++) if (sources[i].ProviderId == providerId) return sources[i];
            return null;
        }
    }
}
