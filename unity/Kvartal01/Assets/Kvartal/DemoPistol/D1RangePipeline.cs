using UnityEngine;
using UnityEngine.Rendering;

namespace Kvartal.DemoPistol
{
    // Belongs to the generated range only. Fresh source checkouts have no persisted
    // GraphicsSettings asset; never overwrite a configured scene/project pipeline.
    [DefaultExecutionOrder(-1000)]
    public sealed class D1RangePipeline : MonoBehaviour
    {
        public RenderPipelineAsset fallback;
        RenderPipelineAsset previous;
        bool installed;
        void OnEnable()
        {
            if (fallback == null || GraphicsSettings.currentRenderPipeline != null || GraphicsSettings.defaultRenderPipeline != null) return;
            previous = GraphicsSettings.defaultRenderPipeline;
            GraphicsSettings.defaultRenderPipeline = fallback;
            installed = true;
        }

        void OnDisable()
        {
            if (installed && GraphicsSettings.defaultRenderPipeline == fallback) GraphicsSettings.defaultRenderPipeline = previous;
            installed = false;
        }
    }
}
