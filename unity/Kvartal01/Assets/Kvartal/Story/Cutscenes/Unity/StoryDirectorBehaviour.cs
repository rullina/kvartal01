using UnityEngine;
using UnityEngine.InputSystem;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// Тонкая обвязка режиссёра катсцен в Unity:
    /// FixedUpdate шагает <see cref="Timeline.Tick"/> (аналог _physics_process в Godot),
    /// Update опрашивает Input System, шагает карточку выбора и обновляет <see cref="StoryOverlayBehaviour"/>,
    /// потеря фокуса сбрасывает удержание Пробела.
    /// </summary>
    public sealed class StoryDirectorBehaviour : MonoBehaviour
    {
        Timeline _timeline;
        ChoicePanelState _choice;
        StoryInputPoller _poller;
        StoryOverlayBehaviour _overlayView;
        ChoicePanelBehaviour _choiceView;

        public Timeline Timeline => _timeline;
        public ChoicePanelState Choice => _choice;

        public void Bind(
            Timeline timeline,
            ChoicePanelState choice = null,
            StoryOverlayBehaviour overlayView = null,
            ChoicePanelBehaviour choiceView = null,
            Key interactKey = Key.E)
        {
            _timeline = timeline;
            _choice = choice;
            _overlayView = overlayView;
            _choiceView = choiceView;
            _poller = timeline != null ? new StoryInputPoller(timeline, choice, interactKey) : null;
            if (_choiceView != null && _choice != null)
            {
                _choiceView.tickInUpdate = false;
                _choiceView.Bind(_choice);
            }
        }

        public void StepFixed(float fixedDeltaTime, float timeScale)
        {
            if (_timeline != null && _timeline.Active)
                _timeline.Tick(fixedDeltaTime, timeScale);
        }

        public void StepFrame(float deltaTime, Keyboard keyboard, float screenWidth, float screenHeight)
        {
            if (_poller != null)
                _poller.Poll(keyboard);

            if (_choice != null)
            {
                _choice.Tick(deltaTime);
                if (_choiceView != null) _choiceView.SyncView();
            }

            if (_timeline != null && !_timeline.Active)
            {
                // Вне катсцены субтитры речи Ярика всё равно должны тикать и гаснуть по таймеру.
                _timeline.Overlay.Tick(deltaTime);
            }

            if (_overlayView != null && _timeline != null)
                _overlayView.Refresh(_timeline.Overlay, screenWidth, screenHeight);
        }

        void FixedUpdate() => StepFixed(Time.fixedDeltaTime, Time.timeScale);

        void Update() => StepFrame(Time.deltaTime, Keyboard.current, Screen.width, Screen.height);

        void OnApplicationFocus(bool focused)
        {
            if (!focused && _timeline != null)
                _timeline.FocusLost();
        }
    }
}
