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

        public delegate bool CapsuleHandlerFn(Vector3 point1, Vector3 point2, float radius, Vector3 direction, out RaycastHit hit, float maxDistance, int layerMask, QueryTriggerInteraction triggers);
        /// <summary>Тест подкладывает ответ на CapsuleCast; без обработчика преград нет.</summary>
        public static CapsuleHandlerFn CapsuleHandler;

        public static bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction, out RaycastHit hitInfo,
                                       float maxDistance = float.PositiveInfinity, int layerMask = ~0,
                                       QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
        {
            if (CapsuleHandler == null) { hitInfo = default; return false; }
            return CapsuleHandler(point1, point2, radius, direction, out hitInfo, maxDistance, layerMask, queryTriggerInteraction);
        }

        public static void SyncTransforms() { }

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
