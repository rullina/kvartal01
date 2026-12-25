using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.School.Destruction.UnityAdapters
{
    /// <summary>Maps a school physics prop (<see cref="PropRef"/>) to its Unity <see cref="Rigidbody"/>.</summary>
    public sealed class UnitySchoolPropBinding
    {
        public PropRef Prop { get; }
        public Rigidbody Body { get; }

        public UnitySchoolPropBinding(PropRef prop, Rigidbody body)
        {
            Prop = prop ?? throw new ArgumentNullException(nameof(prop));
            Body = body ?? throw new ArgumentNullException(nameof(body));
        }

        public void SyncPositionFromUnity()
        {
            Prop.Position = DestructionAxes.ToGodot(Body.transform.position);
            Prop.Mass = Body.mass;
            Prop.Frozen = Body.isKinematic;
        }
    }

    /// <summary>
    /// Coordinates school destruction like <c>School.apply_blast</c> and <c>WorldBreaker</c>.
    /// Combines walls (<see cref="UnitySchoolWallBehaviour"/>), windows (<see cref="UnityGlassPaneBehaviour"/>),
    /// furniture physics (<see cref="UnitySchoolPropBinding"/>) and an optional <see cref="WorldBreaker"/>.
    /// </summary>
    public sealed class UnitySchoolDestructionCoordinator : MonoBehaviour
    {
        readonly List<UnitySchoolWallBehaviour> _walls = new List<UnitySchoolWallBehaviour>();
        readonly List<UnityGlassPaneBehaviour> _windows = new List<UnityGlassPaneBehaviour>();
        readonly List<UnitySchoolPropBinding> _props = new List<UnitySchoolPropBinding>();

        public UnityDebrisManager DebrisManager { get; set; }
        public IDestructionEffectsSink Effects { get; set; }
        public WorldBreaker WorldBreaker { get; set; }
        public IRandom Random { get; set; } = new SeededRandom(1);

        public event Action<BreakEvent> WorldTargetBroken;
        public event Action<FenceBreakEvent> WorldFenceBroken;

        public void RegisterWall(UnitySchoolWallBehaviour wall)
        {
            if (wall != null && !_walls.Contains(wall)) _walls.Add(wall);
        }

        public void RegisterWindow(UnityGlassPaneBehaviour window)
        {
            if (window != null && !_windows.Contains(window)) _windows.Add(window);
        }

        public void RegisterProp(UnitySchoolPropBinding binding)
        {
            if (binding != null && !_props.Contains(binding)) _props.Add(binding);
        }

        /// <summary>Applies a blast of strength <paramref name="power"/> at a Unity world point to walls, windows, furniture and WorldBreaker.</summary>
        public BlastResult ApplyBlast(Vector3 unityPosition, float power)
        {
            Vec3 pos = DestructionAxes.ToGodot(unityPosition);

            var wallModels = new List<SchoolWall>(_walls.Count);
            for (int i = 0; i < _walls.Count; i++)
            {
                if (_walls[i].Wall != null) wallModels.Add(_walls[i].Wall);
            }

            var windowRefs = new List<WindowRef>(_windows.Count);
            var windowMap = new Dictionary<WindowRef, UnityGlassPaneBehaviour>(_windows.Count);
            for (int i = 0; i < _windows.Count; i++)
            {
                UnityGlassPaneBehaviour win = _windows[i];
                if (win.Pane == null) continue;
                var wref = new WindowRef { Position = win.Pane.Position, Glass = win.Pane };
                windowRefs.Add(wref);
                windowMap[wref] = win;
            }

            var propRefs = new List<PropRef>(_props.Count);
            var propMap = new Dictionary<PropRef, Rigidbody>(_props.Count);
            for (int i = 0; i < _props.Count; i++)
            {
                _props[i].SyncPositionFromUnity();
                propRefs.Add(_props[i].Prop);
                propMap[_props[i].Prop] = _props[i].Body;
            }

            BlastResult res = BlastField.ApplyBlast(pos, power, wallModels, windowRefs, propRefs, Random);

            for (int i = 0; i < res.Windows.Count; i++)
            {
                var entry = res.Windows[i];
                if (entry.Shatter != null && windowMap.TryGetValue(entry.Window, out UnityGlassPaneBehaviour view))
                {
                    view.ApplyExternalShatter(entry.Shatter);
                }
            }

            for (int i = 0; i < res.Kicks.Count; i++)
            {
                PropKick kick = res.Kicks[i];
                if (propMap.TryGetValue(kick.Prop, out Rigidbody rb) && rb != null)
                {
                    rb.isKinematic = false;
                    rb.AddForce(DestructionAxes.ToUnity(kick.Impulse), ForceMode.Impulse);
                    rb.AddTorque(DestructionAxes.AngularVelToUnity(kick.TorqueImpulse), ForceMode.Impulse);
                }
            }

            if (res.Dust)
            {
                Effects?.SpawnDust(unityPosition, res.DustRadius);
            }

            if (WorldBreaker != null)
            {
                var wb = WorldBreaker.ApplyBlast(pos, power);
                for (int i = 0; i < wb.Targets.Count; i++)
                {
                    BreakEvent ev = wb.Targets[i];
                    if (DebrisManager != null && ev.BlockPieceOffsets.Count > 0)
                    {
                        DebrisManager.SpawnBlockPieces(ev);
                    }
                    Effects?.PlaySound(ev.Sound, -2f, DestructionAxes.ToUnity(ev.Target.Box.Center));
                    WorldTargetBroken?.Invoke(ev);
                }
                for (int i = 0; i < wb.Fences.Count; i++)
                {
                    WorldFenceBroken?.Invoke(wb.Fences[i]);
                }
            }

            return res;
        }
    }
}
