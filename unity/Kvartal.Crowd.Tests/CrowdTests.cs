using System;
using System.Collections.Generic;
using System.Linq;
using Kvartal.Contracts;
using Xunit;

namespace Kvartal.Crowd.Tests
{
    public class CrowdTests
    {
        [Fact]
        public void TracksMatchGodotAndAreWellFormed()
        {
            var tracks = V.Crowd.GetProperty("tracks");
            Assert.Equal(tracks.GetArrayLength(), GestureTracks.Tracks.Length);
            Assert.Equal(172, Gestures.TrackCount);
            int i = 0;
            foreach (var tr in tracks.EnumerateArray())
            {
                double[][] mine = GestureTracks.Tracks[i];
                Assert.Equal(tr.GetArrayLength(), mine.Length);
                Assert.Equal(7, mine.Length);
                for (int k = 0; k < mine.Length; k++)
                    for (int c = 0; c < 3; c++)
                        Assert.Equal(tr[k][c].GetDouble(), mine[k][c]);
                // Rest angles at the start and end are 0° and 6°. Times increase, and _sample loops at the last timestamp.
                Assert.Equal(0.0, mine[0][0]); Assert.Equal(0.0, mine[0][1]); Assert.Equal(6.0, mine[0][2]);
                Assert.Equal(0.0, mine[6][1]); Assert.Equal(6.0, mine[6][2]);
                for (int k = 1; k < mine.Length; k++)
                    Assert.True(mine[k][0] > mine[k - 1][0], "время дорожки " + i + " растёт");
                i++;
            }
        }

        [Fact]
        public void SamplesMatchGodot()
        {
            int count = 0;
            foreach (var s in V.Crowd.GetProperty("samples").EnumerateArray())
            {
                int ti = s[0].GetInt32();
                double t = s[1].GetDouble();
                V2 v = Gestures.Sample(GestureTracks.Tracks[ti], t);
                V.Near(s[2][0].GetDouble(), v.X, "рыскание дорожки " + ti + " в " + t, 1e-6);
                V.Near(s[2][1].GetDouble(), v.Y, "тангаж дорожки " + ti + " в " + t, 1e-6);
                count++;
            }
            Assert.True(count > 80);
            // Wrap around at the end of the track.
            double[][] tr = GestureTracks.Tracks[3];
            double end = tr[tr.Length - 1][0];
            V2 a = Gestures.Sample(tr, 1.7), b = Gestures.Sample(tr, 1.7 + end);
            V.Near(a.X, b.X, "цикл по рысканию", 1e-5);
            V.Near(a.Y, b.Y, "цикл по тангажу", 1e-5);
        }

        [Fact]
        public void ConstantsAndScalesMatchGodot()
        {
            var consts = V.Crowd.GetProperty("consts");
            Assert.Equal(consts.GetProperty("VARIANTS").EnumerateArray().Select(e => e.GetString()).ToArray(), AudienceData.Variants);
            Assert.Equal(consts.GetProperty("YOUNG_ADULTS").EnumerateArray().Select(e => e.GetString()).ToArray(), AudienceData.YoungAdults);
            Assert.Equal(AudienceData.Pace, consts.GetProperty("PACE").GetDouble());
            Assert.Equal(AudienceData.SeatTop, consts.GetProperty("SEAT_TOP").GetDouble());
            Assert.Equal(AudienceData.RoomGap, consts.GetProperty("ROOM_GAP").GetDouble());
            Assert.Equal(AudienceData.FloorGap, consts.GetProperty("FLOOR_GAP").GetDouble());
            Assert.Equal(AudienceData.Floor1, consts.GetProperty("F1").GetDouble());
            Assert.Equal(AudienceData.Floor2, consts.GetProperty("F2").GetDouble());
            foreach (var kv in consts.GetProperty("DOORS").EnumerateObject())
                Assert.Equal(kv.Value.GetDouble(), AudienceData.DoorX(kv.Name));
            Assert.Equal(consts.GetProperty("DOORS").EnumerateObject().Select(p => p.Name).ToArray(), AudienceData.DoorCodes.OrderBy(c => Array.IndexOf(new[] { "101", "102", "103", "201", "202", "203", "204", "Учительская" }, c)).ToArray());
            foreach (var kv in consts.GetProperty("ROOMS").EnumerateObject())
            {
                RoomLane lane = AudienceData.Lanes[kv.Name];
                Assert.Equal(kv.Value[0].GetDouble(), lane.DoorX);
                Assert.Equal(kv.Value[1].GetDouble(), lane.LaneZ);
                Assert.Equal(kv.Value[2].GetDouble(), lane.StairsX);
            }
            foreach (var s in V.Crowd.GetProperty("scales").EnumerateArray())
            {
                int i = s[0].GetInt32();
                Assert.Equal(s[1].GetInt32(), AudienceData.ShorterIndex(i));
                V.Near(s[2].GetDouble(), AudienceData.GuestScale(i), "рост " + i, 1e-12);
            }
        }

