using System;
using UnityEngine;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>
    /// Тонкая обвязка ядра состояния (<see cref="Settings"/>, <see cref="Objectives"/>, <see cref="Route"/>,
    /// <see cref="Chapter"/>, <see cref="MenuFlow"/>) в Unity:
    /// - Update исполняет отложенные действия <see cref="UnityChapterWorld.FlushDeferred"/>;
    /// - часы главы <see cref="Chapter.Tick"/> идут по реальному времени при замедлении Q (dt / timeScale)
    ///   и стоят на паузе при MenuFlow.Paused или Time.timeScale == 0;
    /// - связывает Route.Reached → Chapter.Checkpoint и Settings.Changed → FOV камеры;
    /// - OnApplicationQuit вызывает Chapter.OnLeave.
    /// </summary>
    public sealed class CoreStateBehaviour : MonoBehaviour
    {
        Settings _settings;
        Objectives _objectives;
        Route _route;
        Chapter _chapter;
        MenuFlow _menu;
        UnityChapterWorld _chapterWorld;
        UnityCameraFovSync _fovSync;
        IMarkerCamera _markerCamera;
        ObjectivesOverlayBehaviour _objectivesView;
        UnityMenuUiBehaviour _menuUi;
        Func<RouteInput> _routeInputProvider;

        public Settings Settings => _settings;
        public Objectives Objectives => _objectives;
        public Route Route => _route;
        public Chapter Chapter => _chapter;
        public MenuFlow Menu => _menu;

        public void Bind(
            Settings settings,
            Objectives objectives,
            Route route,
            Chapter chapter,
            UnityChapterWorld chapterWorld,
            MenuFlow menu = null,
            UnityCameraFovSync fovSync = null,
            IMarkerCamera markerCamera = null,
            ObjectivesOverlayBehaviour objectivesView = null,
            UnityMenuUiBehaviour menuUi = null,
            Func<RouteInput> routeInputProvider = null)
        {
            UnbindEvents();

            _settings = settings;
            _objectives = objectives;
            _route = route;
            _chapter = chapter;
            _chapterWorld = chapterWorld;
            _menu = menu;
            _fovSync = fovSync;
            _markerCamera = markerCamera;
            _objectivesView = objectivesView;
            _menuUi = menuUi;
            _routeInputProvider = routeInputProvider;

            if (_chapterWorld != null && _menu != null)
                _chapterWorld.Menu = _menu;

            if (_route != null && _chapter != null)
            {
                _route.Restoring = () => _chapter.Restoring;
                _route.Reached += OnRouteReached;
            }

            if (_settings != null && _fovSync != null)
            {
                _settings.Changed += OnSettingsChanged;
                _fovSync.Apply();
            }
        }

        public void StepFrame(float deltaTime, float timeScale, float screenWidth, float screenHeight)
        {
            _chapterWorld?.FlushDeferred();

            RouteInput input = _routeInputProvider != null ? _routeInputProvider() : null;
            bool paused = (_menu != null && _menu.Paused) || timeScale <= 0f;

            if (_chapter != null && !paused && input != null)
            {
                _chapter.Tick(deltaTime, timeScale, input.Loading, input.ControlsEnabled, input.Downed, input.PlayerPos);
            }

            if (_route != null && input != null)
            {
                input.Paused = paused;
                _route.Tick(input);
            }

            if (_objectivesView != null && _objectives != null)
            {
                bool markerEnabled = _settings == null || _settings.Marker;
                _objectivesView.Refresh(_objectives, _markerCamera, screenWidth, screenHeight, markerEnabled);
            }

            _menuUi?.SyncOptionsAndSummary();
        }

        void Update() => StepFrame(Time.deltaTime, Time.timeScale, Screen.width, Screen.height);

        void OnApplicationQuit()
        {
            if (_chapter != null)
            {
                RouteInput input = _routeInputProvider != null ? _routeInputProvider() : null;
                _chapter.OnLeave(input != null && input.Downed);
            }
        }

        void OnDestroy()
        {
            UnbindEvents();
            _route?.Dispose();
        }

        void OnRouteReached(string id, int wave)
        {
            RouteInput input = _routeInputProvider != null ? _routeInputProvider() : null;
            bool downed = input != null && input.Downed;
            _chapter?.Checkpoint(id, wave, downed);
        }

        void OnSettingsChanged() => _fovSync?.Apply();

        void UnbindEvents()
        {
            if (_route != null) _route.Reached -= OnRouteReached;
            if (_settings != null) _settings.Changed -= OnSettingsChanged;
        }
    }
}
