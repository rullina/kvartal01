using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>Yarik's carried rifle or crate (<see cref="ICarryProp"/>).</summary>
    public sealed class UnityCarryProp : ICarryProp
    {
        readonly Transform _transform;
        readonly Transform _leftHandBone;

        public UnityCarryProp(Transform transform, Transform leftHandBone = null)
        {
            _transform = transform ?? throw new ArgumentNullException(nameof(transform));
            _leftHandBone = leftHandBone;
        }

        public bool Visible
        {
            get => _transform.gameObject.activeSelf;
            set => _transform.gameObject.SetActive(value);
        }

        public Vec3 Position
        {
            get => YarikAxes.ToStory(_transform.position);
            set => _transform.position = YarikAxes.ToUnity(value);
        }

        public void AttachToLeftHand(float[] carryPose)
        {
            if (_leftHandBone != null)
                _transform.SetParent(_leftHandBone, false);

            YarikAxes.CarryPoseToUnity(carryPose, out Vector3 localPos, out Quaternion localRot);
            _transform.localPosition = localPos;
            _transform.localRotation = localRot;
        }
    }

    /// <summary>Pushable desk (<see cref="IDesk"/>) backed by a Unity <see cref="Rigidbody"/>.</summary>
    public sealed class UnityDesk : IDesk
    {
        readonly Rigidbody _body;

        public UnityDesk(Rigidbody body) { _body = body; }

        public bool IsValid => _body != null && _body.gameObject.activeInHierarchy;

        public Vec3 Position => _body != null ? YarikAxes.ToStory(_body.position) : Vec3.Zero;

        public bool Frozen
        {
            get => _body == null || _body.isKinematic;
            set { if (_body != null) _body.isKinematic = value; }
        }

        public Vec3 LinearVelocity
        {
            get => _body != null ? YarikAxes.ToStory(_body.linearVelocity) : Vec3.Zero;
            set { if (_body != null) _body.linearVelocity = YarikAxes.ToUnity(value); }
        }
    }

    /// <summary>Cover object (<see cref="ICoverObject"/>) backed by a <see cref="Transform"/>.</summary>
    public sealed class UnityCoverObject : ICoverObject
    {
        readonly Transform _transform;

        public UnityCoverObject(Transform transform)
        {
            _transform = transform ?? throw new ArgumentNullException(nameof(transform));
        }

        public Vec3 Position => YarikAxes.ToStory(_transform.position);
    }

    /// <summary>Outside threat to the leader at the windows (<see cref="IThreat"/>).</summary>
    public sealed class UnityThreatRef : IThreat
    {
        readonly Transform _transform;
        readonly Func<bool> _isAlive;

        public UnityThreatRef(Transform transform, Func<bool> isAlive)
        {
            _transform = transform ?? throw new ArgumentNullException(nameof(transform));
            _isAlive = isAlive ?? (() => true);
        }

        public Vec3 Position => YarikAxes.ToStory(_transform.position);
        public bool Alive => _transform != null && _transform.gameObject.activeInHierarchy && _isAlive();
    }

    /// <summary>Threat registry by group ("swat", "police", "heli") for <see cref="YarikLeader"/>.</summary>
    public sealed class UnityThreatRegistry : IThreatSource
    {
        readonly Dictionary<string, List<IThreat>> _groups = new Dictionary<string, List<IThreat>>(StringComparer.Ordinal);

        public void Register(string group, IThreat threat)
        {
            if (string.IsNullOrEmpty(group) || threat == null) return;
            if (!_groups.TryGetValue(group, out List<IThreat> list))
            {
                list = new List<IThreat>();
                _groups[group] = list;
            }
            if (!list.Contains(threat)) list.Add(threat);
        }

        public void Unregister(string group, IThreat threat)
        {
            if (string.IsNullOrEmpty(group) || threat == null) return;
            if (_groups.TryGetValue(group, out List<IThreat> list)) list.Remove(threat);
        }

        public IEnumerable<IThreat> InGroups(params string[] groups)
        {
            if (groups == null) yield break;
            for (int i = 0; i < groups.Length; i++)
            {
                string g = groups[i];
                if (g == null || !_groups.TryGetValue(g, out List<IThreat> list)) continue;
                for (int j = 0; j < list.Count; j++)
                    yield return list[j];
            }
        }
    }
}
