using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Crowd
{
    /// <summary>Intro room door and lane (ROOMS in audience.gd). Door x, corridor z in front of it and stairs x.</summary>
    public readonly struct RoomLane
    {
        public readonly double DoorX, LaneZ, StairsX;
        public RoomLane(double doorX, double laneZ, double stairsX) { DoorX = doorX; LaneZ = laneZ; StairsX = stairsX; }
    }

    /// <summary>Stand and exit times for a guest following a curve in Niva mode without short_cast.</summary>
    public readonly struct EvacTime
    {
        public readonly double Leave, Rise;
        public EvacTime(double leave, double rise) { Leave = leave; Rise = rise; }
    }

    /// <summary>Crowd rules and tables from scripts/arrival/audience.gd for seating, height and escape routes.</summary>
    public static class AudienceData
    {
        public const double Pace = 3.26;
        public const double SeatTop = 0.4625;
        public const double RoomGap = 0.78;
        public const double FloorGap = 1.45;
        public const double Floor1 = 0.6, Floor2 = 4.35;

        public static readonly string[] Variants =
        {
            "Male_Adult_01", "Male_Adult_03", "Male_Adult_04", "Male_Adult_06", "Male_Adult_07",
            "Male_Adult_08", "Male_Adult_09", "Male_Adult_10", "Male_Adult_12", "Male_Adult_13", "Male_Adult_18",
            "Female_Adult_01", "Female_Adult_02", "Female_Adult_04", "Female_Adult_07", "Female_Adult_13", "Female_Adult_17",
        };

        public static readonly string[] YoungAdults =
        {
            "Male_Adult_01", "Female_Adult_04", "Male_Adult_10", "Female_Adult_01",
            "Male_Adult_06", "Female_Adult_13", "Male_Adult_12", "Female_Adult_07",
            "Male_Adult_09", "Female_Adult_17",
        };

        /// <summary>ROOMS lists Niva intro rooms.</summary>
        public static readonly Dictionary<string, RoomLane> Lanes = new Dictionary<string, RoomLane>
        {
            { "201", new RoomLane(-19.6, 3.52, 8.70) },
            { "202", new RoomLane(-9.1, 4.23, 8.31) },
            { "203", new RoomLane(1.5, 5.01, 7.93) },
        };

        /// <summary>DOORS lists door x coordinates for free-roam rooms in declaration order.</summary>
        public static readonly string[] DoorCodes = { "101", "102", "103", "201", "202", "203", "204", "Учительская" };

        public static double DoorX(string code)
        {
            switch (code)
            {
                case "101": return -19.6;
                case "102": return -9.1;
                case "103": return 1.5;
                case "201": return -19.6;
                case "202": return -9.1;
                case "203": return 1.5;
                case "204": return 12.4;
                case "Учительская": return 4.3;
            }
            throw new ArgumentException("No door for " + code);
        }

        /// <summary>Follow build() order. Fill the main room, then the remaining ROOMS, then other rooms in free roam.</summary>
        public static string[] FillOrder(string principal, bool shortCast)
        {
            var list = new List<string> { principal };
            foreach (string code in new[] { "201", "202", "203" })
                if (code != principal)
                    list.Add(code);
            if (shortCast)
                list.AddRange(new[] { "101", "102", "103", "204", "Учительская" });
            return list.ToArray();
        }

        public static int ShorterIndex(int index) { return index - (int)Math.Floor((index + 4) / 10.0); }

        /// <summary>Every tenth guest has normal height. The rest use 11 values from 0.70 to 0.80.</summary>
        public static double GuestScale(int index)
        {
            if (index % 10 == 5)
                return 1.0;
            int rank = ShorterIndex(index);
            return (70 + (rank * 7 + 3) % 11) / 100.0;
        }

        /// <summary>Model name for guest n.</summary>
        public static string VariantFor(int n, bool shortCast)
        {
            int variantIndex = n == 2 ? 4 : (n == 4 ? 2 : n);
            string id = Variants[(variantIndex * 7 + 3) % Variants.Length];
            double stature = shortCast ? GuestScale(n) : 1.0;
            if (stature < 1.0)
                id = YoungAdults[ShorterIndex(n) % YoungAdults.Length];
            return id;
        }

        public static bool IsFemale(string variant) { return variant.StartsWith("Female", StringComparison.Ordinal); }

        public static double Delay(int n) { return 0.11 + (0.61 * n) % 1.45; }
        public static double Phase(int n) { return n * 4.743; }
        public static double Lean(int n) { return 0.065 + 0.048 * Math.Sin(n * 3.81); }
        /// <summary>Seconds from the room alarm until the guest jumps up.</summary>
        public static double AlertDelay(int n) { return 0.03 + Delay(n) * 0.42; }

        /// <summary>Pelvis height above the chair is 0.554 at scale 1.0 and closer to SeatTop for shorter guests.</summary>
        public static double SeatHeight(double stature) { return SeatTop + (0.554 - SeatTop) * stature; }
        public static double SeatOffsetX(bool shortCast) { return shortCast ? -0.022 : 0.017; }

        /// <summary>Seated rotation.y faces the board with an offset from chair rotation. Room 204 and the staff room have special rules.</summary>
        public static float ModelYaw(string code, double chairYaw, float px, float pz, RectXZ rect)
        {
            double yaw = -Math.PI / 2 + chairYaw * 0.6;
            if (code == "204")
                yaw = pz < rect.CenterZ ? Math.PI : 0.0;
            if (code == "Учительская")
                yaw = px < rect.CenterX ? Math.PI / 2 : -Math.PI / 2;
            return (float)yaw;
        }

        /// <summary>Free-roam escape route to the stairs (_escape) via the aisle, door and corridor.</summary>
        public static Vec3[] Escape(string code, RectXZ rect, Vec3 p, int index)
        {
            var path = new List<Vec3>();
            double door = DoorX(code);
            double z = rect.Z;
            double y = p.Y;
            if (code == "204")
            {
                double aisle = z + 2.12;
                if (p.Z > rect.CenterZ)
                {
                    path.Add(GdMath.Vec(p.X, y, rect.EndZ - 2.74));
                    double around = p.X < 13.1 ? 11.91 : Math.Max(14.55, p.X);
                    path.Add(GdMath.Vec(around, y, rect.EndZ - 2.74));
                    path.Add(GdMath.Vec(around, y, aisle + 0.38));
                }
                else
                {
                    path.Add(GdMath.Vec(p.X, y, aisle));
                }
                path.Add(GdMath.Vec(door, y, aisle));
            }
            else if (code == "Учительская")
            {
                double x = rect.CenterX + GdMath.Signf((double)p.X - (double)rect.CenterX) * 1.01;
                path.Add(GdMath.Vec(x, y, p.Z));
                path.Add(GdMath.Vec(x, y, z + 0.59));
            }
            else
            {
                double mid = rect.CenterZ;
                double aisle = z + 0.48;
                if (p.Z > z + 1.45)
                    aisle = (z + 1.45 + mid) * 0.5;
                if (p.Z > mid)
                    aisle = (mid + rect.EndZ - 1.7) * 0.5;
                if (p.Z > rect.EndZ - 1.7)
                    aisle = rect.EndZ - 0.57;
                double rear = rect.EndX - 0.97;
                path.Add(GdMath.Vec(p.X + 0.05, y, aisle));
                path.Add(GdMath.Vec(rear, y, aisle));
                path.Add(GdMath.Vec(rear, y, z + 0.54));
            }
            path.Add(GdMath.Vec(door, y, z + 0.37));
            path.Add(GdMath.Vec(door, y, z - 0.65));
            double lane = z - 1.18 - 0.38 * (index % 4);
            path.Add(GdMath.Vec(door, y, lane));
            double end = code.StartsWith("1", StringComparison.Ordinal) ? 8.8 : (door < -5.0 ? -23.0 : 18.2);
            path.Add(GdMath.Vec(end + 0.39 * (index % 7), y, lane));
            return path.ToArray();
        }

        /// <summary>
        /// In Niva mode, assign exit slots by path length to the door (to_door), nearest first.
        /// Return the schedule in input order.
        /// </summary>
        public static EvacTime[] Schedule(int roomNumber, IList<int> ns, IList<double> toDoor)
        {
            int count = ns.Count;
            var order = new int[count];
            for (int i = 0; i < count; i++)
                order[i] = i;
            Array.Sort(order, (a, b) =>
            {
                int c = toDoor[a].CompareTo(toDoor[b]);
                return c != 0 ? c : a.CompareTo(b);
            });
            var result = new EvacTime[count];
            double slot = 1.24 + 0.09 * (roomNumber - 201);
            foreach (int i in order)
            {
                double travel = toDoor[i] / Pace;
                slot = Math.Max(slot, 0.75 + travel);
                double leave = slot - travel;
                double rise = Math.Min(leave - 0.51, 0.105 + Delay(ns[i]) * 0.81);
                result[i] = new EvacTime(leave, rise);
                slot += 0.253 + 0.019 * Math.Cos(Phase(ns[i]));
            }
            return result;
        }
    }
}
