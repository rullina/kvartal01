using System;
using System.Collections.Generic;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>Снимок и восстановление игрового мира для <see cref="UnityChapterWorld"/> (аналог Snapshot.capture/restore).</summary>
    public interface IWorldSnapshotBridge
    {
        bool OpeningBlocksRetry { get; }
        CheckpointData Capture(string id, int wave, ChapterStats stats);
        void Restore(CheckpointData point, bool cold);
        void HideDownedLabel();
    }

    /// <summary>Асинхронный загрузчик сцен (в Unity-проекте оборачивает SceneManager.LoadSceneAsync).</summary>
    public interface ISceneLoader
    {
        bool IsLoading { get; }
        float Progress { get; }
        void LoadSceneAsync(string sceneName, Action onCompleted = null);
    }

    /// <summary>
    /// Реализация <see cref="IChapterWorld"/> для Unity:
    /// очередь отложенных действий <see cref="Defer"/> (аналог call_deferred в Godot, выполняется в начале следующего Update),
    /// опциональная асинхронная загрузка сцен через <see cref="ISceneLoader"/>,
    /// уведомления о контрольной точке и показ экрана результата через <see cref="MenuFlow"/>.
    /// </summary>
    public sealed class UnityChapterWorld : IChapterWorld
    {
        readonly IWorldSnapshotBridge _bridge;
        readonly Queue<Action> _deferred = new Queue<Action>();

        public MenuFlow Menu { get; set; }
        public ISceneLoader SceneLoader { get; set; }

        public event Action<string, bool> CheckpointNotified;
        public event Action<bool> ResultShown;
        public event Action<string> SceneLoadRequested;

        public string LastNotification { get; private set; } = "";
        public bool LastNotificationError { get; private set; }
        public int PendingDeferredCount => _deferred.Count;
        public bool IsLoadingScene => SceneLoader != null && SceneLoader.IsLoading;
        public float SceneLoadProgress => SceneLoader != null ? SceneLoader.Progress : 1f;

        public UnityChapterWorld(IWorldSnapshotBridge bridge, MenuFlow menu = null, ISceneLoader sceneLoader = null)
        {
            _bridge = bridge ?? throw new ArgumentNullException(nameof(bridge));
            Menu = menu;
            SceneLoader = sceneLoader;
        }

        public bool OpeningBlocksRetry => _bridge.OpeningBlocksRetry;

        public CheckpointData Capture(string id, int wave, ChapterStats stats) =>
            _bridge.Capture(id, wave, stats);

        public void Restore(CheckpointData point, bool cold) =>
            _bridge.Restore(point, cold);

        public void Defer(Action action)
        {
            if (action != null) _deferred.Enqueue(action);
        }

        /// <summary>Запускает асинхронную загрузку сцены (если задан <see cref="SceneLoader"/>), иначе вызывает событие <see cref="SceneLoadRequested"/>.</summary>
        public void RequestSceneLoad(string sceneName, Action onCompleted = null)
        {
            if (string.IsNullOrEmpty(sceneName)) return;
            SceneLoadRequested?.Invoke(sceneName);
            if (SceneLoader != null)
            {
                SceneLoader.LoadSceneAsync(sceneName, onCompleted);
            }
            else
            {
                onCompleted?.Invoke();
            }
        }

        /// <summary>Исполняет отложенные действия этого кадра (вызывается из <see cref="CoreStateBehaviour.Update"/>).</summary>
        public void FlushDeferred()
        {
            int count = _deferred.Count;
            for (int i = 0; i < count; i++)
            {
                Action next = _deferred.Dequeue();
                next();
            }
        }

        public void NotifyCheckpoint(string caption, bool error)
        {
            LastNotification = caption ?? "";
            LastNotificationError = error;
            CheckpointNotified?.Invoke(LastNotification, error);
        }

        public void HideDownedLabel() => _bridge.HideDownedLabel();

        public void ShowResult(bool finished)
        {
            Menu?.ShowResult(finished);
            ResultShown?.Invoke(finished);
        }
    }
}
