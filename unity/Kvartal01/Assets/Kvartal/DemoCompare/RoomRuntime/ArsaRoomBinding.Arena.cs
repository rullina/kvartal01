using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using UnityEngine;
using UnityEngine.InputSystem;
using Debug = UnityEngine.Debug;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // The arena: ARSA fighters on the screen's left, Open Delirium++ on its right, a car in the lane
    // between them. Fighters live in separate engine worlds and do not collide with each other.
    public sealed partial class ArsaRoomBinding
    {
        sealed partial class Session
        {
            static readonly Vector3 ArenaEye = new Vector3(0f, 1.66f, 8.8f); // fighters are 1.78 m
            static readonly Quaternion ArenaLook = Quaternion.Euler(6f, 180f, 0f);
            // The lane a ram takes, between the two nearest columns of a side.
            const float RamLane = 2.85f;

            readonly struct Place
            {
                public readonly string Label;
                public readonly Vector3 At;
                public readonly bool Armored, Arsa;
                public readonly int Number;
                public Place(string label, Vector3 at, bool armored, bool arsa, int number)
                { Label = label; At = at; Armored = armored; Arsa = arsa; Number = number; }
            }

            List<Place> places;
            ArenaCar car;
            ArenaPanel panel;
            HivemindPool hive;
            public bool HasHivemind => hive != null;
            GUIStyle centred;
            string warning = "";
            public bool Driving => car != null && car.Driving;
            public ArenaCar Car => car;
            public ArenaSettings Settings => settings;
            public IReadOnlyList<RoomActor> Actors => actors;

            List<Place> ArenaPlaces()
            {
                var list = new List<Place>();
                Side(true, settings.arsaArmored, settings.arsaCivilians);
                Side(false, settings.openArmored, settings.openCivilians);
                return list;

                void Side(bool arsa, int armored, int civilians)
                {
                    int total = armored + civilians, columns = total > 16 ? 6 : 4;
                    var name = arsa ? "ARSA" : "Open";
                    for (int i = 0; i < total; i++)
                    {
                        bool heavy = i < armored;
                        // +X is on the left for the camera, which looks towards -Z.
                        var at = new Vector3((arsa ? 1f : -1f) * (2f + i % columns * 1.7f), 0f, 1.5f - i / columns * 1.9f);
                        var label = name + (heavy ? " armored " + (i + 1) : " civilian " + (i - armored + 1));
                        list.Add(new Place(label, at, heavy, arsa, i));
                    }
                }
            }

            RoomActor OpenArenaActor(Place place)
            {
                RoomActor Make(BodyTuning body)
                {
                    body.recoveryDelay = ((place.Number * 5 + (place.Arsa ? 0 : 2)) % 7) * .065f;
                    return new RoomActor(views, place.Label,
                        place.Armored ? tacticalModel : civilianModel, place.At, place.Armored, TickRate,
                        place.Arsa ? null : open, effects, body, 4703 + place.Number * 1051 + (place.Arsa ? 0 : 71),
                        place.Number % 7 * 4f - 12f, place.Armored ? place.Number % 3 : 0);
                }
                try { return Make(settings.Body(place.Armored)); }
                catch (InvalidOperationException error)
                {
                    // An extreme setting must not close the arena: the panel is where to undo it.
                    warning = "These body settings break the physics, so some fighters use the engine's own.";
                    Debug.LogWarning($"DemoCompare: {place.Label}: {error.Message}");
                    return Make(new BodyTuning());
                }
            }

            void StartArena()
            {
                car = ArenaCar.Create(views);
                if (car == null) Debug.LogWarning("DemoCompare: the arena car is not prepared, see RoomTools.PrepareCar.");
                room.SetDynamicShadows(!settings.fpsMode);
                hive = HivemindPool.Create(views, room.Camera.transform, settings);
                panel = new ArenaPanel(this);
            }

            void DisposeActors()
            {
                if (Grab != null && Grab.Active) Grab.Release();
                Exception first = null;
                foreach (var actor in actors)
                {
                    // One failure must not leave the other native worlds alive: the SDK cannot close then.
                    try { actor.Dispose(); }
                    catch (Exception error) { first ??= error; }
                }
                actors.Clear();
                if (first != null) throw first;
            }

            // Rebuild every fighter from the current settings.
            public void Respawn()
            {
                warning = "";
                hive?.Clear();
                DisposeActors();
                SpawnActors();
                FeedbackUntil = 0f;
            }

            public void StandUp(bool arsa)
            {
                for (int i = 0; i < actors.Count; i++)
                {
                    var actor = actors[i];
                    if (actor.Arsa == arsa && (actor.Down || actor.Broken || actor.PartPosition(0).y < .55f))
                        ResetActor(i);
                }
            }

            public void ArenaKeys(Keyboard keyboard)
            {
                if (keyboard.f1Key.wasPressedThisFrame) StandUp(true);
                if (keyboard.f2Key.wasPressedThisFrame) StandUp(false);
                if (keyboard.fKey.wasPressedThisFrame && !Menu) ToggleCar();
                if (keyboard.bKey.wasPressedThisFrame)
                {
                    settings.BloodOption = (settings.BloodOption + 1) % ArenaSettings.BloodNames.Length;
                    settings.Save();
                    Describe(settings.hivemind && !HasHivemind ? "Realistic Blood VFX package missing"
                        : "Blood: " + ArenaSettings.BloodNames[settings.BloodOption]);
                }
            }

            public void ToggleCar()
            {
                if (car == null) return;
                if (Driving) LeaveCar();
                else
                {
                    Grab.Release();
                    car.SetDriving(true);
                    input.Paused = true;
                    car.Follow(room.Camera.transform, 1f);
                }
            }

            public void LeaveCar()
            {
                if (!Driving) return;
                car.SetDriving(false);
                input.Paused = false;
            }

            public void Ram(bool arsa)
            {
                if (car == null) return;
                LeaveCar();
                car.Ram(arsa ? RamLane : -RamLane, settings.carRamSpeed);
            }

            public void ArenaUpdate()
            {
                if (panel != null && panel.TakeRebuild()) Respawn();
                car?.SetMass(settings.carMass);
                BloodStyle.Use(settings);
                if (Arena) room.SetDynamicShadows(!settings.fpsMode);
                hive?.Draw();
            }

            public void ArenaLate(Keyboard keyboard, float seconds)
            {
                if (!Driving) return;
                car.Drive(keyboard);
                car.Follow(room.Camera.transform, seconds);
            }

            static readonly ParallelOptions Workers =
                new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) };
            Action<int> simulate;

            // Step independent native worlds in parallel. Keep scene work and SDK lifecycle
            // operations on the Unity thread.
            void StepActors()
            {
                long began = Stopwatch.GetTimestamp();
                foreach (var actor in actors)
                {
                    if (actor.Broken) continue;
                    try
                    {
                        if (car != null)
                        {
                            car.Collide(actor, settings, (float)TickSeconds);
                            actor.Car(car.BoxesFor(actor));
                        }
                        actor.BraceStep((float)TickSeconds);
                        actor.WoundReachStep((float)TickSeconds);
                    }
                    catch (InvalidOperationException error) when (Arena) { Break(actor, error); }
                }
                if (simulate == null) simulate = i => { if (!actors[i].Broken) actors[i].Simulate(); };
                if (actors.Count > 2) Parallel.For(0, actors.Count, Workers, simulate);
                else for (int i = 0; i < actors.Count; i++) simulate(i);
                foreach (var actor in actors)
                {
                    if (actor.Broken) continue;
                    try { actor.Settle(car != null); }
                    catch (InvalidOperationException error) when (Arena) { Break(actor, error); }
                }
                long stepped = Stopwatch.GetTimestamp();
                PhysicsTicks += stepped - began;
                // Drawing the poses is Unity's work, counted apart from the engines'.
                foreach (var actor in actors)
                {
                    if (actor.Broken) continue;
                    try { actor.Present(); }
                    catch (InvalidOperationException error) when (Arena) { Break(actor, error); }
                }
                PoseTicks += Stopwatch.GetTimestamp() - stepped;
            }

            void Break(RoomActor actor, Exception error)
            {
                actor.Broken = true;
                warning = "The physics of " + actor.Name + " broke with these settings. Stand everyone up to retry.";
                Debug.LogWarning($"DemoCompare: {actor.Name}: {error.Message}");
            }

            bool RaycastSolid(Ray ray, float limit, out RaycastHit hit)
            {
                bool found = room.RaycastSurface(ray, limit, out hit);
                if (car != null && car.Raycast(ray, found ? hit.distance : limit, out var body))
                {
                    hit = body;
                    return true;
                }
                return found;
            }

            static HitKind Category(VisualSlot slot)
            {
                switch (slot)
                {
                    case VisualSlot.Head:
                    case VisualSlot.Neck:
                        return HitKind.Head;
                    case VisualSlot.LeftUpperArm:
                    case VisualSlot.LeftForearm:
                    case VisualSlot.LeftHand:
                    case VisualSlot.RightUpperArm:
                    case VisualSlot.RightForearm:
                    case VisualSlot.RightHand:
                        return HitKind.Arm;
                    case VisualSlot.LeftThigh:
                    case VisualSlot.LeftShin:
                    case VisualSlot.LeftFoot:
                    case VisualSlot.RightThigh:
                    case VisualSlot.RightShin:
                    case VisualSlot.RightFoot:
                        return HitKind.Leg;
                    default:
                        return HitKind.Torso;
                }
            }

            // As in the two-fighter room, with the panel's push and damage for each surface.
            void ArenaStrike(RoomActor actor, Vector3 from, Vector3 to, SkinHit skin, bool blade)
            {
                bool armored = skin.Zone != HitZone.Open;
                var part = Category(actor.Slot(skin.Part));
                var kind = blade ? HitKind.Knife
                    : skin.Zone == HitZone.Plate ? HitKind.Plate
                    : armored ? (part == HitKind.Head ? HitKind.Helmet : HitKind.Vest)
                    : part;
                float push = settings.Push(kind);
                // ARSA's localized punch and broad armor shove are much stronger at the same
                // setting. Keep the configured damage and cap the moment delivered by gunfire.
                if (!blade && (actor.Arsa || kind == HitKind.Leg)) push *= .48f;
                bool torso = !blade && armored && actor.TorsoReachable(from, skin.Point);
                bool plate = torso && skin.Zone == HitZone.Plate;
                if (push > 0f)
                {
                    if (torso)
                        RoomActor.Require(actor.Strike(++contactSerial, from, to, push, actor.PlatePart, skin.Point));
                    else if (actor.TryAim(from, to, skin.Point, skin.Part, out var aimFrom, out var aimTo, out var aimed))
                        RoomActor.Require(actor.Strike(++contactSerial, aimFrom, aimTo, push, aimed, null));
                }
                float hurt = settings.Damage(kind);
                bool wound = !armored && (part == HitKind.Head || WoundResponse(actor, part, hurt));
                if (hurt > 0f && !actor.Down) actor.Damage(skin.Part, hurt, wound);
                if (!blade) actor.Brace(from - to);
                actor.ShowHit(skin.Point, skin.Normal, plate);
                if (!armored)
                {
                    if (wound) actor.React(skin.Part, hurt, (to - from).normalized);
                    actor.Wound(skin, (to - from).normalized, !blade, settings.hivemind ? hive : null);
                }
                Describe($"{actor.Name} | {kind} | push {push:F0} | damage {hurt:F0} | health {actor.Health:F0}" +
                    (actor.Down ? " | down" : ""));
            }

            static bool WoundResponse(RoomActor actor, HitKind part, float damage)
            {
                if (damage <= 0f) return false;
                if (damage >= 28f) return true;
                float chance = (actor.Armored ? .25f : .53f) + .012f * damage;
                if (part == HitKind.Leg) chance += .16f;
                if (actor.Health < 55f) chance += .16f;
                return actor.Reactions.NextDouble() < Mathf.Min(.95f, chance);
            }

            public void ArenaGUI()
            {
                if (warning.Length > 0)
                    GUI.Box(new Rect(Screen.width * .5f - 330f, Screen.height - 74f, 660f, 24f), warning);
                if (Menu)
                {
                    panel?.Draw();
                    return;
                }
                if (centred == null)
                    centred = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
                var camera = room.Camera;
                var colour = GUI.color;
                int arsaUp = 0, arsaAll = 0, openUp = 0, openAll = 0;
                foreach (var actor in actors)
                {
                    var head = actor.PartPosition(actor.Arsa ? 4 : 12);
                    bool standing = !actor.Down && head.y > 1f;
                    if (actor.Arsa) { arsaAll++; if (standing) arsaUp++; }
                    else { openAll++; if (standing) openUp++; }
                    var screen = camera.WorldToScreenPoint(head + Vector3.up * .32f);
                    if (screen.z <= 0f || screen.z > 30f) continue;
                    GUI.color = actor.Down ? Color.red
                        : actor.Arsa ? new Color(.55f, .85f, 1f) : new Color(1f, .8f, .45f);
                    var text = actor.HudName + " " + (actor.Down ? "down" : actor.Health.ToString("F0"));
                    GUI.Label(new Rect(screen.x - 56f, Screen.height - screen.y - 10f, 112f, 20f), text, centred);
                }
                GUI.color = colour;
                GUI.Box(new Rect(Screen.width * .5f - 230f, 8f, 460f, 24f),
                    $"ARSA standing {arsaUp}/{arsaAll}   |   Open Delirium++ standing {openUp}/{openAll}");
                var keys = Driving
                    ? $"WASD drive | Space handbrake | F leave the car | {car.SpeedKmh:F0} km/h | dents {car.Dents}"
                    : "Tab settings | F drive the car | B blood | F1/F2 stand ARSA/Open up | R rebuild";
                GUI.Label(new Rect(Screen.width * .5f - 300f, 34f, 600f, 22f), keys, centred);
                if (car != null && car.LastHit.Length > 0)
                    GUI.Label(new Rect(Screen.width * .5f - 300f, 54f, 600f, 22f), car.LastHit, centred);
            }
        }
    }
}
