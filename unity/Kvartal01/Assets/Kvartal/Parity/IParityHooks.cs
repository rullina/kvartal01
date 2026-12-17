using System.Collections;

namespace Kvartal.Parity
{
    /// <summary>
    /// То, что мир Unity даёт стенду: время суток и подготовку сцены точки (свет в школе, двери, огонь, вертолёт).
    /// Реализует MonoBehaviour в сцене (U-21 — SetTimeOfDay, U-22/U-24/U-25/U-53 — Prep). Пока интерфейса в мире нет,
    /// раннер снимает кадр как есть и пишет в metrics.json, что не повторил. Когда появится Kvartal.Contracts (U-00),
    /// интерфейс стоит перенести туда.
    /// </summary>
    public interface IParityHooks
    {
        /// <summary>sky.set_time(k) из Godot: 0 … 1, небо на время снимка заморожено.</summary>
        void SetTimeOfDay(float k);

        /// <summary>Подготовка точки по prep.id из points.json; true — сцена подготовлена. Корутина может ждать кадры.</summary>
        IEnumerator Prep(ParityPoint point, System.Action<bool> done);
    }
}
