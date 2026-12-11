using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public sealed class MarketWaypoint : MonoBehaviour
    {
        [SerializeField] private int id;
        [SerializeField] private int aisleId;
        [SerializeField] private Transform target;
        [SerializeField] private List<MarketWaypoint> neighbors = new();
        [SerializeField] private bool showInScene = true;
        [SerializeField] private bool showConnectionsInScene;
        [SerializeField] private float sceneRadius = 0.15f;

        public int Id => id;
        public int AisleId
        {
            get => aisleId;
            set => aisleId = value;
        }

        public IReadOnlyList<MarketWaypoint> Neighbors => neighbors;

        public Vector3 WorldPosition => target != null ? target.position : transform.position;

        public void SetNeighbors(List<MarketWaypoint> newNeighbors)
        {
            neighbors = newNeighbors ?? new List<MarketWaypoint>();
        }

        private void OnDrawGizmos()
        {
            if (!showInScene) return;

            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.9f);
            Gizmos.DrawSphere(WorldPosition, sceneRadius);

            if (!showConnectionsInScene) return;
            if (neighbors == null) return;

            Gizmos.color = new Color(1f, 0.5f, 0.5f, 0.7f);
            for (int i = 0; i < neighbors.Count; i++)
            {
                MarketWaypoint n = neighbors[i];
                if (n == null) continue;
                Gizmos.DrawLine(WorldPosition, n.WorldPosition);
            }
        }
    }
}
