namespace Kvartal.SoundDsp
{
    /// <summary>Vector3 Godot: компоненты float32, как в Godot, чтобы числа совпадали.</summary>
    public readonly struct Vec3
    {
        public readonly float X, Y, Z;
        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);
    }

    /// <summary>Vector4 Godot (четыре покрытия дороги): индексатор и float32-хранение.</summary>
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
