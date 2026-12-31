#if KVARTAL_ONE_MAP
using System;

namespace Kvartal.Game
{
    internal static class ArenaTable
    {
        internal static void Set(float[] values,int selected,float value)
        {
            if (selected==values.Length) Array.Fill(values,value);
            else values[selected]=value;
        }
    }
}
#endif
