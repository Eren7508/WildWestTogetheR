using System.Collections;
using Unity.Netcode;
using UnityEngine;

namespace Market.Networking
{
    public sealed class NetworkProjectile : NetworkBehaviour
    {
        [SerializeField] private float lifeSeconds = 3f;
        [SerializeField] private Rigidbody body;

        public override void OnNetworkSpawn()
        {
            if (IsServer)
            {
                StartCoroutine(DespawnAfter(lifeSeconds));
            }
        }

        public void SetVelocity(Vector3 velocity)
        {
            if (!IsServer) return;

            if (body == null)
            {
                body = GetComponent<Rigidbody>();
            }

            if (body != null)
            {
                body.linearVelocity = velocity;
            }
        }

        private IEnumerator DespawnAfter(float seconds)
        {
            if (seconds > 0f)
            {
                yield return new WaitForSeconds(seconds);
            }

            if (IsServer && NetworkObject != null && NetworkObject.IsSpawned)
            {
                NetworkObject.Despawn(true);
            }
        }
    }
}