        static IEnumerable<JsonPerson> People(string mode)
        {
            foreach (var p in V.Crowd.GetProperty(mode).GetProperty("people").EnumerateArray())
                yield return new JsonPerson { E = p };
        }

        sealed class JsonPerson { public System.Text.Json.JsonElement E; }

        [Fact]
        public void PrologueGuestsMatchGodot()
        {
            var counts = new Dictionary<string, int>();
            var byRoom = new Dictionary<string, List<System.Text.Json.JsonElement>>();
            int total = 0;
            foreach (var jp in People("prologue"))
            {
                var p = jp.E;
                int n = p.GetProperty("n").GetInt32();
                Assert.Equal(total, n);
                total++;
                string room = p.GetProperty("room").GetString();
                Assert.Equal(AudienceData.VariantFor(n, false), p.GetProperty("model").GetString());
                Assert.Equal(AudienceData.IsFemale(p.GetProperty("model").GetString()), p.GetProperty("female").GetBoolean());
                Assert.Equal(1.0, p.GetProperty("stature").GetDouble());
                Assert.Equal(n % Gestures.TrackCount, p.GetProperty("track").GetInt32());
                V.Near(p.GetProperty("delay").GetDouble(), AudienceData.Delay(n), "задержка " + n, 1e-12);
                V.Near(p.GetProperty("phase").GetDouble(), AudienceData.Phase(n), "фаза " + n, 1e-12);
                V.Near(p.GetProperty("lean").GetDouble(), AudienceData.Lean(n), "наклон " + n, 1e-12);
                var chair = V.Vec(p.GetProperty("chair"));
                RectXZ rect = V.Rect(V.Crowd.GetProperty("rooms").GetProperty(room));
                V.NearAngle(p.GetProperty("model_yaw").GetDouble(), AudienceData.ModelYaw(room, p.GetProperty("chair_yaw").GetDouble(), chair.X, chair.Z, rect), "поворот " + n, 1e-6);
                counts[room] = counts.GetValueOrDefault(room) + 1;
                if (!byRoom.ContainsKey(room)) byRoom[room] = new List<System.Text.Json.JsonElement>();
                byRoom[room].Add(p);
            }
            Assert.Equal(74, total);
            foreach (var kv in V.Crowd.GetProperty("prologue").GetProperty("counts").EnumerateObject())
                Assert.Equal(kv.Value.GetInt32(), counts[kv.Name]);
            // Schedule departures by path length to the door.
            foreach (var kv in byRoom)
            {
                var ns = kv.Value.Select(p => p.GetProperty("n").GetInt32()).ToList();
                var toDoor = kv.Value.Select(p => p.GetProperty("to_door").GetDouble()).ToList();
                Assert.Equal(toDoor.Count, toDoor.Distinct().Count());   // Distinct path lengths keep slot order independent of sort stability.
                EvacTime[] times = AudienceData.Schedule(int.Parse(kv.Key), ns, toDoor);
                for (int i = 0; i < times.Length; i++)
                {
                    V.Near(kv.Value[i].GetProperty("leave").GetDouble(), times[i].Leave, "выход " + ns[i], 1e-9);
                    V.Near(kv.Value[i].GetProperty("rise").GetDouble(), times[i].Rise, "подъём " + ns[i], 1e-9);
                }
            }
        }

