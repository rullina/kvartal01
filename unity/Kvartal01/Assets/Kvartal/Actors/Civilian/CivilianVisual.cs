using UnityEngine;

namespace Kvartal.Actors.Civilian
{
    [DisallowMultipleComponent]
    public sealed class CivilianVisual : MonoBehaviour
    {
        // U-30: rb_m_walk_neutral covers 1.496 m in 1.067 s at its original rate.
        public const float WalkSpeed = 1.402373f;

        static readonly int GroundSpeed = Animator.StringToHash("GroundSpeed");
        static readonly int WalkRate = Animator.StringToHash("WalkRate");
        static readonly int Idle = Animator.StringToHash("Base Layer.rb_m_idle_neutral_01");

        [SerializeField] Animator animator;

        // The NPC supplies its actual horizontal speed after moving its gameplay root.
        public void SetPlanarSpeed(float metresPerSecond)
        {
            float speed = Mathf.Max(0f, metresPerSecond);
            animator.SetFloat(GroundSpeed, speed);
            animator.SetFloat(WalkRate, Mathf.Clamp(speed / WalkSpeed, .2f, 1.5f));
        }

        // Call after restoring the owning NPC's position and facing.
        public void ResetPose()
        {
            animator.Rebind();
            animator.SetFloat(GroundSpeed, 0f);
            animator.SetFloat(WalkRate, 1f);
            animator.Play(Idle, 0, 0f);
            animator.Update(0f);
        }
    }
}
