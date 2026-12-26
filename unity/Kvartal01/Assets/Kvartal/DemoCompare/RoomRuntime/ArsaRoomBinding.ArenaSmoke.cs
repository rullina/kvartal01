using System.Collections;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // -kvRoomShots <folder> -kvRoomArena: the unattended check of the arena.
    public sealed partial class ArsaRoomBinding
    {
        IEnumerator ArenaSmoke()
        {
            yield return null;
            room.Selection.Select(BackendChoice.Arena);
            yield return null;
            var s = active;
            if (s == null || !s.Arena)
            {
                Debug.LogError("KV-ROOM FAIL arena did not open: " + room.Selection.Reason);
                Application.Quit(1);
                yield break;
            }
            s.Automate();
            var eye = new Vector3(0f, 3.4f, 9.5f);
            var at = new Vector3(0f, .7f, -1f);
            s.Look(eye, at);
            yield return Ticks(s, 120);
            yield return Save("arena-01-stand");
            int fighters = s.Actors.Count;
            Verdict("both squads stand", fighters == 16 && s.Standing(true) == 8 && s.Standing(false) == 8,
                $"{s.Standing(true)} ARSA and {s.Standing(false)} Open of {fighters}");
            Verdict("the car is there", s.Car != null, s.Car == null ? "no prefab" : "parked");
            if (s.Car == null)
            {
                Finish();
                yield break;
            }

            // Cost of a bullet landing, fired through the gun: a first and a second hit on a fighter.
            foreach (var target in new[] { 0, 2, 8, 10 })
            {
                Debug.Log($"KV-HIT fighter {target} skin: {s.SkinSize(target)}");
                for (int shot = 1; shot <= 2; shot++)
                {
                    var chest = s.Chest(target);
                    s.Look(chest + new Vector3(0f, .1f, 1.6f), chest);
                    yield return Ticks(s, 40);
                    var idle = HitProfile.Take();
                    var health = new float[fighters];
                    var wounds = new int[fighters];
                    for (int i = 0; i < fighters; i++)
                    {
                        health[i] = s.Actors[i].Health;
                        wounds[i] = s.Actors[i].WoundCount;
                    }
                    int collections = System.GC.CollectionCount(0);
                    s.Fire();
                    yield return Ticks(s, 20);
                    Debug.Log($"KV-HIT fighter {target} before shot {shot}: {idle}");
                    Debug.Log($"KV-HIT fighter {target} shot {shot}: {HitProfile.Take()}" +
                        $"collections {System.GC.CollectionCount(0) - collections}; {s.LastContact}");
                    bool isolated = true;
                    for (int i = 0; i < fighters; i++)
                        if (i != target && (s.Actors[i].Health != health[i] || s.Actors[i].WoundCount != wounds[i]))
                            isolated = false;
                    Verdict("gunfire leaves every other fighter's health and wounds unchanged", isolated, s.LastContact);
                }
            }
            s.Respawn();
            yield return Ticks(s, 60);
            var standingActor = s.Actors[0];
            s.StandUp(true);
            Verdict("standing a squad back up leaves a standing fighter in its world",
                ReferenceEquals(standingActor, s.Actors[0]), standingActor.Name);

            // Fighter order: each side lists its two armored first.
            foreach (bool arsa in new[] { true, false })
            {
                var side = arsa ? "ARSA" : "Open";
                int heavy = arsa ? 0 : 8, light = heavy + 2;
                foreach (var target in new[] { heavy, light })
                {
                    float before = s.Actors[target].Health;
                    var chest = s.Chest(target);
                    var from = chest + new Vector3(0f, .1f, 1.6f);
                    var result = s.Shoot(target, from, chest);
                    yield return Ticks(s, 6);
                    float lost = before - s.Actors[target].Health;
                    Verdict($"a shot damages the {side} {(target == heavy ? "armored" : "civilian")}",
                        result != null && lost > 0f, $"{result}, lost {lost:F0}");
                }
            }

            // A shot in the leg must show: the fighter bends to the wound and stays up.
            foreach (bool arsa in new[] { true, false })
            {
                var side = arsa ? "ARSA" : "Open";
                // These independent arena seeds take the reach branch on their first leg hit.
                int target = arsa ? 5 : 13, head = arsa ? 4 : 12, leg = arsa ? 11 : 1;
                float before = s.Part(target, head).y;
                // Aim at the drawn thigh: a part's anchor may sit at its joint, off the skin.
                var from = s.Part(target, leg) + new Vector3(0f, .1f, 1.6f);
                string shot = s.Facing(target, leg, from, out var thigh) ? s.Shoot(target, from, thigh) : "no skin";
                float lowest = before;
                for (int i = 0; i < 8; i++)
                {
                    yield return Ticks(s, 6);
                    lowest = Mathf.Min(lowest, s.Part(target, head).y);
                }
                Verdict($"a leg wound bends the {side} civilian", before - lowest > .05f && !s.Actors[target].Down,
                    $"{shot}, head {before:F2} -> {lowest:F2} m, health {s.Actors[target].Health:F0}");
            }

            // Both blood effects, one frame each.
            s.Respawn();
            yield return Ticks(s, 60);
            foreach (bool own in new[] { false, true })
            {
                s.Settings.ownBlood = own;
                int target = own ? 3 : 2;
                var chest = s.Chest(target);
                var from = chest + new Vector3(.35f, .15f, 1.3f);
                s.Look(from, chest);
                yield return Ticks(s, 30);
                // The pistol is empty after the hit timings, and at this frame rate a spray is gone within
                // a few frames: strike directly and take the next one.
                Verdict($"a {(own ? "own" : "pack")} blood shot lands", s.Shoot(target, from, chest) != null, "chest");
                yield return null;
                yield return Save("arena-blood-" + (own ? "own" : "pack"));
            }
            s.Settings.ownBlood = false;

            foreach (bool arsa in new[] { true, false })
            {
                var side = arsa ? "ARSA" : "Open";
                s.Respawn();
                s.Car.Repair();
                yield return Ticks(s, 60);
                s.Look(eye, at);
                s.Ram(arsa);
                yield return Ticks(s, 20);
                Verdict($"the car runs at the set speed on the {side} side",
                    s.Car.SpeedKmh > s.Settings.carRamSpeed * .7f, $"{s.Car.SpeedKmh:F0} km/h");
                yield return Ticks(s, 70);
                yield return Save($"arena-02-ram-{side}");
                yield return Ticks(s, 150);
                Verdict($"the car hurts the {side} side", s.Hurt(arsa) >= 2, $"{s.Hurt(arsa)} hurt, {s.Car.LastHit}");
                Verdict($"the {side} ram leaves the other side alone", s.Hurt(!arsa) == 0, s.Hurt(!arsa) + " hurt");
                Verdict($"the car dents on the {side} side", s.Car.Dents >= 1, s.Car.Dents + " dents");
                yield return Save($"arena-03-after-{side}");
                var car = s.Car.Position;
                s.Look(car + new Vector3(2.6f, 1.6f, 3.6f), car + Vector3.up * .7f);
                yield return Ticks(s, 2);
                yield return Save($"arena-04-car-{side}");
                // Those the car only knocked over get back on their feet.
                yield return Ticks(s, 420);
                int alive = s.Alive(arsa), standing = s.Standing(arsa);
                Verdict($"knocked-over {side} fighters get up", standing >= alive - 2, $"{standing} of {alive} not down stand");
            }

            s.Car.Repair();
            // The player's view runs again here: it must leave the camera to the car.
            s.Look(eye, at);
            s.PlayerView(true);
            s.ToggleCar();
            yield return Ticks(s, 30);
            Verdict("the car can be taken", s.Driving, s.Driving ? "driving" : "not driving");
            Verdict("the camera follows the car", s.CameraGap < .5f, $"{s.CameraGap:F2} m from the chase point");
            yield return Save("arena-05-driving");
            s.LeaveCar();
            s.PlayerView(false);

            s.Settings.armoredMass = 150f;
            s.Respawn();
            s.Look(eye, at);
            yield return Ticks(s, 120);
            Verdict("a rebuild with heavier armor stands up with full health",
                s.Actors.Count == 16 && s.Standing(true) == 8 && s.Standing(false) == 8 && s.Hurt(true) + s.Hurt(false) == 0
                    && s.Actors[0].Mass == 150f,
                $"{s.Standing(true)}+{s.Standing(false)} standing, mass {s.Actors[0].Mass:F0}");

            // Physics cost with many fighters. Frame time on a CI machine without a video card says little.
            s.Look(eye, at);
            foreach (var perSide in new[] { 20, 40 })
            {
                s.Settings.arsaArmored = s.Settings.openArmored = perSide / 5;
                s.Settings.arsaCivilians = s.Settings.openCivilians = perSide - perSide / 5;
                s.Respawn();
                yield return Ticks(s, 60);
                long ticks = s.Ticks, physics = s.PhysicsTicks, poses = s.PoseTicks;
                float began = Time.realtimeSinceStartup;
                int frames = Time.frameCount;
                yield return Ticks(s, 60);
                long ran = s.Ticks - ticks;
                double toMs = 1000.0 / System.Diagnostics.Stopwatch.Frequency / ran;
                Debug.Log($"KV-PERF {s.Actors.Count} fighters: physics {(s.PhysicsTicks - physics) * toMs:F1} ms/tick, " +
                    $"poses {(s.PoseTicks - poses) * toMs:F1} ms/tick, " +
                    $"frame {(Time.realtimeSinceStartup - began) * 1000f / (Time.frameCount - frames):F0} ms, " +
                    $"cores {System.Environment.ProcessorCount}");
                yield return Save("arena-perf-" + s.Actors.Count);
            }

            s.SetMenu(true);
            for (int tab = 0; tab < 5; tab++)
            {
                s.ShowTab(tab);
                yield return null;
                yield return Save("arena-06-panel-" + tab);
            }
            Finish();

            void Finish()
            {
                Debug.Log(smokeFailures == 0 ? "KV-ROOM PASS arena" : $"KV-ROOM FAIL {smokeFailures} arena");
                Application.Quit(smokeFailures == 0 ? 0 : 1);
            }
        }

        sealed partial class Session
        {
            public void ShowTab(int tab) => panel.Show(tab);

            public float CameraGap => car.ChaseGap(room.Camera.transform);

            // Automate() switches the player's view off; the driving check needs it.
            public void PlayerView(bool on)
            {
                input.enabled = on;
                if (on) BeginInput(room.Camera, intent => { });
            }

            public string SkinSize(int actor)
            {
                var text = "";
                foreach (var renderer in actors[actor].Renderers)
                    if (renderer is SkinnedMeshRenderer skin && skin.sharedMesh.name != "Wound")
                        text += $"{skin.sharedMesh.vertexCount}v ";
                return text;
            }

            public int Standing(bool arsa)
            {
                int count = 0;
                foreach (var actor in actors)
                    if (actor.Arsa == arsa && !actor.Down && actor.PartPosition(arsa ? 4 : 12).y > 1.2f) count++;
                return count;
            }

            public bool Facing(int actor, int part, Vector3 eye, out Vector3 point) =>
                actors[actor].TryFacingPoint(part, eye, out point);

            public int Alive(bool arsa)
            {
                int count = 0;
                foreach (var actor in actors)
                    if (actor.Arsa == arsa && !actor.Down) count++;
                return count;
            }

            public int Hurt(bool arsa)
            {
                int count = 0;
                foreach (var actor in actors)
                    if (actor.Arsa == arsa && actor.Health < SandboxRules.FullHealth) count++;
                return count;
            }
        }
    }
}