        [Fact]
        public void FreeRoamGuestsMatchGodot()
        {
            var rooms = V.Crowd.GetProperty("rooms");
            var counts = new Dictionary<string, int>();
            int total = 0, shorter = 0;
            foreach (var jp in People("free"))
            {
                var p = jp.E;
                int n = p.GetProperty("n").GetInt32();
                Assert.Equal(total, n);
                total++;
                string room = p.GetProperty("room").GetString();
                string model = p.GetProperty("model").GetString();
                Assert.Equal(AudienceData.VariantFor(n, true), model);
                double stature = AudienceData.GuestScale(n);
                V.Near(p.GetProperty("stature").GetDouble(), stature, "рост " + n, 1e-12);
                if (stature < 1.0) shorter++;
                V.Near(p.GetProperty("model_scale")[0].GetDouble(), stature, "масштаб " + n, 1e-6);
                Assert.Equal(n % Gestures.TrackCount, p.GetProperty("track").GetInt32());
                V.Near(p.GetProperty("delay").GetDouble(), AudienceData.Delay(n), "задержка " + n, 1e-12);
                var chair = V.Vec(p.GetProperty("chair"));
                RectXZ rect = V.Rect(rooms.GetProperty(room));
                // In free roam, the model lives in Guest and uses the same rotation calculation.
                V.NearAngle(p.GetProperty("model_yaw").GetDouble(), AudienceData.ModelYaw(room, p.GetProperty("chair_yaw").GetDouble(), chair.X, chair.Z, rect), "поворот " + n, 1e-6);
                Vec3[] escape = AudienceData.Escape(room, rect, chair, n);
                var want = p.GetProperty("escape");
                Assert.Equal(want.GetArrayLength(), escape.Length);
                for (int i = 0; i < escape.Length; i++)
                    V.NearVec(want[i], escape[i], "маршрут " + n + "[" + i + "]", 1e-5);
                counts[room] = counts.GetValueOrDefault(room) + 1;
            }
            Assert.Equal(172, total);
            Assert.True(shorter > 100, "большинство гостей ниже обычного роста");
            foreach (var kv in V.Crowd.GetProperty("free").GetProperty("counts").EnumerateObject())
                Assert.Equal(kv.Value.GetInt32(), counts[kv.Name]);
            Assert.Equal(AudienceData.FillOrder("203", true), new[] { "203", "201", "202", "101", "102", "103", "204", "Учительская" });
            Assert.Equal(AudienceData.FillOrder("203", false), new[] { "203", "201", "202" });
            // Starting indices for the first rooms. Guests get consecutive numbers in fill order.
            var firstOfRoom = new Dictionary<string, int>();
            foreach (var jp in People("free"))
            {
                string room = jp.E.GetProperty("room").GetString();
                if (!firstOfRoom.ContainsKey(room)) firstOfRoom[room] = jp.E.GetProperty("n").GetInt32();
            }
            var order = firstOfRoom.OrderBy(kv => kv.Value).Select(kv => kv.Key).ToArray();
            Assert.Equal(AudienceData.FillOrder("203", true), order);
        }

