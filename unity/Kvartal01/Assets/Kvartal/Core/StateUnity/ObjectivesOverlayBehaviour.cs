using UnityEngine;
using UnityEngine.UI;

namespace Kvartal.Core.State.UnityAdapters
{
    /// <summary>Display the current objective and distance marker in uGUI.</summary>
    public sealed class ObjectivesOverlayBehaviour : MonoBehaviour
    {
        public GameObject panelRoot;
        public RectTransform panelRect;
        public Text captionText;

        public GameObject markerRoot;
        public RectTransform markerRect;
        public Text markerDistanceText;

        public MarkerShape LastMarker { get; private set; }

        public void Refresh(Objectives objectives, IMarkerCamera camera, float width, float height, bool markerEnabled)
        {
            if (objectives == null) return;

            bool visible = objectives.Visible;
            if (panelRoot != null) panelRoot.SetActive(visible);
            if (captionText != null) captionText.text = objectives.Caption;
            if (panelRect != null)
                panelRect.anchoredPosition = new Vector2(panelRect.anchoredPosition.x, -objectives.PanelTop);

            MarkerShape shape = visible
                ? ObjectiveMarker.Compute(objectives.Current, camera, new Vec2(width, height), markerEnabled)
                : null;
            LastMarker = shape;

            if (markerRoot != null) markerRoot.SetActive(shape != null);
            if (shape != null)
            {
                if (markerRect != null)
                    markerRect.anchoredPosition = new Vector2(shape.Point.X, -shape.Point.Y);
                if (markerDistanceText != null)
                    markerDistanceText.text = shape.Label;
            }
        }
    }
}
