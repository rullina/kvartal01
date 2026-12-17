using System;

namespace UnityEngine
{
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }

    public struct RaycastHit
    {
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
        public Collider collider { get; set; }
    }

    /// <summary>
    /// Физики нет. Raycast и RaycastNonAlloc отдают то, что положил тест через Physics.Handler
    /// (заглушка не знает ни форм коллайдеров, ни слоёв). Без обработчика лучи ничего не находят.
    /// </summary>
    public static class Physics
    {
        public delegate int RayHandler(Vector3 origin, Vector3 direction, RaycastHit[] results, float maxDistance, int layerMask, QueryTriggerInteraction triggers);

        public static RayHandler Handler;

        public static int RaycastNonAlloc(Vector3 origin, Vector3 direction, RaycastHit[] results, float maxDistance = float.PositiveInfinity,
                                          int layerMask = ~0, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
            => Handler == null ? 0 : Handler(origin, direction, results, maxDistance, layerMask, queryTriggerInteraction);

        public static bool Raycast(Vector3 origin, Vector3 direction, out RaycastHit hit, float maxDistance = float.PositiveInfinity,
                                   int layerMask = ~0, QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
        {
            var one = new RaycastHit[1];
            int n = RaycastNonAlloc(origin, direction, one, maxDistance, layerMask, queryTriggerInteraction);
            hit = n > 0 ? one[0] : default;
            return n > 0;
        }
    }
}
