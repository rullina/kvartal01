using Kvartal.Contracts;

namespace Kvartal.Core.Ballistics
{
    /// <summary>Физика мира для пули: луч и положение игрока.</summary>
    public interface IBulletWorld
    {
        /// <summary>
        /// Первый коллайдер на отрезке from→to. Участвуют все слои, кроме капсул движения
        /// (CollisionLayers.MovementCapsule, слой 21 в Godot; маска LayerMasks.Bullet), триггеры тоже
        /// (в Godot collide_with_areas). При excludePlayer тело игрока в расчёт не берётся
        /// (свои пули его не задевают). Старт внутри коллайдера попадания не даёт.
        /// </summary>
        bool Raycast(Vec3 from, Vec3 to, bool excludePlayer, out RayHit hit);

        /// <summary>Положение ног игрока; false, если игрока в мире нет.</summary>
        bool TryGetPlayerPosition(out Vec3 position);
    }
}
