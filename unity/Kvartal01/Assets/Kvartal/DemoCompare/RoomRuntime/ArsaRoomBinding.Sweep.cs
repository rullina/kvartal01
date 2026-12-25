using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Kvartal.DemoCompare.ActorView;
using Kvartal.DemoCompare.Contracts;
using Kvartal.DemoCompare.Host;
using UnityEngine;

namespace Kvartal.DemoCompare.RoomRuntime
{
    // Second half of the unattended check: every part from four sides, the drawn silhouette
    // against what a bullet strikes, and restarting or switching the engine.
    public sealed partial class ArsaRoomBinding
    {
        static readonly (string Name, Vector3 Way)[] Sides =
        {
            ("front", Vector3.forward), ("back", Vector3.back), ("left", Vector3.left), ("right", Vector3.right)
        };

        static Vector3 Eye(Session s, int actor, Vector3 way)
        {
            var chest = s.Chest(actor);
            return new Vector3(chest.x, 1.38f, chest.z) + way * 1.6f;
        }

        IEnumerator Sweep(Session s, string name, bool useOpen)
        {
            var source = useOpen ? PoseSource.Open : PoseSource.Arsa;
            foreach (int actor in new[] { Armored, Civilian })
            {
                var who = actor == Armored ? "armored" : "civilian";
                foreach (var side in Sides)
                {
                    s.ResetActor(actor);
                    yield return Ticks(s, 20);
                    s.Look(Eye(s, actor, side.Way), s.Chest(actor));
                    yield return Edges(s, name, actor, side.Name);

                    // Where an unhit fighter stands a third of a second later, measured twice:
                    // a hit reacts only if it ends up somewhere else than both.
                    s.ResetActor(actor);
                    yield return Ticks(s, 28);
                    var calm = s.Pose(actor);
                    s.ResetActor(actor);
                    yield return Ticks(s, 28);
                    var again = s.Pose(actor);
                    float noise = s.Moved(actor, calm);

                    var report = new List<string>();
                    int struck = 0, silent = 0, broken = 0, parts = 0;
                    room.Camera.enabled = false;
                    for (int part = 0; part < s.PartCount(actor); part++)
                    {
                        if (!NativePoseMap.TrySlot(source, part, out var slot) || slot == VisualSlot.AnchorOnly) continue;
                        s.ResetActor(actor);
                        yield return Ticks(s, 8);
                        var eye = Eye(s, actor, side.Way);
                        if (!s.FacingPoint(actor, part, eye, out var point)) continue;
                        parts++;
                        var result = s.Shoot(actor, eye, point);
                        if (result == null) { report.Add(slot + ": missed"); continue; }
                        if (result.StartsWith("error", StringComparison.Ordinal)) broken++;
                        struck++;
                        yield return Ticks(s, 20);
                        float pushed = Mathf.Min(s.Moved(actor, calm), s.Moved(actor, again));
                        if (pushed < noise + .004f) silent++;
                        report.Add($"{slot}: {result}, pushed {pushed:F3}");
                    }
                    room.Camera.enabled = true;
                    Debug.Log($"KV-SWEEP {name} {who} {side.Name} unhit noise {noise:F3} | " + string.Join(" | ", report));
                    Verdict($"{who} from the {side.Name}: every part takes the hit and reacts",
                        parts > 0 && struck == parts && silent == 0 && broken == 0,
                        $"{struck}/{parts} struck, {silent} without reaction, {broken} errors");
                }
            }
            s.ResetActor(Armored);
            s.ResetActor(Civilian);
        }

