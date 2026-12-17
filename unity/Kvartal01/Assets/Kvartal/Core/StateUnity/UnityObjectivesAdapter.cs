using System;
using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>Подвижная цель (<see cref="IGoalTarget"/>) поверх Unity <see cref="Transform"/>.</summary>
    public sealed class UnityGoalTarget : IGoalTarget
    {
        readonly Transform _transform;

        public UnityGoalTarget(Transform transform)
        {
            _transform = transform;
        }

        public bool IsValid => _transform != null && _transform.gameObject.activeInHierarchy;
        public Vec3 Position => _transform != null ? CoreStateAxes.ToCore(_transform.position) : Vec3.Zero;
    }

    /// <summary>
    /// Камера маркера цели (<see cref="IMarkerCamera"/>) поверх Unity <see cref="Camera"/>.
    /// Переводит экранную координату Y из системы Unity (снизу вверх) в систему <see cref="ObjectiveMarker"/> (сверху вниз).
    /// </summary>
    public sealed class UnityMarkerCamera : IMarkerCamera
    {
        readonly Camera _camera;
        readonly Func<float> _screenHeight;

        public UnityMarkerCamera(Camera camera, Func<float> screenHeight = null)
        {
            _camera = camera ?? throw new ArgumentNullException(nameof(camera));
            _screenHeight = screenHeight ?? (() => Screen.height);
        }

        public Vec3 Position => CoreStateAxes.ToCore(_camera.transform.position);

        public bool IsBehind(Vec3 world)
        {
            Vector3 toTarget = CoreStateAxes.ToUnity(world) - _camera.transform.position;
            return Vector3.Dot(_camera.transform.forward, toTarget) <= 0f;
        }

        public Vec2 Unproject(Vec3 world)
        {
            Vector3 sp = _camera.WorldToScreenPoint(CoreStateAxes.ToUnity(world));
            float h = _screenHeight();
            return new Vec2(sp.x, h - sp.y);
        }

        public Vec3 ToLocal(Vec3 world)
        {
            Vector3 local = _camera.transform.InverseTransformPoint(CoreStateAxes.ToUnity(world));
            return new Vec3(local.x, local.y, -local.z);
        }
    }

    /// <summary>uGUI-отображение плашки текущей цели и экранного маркера расстояния (<see cref="ObjectiveMarker"/>).</summary>
    public sealed class ObjectivesOverlayBehaviour : MonoBehaviour
    {
        public GameObject panelRoot;
        public RectTransform panelRect;
        public Text captionText;

        public GameObject markerRoot;
        public RectTransform markerRect;
        public Text markerDistanceText;

        public MarkerShape LastMarker { get; private set; }

        public void Refresh(Objectives objectives, IMarkerCamera camera, float width, float height, bool markerEnabled)
        {
            if (objectives == null) return;

            bool visible = objectives.Visible;
            if (panelRoot != null) panelRoot.SetActive(visible);
            if (captionText != null) captionText.text = objectives.Caption;
            if (panelRect != null)
                panelRect.anchoredPosition = new Vector2(panelRect.anchoredPosition.x, -objectives.PanelTop);

            MarkerShape shape = visible
                ? ObjectiveMarker.Compute(objectives.Current, camera, new Vec2(width, height), markerEnabled)
                : null;
            LastMarker = shape;

            if (markerRoot != null) markerRoot.SetActive(shape != null);
            if (shape != null)
            {
                if (markerRect != null)
                    markerRect.anchoredPosition = new Vector2(shape.Point.X, -shape.Point.Y);
                if (markerDistanceText != null)
                    markerDistanceText.text = shape.Label;
            }
        }
    }
}
