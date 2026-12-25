using System;
using System.Collections.Generic;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>Hatch lid pivot (<see cref="ILidPivot"/>) backed by <see cref="Transform.localEulerAngles"/>.</summary>
    public sealed class UnityLidPivot : ILidPivot
    {
        readonly Transform _pivot;

        public UnityLidPivot(Transform pivot)
        {
            _pivot = pivot ?? throw new ArgumentNullException(nameof(pivot));
        }

        public float RotationZ
        {
            get => _pivot.localEulerAngles.z * Mathf.Deg2Rad;
            set
            {
                Vector3 e = _pivot.localEulerAngles;
                _pivot.localEulerAngles = new Vector3(e.x, e.y, value * Mathf.Rad2Deg);
            }
        }
    }

    /// <summary>
    /// Roof hatch adapter (<see cref="IHatch"/>) using Unity transforms and <see cref="UnityLidShieldBehaviour"/>.
    /// </summary>
    public sealed class UnityHatchAdapter : IHatch
    {
        readonly Transform _center;
        readonly Transform _topPoint;
        readonly Transform _lidPivot;
        readonly IReadOnlyList<Transform> _descendTransforms;
        readonly Func<float, float, float> _roofHeight;
        readonly Action<float> _onOpen;
        readonly Action _onInstallLid;

        public bool IsOpen { get; private set; }
        public bool LidInstalled { get; private set; }
        public float LastOpenDuration { get; private set; }

        public UnityHatchAdapter(
            Transform center,
            Transform topPoint,
            Transform lidPivot,
            IReadOnlyList<Transform> descendWaypoints,
            Func<float, float, float> roofHeight = null,
            Action<float> onOpen = null,
            Action onInstallLid = null)
        {
            _center = center ?? throw new ArgumentNullException(nameof(center));
            _topPoint = topPoint ?? throw new ArgumentNullException(nameof(topPoint));
            _lidPivot = lidPivot ?? throw new ArgumentNullException(nameof(lidPivot));
            _descendTransforms = descendWaypoints ?? Array.Empty<Transform>();
            _roofHeight = roofHeight;
            _onOpen = onOpen;
            _onInstallLid = onInstallLid;
        }

        public Vec3 Center => YarikAxes.ToStory(_center.position);
        public Vec3 TopPoint => YarikAxes.ToStory(_topPoint.position);
        public Vec3 LidPivotPosition => YarikAxes.ToStory(_lidPivot.position);

        public float RoofHeight(float x, float z)
        {
            if (_roofHeight != null) return _roofHeight(x, z);
            return _topPoint.position.y;
        }

        public IReadOnlyList<Vec3> DescendPath
        {
            get
            {
                var path = new Vec3[_descendTransforms.Count];
                for (int i = 0; i < _descendTransforms.Count; i++)
                    path[i] = YarikAxes.ToStory(_descendTransforms[i].position);
                return path;
            }
        }

        public void Open(float seconds)
        {
            IsOpen = true;
            LastOpenDuration = seconds;
            _onOpen?.Invoke(seconds);
        }

        public void InstallLid()
        {
            LidInstalled = true;
            _onInstallLid?.Invoke();
        }
    }
}
