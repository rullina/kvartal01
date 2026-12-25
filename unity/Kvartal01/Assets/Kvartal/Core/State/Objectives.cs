using System;
using System.Collections.Generic;
using Kvartal.Contracts;

namespace Kvartal.Core.State
{
    /// <summary>Moving target (Godot Node3D). IsValid is false when destroyed or outside the scene.</summary>
    public interface IGoalTarget
    {
        bool IsValid { get; }
        Vec3 Position { get; }
    }

    /// <summary>Objective text, optional point (Vec3 or IGoalTarget) and cinematic flag.</summary>
    public sealed class Goal
    {
        public static readonly Goal None = new Goal("", null, false);

        public readonly string Text;
        /// <summary>null, boxed Vec3 or IGoalTarget.</summary>
        public readonly object Target;
        public readonly bool Cinematic;

        public Goal(string text, object target = null, bool cinematic = false)
        {
            Text = text ?? "";
            Target = target;
            Cinematic = cinematic;
        }

        public bool IsEmpty => Text.Length == 0 && Target == null && !Cinematic;

        static bool SameTarget(object a, object b)
        {
            if (a == null || b == null) return a == null && b == null;
            if (a is Vec3 va && b is Vec3 vb) return va == vb;
            if (a is PositionSourceTarget pa && b is PositionSourceTarget pb) return ReferenceEquals(pa.Source, pb.Source);
            return ReferenceEquals(a, b);
        }

        public bool SameAs(Goal o) => o != null && Text == o.Text && Cinematic == o.Cinematic && SameTarget(Target, o.Target);
    }

    /// <summary>
    /// Rendering-independent port of scripts/core/objectives.gd for the current goal, objective label, visibility and panel inset.
    /// Godot Objectives autoload. An empty goal clears the panel.
    /// </summary>
    public sealed class Objectives : IObjectivesService
    {
        Goal _goal = Goal.None;
        bool _hiddenByMenu;

        public event Action<string> Changed;

        public Goal Current => _goal;
        public string Caption => _goal.Text;

        /// <summary>Show the panel when it has a label and the menu allows it.</summary>
        public bool Visible => !_hiddenByMenu && _goal.Text.Length > 0;

        /// <summary>Increase the top inset during cutscenes to clear the black bar.</summary>
        public int PanelTop => _goal.Cinematic ? 78 : 30;

        /// <summary>Set the goal. Repeating the same goal raises no event.</summary>
        public void Set(Goal goal)
        {
            goal = goal ?? Goal.None;
            if (goal.SameAs(_goal) || (goal.IsEmpty && _goal.IsEmpty)) return;
            _goal = goal;
            Changed?.Invoke(_goal.Text);
        }

        public void Clear() => Set(Goal.None);

        // ---------- IObjectivesService (Kvartal.Contracts) shared goal ----------

        ObjectiveGoal IObjectivesService.Current => ToContract(_goal);

        void IObjectivesService.Set(ObjectiveGoal goal) => Set(FromContract(goal));

        /// <summary>Convert a core goal to the shared contract, including fixed and moving targets.</summary>
        public static ObjectiveGoal ToContract(Goal goal)
        {
            if (goal == null) return ObjectiveGoal.None;
            switch (goal.Target)
            {
                case Vec3 v: return new ObjectiveGoal(goal.Text, new Kvartal.Contracts.Vec3(v.X, v.Y, v.Z), goal.Cinematic);
                case PositionSourceTarget p: return new ObjectiveGoal(goal.Text, p.Source, goal.Cinematic);
                case IGoalTarget t: return new ObjectiveGoal(goal.Text, new GoalTargetSource(t), goal.Cinematic);
                default: return new ObjectiveGoal(goal.Text, (IPositionSource)null, goal.Cinematic);
            }
        }

        /// <summary>Convert a shared goal to a core goal.</summary>
        public static Goal FromContract(ObjectiveGoal goal)
        {
            if (goal == null) return Goal.None;
            object target = null;
            if (goal.Point.HasValue) { var p = goal.Point.Value; target = new Vec3(p.X, p.Y, p.Z); }
            else if (goal.Target is GoalTargetSource g) target = g.Inner;
            else if (goal.Target != null) target = new PositionSourceTarget(goal.Target);
            return new Goal(goal.Text, target, goal.Cinematic);
        }

        /// <summary>The pause menu hides the goal and marker.</summary>
        public void Hide() => _hiddenByMenu = true;

        /// <summary>On resume, restore visibility if a goal exists.</summary>
        public void Show() => _hiddenByMenu = false;
    }

