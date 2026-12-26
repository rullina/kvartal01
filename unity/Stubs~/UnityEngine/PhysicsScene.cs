namespace UnityEngine
{
    /// <summary>One stub scene: casts go to the same test handlers as Physics.</summary>
    public struct PhysicsScene
    {
        public bool CapsuleCast(Vector3 point1, Vector3 point2, float radius, Vector3 direction, out RaycastHit hitInfo,
                                float maxDistance = float.PositiveInfinity, int layerMask = ~0,
                                QueryTriggerInteraction queryTriggerInteraction = QueryTriggerInteraction.UseGlobal)
            => Physics.CapsuleCast(point1, point2, radius, direction, out hitInfo, maxDistance, layerMask, queryTriggerInteraction);
    }
}
