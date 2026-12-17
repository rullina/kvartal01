#if UNITY_5_3_OR_NEWER
using System;
using UnityEngine;

namespace Kvartal.Contracts
{
    /// <summary>
    /// Перевод осей между Unity и ядром. Ядро считает в осях Godot (правая система, вперёд −Z), потому что
    /// тестовые векторы сняты там. Unity: левая система, вперёд +Z. Перевод — смена знака Z.
    /// Рыскание игрока: yawGodot = −(Euler Y в радианах), потому что направление вращения противоположное.
    /// </summary>
    public static class UnityAxes
    {
        public static Vec3 ToCore(Vector3 v) => new Vec3(v.x, v.y, -v.z);
        public static Vector3 ToUnity(Vec3 v) => new Vector3(v.X, v.Y, -v.Z);
        public static double YawToCore(float eulerYDegrees) => -eulerYDegrees * Math.PI / 180.0;
    }
}
#endif
