using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public class AisleEntryNode : MonoBehaviour
    {
        [Tooltip("Other aisle entry waypoints connected to this one.")]
        [SerializeField] private List<AisleEntryNode> connectedEntries = new();

        public List<AisleEntryNode> ConnectedEntries => connectedEntries;
    }
}
