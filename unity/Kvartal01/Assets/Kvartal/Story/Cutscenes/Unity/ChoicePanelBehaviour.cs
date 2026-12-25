using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.Story.Cutscenes.UnityAdapters
{
    /// <summary>
    /// uGUI choice panel wrapper (<see cref="ChoicePanelState"/> from choice_panel.gd, U-13).
    /// Bind Toggle and advance the 0.28 s timer via Time.deltaTime (paused when Time.timeScale == 0).
    /// When <see cref="StoryDirectorBehaviour"/> controls the panel, it sets <see cref="tickInUpdate"/> = false
    /// to avoid ticking the timer twice per frame.
    /// </summary>
    public sealed class ChoicePanelBehaviour : MonoBehaviour
    {
        public GameObject panelRoot;
        public Text titleText;
        public Toggle confirmToggle;
        public Text optionLabel;
        public bool tickInUpdate = true;

        ChoicePanelState _state;
        bool _syncing;

        public ChoicePanelState State => _state;

        public void Bind(ChoicePanelState state)
        {
            if (_state != null)
                _state.Confirmed -= HandleConfirmed;
            if (confirmToggle != null)
                confirmToggle.onValueChanged.RemoveListener(HandleToggleChanged);

            _state = state;
            if (_state != null)
                _state.Confirmed += HandleConfirmed;
            if (confirmToggle != null)
                confirmToggle.onValueChanged.AddListener(HandleToggleChanged);

            SyncView();
        }

        public void SyncView()
        {
            if (_state == null) return;
            if (panelRoot != null) panelRoot.SetActive(_state.Visible);
            if (titleText != null) titleText.text = _state.Title;
            if (optionLabel != null) optionLabel.text = _state.OptionText;
            if (confirmToggle != null)
            {
                _syncing = true;
                confirmToggle.isOn = _state.Checked;
                _syncing = false;
            }
        }

        void Update()
        {
            if (!tickInUpdate || _state == null) return;
            _state.Tick(Time.deltaTime);
            SyncView();
        }

        void HandleToggleChanged(bool on)
        {
            if (_syncing || _state == null) return;
            if (on) _state.SetChecked(true);
        }

        void HandleConfirmed()
        {
            SyncView();
        }

        void OnDestroy()
        {
            if (_state != null) _state.Confirmed -= HandleConfirmed;
            if (confirmToggle != null) confirmToggle.onValueChanged.RemoveListener(HandleToggleChanged);
        }
    }
}
