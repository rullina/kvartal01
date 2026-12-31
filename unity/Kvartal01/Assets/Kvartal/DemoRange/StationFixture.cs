using System.Collections.Generic;
using Kvartal.Contracts;
using Kvartal.Core.Ballistics;
using UnityEngine;

namespace Kvartal.DemoRange
{
    // One receiver and one compound on the unscaled fixture root. The real crate
    // Rigidbody owns every surviving cell. Static samples keep their own ram relay.
    internal sealed class StationFixture
    {
        readonly CourtyardBreakable target;
        readonly CourtyardDestruction owner;
        readonly Transform frame;
        readonly Material finish;
        readonly Rigidbody body;
        BoxCollider original, spare;
        bool lodgedOnOriginal, touched;
        BoxCollider[] boxes, reserve;
        readonly StationMesh mesh;
        readonly string surface;
        readonly BoxCollider paneBox;
        readonly IBulletTarget pane;
        readonly List<Rigidbody> shards;
        readonly Vector3 center, half;
        public readonly StationBreakage State;

        public StationFixture(CourtyardBreakable target, CourtyardDestruction owner,
            FractureKind kind, Vector3 center, Vector3 size, Material finish, Material detail, BoxCollider paneBox)
        {
            this.target = target;
            this.owner = owner;
            this.finish = finish;
            this.center = center;
            this.paneBox = paneBox;
            half = size * .5f;
            frame = target.transform;
            body = target.GetComponent<Rigidbody>();
            var host = target.gameObject;
            host.layer = CollisionLayers.ToUnityLayer(CollisionLayers.World);
            surface = kind == FractureKind.Brick ? SurfaceKinds.Brick :
                kind == FractureKind.Glass ? SurfaceKinds.Glass : SurfaceKinds.Wood;
            host.AddComponent<BulletSurface>().surface = surface;
            host.AddComponent<CourtyardWallImpact>().Wall = target;
            if (paneBox)
            {
                pane = paneBox.GetComponent<IBulletTarget>();
                shards = new List<Rigidbody>(32);
            }
            State = new StationBreakage(kind, size.x, size.y, size.z);
            // WallPin tracks a specific static collider. Start with the final brick
            // and plank boxes so opening an adjacent cell never releases that pin.
            // Keep movable crates as one box until the first cut.
            if (kind == FractureKind.Brick || kind == FractureKind.Wood)
                reserve = new BoxCollider[State.Grid.Count];
            else
            {
                original = MakeBox(center, size);
                if (body) spare = MakeBox(center, size);
            }
            boxes = new BoxCollider[State.Grid.Count];
            for (int i = 0; i < boxes.Length; i++)
            {
                var cell = State.Grid[i];
                var p = center + new Vector3(cell.X, cell.Y, cell.Z);
                var s = new Vector3(cell.SizeX, cell.SizeY, cell.SizeZ);
                boxes[i] = MakeBox(p, s);
                if (reserve != null) reserve[i] = MakeBox(p, s);
            }
            mesh = new StationMesh(host, State, center, finish, detail);
            Reset();
        }

        public void Dispose() => mesh.Dispose();

        BoxCollider MakeBox(Vector3 p, Vector3 size)
        {
            var box = target.gameObject.AddComponent<BoxCollider>();
            box.enabled = false;
            box.center = p;
            box.size = size;
            return box;
        }

        public void Reset()
        {
            // DemoPane.ResetPane re-enables the old whole-sheet collider.
            if (paneBox) paneBox.enabled = false;
            foreach (var cell in boxes) cell.enabled = false;
            // ArrowFlight validates the exact Collider on the next step. Swapping
            // just once also handles two resets before that step without a stale shaft.
            if (lodgedOnOriginal)
            {
                original.enabled = false;
                (original, spare) = (spare, original);
                lodgedOnOriginal = false;
            }
            if (reserve != null)
            {
                if (touched) (boxes, reserve) = (reserve, boxes);
                foreach (var cell in boxes) cell.enabled = true;
            }
            else original.enabled = true;
            touched = false;
            State.Reset();
            mesh.Rebuild();
        }

