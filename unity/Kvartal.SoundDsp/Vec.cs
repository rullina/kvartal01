namespace Kvartal.SoundDsp
{
    // This module uses Kvartal.Contracts.Vec3 after removal of the duplicate Vec3.

    /// <summary>Godot Vector4 for four road surfaces, with an indexer and float32 storage.</summary>
    public struct Vec4
    {
        public float X, Y, Z, W;
        public Vec4(float x, float y, float z, float w) { X = x; Y = y; Z = z; W = w; }

        public float this[int i]
        {
            get
            {
                switch (i)
                {
                    case 0: return X;
                    case 1: return Y;
                    case 2: return Z;
                    default: return W;
                }
            }
            set
            {
                switch (i)
                {
                    case 0: X = value; break;
                    case 1: Y = value; break;
                    case 2: Z = value; break;
                    default: W = value; break;
                }
            }
        }
    }
}
