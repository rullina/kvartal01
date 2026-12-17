using System;
using System.Collections.Generic;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>Ось крышки люка (<see cref="ILidPivot"/>) поверх <see cref="Transform.localEulerAngles"/>.</summary>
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
    /// Адаптер люка с крыши (<see cref="IHatch"/>) поверх Unity-трансформов и <see cref="UnityLidShieldBehaviour"/>.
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

        public Kvartal.Story.Vec3 Center => YarikAxes.ToStory(_center.position);
        public Kvartal.Story.Vec3 TopPoint => YarikAxes.ToStory(_topPoint.position);
        public Kvartal.Story.Vec3 LidPivotPosition => YarikAxes.ToStory(_lidPivot.position);

        public float RoofHeight(float x, float z)
        {
            if (_roofHeight != null) return _roofHeight(x, z);
            return _topPoint.position.y;
        }

        public IReadOnlyList<Kvartal.Story.Vec3> DescendPath
        {
            get
            {
                var path = new Kvartal.Story.Vec3[_descendTransforms.Count];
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
