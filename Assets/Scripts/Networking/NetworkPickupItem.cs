using Unity.Netcode;
using UnityEngine;

namespace Market.Networking
{
    public sealed class NetworkPickupItem : NetworkBehaviour
    {
        [SerializeField] private bool despawnOnPickup = true;

        private bool picked;

        public bool TryPickup(ulong byClientId)
        {
            if (!IsServer) return false;
            if (picked) return false;

            picked = true;

            if (despawnOnPickup)
            {
                NetworkObject.Despawn(true);
            }

            return true;
        }
    }
}
