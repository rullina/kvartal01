using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// MonoBehaviour coordinating Yarik's actions and leadership (U-82).
    /// FixedUpdate advances <see cref="YarikActions.Tick"/> and <see cref="YarikLeader.Tick"/>.
    /// Update turns Yarik's model smoothly toward <see cref="UnityYarikBody.TargetYaw"/>.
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
