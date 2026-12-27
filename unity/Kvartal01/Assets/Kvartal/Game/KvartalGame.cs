using Kvartal.DemoRange;
using UnityEngine;

namespace Kvartal.Game
{
    /// <summary>The scene owns one player, combat simulation and set of game services.</summary>
    [DefaultExecutionOrder(100)]
    public sealed class KvartalGame : MonoBehaviour
    {
        [SerializeField] string revision = "local";
        [SerializeField] CourtyardRange range;

        public string Revision => revision;
        public CourtyardRange Range => range;
        public CourtyardDestruction Destruction { get; private set; }

        public void Configure(string sourceRevision, CourtyardRange sceneRange)
        {
            revision = sourceRevision;
            range = sceneRange;
        }

        // CourtyardRange runs at -100 and binds the shared simulation in Start.
        void Start()
        {
            if (!range || range.gameObject.scene != gameObject.scene || !range.Ready)
                throw new System.InvalidOperationException("Game startup requires a bound session in the same scene.");
            if (range.InTavda) Debug.Log("KV-GAME DISTRICT courtyard_destruction=false");
            else Destruction = CourtyardDestruction.Install(range.Yard, range.Feet);
            Debug.Log($"KV-GAME START sha={revision} scene={gameObject.scene.name}");
        }
    }
}
