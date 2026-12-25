namespace UnityEngine
{
    public sealed class Mesh : Object
    {
        public Vector3[] vertices { get; set; }
        public int[] triangles { get; set; }
    }
}

namespace UnityEngine.AI
{
    public enum NavMeshPathStatus { PathComplete, PathPartial, PathInvalid }

    // Tests supply the pathfinding result. This assembly has no real map or movement.
    public sealed class NavMeshAgent : Behaviour
    {
        public float speed { get; set; }
        public float stoppingDistance { get; set; }
        public bool isOnNavMesh { get; set; } = true;
        public bool isStopped { get; set; }
        public bool pathPending { get; set; }
        public bool hasPath { get; set; }
        public NavMeshPathStatus pathStatus { get; set; }
        public float remainingDistance { get; set; }
        public Vector3 destination { get; private set; }
        public bool AcceptDestination = true;

        public bool Warp(Vector3 newPosition)
        {
            if (!isOnNavMesh) return false;
            transform.position = newPosition;
            return true;
        }

        public bool SetDestination(Vector3 target)
        {
            if (!isOnNavMesh || !AcceptDestination) return false;
            destination = target;
            pathPending = true;
            return true;
        }

        public void ResetPath() => hasPath = pathPending = false;
    }
}
