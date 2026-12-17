using System;

namespace Kvartal.Cloth
{
    [Serializable]
    public sealed class CurtainProfile
    {
        public int version;
        public string id;
        public float[] windowCenterGodotMeters;
        public float windowWidthMeters;
        public float windowHeightMeters;
        public float[] panelCenterGodotMeters;
        public float widthMeters;
        public float heightMeters;
        public int verticesAcross;
        public int verticesDown;
        public bool pinTopEdge;
        public bool doubleSided;
        public bool castShadows;
        public float[] tintRgb;
        public float pleatFrequencyRadians;
        public float pleatDepthMeters;
        public float sheerness;
        public float phase01;
        public float windStrength;
    }
}
