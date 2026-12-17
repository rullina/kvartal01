using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Тонкий MonoBehaviour-оркестратор действий и ведущего Ярика (U-82):
    /// FixedUpdate шагает <see cref="YarikActions.Tick"/> и <see cref="YarikLeader.Tick"/>,
    /// Update плавно доворачивает модель Ярика к <see cref="UnityYarikBody.TargetYaw"/>.
    /// </summary>
    public sealed class YarikDirectorBehaviour : MonoBehaviour
    {
        public float turnSpeedDegPerSec = 540f;

        UnityYarikBody _body;
        YarikActions _actions;
        YarikLeader _leader;

        public UnityYarikBody Body => _body;
        public YarikActions Actions => _actions;
        public YarikLeader Leader => _leader;

        public void Bind(UnityYarikBody body, YarikActions actions, YarikLeader leader = null)
        {
            _body = body;
            _actions = actions;
            _leader = leader;
            if (_actions != null && _leader != null)
                _actions.Leader = _leader;
        }

        public void StepFixed(float fixedDeltaTime)
        {
            _actions?.Tick(fixedDeltaTime);
            _leader?.Tick(fixedDeltaTime);
        }

        public void StepVisual(float deltaTime)
        {
            _body?.TickSpeech(deltaTime);
            _body?.ApplyYawRotation(deltaTime, turnSpeedDegPerSec);
        }

        void FixedUpdate() => StepFixed(Time.fixedDeltaTime);

        void Update() => StepVisual(Time.deltaTime);
    }
}
