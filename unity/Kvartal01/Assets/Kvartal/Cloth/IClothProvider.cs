using System;

namespace Kvartal.Cloth
{
    public enum ClothBackend { Cloth, Obi, Magica }

    public interface IClothProvider
    {
        ClothBackend Backend { get; }

        /// <summary>
        /// Пытается создать симуляцию по профилю. При успехе вызывающий освобождает instance.
        /// False и null означают, что поставщик недоступен или не поддерживает профиль.
        /// </summary>
        bool TryCreate(CurtainProfile profile, out IDisposable instance);
    }
}
