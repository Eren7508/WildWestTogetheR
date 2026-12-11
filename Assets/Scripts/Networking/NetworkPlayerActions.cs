using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Market.Networking
{
    public sealed class NetworkPlayerActions : NetworkBehaviour
    {
        [Header("Pickup")]
        [SerializeField] private float pickupDistance = 2.2f;
        [SerializeField] private LayerMask pickupMask = ~0;

        [Header("Fire")]
        [SerializeField] private NetworkObject projectilePrefab;
        [SerializeField] private Transform muzzle;
        [SerializeField] private float projectileSpeed = 18f;

        private void Update()
        {
            if (!IsOwner) return;
            if (MarketMenuFlow.Instance != null && !string.IsNullOrWhiteSpace(MarketMenuFlow.Instance.MenuSceneName) &&
                UnityEngine.SceneManagement.SceneManager.GetActiveScene().name == MarketMenuFlow.Instance.MenuSceneName)
            {
                return;
            }

            Keyboard kb = Keyboard.current;
            if (kb != null && kb.eKey.wasPressedThisFrame)
            {
                TryPickup();
            }

            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                TryFire();
            }
        }

        private void TryPickup()
        {
            if (Camera.main == null) return;

            Ray ray = new(Camera.main.transform.position, Camera.main.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, pickupDistance, pickupMask, QueryTriggerInteraction.Ignore)) return;

            NetworkObject no = hit.collider != null ? hit.collider.GetComponentInParent<NetworkObject>() : null;
            if (no == null) return;

            PickupServerRpc(new NetworkObjectReference(no));
        }

        private void TryFire()
        {
            if (projectilePrefab == null) return;

            Vector3 pos = muzzle != null ? muzzle.position : transform.position + transform.forward * 0.8f + Vector3.up * 1.2f;
            Vector3 dir = muzzle != null ? muzzle.forward : transform.forward;

            FireServerRpc(pos, dir);
        }

        [ServerRpc]
        private void PickupServerRpc(NetworkObjectReference target, ServerRpcParams rpcParams = default)
        {
            if (!target.TryGet(out NetworkObject obj)) return;
            NetworkPickupItem item = obj.GetComponent<NetworkPickupItem>();
            if (item == null) return;

            if (!item.TryPickup(rpcParams.Receive.SenderClientId)) return;

            PickupFeedbackClientRpc(obj.NetworkObjectId);
        }

        [ClientRpc]
        private void PickupFeedbackClientRpc(ulong pickedObjectId, ClientRpcParams rpcParams = default)
        {
        }

        [ServerRpc]
        private void FireServerRpc(Vector3 position, Vector3 direction, ServerRpcParams rpcParams = default)
        {
            if (projectilePrefab == null) return;
            if (!projectilePrefab.IsSpawned && projectilePrefab.gameObject.scene.IsValid()) return;

            NetworkObject proj = Instantiate(projectilePrefab, position, Quaternion.LookRotation(direction));
            proj.Spawn(true);

            NetworkProjectile p = proj.GetComponent<NetworkProjectile>();
            if (p != null)
            {
                p.SetVelocity(direction.normalized * projectileSpeed);
            }

            FireFeedbackClientRpc(position, direction);
        }

        [ClientRpc]
        private void FireFeedbackClientRpc(Vector3 position, Vector3 direction, ClientRpcParams rpcParams = default)
        {
        }
    }
}
