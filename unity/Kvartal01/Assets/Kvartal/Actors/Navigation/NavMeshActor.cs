using System;
using Kvartal.Actors.AI;
using Kvartal.Contracts;
using UnityEngine;
using UnityEngine.AI;

namespace Kvartal.Actors.Navigation
{
    /// <summary>Actor for PoliceAI or Crowd. The prefab sets the agent type (district or school).</summary>
    public sealed class NavMeshActor : IPoliceActor, ICrowdActor
    {
        const float RunSpeed = 3.3f, SprintSpeed = 5.4f; // actor.gd
        readonly NavMeshAgent agent;
        bool released;
        public string Kind { get; }
        public bool IsValid => !released && agent != null;
        public bool Alive => IsValid;
        public bool IsDown { get; private set; }
        public bool IsRising { get; private set; }
        public bool CrouchWanted { get; set; }
        public bool Fleeing { get; set; }
        public bool IsIdle => Alive && !IsDown && !IsRising && !HasGoal;
        bool OnMap => IsValid && agent.enabled && agent.isOnNavMesh;
        public bool HasGoal => OnMap && (agent.pathPending ||
            (agent.hasPath && agent.pathStatus != NavMeshPathStatus.PathInvalid &&
             agent.remainingDistance > agent.stoppingDistance));

        // The prefab handles animation, firing, panic audio and return to the pool.
        public event Action GotUp;
        public event Action<IAimTarget, bool> Aiming;
        public event Action<IAimTarget> Shooting;
        public event Action<Vec3> Panicking;
        public event Action Released;
        public event Action<Vec3> RouteRejected;

        public NavMeshActor(NavMeshAgent agent, string kind)
        {
            if (agent == null) throw new ArgumentNullException(nameof(agent));
            this.agent = agent;
            Kind = kind;
            agent.stoppingDistance = 0.45f; // actor.gd: _move
        }

        public Vec3 Position
        {
            get => UnityAxes.ToCore(agent.transform.position);
            set
            {
                if (!IsValid || !value.IsFinite || !agent.Warp(UnityAxes.ToUnity(value)))
                    throw new InvalidOperationException("Failed to place actor on NavMesh");
                agent.ResetPath();
                agent.isStopped = IsDown || IsRising;
            }
        }

        public void Place(Vec3 position, float yaw)
        {
            Position = position;
            agent.transform.rotation = Quaternion.Euler(0f, -yaw * Mathf.Rad2Deg, 0f);
        }

        public void TakeCover(Vec3 position) => Move(position, RunSpeed);
        public void RunTo(Vec3 position) => Move(position, Fleeing ? SprintSpeed : RunSpeed);
        public void WalkTo(Vec3 position, float speed) => Move(position, speed);

        void Move(Vec3 position, float speed)
        {
            if (!Alive || IsDown || IsRising) return;
            CrouchWanted = false;
            if (OnMap)
            {
                agent.speed = speed;
                if (position.IsFinite && agent.SetDestination(UnityAxes.ToUnity(position))) return;
                agent.ResetPath();
            }
            RouteRejected?.Invoke(position);
        }

        public void SetPosture(bool down, bool rising)
        {
            bool stoodUp = IsRising && !down && !rising;
            IsDown = down;
            IsRising = rising;
            if (OnMap) agent.isStopped = down || rising;
            if (stoodUp && Alive) GotUp?.Invoke();
        }

        public void AimAt(IAimTarget target, bool hold) => Aiming?.Invoke(target, hold);
        public void ShootAt(IAimTarget target) => Shooting?.Invoke(target);
        public void Panic(Vec3 from)
        {
            Fleeing = true;
            Panicking?.Invoke(from);
        }

        public void Free()
        {
            if (!Alive) return;
            if (OnMap) agent.ResetPath();
            released = true;
            Released?.Invoke();
        }
    }
}