        [Fact]
        public void AlarmWaveMatchesGodot()
        {
            var rooms = new Dictionary<string, WaveRoom>();
            foreach (var kv in V.Crowd.GetProperty("rooms").EnumerateObject())
                rooms[kv.Name] = new WaveRoom(kv.Value.GetProperty("y0").GetDouble(), kv.Value.GetProperty("z").GetDouble());
            int waves = 0;
            foreach (var w in V.Crowd.GetProperty("waves").EnumerateArray())
            {
                var o = V.Vec(w.GetProperty("origin"));
                var sched = new WaveScheduler(rooms);
                double elapsed = 0.0;
                sched.HearShot(o.X, o.Y, o.Z, w.GetProperty("room").GetString(), elapsed);
                V.Near(w.GetProperty("floor").GetDouble(), sched.OriginFloor, "этаж выстрела", 1e-12);
                int steps = 0;
                while (sched.Active && steps < 2000)
                {
                    elapsed += 1.0 / 60.0;
                    sched.Step(1.0 / 60.0, elapsed);
                    steps++;
                }
                Assert.Equal(w.GetProperty("steps").GetInt32(), steps);
                var order = w.GetProperty("order").EnumerateArray().Select(e => e.GetString()).ToArray();
                Assert.Equal(order, sched.Alerted.Select(kv => kv.Key).ToArray());
                foreach (var kv in sched.Alerted)
                    V.Near(w.GetProperty("at").GetProperty(kv.Key).GetDouble(), kv.Value, "время тревоги " + kv.Key, 1e-9);
                Assert.True(sched.AllAlerted);
                // Another shot leaves the queue intact.
                Assert.Empty(sched.HearShot(o.X, o.Y, o.Z, w.GetProperty("room").GetString(), elapsed));
                waves++;
            }
            Assert.Equal(4, waves);
        }

        [Fact]
        public void HeadPoseMatchesGodot()
        {
            int checkedSteps = 0;
            foreach (string mode in new[] { "heads_prologue", "heads_free" })
            {
                bool free = mode == "heads_free";
                foreach (var rec in V.Crowd.GetProperty(mode).EnumerateArray())
                {
                    var g = new SeatedGuest
                    {
                        Track = GestureTracks.Tracks[rec.GetProperty("track").GetInt32()],
                        Lean = rec.GetProperty("lean").GetDouble(), Delay = rec.GetProperty("delay").GetDouble(), Phase = rec.GetProperty("phase").GetDouble(),
                        Up = V.Vec(rec.GetProperty("up")), Right = V.Vec(rec.GetProperty("right")), Axis = V.Vec(rec.GetProperty("axis")),
                        Base = V.Q(rec.GetProperty("base")), Chest = V.Q(rec.GetProperty("chest")),
                    };
                    string number = rec.GetProperty("number").GetString();
                    int n = rec.GetProperty("n").GetInt32();
                    V.Near(g.Delay, AudienceData.Delay(n), "задержка", 1e-12);
                    foreach (var s in rec.GetProperty("steps").EnumerateArray())
                    {
                        bool observed = free && s.GetProperty("observed").GetString().StartsWith(number, StringComparison.Ordinal);
                        Quat head, spine;
                        HeadPose.Compute(g, s.GetProperty("elapsed").GetDouble(), s.GetProperty("cue").GetDouble(), observed,
                            s.GetProperty("entered_at").GetDouble(), V.Vec(s.GetProperty("local")), out head, out spine);
                        V.NearQ(s.GetProperty("head"), head, "голова " + n + " t=" + s.GetProperty("elapsed").GetDouble(), 2e-5);
                        V.NearQ(s.GetProperty("spine"), spine, "спина " + n + " t=" + s.GetProperty("elapsed").GetDouble(), 2e-5);
                        checkedSteps++;
                    }
                }
            }
            Assert.True(checkedSteps >= 60, "проверено шагов: " + checkedSteps);
        }

        [Fact]
        public void WaveAlarmCallsAreIdempotent()
        {
            var rooms = new Dictionary<string, WaveRoom>();
            foreach (string c in AudienceData.DoorCodes) rooms[c] = new WaveRoom(c.StartsWith("1") ? 0.6 : 4.35, 5.0);
            var s = new WaveScheduler(rooms);
            Assert.True(s.Alarm("203", 1.0));
            Assert.False(s.Alarm("203", 2.0));
            Assert.Equal(1.0, s.Alerted[0].Value);
            Assert.Equal(0.03 + AudienceData.Delay(7) * 0.42, AudienceData.AlertDelay(7));
        }
    }
}