        // A ray hits the simulated pose. After moving a crate its Transform may
        // still describe the rendered frame until the next physics update.
        Vector3 GridPoint(Vector3 point)
        {
            if (!body) return frame.InverseTransformPoint(point) - center;
            var local = Quaternion.Inverse(body.rotation) * (point - body.position);
            var scale = frame.lossyScale;
            return new Vector3(local.x / scale.x, local.y / scale.y, local.z / scale.z) - center;
        }

        Vector3 WorldPoint(Vector3 point) => body
            ? body.position + body.rotation * Vector3.Scale(center + point, frame.lossyScale)
            : frame.TransformPoint(center + point);

        int Locate(Vector3 point, Collider collider)
        {
            if (collider)
            {
                if (!collider.enabled || !collider.gameObject.activeInHierarchy) return -1;
                if (collider != original) return System.Array.IndexOf(boxes, collider);
            }
            return State.Grid.Find(point.x, point.y, point.z);
        }

        public bool Projectile(BulletHitInfo info)
        {
            if (!info.Position.IsFinite || !info.Velocity.IsFinite) return false;
            var point = UnityAxes.ToUnity(info.Position);
            var local = GridPoint(point);
            int index = Locate(local, (info.Collider as UnityBulletCollider)?.Collider);
            if (index < 0 || !State.Grid.IsIntact(index)) return true;
            var hit = new DamageInfo(info.Damage, DamageKind.Bullet, source: info.Source);
            var before = State.Grid.IntactMask;
            var stage = State.CellStage(index);
            if (!State.Hit(index, local.x, local.y, local.z, hit, info.Velocity.Length)) return false;
            if (spare && original.enabled && (info.Source == "arrow" || info.Source == "bolt"))
                lodgedOnOriginal = true;
            Present(hit, point, UnityAxes.ToUnity(info.Velocity).normalized, before,
                stage != State.CellStage(index), info);
            return true;
        }

        public void Ram(float mass, float normalSpeed, Vector3 origin, Vector3 point)
        {
            // PhysX can report the midpoint of a penetrating pair outside the sheet.
            var p = GridPoint(point);
            p = Vector3.Min(half, Vector3.Max(-half, p));
            int index = Locate(p, null);
            if (index < 0 || !State.Grid.IsIntact(index)) return;
            var before = State.Grid.IntactMask;
            var stage = State.CellStage(index);
            if (State.Ram(index, p.x, p.y, p.z, mass, normalSpeed, Time.fixedTimeAsDouble,
                UnityAxes.ToCore(origin), out var hit))
                Present(hit, point, (point - origin).normalized, before, stage != State.CellStage(index), null);
        }

        public void Damage(in DamageInfo hit)
        {
            // IDamageable has no contact. Fire changes the crate's fuel/HP only.
            var point = WorldPoint(Vector3.zero);
            var direction = hit.HasOrigin ? (point - UnityAxes.ToUnity(hit.Origin)).normalized : Vector3.up;
            var before = State.Grid.IntactMask;
            int index = Locate(Vector3.zero, null);
            Vector3 p = Vector3.zero;
            if (hit.Kind != DamageKind.Fire && index >= 0 && !State.Grid.IsIntact(index))
            {
                // Area damage has no surface sample. Use the nearest surviving cell.
                float best = float.PositiveInfinity;
                var from = hit.HasOrigin ? GridPoint(UnityAxes.ToUnity(hit.Origin)) : p;
                for (int i = 0; i < State.Grid.Count; ++i)
                {
                    if (!State.Grid.IsIntact(i)) continue;
                    var c = State.Grid[i];
                    float d = c.DistanceSquared(from.x, from.y, from.z);
                    if (d >= best) continue;
                    index = i;
                    best = d;
                    p = new Vector3(c.X, c.Y, c.Z);
                }
                point = WorldPoint(p);
            }
            if (State.Hit(index, p.x, p.y, p.z, hit, 0))
                Present(hit, point, direction, before, hit.Kind != DamageKind.Fire, null);
        }

