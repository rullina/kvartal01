using System;

namespace Kvartal.Cloth
{
    public sealed class ClothProviderStub : IClothProvider
    {
        public ClothBackend Backend => ClothBackend.Cloth;

        public bool TryCreate(CurtainProfile profile, out IDisposable instance)
        {
            instance = null;
            return false;
        }
    }

    public sealed class ObiProviderStub : IClothProvider
    {
        public ClothBackend Backend => ClothBackend.Obi;

        public bool TryCreate(CurtainProfile profile, out IDisposable instance)
        {
            instance = null;
            return false;
        }
    }

    public sealed class MagicaProviderStub : IClothProvider
    {
        public ClothBackend Backend => ClothBackend.Magica;

        public bool TryCreate(CurtainProfile profile, out IDisposable instance)
        {
            instance = null;
            return false;
        }
    }
}
