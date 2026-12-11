using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public sealed class MarketGraph : MonoBehaviour
    {
        [SerializeField] private bool autoLinkWaypointsById = true;
        [SerializeField] private bool autoAssignAisleFromId = true;
        [SerializeField] private bool autoAssignShelfAisleFromNearestWaypoint = true;

        private readonly Dictionary<int, MarketWaypoint> waypointById = new();
        private readonly Dictionary<int, List<MarketShelfPoint>> shelvesByAisleId = new();

        public bool IsBuilt { get; private set; }
        public IEnumerable<MarketWaypoint> Waypoints => waypointById.Values;

        private void Awake()
        {
            Build();
        }

        public void Build()
        {
            waypointById.Clear();
            shelvesByAisleId.Clear();

            MarketWaypoint[] waypoints = FindObjectsByType<MarketWaypoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < waypoints.Length; i++)
            {
                MarketWaypoint wp = waypoints[i];
                if (wp == null) continue;
                if (wp.Id <= 0) continue;

                if (!waypointById.TryAdd(wp.Id, wp))
                {
                    Debug.LogError($"MarketGraph: Duplicate waypoint id={wp.Id} on '{wp.name}'.", wp);
                }
            }

            if (autoAssignAisleFromId)
            {
                foreach (KeyValuePair<int, MarketWaypoint> kvp in waypointById)
                {
                    int aisleId = ((kvp.Key - 1) / 2) + 1;
                    kvp.Value.AisleId = aisleId;
                }
            }

            if (autoLinkWaypointsById)
            {
                foreach (KeyValuePair<int, MarketWaypoint> kvp in waypointById)
                {
                    List<MarketWaypoint> neighbors = new();
                    int id = kvp.Key;
                    int[] neighborIds = GetNeighborIds(id);
                    for (int n = 0; n < neighborIds.Length; n++)
                    {
                        if (waypointById.TryGetValue(neighborIds[n], out MarketWaypoint neighbor))
                        {
                            neighbors.Add(neighbor);
                        }
                    }
                    kvp.Value.SetNeighbors(neighbors);
                }
            }

            MarketShelfPoint[] shelves = FindObjectsByType<MarketShelfPoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (autoAssignShelfAisleFromNearestWaypoint)
            {
                for (int i = 0; i < shelves.Length; i++)
                {
                    MarketShelfPoint shelf = shelves[i];
                    if (shelf == null) continue;
                    if (shelf.AisleId > 0) continue;

                    MarketWaypoint nearest = GetNearestWaypoint(shelf.WorldPosition);
                    if (nearest != null && nearest.AisleId > 0)
                    {
                        shelf.AisleId = nearest.AisleId;
                    }
                }
            }

            for (int i = 0; i < shelves.Length; i++)
            {
                MarketShelfPoint shelf = shelves[i];
                if (shelf == null) continue;
                if (shelf.AisleId <= 0) continue;

                if (!shelvesByAisleId.TryGetValue(shelf.AisleId, out List<MarketShelfPoint> list))
                {
                    list = new List<MarketShelfPoint>();
                    shelvesByAisleId.Add(shelf.AisleId, list);
                }

                list.Add(shelf);
            }

            IsBuilt = true;
        }

        public MarketWaypoint GetWaypoint(int id)
        {
            waypointById.TryGetValue(id, out MarketWaypoint wp);
            return wp;
        }

        public MarketWaypoint GetNearestWaypoint(Vector3 position)
        {
            MarketWaypoint best = null;
            float bestSqrDist = float.PositiveInfinity;

            foreach (KeyValuePair<int, MarketWaypoint> kvp in waypointById)
            {
                MarketWaypoint wp = kvp.Value;
                if (wp == null) continue;
                float sqr = (wp.WorldPosition - position).sqrMagnitude;
                if (sqr < bestSqrDist)
                {
                    bestSqrDist = sqr;
                    best = wp;
                }
            }

            return best;
        }

        public IReadOnlyList<MarketShelfPoint> GetShelfPointsForAisle(int aisleId)
        {
            if (aisleId <= 0) return System.Array.Empty<MarketShelfPoint>();
            return shelvesByAisleId.TryGetValue(aisleId, out List<MarketShelfPoint> list) ? list : System.Array.Empty<MarketShelfPoint>();
        }

        private static int[] GetNeighborIds(int id)
        {
            return id switch
            {
                1 => new[] { 2, 3 },
                2 => new[] { 1, 4 },
                3 => new[] { 1, 4, 5 },
                4 => new[] { 2, 3, 6 },
                5 => new[] { 3, 6 },
                6 => new[] { 4, 5 },
                _ => System.Array.Empty<int>(),
            };
        }

        [ContextMenu("Market/Waypoints/Sil (Delete) Kirmizi Waypoint'leri")]
        private void DeleteRedWaypoints()
        {
            MarketWaypoint[] waypoints = FindObjectsByType<MarketWaypoint>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = waypoints.Length - 1; i >= 0; i--)
            {
                MarketWaypoint wp = waypoints[i];
                if (wp == null) continue;

#if UNITY_EDITOR
                UnityEditor.Undo.DestroyObjectImmediate(wp.gameObject);
#else
                Destroy(wp.gameObject);
#endif
            }
        }
    }
}