        void Present(in DamageInfo hit, Vector3 point, Vector3 direction, ulong before,
            bool changed, BulletHitInfo projectile)
        {
            var grid = State.Grid;
            bool removed = grid.IntactMask != before;
            touched = true;
            bool first = original && original.enabled && removed;
            if (removed)
            {
                if (original) original.enabled = false;
                for (int i = 0; i < boxes.Length; ++i)
                    if (boxes[i].enabled != grid.CellEnabled(i)) boxes[i].enabled = grid.CellEnabled(i);
            }
            if (removed || changed) mesh.Rebuild();

            if (body && State.IsAlive && (hit.Kind == DamageKind.Bullet || hit.Kind == DamageKind.Blast))
                body.AddForceAtPosition(direction * (float)System.Math.Min(4, hit.Amount * .09), point, ForceMode.Impulse);

            if (body && !State.IsAlive)
            {
                owner.Chips.Splinter(original, body.linearVelocity, direction, finish);
                target.gameObject.SetActive(false);
            }
            else if (removed || changed)
                owner.Chips.Fragment(point, direction, finish, State.Kind, removed);

            // Keep the existing D2 first-shatter event, sound, draft and shard accounting.
            // Subsequent holes use only the local, bounded chip pool.
            if (first && pane != null)
            {
                pane.BulletHit(projectile ?? new BulletHitInfo
                {
                    Position = UnityAxes.ToCore(point), Velocity = UnityAxes.ToCore(direction),
                    Source = hit.Source, Damage = hit.Amount
                });
                LocalizeShards(direction);
            }
            else if (pane == null)
            {
                if (projectile != null) Kvartal.DemoPistol.D1Impact.PlayContact(projectile, surface);
                else if (hit.Kind == DamageKind.Collision) Services.Sfx.Impact(UnityAxes.ToCore(point), surface);
            }
            if (body) owner.NotifyProp(target, hit);
        }

        // D2 distributes its first shard batch over a complete window. Place these same
        // bodies over the released cells only. Keep the original lifetime and world bounce.
        void LocalizeShards(Vector3 travel)
        {
            var grid = State.Grid;
            int holes = grid.Count - grid.Remaining;
            if (holes == 0 || !paneBox) return;
            paneBox.transform.parent.GetComponentsInChildren(false, shards);
            int side = Mathf.CeilToInt(Mathf.Sqrt(shards.Count / (float)holes));
            int debris = CollisionLayers.ToUnityLayer(CollisionLayers.Debris);
            int ignore = (1 << debris) | (1 << CollisionLayers.ToUnityLayer(CollisionLayers.Vehicle));
            float outward = Vector3.Dot(travel, frame.forward) < 0 ? -.025f : .025f;
            int hole = -1, n = 0;
            foreach (var shard in shards)
            {
                if (!shard || shard.gameObject.layer != debris) continue;
                do { hole = (hole + 1) % grid.Count; } while (grid.IsIntact(hole));
                var c = grid[hole];
                int tile = n++ / holes;
                float u = ((tile % side) + .5f) / side - .5f;
                float v = ((tile / side) + .5f) / side - .5f;
                var local = new Vector3(c.X + u * c.SizeX, c.Y + v * c.SizeY, c.Z + outward);
                var size = shard.transform.localScale;
                float ratio = Mathf.Min(1f, .68f * Mathf.Min(c.SizeX, c.SizeY) / (side * Mathf.Max(size.x, size.y)));
                shard.transform.localScale = new Vector3(size.x * ratio, size.y * ratio, size.z * .5f);
                shard.mass *= ratio * ratio;
                shard.excludeLayers = shard.excludeLayers.value | ignore;
                shard.position = frame.TransformPoint(center + local);
            }
            shards.Clear();
        }
    }
}
