using System;

namespace Kvartal.Core.State
{
    public enum MenuScreen { None, Title, Confirm, Pause, Death, End }

    /// <summary>Что меню просит у игры.</summary>
    public interface IMenuHost
    {
        bool InGame { get; }
        /// <summary>Идёт загрузка (get_meta("loader")).</summary>
        bool Loading { get; }
        /// <summary>Открыта панель демонстрации: пауза по Esc не открывается.</summary>
        bool DemoPanelOpen { get; }
        bool CanRetry { get; }
        /// <summary>Остановить мир: отпустить удержание и прицел, пауза дерева, курсор виден.</summary>
        void FreezeWorld();
        void ResumeWorld();
        void HideObjectives();
        void ShowObjectives();
        void BuildScreen(MenuScreen screen);
        void Retry();
    }

    /// <summary>
    /// Порт логики scripts/core/menu.gd и захвата клавиши из settings_panel.gd: какие кнопки что делают,
    /// как пауза замораживает мир. Меню работает при остановленном дереве: мир и таймеры главы на паузе.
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
        /// <summary>Действие, ожидающее клавишу; 0 — захвата нет.</summary>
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

        /// <summary>Нажатие клавиши (physicalKey из ввода). true — событие поглощено.</summary>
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

        /// <summary>Глава закончена или игрок погиб.</summary>
        public void ShowResult(bool finished) => Freeze(finished ? MenuScreen.End : MenuScreen.Death);

        public void ShowConfirm() => Build(MenuScreen.Confirm);
        public void ShowTitle() => Build(MenuScreen.Title);

        // ---------- настройки ----------

        public void OpenOptions()
        {
            OptionsOpen = true;
            Capture = 0;
            Status = "Изменения сохраняются при выходе из настроек";
        }

        bool _saveFailed;

        /// <summary>Закрыть настройки. Если запись не удалась, первый Esc предупреждает, второй выходит без сохранения.</summary>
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

        /// <summary>Клик мышью отменяет захват (как в панели настроек).</summary>
        public void MouseClick()
        {
            if (Capture != 0) CancelBind();
        }
    }
}
