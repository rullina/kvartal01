using System;

namespace Kvartal.Crowd
{
    /// <summary>Покачивание головы сидящего: порт _sample из audience.gd по дорожкам gestures.gd.</summary>
    public static class Gestures
    {
        public static int TrackCount { get { return GestureTracks.Tracks.Length; } }

        /// <summary>Дорожка гостя с номером n: Motions.TRACKS[n % размер].</summary>
        public static double[][] TrackFor(int n) { return GestureTracks.Tracks[n % GestureTracks.Tracks.Length]; }

        /// <summary>Рыскание и тангаж головы в радианах в момент elapsed (дорожка идёт по кругу).</summary>
        public static V2 Sample(double[][] track, double elapsed)
        {
            double now = elapsed % track[track.Length - 1][0];
            for (int i = 1; i < track.Length; i++)
            {
                double[] b = track[i];
                if (b[0] < now)
                    continue;
                double[] a = track[i - 1];
                float amount = (float)GdMath.Smoothstep(a[0], b[0], now);
                var from = new V2((float)a[1], (float)a[2]);
                var to = new V2((float)b[1], (float)b[2]);
                V2 v = from.Lerp(to, amount);
                float k = (float)(Math.PI / 180.0);
                return new V2(v.X * k, v.Y * k);
            }
            return new V2(0f, 0f);
        }
    }
}
