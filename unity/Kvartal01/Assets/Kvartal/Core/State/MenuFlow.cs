using System;

namespace Kvartal.Core.State
{
    public enum MenuScreen { None, Title, Confirm, Pause, Death, End }

    /// <summary>Game services required by the menu.</summary>
    public interface IMenuHost
    {
        bool InGame { get; }
        /// <summary>Loading in progress (get_meta("loader")).</summary>
        bool Loading { get; }
        /// <summary>Demo panel open. Esc cannot open the pause menu.</summary>
        bool DemoPanelOpen { get; }
        bool CanRetry { get; }
        /// <summary>Freeze the world. Release held actions and aim, pause the tree and show the cursor.</summary>
        void FreezeWorld();
        void ResumeWorld();
        void HideObjectives();
        void ShowObjectives();
        void BuildScreen(MenuScreen screen);
        void Retry();
    }

    /// <summary>
    /// Button and pause logic from scripts/core/menu.gd with key capture from settings_panel.gd.
    /// The menu runs while the tree, world and chapter timers are paused.
    /// </summary>
    public sealed class MenuFlow
    {
        readonly IMenuHost _host;
        readonly Settings _settings;

        public MenuScreen Screen { get; private set; } = MenuScreen.None;
        public bool Visible { get; private set; }
        public bool Paused { get; private set; }
        public bool Busy;

        public bool OptionsOpen { get; private set; }
        /// <summary>Action waiting for a key. 0 means no capture.</summary>
        public int Capture { get; private set; }
        public string Status { get; private set; } = "";

        public MenuFlow(IMenuHost host, Settings settings)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            if (!host.InGame) Build(MenuScreen.Title);
        }

        void Build(MenuScreen screen)
        {
            Screen = screen;
            Visible = true;
            _host.BuildScreen(screen);
        }

        /// <summary>Key press (physicalKey from input). True means consumed.</summary>
        public bool HandleKey(int physicalKey, bool pressed, bool echo, int keycode = 0)
        {
            if (Busy || !pressed || echo) return false;
            int code = _settings.Code(physicalKey, keycode);
            if (OptionsOpen)
            {
                if (Capture != 0) return HandleCapture(physicalKey != 0 ? physicalKey : keycode);
                if (code == K.Escape) { CloseOptions(); return true; }
                return false;
            }
            if (code == K.Escape)
            {
                if (!Visible)
                {
                    if (!_host.InGame || _host.Loading || _host.DemoPanelOpen) return false;
                    Freeze(MenuScreen.Pause);
                }
                else if (Screen == MenuScreen.Pause) Resume();
                else if (Screen == MenuScreen.Confirm) Build(MenuScreen.Title);
                else return false;
            }
            else if (code == K.B && _host.InGame && _host.CanRetry && Screen != MenuScreen.End)
            {
                Retry();
            }
            else return false;
            return true;
        }

        void Freeze(MenuScreen which)
        {
            _host.HideObjectives();
            if (!Paused)
            {
                Paused = true;
                _host.FreezeWorld();
            }
            Build(which);
        }

        public void Resume()
        {
            _host.ShowObjectives();
            Visible = false;
            Screen = MenuScreen.None;
            Paused = false;
            _host.ResumeWorld();
        }

        public void Retry()
        {
            if (!_host.CanRetry) return;
            if (Visible) Resume();
            _host.Retry();
        }

        /// <summary>Chapter finished or player died.</summary>
        public void ShowResult(bool finished) => Freeze(finished ? MenuScreen.End : MenuScreen.Death);

        public void ShowConfirm() => Build(MenuScreen.Confirm);
        public void ShowTitle() => Build(MenuScreen.Title);

        // ---------- Settings ----------

        public void OpenOptions()
        {
            OptionsOpen = true;
            Capture = 0;
            Status = "Изменения сохраняются при выходе из настроек";
        }

        bool _saveFailed;

        /// <summary>Close settings. If saving fails, the first Esc warns and the second exits without saving.</summary>
        public void CloseOptions()
        {
            if (!_settings.Save() && !_saveFailed)
            {
                _saveFailed = true;
                Status = "Ошибка записи. Ещё раз Esc — выйти без сохранения.";
                return;
            }
            _saveFailed = false;
            OptionsOpen = false;
            Capture = 0;
        }

        public void BeginBind(int action)
        {
            CancelBind();
            Capture = action;
            Status = "Занятые клавиши поменяются местами     ·     Esc   Отмена";
        }

        public void CancelBind()
        {
            Capture = 0;
            Status = "Изменения сохраняются при выходе из настроек";
        }

        public void ResetKeys()
        {
            _settings.ResetKeys();
            CancelBind();
            _settings.RaiseChanged();
        }

        bool HandleCapture(int key)
        {
            if (key == K.Escape) CancelBind();
            else if (_settings.BindKey(Capture, key))
            {
                CancelBind();
                _settings.RaiseChanged();
            }
            else Status = "Эта клавиша зарезервирована. Выберите другую.";
            return true;
        }

        /// <summary>Mouse click cancels capture as in the settings panel.</summary>
        public void MouseClick()
        {
            if (Capture != 0) CancelBind();
        }
    }
}