        // Draw the fighter alone, with and without, and fire along both sides of its drawn outline.
        IEnumerator Edges(Session s, string name, int actor, string view)
        {
            var who = actor == Armored ? "armored" : "civilian";
            s.Freeze(true);
            s.HideWeapon(true);
            var shadows = new List<(Renderer, UnityEngine.Rendering.ShadowCastingMode)>();
            foreach (var renderer in s.Renderers(actor))
            {
                shadows.Add((renderer, renderer.shadowCastingMode));
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var others = s.Renderers(1 - actor);
            foreach (var renderer in others) renderer.enabled = false;
            yield return null;
            yield return new WaitForEndOfFrame();
            var with = ScreenCapture.CaptureScreenshotAsTexture();
            var own = s.Renderers(actor);
            // The same frame again in one flat colour, to read the outline without lighting.
            var flat = new Material(Resources.Load<Shader>("DemoCompareActor319/Mask"));
            var materials = new List<Material[]>();
            foreach (var renderer in own)
            {
                var worn = renderer.sharedMaterials;
                materials.Add(worn);
                var mask = new Material[worn.Length];
                for (int i = 0; i < mask.Length; i++) mask[i] = flat;
                renderer.sharedMaterials = mask;
            }
            yield return null;
            yield return new WaitForEndOfFrame();
            var shape = ScreenCapture.CaptureScreenshotAsTexture();
            for (int i = 0; i < own.Length; i++) own[i].sharedMaterials = materials[i];
            Destroy(flat);
            foreach (var renderer in own) renderer.enabled = false;
            yield return null;
            yield return new WaitForEndOfFrame();
            var without = ScreenCapture.CaptureScreenshotAsTexture();
            foreach (var renderer in own) renderer.enabled = true;
            foreach (var renderer in others) renderer.enabled = true;

            int width = with.width, height = with.height;
            var a = with.GetPixels32();
            var m = shape.GetPixels32();
            var b = without.GetPixels32();
            var drawn = new bool[width * height];
            for (int i = 0; i < drawn.Length; i++)
                drawn[i] = Math.Abs(m[i].r - b[i].r) + Math.Abs(m[i].g - b[i].g) + Math.Abs(m[i].b - b[i].b) > 60;

            var area = s.ScreenArea(actor, width, height);
            int inside = 0, insideMissed = 0, outside = 0, outsideStruck = 0;
            void Test(int x, int y, bool expected)
            {
                bool hit = s.Strikes(actor, x, y);
                if (expected)
                {
                    inside++;
                    if (!hit) insideMissed++;
                }
                else
                {
                    outside++;
                    if (hit) outsideStruck++;
                }
                var colour = hit == expected ? new Color32(0, 255, 0, 255) : new Color32(255, 0, 255, 255);
                a[y * width + x] = colour;
            }
            // Walk each scan line from both ends to the first run of three drawn pixels.
            void Scan(int fixedAt, int from, int to, bool horizontal)
            {
                bool At(int v) => drawn[horizontal ? fixedAt * width + v : v * width + fixedAt];
                for (int step = 1; step >= -1; step -= 2)
                {
                    int v = step > 0 ? from : to;
                    int end = step > 0 ? to : from;
                    while ((end - v) * step >= 2 && !(At(v) && At(v + step) && At(v + 2 * step))) v += step;
                    if ((end - v) * step < 2) return;
                    int near = v + 2 * step, far = v - 3 * step;
                    Test(horizontal ? near : fixedAt, horizontal ? fixedAt : near, true);
                    if (far < from || far > to || At(far)) continue;
                    Test(horizontal ? far : fixedAt, horizontal ? fixedAt : far, false);
                }
            }
            for (int y = area.yMin; y < area.yMax; y += 4) Scan(y, area.xMin, area.xMax - 1, true);
            for (int x = area.xMin; x < area.xMax; x += 4) Scan(x, area.yMin, area.yMax - 1, false);

            with.SetPixels32(a);
            with.Apply();
            File.WriteAllBytes(Path.Combine(shotsFolder, $"{name}-10-edges-{who}-{view}.png"), with.EncodeToPNG());
            Destroy(with);
            Destroy(shape);
            Destroy(without);
            foreach (var (renderer, mode) in shadows) renderer.shadowCastingMode = mode;
            s.HideWeapon(false);
            s.Freeze(false);
            Verdict($"{who} {view}: bullets meet the drawn outline",
                inside > 40 && insideMissed <= inside * .02f && outsideStruck <= outside * .05f,
                $"{insideMissed} of {inside} just inside missed, {outsideStruck} of {outside} just outside struck");
        }

        IEnumerator Restarts(string name, bool useOpen)
        {
            var other = useOpen ? BackendChoice.Arsa : BackendChoice.Open;
            var chosen = useOpen ? BackendChoice.Open : BackendChoice.Arsa;
            var steps = new (string What, Action Change)[]
            {
                ("restart with R", () => room.Selection.Restart()),
                ("switch engine", () => room.Selection.Select(other)),
                ("switch back", () => room.Selection.Select(chosen))
            };
            foreach (var step in steps)
            {
                step.Change();
                yield return null;
                yield return null;
                var s = active;
                if (s == null)
                {
                    Verdict(step.What, false, "room did not open: " + room.Selection.Reason);
                    yield break;
                }
                s.Automate();
                s.Look(new Vector3(0f, 1.38f, 3.2f), new Vector3(0f, 1.05f, 0f));
                yield return Ticks(s, 40);
                var eye = Eye(s, Civilian, Vector3.forward);
                s.Look(eye, s.Chest(Civilian));
                yield return Ticks(s, 4);
                s.Fire();
                yield return Ticks(s, 30);
                Verdict(step.What, s.Wounds(Civilian) == 1, s.Wounds(Civilian) + " wounds after one shot");
            }
        }

        sealed partial class Session
        {
            public void Freeze(bool on) => frozen = on;
            public void HideWeapon(bool on) => firstPerson.Hidden = on;
            public int PartCount(int actor) => actors[actor].PartCount;

            public Renderer[] Renderers(int actor) => actors[actor].Renderers;

            public bool FacingPoint(int actor, int part, Vector3 eye, out Vector3 point) =>
                actors[actor].TryFacingPoint(part, eye, out point);

            public Vector3[] Pose(int actor)
            {
                var pose = new Vector3[actors[actor].PartCount];
                for (int i = 0; i < pose.Length; i++) pose[i] = actors[actor].Anchor(i).position;
                return pose;
            }

            public float Moved(int actor, Vector3[] since)
            {
                float most = 0f;
                for (int i = 0; i < since.Length; i++)
                    most = Mathf.Max(most, Vector3.Distance(since[i], actors[actor].Anchor(i).position));
                return most;
            }

            // The bullet's own hit path without its flight: skin test, then the engine strike.
            public string Shoot(int actor, Vector3 eye, Vector3 point)
            {
                var direction = (point - eye).normalized;
                var target = actors[actor];
                if (!target.TrySkin(eye, direction, 6f, out var skin)) return null;
                try
                {
                    Strike(target, eye, eye + direction * 6f, skin, false);
                    NativePoseMap.TrySlot(UsesArsa ? PoseSource.Arsa : PoseSource.Open, skin.Part, out var reached);
                    return skin.Zone + " on " + reached;
                }
                catch (Exception error) { return "error " + error.Message; }
            }

            public bool Strikes(int actor, int x, int y)
            {
                var ray = room.Camera.ScreenPointToRay(new Vector3(x + .5f, y + .5f, 0f));
                // As a bullet does: a wall or the floor in front of the body stops it first.
                float range = room.RaycastSurface(ray, 8f, out var wall) ? wall.distance : 8f;
                return actors[actor].TrySkin(ray.origin, ray.direction, range, out _);
            }

            public RectInt ScreenArea(int actor, int width, int height)
            {
                var min = new Vector2(width, height);
                var max = Vector2.zero;
                foreach (var renderer in actors[actor].Renderers)
                {
                    var bounds = renderer.bounds;
                    for (int corner = 0; corner < 8; corner++)
                    {
                        var at = bounds.center + Vector3.Scale(bounds.extents,
                            new Vector3((corner & 1) * 2 - 1, (corner & 2) - 1, (corner & 4) / 2 - 1));
                        var screen = room.Camera.WorldToScreenPoint(at);
                        if (screen.z <= 0f) continue;
                        min = Vector2.Min(min, screen);
                        max = Vector2.Max(max, screen);
                    }
                }
                // Leave the text of the HUD out of the comparison.
                int left = Mathf.Clamp((int)min.x, 0, width - 1), bottom = Mathf.Clamp((int)min.y, 60, height - 1);
                int right = Mathf.Clamp((int)max.x + 1, 0, width), top = Mathf.Clamp((int)max.y + 1, 0, height - 60);
                return new RectInt(left, bottom, Mathf.Max(0, right - left), Mathf.Max(0, top - bottom));
            }
        }
    }
}
