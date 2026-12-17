using System;

namespace Kvartal.Story
{
    /// <summary>
    /// Всё, что Timeline делает с миром: в Godot это game.player / hud / yarik / камеры.
    /// В Unity реализуется адаптером; здесь только контракт, без движка.
    /// </summary>
    public interface ITimelineHost
    {
        /// <summary>Перед сценой: отменить действия Ярика, запереть игрока, спрятать HUD,
        /// взять камеру игрока и сделать камеру сцены текущей. Возвращает снимок состояния.</summary>
        object Begin();

        /// <summary>После сцены: остановить речь, вернуть управление, HUD, камеру и прочее из снимка.</summary>
        void End(object snapshot);

        /// <summary>Поставить камеру сцены (look_at по focus).</summary>
        void SetCamera(Vec3 eye, Vec3 focus, float fov);
    }

    /// <summary>Источник звуков сцены. Пропуск и отмена останавливают их, естественный конец нет.</summary>
    public interface ISfx
    {
        /// <summary>Играет звук, pos == null: без позиции. Вернуть null, если звука нет.</summary>
        ISoundHandle Play(string key, float db, Vec3? pos);
    }

    public interface ISoundHandle
    {
        void Stop();
    }

    /// <summary>
    /// Проигрыватель записей голоса. Записи кладёт владелец; синтетической речью не заменяем.
    /// Если записи нет, Play возвращает null, и остаются только субтитры.
    /// </summary>
    public interface IVoiceOutput
    {
        /// <summary>Играет запись по ключу (например, "yarik_roll_1"). Длина в секундах или null, если записи нет.</summary>
        float? Play(string key);
        void Stop();
    }

    public enum StoryKey
    {
        Space,
        Interact,
    }
}
