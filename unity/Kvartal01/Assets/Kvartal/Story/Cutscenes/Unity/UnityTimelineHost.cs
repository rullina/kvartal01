using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Хуки мира (игрок, HUD, Ярик), которые timeline.gd сохраняет в Begin и возвращает в End.
    /// Позволяет подключить адаптер до готовности всех сцен и проверять его изолированно.
    /// </summary>
    public interface IStorySceneBridge
    {
        /// <summary>Отменить действия Ярика, запереть и спрятать игрока, спрятать HUD; вернуть снимок мира.</summary>
        object CaptureAndLockWorld();

        /// <summary>Вернуть состояние игрока, HUD и Ярика из снимка и заблокировать зажатый прыжок (block_held_jump).</summary>
        void RestoreWorld(object worldSnapshot);
    }

    /// <summary>
    /// Реализация <see cref="ITimelineHost"/> для Unity: управляет камерой катсцены (<see cref="Camera"/>),
    /// зеркалит координаты Godot → Unity (<see cref="StoryAxes"/>) и сохраняет/возвращает камеру игрока и мир.
    /// </summary>
    public sealed class UnityTimelineHost : ITimelineHost
    {
        sealed class HostSnapshot
        {
            public Camera PreviousCamera;
            public bool PreviousCameraEnabled;
            public object WorldSnapshot;
        }

        readonly Camera _storyCamera;
        readonly Camera _playerCamera;
        readonly IStorySceneBridge _bridge;
        readonly Func<Camera> _activeCameraProvider;

        public UnityTimelineHost(
            Camera storyCamera,
            Camera playerCamera = null,
            IStorySceneBridge bridge = null,
            Func<Camera> activeCameraProvider = null)
        {
            _storyCamera = storyCamera ?? throw new ArgumentNullException(nameof(storyCamera));
            _playerCamera = playerCamera;
            _bridge = bridge;
            _activeCameraProvider = activeCameraProvider ?? (() => Camera.main);
            SyncClipPlanes();
            _storyCamera.enabled = false;
        }

        public void SyncClipPlanes()
        {
            if (_playerCamera == null) return;
            _storyCamera.nearClipPlane = _playerCamera.nearClipPlane;
            _storyCamera.farClipPlane = _playerCamera.farClipPlane;
        }

        public object Begin()
        {
            Camera active = _activeCameraProvider != null ? _activeCameraProvider() : null;
            Camera previous = active != null ? active : _playerCamera;
            var snapshot = new HostSnapshot
            {
                PreviousCamera = previous,
                PreviousCameraEnabled = previous != null && previous.enabled,
                WorldSnapshot = _bridge?.CaptureAndLockWorld(),
            };

            if (_playerCamera != null)
            {
                SyncClipPlanes();
                _storyCamera.transform.position = _playerCamera.transform.position;
                _storyCamera.transform.rotation = _playerCamera.transform.rotation;
                _storyCamera.fieldOfView = _playerCamera.fieldOfView;
            }

            if (previous != null && previous != _storyCamera)
                previous.enabled = false;
            _storyCamera.enabled = true;
            return snapshot;
        }

        public void End(object snapshot)
        {
            var saved = snapshot as HostSnapshot;
            _storyCamera.enabled = false;

            if (saved != null && saved.PreviousCamera != null)
                saved.PreviousCamera.enabled = saved.PreviousCameraEnabled;
            else if (_playerCamera != null)
                _playerCamera.enabled = true;

            _bridge?.RestoreWorld(saved?.WorldSnapshot);
        }

        public void SetCamera(Vec3 eye, Vec3 focus, float fov)
        {
            Vector3 unityEye = StoryAxes.ToUnity(eye);
            Vector3 unityFocus = StoryAxes.ToUnity(focus);
            _storyCamera.transform.position = unityEye;
            _storyCamera.transform.LookAt(unityFocus);
            _storyCamera.fieldOfView = fov;
        }
    }
}
