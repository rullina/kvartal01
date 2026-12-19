using System;
using Kvartal.Contracts;
using System.Collections.Generic;

namespace Kvartal.Crowd
{
    /// <summary>Поза покоя кости модели (Skeleton3D.get_bone_global_rest): начало и поворот в пространстве скелета.</summary>
    public sealed class RestBone
    {
        public string Parent;
        public Vec3 Origin;
        public Quat Rot;
    }

    /// <summary>
    /// Поза «сидит на стуле» (_fill в audience.gd): бёдра вперёд, голени вниз, руки на колени или на стол.
    /// Каждая кость поворачивается так, чтобы её отрезок к потомку смотрел в заданную сторону: глобальный поворот
    /// кости = (кратчайший поворот от отрезка покоя к цели) * (поворот покоя). Родитель при этом сокращается, поэтому
    /// порядок обхода важен только для положения локтя в расчёте высоты стола.
    /// </summary>
    public static class SeatPose
    {
        public static readonly string[] Bones =
        {
            "L Thigh", "L Calf", "L Foot", "L UpperArm", "L Forearm", "L Hand",
            "R Thigh", "R Calf", "R Foot", "R UpperArm", "R Forearm", "R Hand",
        };

        /// <param name="rest">кости покоя по именам без префикса «Bip01 »: Pelvis, L/R Thigh, Calf, Foot, UpperArm, Forearm, Hand, Finger2</param>
        /// <param name="n">номер гостя (разброс стоп)</param>
        /// <param name="lean">наклон гостя (AudienceData.Lean)</param>
        /// <param name="shortCast">свободная игра: кисти подводятся к столешнице</param>
        /// <param name="chairY">высота стула (p.y)</param>
        /// <param name="stature">масштаб модели</param>
        /// <param name="skeletonOriginY">мировая высота начала скелета</param>
        /// <returns>глобальные повороты костей в пространстве скелета (ключи как в Bones)</returns>
        public static Dictionary<string, Quat> Compute(IDictionary<string, RestBone> rest, int n, double lean, bool shortCast,
            double chairY, double stature, double skeletonOriginY)
        {
            var result = new Dictionary<string, Quat>();
            foreach (string side in new[] { "L", "R" })
            {
                double sign = side == "L" ? 1.0 : -1.0;
                Align(rest, result, side + " Thigh", side + " Calf", GdMath.Vec(sign * 0.078, -0.12, 1.0));
                Align(rest, result, side + " Calf", side + " Foot", GdMath.Vec(0.0, -1.0, 0.07 + 0.14 * Math.Sin(n)));
                result[side + " Foot"] = rest[side + " Foot"].Rot;     // _orient(Foot, Basis.IDENTITY)
                Align(rest, result, side + " UpperArm", side + " Forearm", GdMath.Vec(0.055 * sign, -0.89, 0.47 + lean));
                var forearm = GdMath.Vec(-sign * (0.32 + lean), 0.12, 0.95);
                if (shortCast)
                {
                    // кисть у столешницы: высота локтя после поворота плеча, длина предплечья в мире
                    Vec3 elbow = PosedOrigin(rest, result, side + " UpperArm", side + " Forearm");
                    Vec3 hand = rest[side + " Hand"].Origin - rest[side + " Forearm"].Origin;
                    float reach = (float)(hand.Length * stature);
                    float elbowY = (float)(skeletonOriginY + stature * elbow.Y);
                    double sine = GdMath.Clampf((chairY + 0.806 - elbowY) / reach, -0.85, 0.85);
                    float planar = new V2(forearm.X, forearm.Z).Length();
                    forearm = GdMath.Vec(forearm.X, (float)(planar * sine / Math.Sqrt(1.0 - sine * sine)), forearm.Z);
                }
                Align(rest, result, side + " Forearm", side + " Hand", forearm);
                Align(rest, result, side + " Hand", side + " Finger2", GdMath.Vec(-sign * 0.41, -0.05, 1.0));
            }
            return result;
        }

        /// <summary>Начало скелета в мире: сиденье + смещение, таз ровно над сиденьем (model.global_position в _fill).</summary>
        public static Vec3 SkeletonOrigin(Vec3 chair, bool shortCast, double stature, double modelYaw, Vec3 hipRest)
        {
            double seatHeight = AudienceData.SeatHeight(stature);
            double offsetX = AudienceData.SeatOffsetX(shortCast);
            float c = (float)Math.Cos(modelYaw), s = (float)Math.Sin(modelYaw);
            float k = (float)stature;
            // Basis(Y, yaw) * scale * hip
            var m = GdMath.Vec(k * (c * hipRest.X + s * hipRest.Z), k * hipRest.Y, k * (-s * hipRest.X + c * hipRest.Z));
            return GdMath.Vec(chair.X + offsetX - m.X, chair.Y + seatHeight - m.Y, chair.Z - m.Z);
        }

        static void Align(IDictionary<string, RestBone> rest, Dictionary<string, Quat> result, string bone, string child, Vec3 target)
        {
            Vec3 dir = rest[child].Origin - rest[bone].Origin;
            Quat change = Quat.FromTo(dir.Normalized(), target.Normalized());
            result[bone] = change * rest[bone].Rot;
        }

        /// <summary>Начало дочерней кости после поворота родителя (родитель стоит на месте покоя).</summary>
        static Vec3 PosedOrigin(IDictionary<string, RestBone> rest, Dictionary<string, Quat> result, string parent, string child)
        {
            Vec3 local = rest[parent].Rot.Inverse().Rotate(rest[child].Origin - rest[parent].Origin);
            return rest[parent].Origin + result[parent].Rotate(local);
        }
    }
}
