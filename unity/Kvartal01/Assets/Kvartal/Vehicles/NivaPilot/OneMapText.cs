namespace Kvartal.Vehicles.Pilot
{
    // The integrated player has a Russian HUD. Keep object names, saves and other build strings stable.
    public static class OneMapText
    {
        public static string Ui(string value)
        {
#if KVARTAL_ONE_MAP
            if (string.IsNullOrEmpty(value)) return value;
            if (value.StartsWith("Slot ") || value.StartsWith("Auto - "))
                return value.Replace("Slot ","Слот ").Replace("Auto - ","Авто - ").Replace(" - empty"," · пусто")
                    .Replace(" - damaged"," · повреждён").Replace(" - Start"," · старт").Replace(" - Niva"," · Нива")
                    .Replace(" - Range"," · рубеж").Replace(" - Complete"," · пройдено").Replace(" (backup)"," (копия)");
            if (value.StartsWith("Blood stains    ")) return value.Replace("Blood stains    ","Следы крови   ").Replace("Off","выкл.");
            if (value.StartsWith("Select again to save in slot ")) return "Нажмите ещё раз для сохранения и выхода.";
            return value switch
            {
                "Paused" => "Пауза",
                "Up / Down   Navigate      Left / Right   Adjust      Enter   Select      Esc   Resume" =>
                    "Стрелки   Выбор и настройка      Enter   Принять      Esc   Вернуться",
                "SESSION" => "ИГРА", "SETTINGS" => "НАСТРОЙКИ", "CONTROLS" => "УПРАВЛЕНИЕ",
                "Resume" => "Вернуться в игру", "Restart Tavda" => "Вернуться к старту", "Restart" or "Restart courtyard" => "Начать заново",
                "Continue latest" => "Продолжить", "Change slot" => "Выбрать слот",
                "Save game" => "Сохранить", "Load game" => "Загрузить",
                "Save and quit" => "Сохранить и выйти", "Confirm save and quit" => "Сохранить и выйти?",
                "Quit" => "Выйти из игры", "Confirm quit" => "Точно выйти?",
                "Save unavailable" => "Запись недоступна", "No save available" => "Нет сохранения",
                "Mouse sensitivity" => "Чувствительность", "Master volume" => "Громкость",
                "Field of view" => "Поле зрения", " deg" => "°",
                "Lighting" => "Освещение", "Lighting    Day" => "Освещение   День",
                "Lighting    Evening" => "Освещение   Вечер", "Lighting unavailable" => "Свет недоступен",
                "Cutscenes" => "Вставки", "Cutscenes    On" => "Вставки   вкл.",
                "Cutscenes    Off" => "Вставки   выкл.", "Cutscenes unavailable" => "Вставки недоступны",
                "Stains unavailable" => "Следы недоступны", "Blood stains" => "Следы крови",
                "WASD   Move      Mouse   Look\nShift   Run      Space   Jump\nCtrl / C   Crouch      Z   Prone" =>
                    "WASD   Ходьба     Shift   Бег\nПробел   Прыжок     Z   Лечь\nCtrl / C   Присесть",
                "E   Enter / exit      C   Camera\nWASD   Drive      Space   Brake\nR   Right and repair car" =>
                    "E   Сесть или выйти     C   Камера\nWASD   Ехать     Пробел   Тормоз\nR   Вернуть на колёса и починить",
                "Replay the completed mission from the start?" => "Пройти задание ещё раз?",
                "Restart from the current checkpoint?" => "Начать с контрольной точки?",
                "Unsaved actions will be lost. Your save file will stay intact." =>
                    "Несохранённые действия пропадут. Сохранения останутся.",
                "Cancel" => "Отмена", "Confirm restart" => "Начать заново",
                "Arrow keys   Choose      Enter   Select      Esc   Cancel" => "Стрелки   Выбор     Enter   Принять     Esc   Отмена",
                "Select again to cycle through the three manual slots and autosave." => "Повторное нажатие меняет слот. Доступны три ручных и автосохранение.",
                "Checkpoint saved." => "Контрольная точка сохранена.",
                "Select Quit again to exit. Unsaved progress will be lost." => "Нажмите ещё раз, чтобы выйти из игры.",
                "Some settings are unavailable. Resume to continue." => "Часть настроек недоступна. Вернитесь в игру.",
                "Setting unavailable. Try again after resuming." => "Настройка недоступна. Попробуйте позже.",
                "Restart failed. Retry or cancel." or "Restart unavailable. Retry or cancel." => "Не удалось начать заново. Повторите или отмените.",
                "Action failed. Try again or resume." or "Restart failed. Try again or resume." => "Не удалось выполнить действие. Вернитесь в игру.",
                "Save failed. Press again to continue." => "Ошибка записи. Для продолжения нажмите ещё раз.",
                "Save failed. Retry or resume." or "Save failed. Still paused. Retry or resume." or
                    "Save failed. Retry or resume without saving." => "Не удалось сохранить. Повторите или вернитесь в игру.",
                "Cannot load this save. Your game is still paused." or "Cannot continue. Select another slot." => "Не удалось загрузить. Выберите другой слот.",
                "Cannot reload Tavda. Resume to continue." or "Cannot reload this scene. Resume to continue." => "Не удалось перезапустить. Вернитесь в игру.",
                "Settings could not be saved. Retry or resume." => "Не удалось сохранить настройки. Попробуйте ещё раз.",
                "Loading..." => "Загрузка…",
                "Autosave failed" => "Ошибка автосохранения", "Use a manual save" => "Сохранитесь вручную",
                "Backup recovered" => "Загружена резервная копия", "Previous checkpoint loaded" => "Возврат к предыдущей точке",
                "3/3  Range complete" => "3/3   Мишень поражена",
                "Restart to play again" => "M   Карта Тавды      B   Повторить",
                "3/3  Return to the range" => "3/3   Вернитесь на рубеж",
                "1/3  Find the Niva" => "1/3   Найдите Ниву",
                "Stop and press E to exit" => "Остановитесь и нажмите E",
                "3/3  Shoot the plate [1 or 2]" => "3/3   Попадите в мишень из оружия 1 или 2",
                "3/3  Walk to the firing line" => "3/3   Подойдите к рубежу",
                "1/3  Enter the Niva [E]" => "1/3   Сядьте в Ниву   [E]",
                "1/3  Niva [E]   Continue [Esc]" => "1/3   Нива [E]     Продолжить [Esc]",
                "2/3  Re-enter the Niva [E]" => "2/3   Вернитесь в Ниву   [E]",
                "2/3  Park at the range" => "2/3   Припаркуйтесь у рубежа",
                "Hold Space to brake" => "Пробел   Тормоз", "Press E to exit" => "E   Выйти из машины",
                "2/3  Drive to the range" => "2/3   Подъезжайте к рубежу",
                "Ahead" => "Впереди", "Behind" => "Позади", "Right" => "Справа", "Left" => "Слева",
                "Stop the car to get out" => "Остановитесь, чтобы выйти",
                "Not enough room beside the car" => "Рядом с дверью мало места",
                "You are down" => "Вы выбыли", "Restarting..." => "Возвращение…",
                "Restart failed. Press R to retry." => "Не удалось вернуться. Нажмите R.",
                "Bleeding stopped" => "Кровотечение остановлено", "Bleeding  /  Exit to treat" => "Для перевязки выйдите",
                "Stopping bleed  /  Hold J" => "Перевязка   /   Держите J", "Bleeding  /  Weapon busy" => "Опустите оружие",
                "Bleeding  /  Release J" => "Отпустите J", "Bleeding  /  Hold J for 2 s" => "Кровотечение   /   J на 2 с",
                _ => value
            };
#else
            return value;
#endif
        }
    }
}