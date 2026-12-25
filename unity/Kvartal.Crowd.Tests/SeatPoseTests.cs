using System;
using Kvartal.Contracts;
using System.Collections.Generic;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    public class SeatPoseTests
    {
        static Dictionary<string, RestBone> Rest(string model)
        {
            var d = new Dictionary<string, RestBone>();
            foreach (var b in V.Crowd.GetProperty("rests").GetProperty(model).EnumerateObject())
                d[b.Name] = new RestBone { Parent = b.Value.GetProperty("parent").GetString(), Origin = V.Vec(b.Value.GetProperty("origin")), Rot = V.Q(b.Value.GetProperty("rot")) };
            return d;
        }

        [Fact]
        public void SeatedPoseMatchesGodot()
        {
            int people = 0, bones = 0;
            foreach (string mode in new[] { "seat_prologue", "seat_free" })
            {
                bool free = mode == "seat_free";
                foreach (var p in V.Crowd.GetProperty(mode).EnumerateArray())
                {
                    int n = p.GetProperty("n").GetInt32();
                    string model = p.GetProperty("model").GetString();
                    double stature = p.GetProperty("stature").GetDouble();
                    var chair = V.Vec(p.GetProperty("chair"));
                    var rest = Rest(model);
                    double originY = p.GetProperty("sk_origin")[1].GetDouble();
                    var pose = SeatPose.Compute(rest, n, AudienceData.Lean(n), free, chair.Y, stature, originY);
                    foreach (string bone in SeatPose.Bones)
                    {
                        V.NearQSign(p.GetProperty("rot").GetProperty(bone), pose[bone], mode + " " + n + " " + bone, 2e-4);
                        bones++;
                    }
                    people++;
                }
            }
            Assert.Equal(14, people);
            Assert.Equal(14 * 12, bones);
        }

        [Fact]
        public void SkeletonOriginMatchesGodot()
        {
            foreach (string mode in new[] { "seat_prologue", "seat_free" })
            {
                bool free = mode == "seat_free";
                foreach (var p in V.Crowd.GetProperty(mode).EnumerateArray())
                {
                    int n = p.GetProperty("n").GetInt32();
                    var rest = Rest(p.GetProperty("model").GetString());
                    // Model rotation from the skeleton matrix, with X axis = (cos, 0, −sin) · scale.
                    var sx = p.GetProperty("sk_x");
                    double yaw = Math.Atan2(-sx[2].GetDouble(), sx[0].GetDouble());
                    Vec3 origin = SeatPose.SkeletonOrigin(V.Vec(p.GetProperty("chair")), free, p.GetProperty("stature").GetDouble(), yaw, rest["Pelvis"].Origin);
                    V.NearVec(p.GetProperty("sk_origin"), new Vec3(origin.X, origin.Y, origin.Z), mode + " " + n + " skeleton origin", 2e-4);
                }
            }
        }

        [Fact]
        public void FreeRoamHandsFollowTableHeight()
        {
            // A higher table raises the hand. The sine of the forearm elevation angle increases with chair height.
            var rest = Rest("Male_Adult_01");
            var low = SeatPose.Compute(rest, 1, 0.08, true, 4.35, 0.73, 4.2);
            var high = SeatPose.Compute(rest, 1, 0.08, true, 4.95, 0.73, 4.2);
            Assert.NotEqual(low["L Forearm"].Y, high["L Forearm"].Y);
            var flat = SeatPose.Compute(rest, 1, 0.08, false, 4.35, 1.0, 4.2);
            var flat2 = SeatPose.Compute(rest, 1, 0.08, false, 4.95, 1.0, 4.2);
            Assert.Equal(flat["L Forearm"].Y, flat2["L Forearm"].Y);   // Table height has no effect in Niva mode.
        }
    }
}
