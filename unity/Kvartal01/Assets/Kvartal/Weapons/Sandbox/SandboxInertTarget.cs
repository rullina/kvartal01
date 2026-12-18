#if UNITY_5_3_OR_NEWER
using Kvartal.Contracts;
using UnityEngine;

namespace Kvartal.Weapons.Sandbox
{
    // Test target only. A real destruction component can replace it without changing shooting.
    public sealed class SandboxInertTarget : MonoBehaviour, IBulletTarget
    {
        public Renderer panel;
        public int Hits { get; private set; }
        public BulletHitInfo LastHit { get; private set; }

        MaterialPropertyBlock block;

        public void ResetHits()
        {
            Hits = 0;
            LastHit = null;
            if (panel != null) panel.SetPropertyBlock(null);
        }

        public bool BulletHit(BulletHitInfo info)
        {
            LastHit = info;
            Hits++;
            if (panel != null)
            {
                block ??= new MaterialPropertyBlock();
                panel.GetPropertyBlock(block);
                Color color = Hits % 2 == 1 ? new Color(1f, 0.65f, 0.03f) : new Color(0.1f, 0.85f, 0.45f);
                block.SetColor("_BaseColor", color);
                block.SetColor("_Color", color);
                panel.SetPropertyBlock(block);
            }
            return true;
        }

        void OnGUI()
        {
            GUI.Box(new Rect(12, 12, 240, 32), "Попадания: " + Hits);
        }
    }
}
#endif