    /// <summary>IPositionSource as IGoalTarget.</summary>
    internal sealed class PositionSourceTarget : IGoalTarget
    {
        public readonly IPositionSource Source;
        public PositionSourceTarget(IPositionSource source) { Source = source; }
        public bool IsValid => Source.IsValid;
        public Vec3 Position { get { var p = Source.Position; return new Vec3(p.X, p.Y, p.Z); } }
    }

    /// <summary>IGoalTarget as IPositionSource.</summary>
    internal sealed class GoalTargetSource : IPositionSource
    {
        public readonly IGoalTarget Inner;
        public GoalTargetSource(IGoalTarget inner) { Inner = inner; }
        public bool IsValid => Inner.IsValid;
        public Kvartal.Contracts.Vec3 Position { get { var p = Inner.Position; return new Kvartal.Contracts.Vec3(p.X, p.Y, p.Z); } }
    }

    /// <summary>Camera data for the marker (Unity Camera.WorldToScreenPoint, etc.).</summary>
    public interface IMarkerCamera
    {
        Vec3 Position { get; }
        bool IsBehind(Vec3 world);
        /// <summary>Screen point in marker area pixels.</summary>
        Vec2 Unproject(Vec3 world);
        /// <summary>Point in camera coordinates (x right, y up).</summary>
        Vec3 ToLocal(Vec3 world);
    }

    public sealed class MarkerShape
    {
        public bool OnEdge;
        public Vec2 Point;
        public Vec2 Direction;
        public Vec2[] Outline;
        public string Label;
        public float Distance;
    }

    /// <summary>Port of Objectives._draw_marker. Draw a diamond above the target or an arrow at the safe area edge.</summary>
    public static class ObjectiveMarker
    {
        public static MarkerShape Compute(Goal goal, IMarkerCamera camera, Vec2 area, bool enabled)
        {
            if (!enabled || goal == null || goal.Target == null || camera == null) return null;
            Vec3 pos;
            if (goal.Target is Vec3 v) pos = v;
            else if (goal.Target is IGoalTarget t && t.IsValid) pos = t.Position;
            else return null;
            if (!pos.IsFinite) return null;

            float distance = camera.Position.DistanceTo(pos);
            if (distance < 0.6f) return null;
            Vec2 center = area * 0.5f;
            float safeX = 62f, safeY = 116f, safeW = area.X - 124f, safeH = area.Y - 262f;
            bool behind = camera.IsBehind(pos);
            Vec2 point = behind ? center : camera.Unproject(pos);
            // Rect2.has_point excludes the right and bottom edges.
            bool inside = point.X >= safeX && point.Y >= safeY && point.X < safeX + safeW && point.Y < safeY + safeH;
            bool edge = behind || !inside;
            Vec2 direction = Vec2.Up;
            if (edge)
            {
                if (behind)
                {
                    Vec3 local = camera.ToLocal(pos);
                    float y = Math.Max(-0.5f, Math.Min(0.5f, -local.Y / distance));
                    direction = new Vec2(local.X >= 0f ? 1f : -1f, y);
                }
                else direction = point - center;
                direction = direction.Normalized();
                Vec2 half = new Vec2(safeW * 0.5f, safeH * 0.5f);
                float k = Math.Min(half.X / Math.Max(0.001f, Math.Abs(direction.X)), half.Y / Math.Max(0.001f, Math.Abs(direction.Y)));
                point = new Vec2(safeX + safeW * 0.5f, safeY + safeH * 0.5f) + direction * k;
            }
            Vec2[] outline;
            if (edge)
            {
                float angle = direction.Angle;
                Vec2[] arrow = { new Vec2(14, 0), new Vec2(-8, -12), new Vec2(-3, 0), new Vec2(-8, 12), new Vec2(14, 0) };
                outline = new Vec2[arrow.Length];
                for (int i = 0; i < arrow.Length; i++) outline[i] = point + arrow[i].Rotated(angle);
            }
            else
            {
                Vec2[] diamond = { Vec2.Up, new Vec2(1, 0), new Vec2(0, 1), new Vec2(-1, 0), Vec2.Up };
                outline = new Vec2[diamond.Length];
                for (int i = 0; i < diamond.Length; i++) outline[i] = point + diamond[i] * 12f;
            }
            int meters = Math.Max(1, (int)Math.Round(distance, MidpointRounding.AwayFromZero));
            return new MarkerShape { OnEdge = edge, Point = point, Direction = direction, Outline = outline, Distance = distance, Label = meters + " м" };
        }
    }
}
