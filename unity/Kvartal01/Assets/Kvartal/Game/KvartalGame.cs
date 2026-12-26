using UnityEngine;

namespace Kvartal.Game
{
    /// <summary>Root of the one game build. Game-wide behaviour goes here; modules supply content.</summary>
    public sealed class KvartalGame : MonoBehaviour
    {
        [SerializeField] string revision = "local";

        public string Revision => revision;

        public void Configure(string sourceRevision) => revision = sourceRevision;

        void Start() => Debug.Log($"KV-GAME START sha={revision} scene={gameObject.scene.name}");
    }
}
