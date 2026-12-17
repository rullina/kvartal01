using System;
using System.Text;
using Kvartal.Core.Controls;
using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>
    /// Реализация <see cref="IMenuUi"/> (из Core/Controls/Logic/PauseHost.cs) на uGUI:
    /// переключает экраны Title / Confirm / Pause / Death / End и панель настроек,
    /// заполняет сводку <see cref="Chapter.Summary"/> и строку статуса <see cref="MenuFlow.Status"/>,
    /// скрывает/возвращает <see cref="Objectives"/> при паузе.
    /// </summary>
    public sealed class UnityMenuUiBehaviour : MonoBehaviour, IMenuUi
    {
        public GameObject titleRoot;
        public GameObject confirmRoot;
        public GameObject pauseRoot;
        public GameObject deathRoot;
        public GameObject endRoot;
        public GameObject optionsRoot;
        public Text summaryText;
        public Text statusText;

        Chapter _chapter;
        Objectives _objectives;
        MenuFlow _menu;

        public bool InGame { get; set; }
        public bool Loading { get; set; }
        public bool DemoPanelOpen { get; set; }
        public MenuScreen LastBuiltScreen { get; private set; } = MenuScreen.None;

        public bool CanRetry => _chapter != null && _chapter.CanRetry();

        public void Bind(Chapter chapter, Objectives objectives, MenuFlow menu = null)
        {
            _chapter = chapter;
            _objectives = objectives;
            _menu = menu;
        }

        public void BuildScreen(MenuScreen screen)
        {
            LastBuiltScreen = screen;
            SetActive(titleRoot, screen == MenuScreen.Title);
            SetActive(confirmRoot, screen == MenuScreen.Confirm);
            SetActive(pauseRoot, screen == MenuScreen.Pause);
            SetActive(deathRoot, screen == MenuScreen.Death);
            SetActive(endRoot, screen == MenuScreen.End);
            SyncOptionsAndSummary();
        }

        public void SyncOptionsAndSummary()
        {
            if (_menu != null)
            {
                SetActive(optionsRoot, _menu.OptionsOpen);
                if (statusText != null) statusText.text = _menu.Status ?? "";
                if (!_menu.Visible)
                {
                    SetActive(titleRoot, false);
                    SetActive(confirmRoot, false);
                    SetActive(pauseRoot, false);
                    SetActive(deathRoot, false);
                    SetActive(endRoot, false);
                }
            }

            if (summaryText != null && _chapter != null)
            {
                var lines = _chapter.Summary();
                var sb = new StringBuilder();
                for (int i = 0; i < lines.Count; i++)
                {
                    if (i > 0) sb.Append('\n');
                    sb.Append(lines[i]);
                }
                summaryText.text = sb.ToString();
            }
        }

        public void HideObjectives() => _objectives?.Hide();

        public void ShowObjectives() { _objectives?.Show(); SetActive(pauseRoot, false); SetActive(optionsRoot, false); SyncOptionsAndSummary(); }

        public void Retry() => _chapter?.Retry();

        static void SetActive(GameObject go, bool active)
        {
            if (go != null) go.SetActive(active);
        }
    }
}
