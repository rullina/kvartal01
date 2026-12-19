using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>Приёмник параметров позы/движения Ярика для Animator или процедурного рига.</summary>
    public interface IYarikAnimatorSink
    {
        void ApplyPose(float extSpeed, float crouch, bool flying, Vec3 poseL, float poseLK, Vec3 poseR, float poseRK, float talking);
    }

    /// <summary>
    /// Реализация <see cref="IYarikBody"/> поверх <see cref="Transform"/> Ярика и <see cref="SpeechService"/>.
    /// Правило владельца: синтетического голоса нет; <see cref="Say"/> отдаёт ключ записи и обязательный субтитр
    /// напрямую в <see cref="SpeechService"/> без смягчения и изменения текста.
    /// </summary>
    public sealed class UnityYarikBody : IYarikBody
    {
        readonly Transform _root;
        readonly SpeechService _speech;
        readonly IYarikAnimatorSink _animatorSink;

        public Transform LookTarget { get; set; }

        public UnityYarikBody(Transform root, SpeechService speech, IYarikAnimatorSink animatorSink = null)
        {
            _root = root ?? throw new ArgumentNullException(nameof(root));
            _speech = speech ?? throw new ArgumentNullException(nameof(speech));
            _animatorSink = animatorSink;
        }

        public Vec3 Position
        {
            get => YarikAxes.ToStory(_root.position);
            set => _root.position = YarikAxes.ToUnity(value);
        }

        public float TargetYaw { get; set; }
        public float ExtSpeed { get; set; }
        public float Crouch { get; set; }
        public bool YawLock { get; set; }
        public bool Flying { get; set; }
        public Vec3 PoseL { get; set; }
        public float PoseLK { get; set; }
        public Vec3 PoseR { get; set; }
        public float PoseRK { get; set; }

        public float Talking => _speech.Talking;

        public void Say(string voiceName, string subtitle, float seconds)
        {
            _speech.Say(voiceName, subtitle, seconds);
        }

        internal void TickSpeech(float deltaTime) => _speech.Tick(deltaTime);

        public void ClearLookTarget()
        {
            LookTarget = null;
        }

        /// <summary>Плавный доворот корня Ярика к <see cref="TargetYaw"/> и передача позы в <see cref="IYarikAnimatorSink"/>.</summary>
        public void ApplyYawRotation(float dt, float turnSpeedDegPerSec = 540f)
        {
            float targetDeg = YarikAxes.YawToUnityDegrees(TargetYaw);
            Vector3 euler = _root.eulerAngles;
            float nextY = Mathf.MoveTowardsAngle(euler.y, targetDeg, turnSpeedDegPerSec * dt);
            _root.eulerAngles = new Vector3(euler.x, nextY, euler.z);
            _animatorSink?.ApplyPose(ExtSpeed, Crouch, Flying, PoseL, PoseLK, PoseR, PoseRK, Talking);
        }
    }

    /// <summary>Ссылка на игрока (<see cref="IPlayerRef"/>) по Transform тела и камеры.</summary>
    public sealed class UnityPlayerRef : IPlayerRef
    {
        readonly Transform _body;
        readonly Transform _camera;

        public UnityPlayerRef(Transform body, Transform camera = null)
        {
            _body = body ?? throw new ArgumentNullException(nameof(body));
            _camera = camera != null ? camera : body;
        }

        public Vec3 Position => YarikAxes.ToStory(_body.position);
        public Vec3 CameraPosition => YarikAxes.ToStory(_camera.position);
    }

    /// <summary>Детерминированный генератор случайных чисел <see cref="IRandom"/> поверх System.Random.</summary>
    public sealed class SystemYarikRandom : IRandom
    {
        readonly System.Random _rng;

        public SystemYarikRandom(int seed) { _rng = new System.Random(seed); }
        public SystemYarikRandom() { _rng = new System.Random(); }

        public float NextFloat() => (float)_rng.NextDouble();
        public int NextInt(int n) => n > 0 ? _rng.Next(n) : 0;
    }
}
