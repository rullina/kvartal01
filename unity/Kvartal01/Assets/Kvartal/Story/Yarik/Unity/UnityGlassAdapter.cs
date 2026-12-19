using System;
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Story.Yarik.UnityAdapters
{
    /// <summary>
    /// Компонент-адаптер оконного стекла (<see cref="IGlass"/>).
    /// Наличие этого компонента на коллайдере также сообщает <see cref="UnityYarikWorld.Blocked"/>,
    /// что стекло не считается непроходимым препятствием на луче ведущего.
    /// </summary>
    public sealed class UnityGlassAdapter : MonoBehaviour, IGlass
    {
        public event Action<Vector3> Shattered;

        public bool Broken { get; private set; }
        public Vector3 LastImpulseUnity { get; private set; }

        public void Shatter(Vec3 impulse)
        {
            if (Broken) return;
            Broken = true;
            LastImpulseUnity = YarikAxes.ToUnity(impulse);
            gameObject.SetActive(false);
            Shattered?.Invoke(LastImpulseUnity);
        }
    }
}
