using System;

namespace Kvartal.Story.Cutscenes
{
    /// <summary>
    /// Чистая логика карточки выбора (порт scripts/story/choice_panel.gd, U-13).
    /// Режим по умолчанию: «ЯРИК / [ ] УБИТЬ ИХ ВСЕХ».
    /// Режим переклички (rollcall): «СТАДИОН   /   ВХОДЯЩИЙ / [ ] ПРИНЯТЬ ВЫЗОВ».
    /// Подтверждение: галочка, Пробел, Enter или NumpadEnter → задержка 0,28 с (с учётом паузы) → Confirmed и закрытие.
    /// Тексты перенесены дословно из choice_panel.gd без смягчения и отсебятины.
    /// </summary>
    public sealed class ChoicePanelState
    {
        public const float ConfirmDelaySeconds = 0.28f;
        public const string DefaultTitle = "ЯРИК";
        public const string DefaultOption = "УБИТЬ ИХ ВСЕХ";
        public const string RollcallTitle = "СТАДИОН   /   ВХОДЯЩИЙ";
        public const string RollcallOption = "ПРИНЯТЬ ВЫЗОВ";

        public event Action Confirmed;

        public bool Visible { get; private set; }
        public bool Rollcall { get; private set; }
        public string Title => Rollcall ? RollcallTitle : DefaultTitle;
        public string OptionText => Rollcall ? RollcallOption : DefaultOption;
        public bool Checked { get; private set; }
        public bool PendingConfirm { get; private set; }
        public float ConfirmTimer { get; private set; }
        public bool Closed { get; private set; }

        public void Show(bool rollcall = false)
        {
            Rollcall = rollcall;
            Visible = true;
            Checked = false;
            PendingConfirm = false;
            ConfirmTimer = 0f;
            Closed = false;
        }

        public void Hide()
        {
            Visible = false;
            Checked = false;
            PendingConfirm = false;
            ConfirmTimer = 0f;
        }

        /// <summary>Переключение галочки (от UI Toggle или клавиатуры). Повторное включение безопасно игнорируется.</summary>
        public void SetChecked(bool on)
        {
            if (!Visible || Closed) return;
            Checked = on;
            if (on && !PendingConfirm)
            {
                PendingConfirm = true;
                ConfirmTimer = 0f;
            }
        }

        /// <summary>
        /// Нажатие клавиши подтверждения (Пробел, Enter, NumpadEnter).
        /// Возвращает true, если событие поглощено видимой карточкой.
        /// </summary>
        public bool HandleConfirmKey(bool pressed, bool echo)
        {
            if (!Visible || Closed) return false;
            if (!pressed || echo) return false;
            SetChecked(true);
            return true;
        }

        /// <summary>
        /// Шаг таймера подтверждения (в Unity передавать Time.deltaTime: в Godot create_timer(0.28, false)
        /// стоит на паузе вместе с деревом).
        /// </summary>
        public void Tick(float dt)
        {
            if (!Visible || !PendingConfirm || Closed) return;
            if (dt <= 0f) return;
            ConfirmTimer += dt;
            if (ConfirmTimer >= ConfirmDelaySeconds)
            {
                PendingConfirm = false;
                Visible = false;
                Closed = true;
                Confirmed?.Invoke();
            }
        }
    }
}
