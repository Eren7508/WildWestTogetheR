using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public partial class MarketGangInvasionManager
    {
        private void UpdatePlayerLaunchTrajectories()
        {
            if (offendingPlayerLaunchActive && offendingPlayer != null)
            {
                offendingPlayer.transform.position += offendingPlayerLaunchVelocity * Time.deltaTime;
                
                // Apply gravity and drag to trajectory
                offendingPlayerLaunchVelocity.y -= 9.81f * Time.deltaTime;
                offendingPlayerLaunchVelocity.x -= offendingPlayerLaunchVelocity.x * 0.5f * Time.deltaTime;
                offendingPlayerLaunchVelocity.z -= offendingPlayerLaunchVelocity.z * 0.5f * Time.deltaTime;

                // Tumble player visual container in air
                Transform visual = GetPlayerVisual(offendingPlayer);

                if (visual != null)
                {
                    if (!originalLocalPositions.ContainsKey(visual))
                    {
                        originalLocalPositions[visual] = visual.localPosition;
                        originalLocalRotations[visual] = visual.localRotation;
                    }
                    visual.Rotate(new Vector3(1f, 0.3f, 0.5f).normalized * (360f * Time.deltaTime), Space.Self);
                }

                if (offendingPlayer.transform.position.y <= offendingPlayerOriginalY && offendingPlayerLaunchVelocity.y < 0f)
                {
                    Vector3 pos = offendingPlayer.transform.position;
                    pos.y = offendingPlayerOriginalY;
                    offendingPlayer.transform.position = pos;
                    offendingPlayerLaunchVelocity = Vector3.zero;
                    offendingPlayerLaunchActive = false;
                    if (visual != null)
                    {
                        visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        visual.localPosition = new Vector3(0f, 0.1f, -0.8f);
                    }
                }
                else
                {
                    offendingPlayerLaunchTimer -= Time.deltaTime;
                    if (offendingPlayerLaunchTimer <= 0f)
                    {
                        offendingPlayerLaunchActive = false;
                        if (visual != null)
                        {
                            visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                            visual.localPosition = new Vector3(0f, 0.1f, -0.8f);
                        }
                    }
                }
            }

            if (bystanderPlayerLaunchActive && bystanderPlayer != null)
            {
                bystanderPlayer.transform.position += bystanderPlayerLaunchVelocity * Time.deltaTime;

                // Apply gravity and drag to trajectory
                bystanderPlayerLaunchVelocity.y -= 9.81f * Time.deltaTime;
                bystanderPlayerLaunchVelocity.x -= bystanderPlayerLaunchVelocity.x * 0.5f * Time.deltaTime;
                bystanderPlayerLaunchVelocity.z -= bystanderPlayerLaunchVelocity.z * 0.5f * Time.deltaTime;

                // Tumble player visual container in air
                Transform visual = GetPlayerVisual(bystanderPlayer);

                if (visual != null)
                {
                    if (!originalLocalPositions.ContainsKey(visual))
                    {
                        originalLocalPositions[visual] = visual.localPosition;
                        originalLocalRotations[visual] = visual.localRotation;
                    }
                    visual.Rotate(new Vector3(1f, 0.3f, 0.5f).normalized * (360f * Time.deltaTime), Space.Self);
                }

                if (bystanderPlayer.transform.position.y <= bystanderPlayerOriginalY && bystanderPlayerLaunchVelocity.y < 0f)
                {
                    Vector3 pos = bystanderPlayer.transform.position;
                    pos.y = bystanderPlayerOriginalY;
                    bystanderPlayer.transform.position = pos;
                    bystanderPlayerLaunchVelocity = Vector3.zero;
                    bystanderPlayerLaunchActive = false;
                    if (visual != null)
                    {
                        visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        visual.localPosition = new Vector3(0f, 0.1f, -0.8f);
                    }
                }
                else
                {
                    bystanderPlayerLaunchTimer -= Time.deltaTime;
                    if (bystanderPlayerLaunchTimer <= 0f)
                    {
                        bystanderPlayerLaunchActive = false;
                        if (visual != null)
                        {
                            visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                            visual.localPosition = new Vector3(0f, 0.1f, -0.8f);
                        }
                    }
                }
            }
        }

        private void SetPlayerRagdoll(Market.Networking.NetworkPlayerController player, bool active, bool snapToDropPoint = true, Vector3? pushForce = null)
        {
            if (player == null) return;

            // 1. Disable player movement controller script
            player.enabled = !active;

            // 2. Disable/Enable animator
            Animator anim = player.GetComponentInChildren<Animator>();
            if (anim != null)
            {
                anim.enabled = !active;
            }

            // Visual rotation knockdown fallback
            Transform visual = GetPlayerVisual(player);

            if (visual != null)
            {
                if (active)
                {
                    if (!originalLocalPositions.ContainsKey(visual))
                    {
                        originalLocalPositions[visual] = visual.localPosition;
                        originalLocalRotations[visual] = visual.localRotation;
                    }
                    visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    visual.localPosition = new Vector3(0f, 0.1f, -0.8f);
                }
                else
                {
                    if (originalLocalPositions.ContainsKey(visual))
                    {
                        visual.localPosition = originalLocalPositions[visual];
                        visual.localRotation = originalLocalRotations[visual];
                    }
                    else
                    {
                        visual.localRotation = Quaternion.identity;
                        visual.localPosition = Vector3.zero;
                    }
                }
            }

            // 3. Root Rigidbody
            Rigidbody rootRb = player.GetComponent<Rigidbody>();
            if (rootRb != null)
            {
                rootRb.isKinematic = true;
                rootRb.useGravity = false;
            }

            // 4. Root Collider
            Collider rootCol = player.GetComponent<Collider>();
            if (rootCol != null)
            {
                rootCol.enabled = !active;
            }

            // 5. CharacterController (if any)
            CharacterController cc = player.GetComponent<CharacterController>();
            if (cc != null)
            {
                cc.enabled = !active;
            }

            // 6. Child Rigidbodies and Colliders
            Rigidbody[] childRbs = player.GetComponentsInChildren<Rigidbody>(true);
            foreach (var rb in childRbs)
            {
                if (rb == null || rb == rootRb) continue;
                rb.isKinematic = !active;
                rb.useGravity = active;

                Collider col = rb.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = active;
                }
            }

            // Sync transforms to physics engine immediately
            if (active && pushForce.HasValue)
            {
                Physics.SyncTransforms();
                foreach (var rb in childRbs)
                {
                    if (rb == null || rb == rootRb) continue;
                    rb.isKinematic = false;
                    rb.linearVelocity = pushForce.Value;
                }
            }

            // 7. Snap back to drop point on restore
            if (!active && snapToDropPoint)
            {
                if (player.NetworkObject == null || !player.NetworkObject.IsSpawned || player.IsOwner)
                {
                    player.transform.position = GetHostageDropPoint();
                    player.transform.rotation = Quaternion.identity;

                    var nt = player.GetComponent<Unity.Netcode.Components.NetworkTransform>();
                    if (nt != null)
                    {
                        nt.Teleport(GetHostageDropPoint(), Quaternion.identity, player.transform.localScale);
                    }
                }
            }
        }

        private void TogglePlayerNetworkTransforms(Market.Networking.NetworkPlayerController player, bool enable)
        {
            if (player == null) return;
            var nt = player.GetComponent<Unity.Netcode.Components.NetworkTransform>();
            if (nt != null) nt.enabled = enable;

            var cnt = player.GetComponent<Market.Networking.ClientNetworkTransform>();
            if (cnt != null) cnt.enabled = enable;
        }

        private Transform GetPlayerVisual(Market.Networking.NetworkPlayerController player)
        {
            if (player == null) return null;

            // 1. Try to find by SkinnedMeshRenderer ancestor (top-most child of player root)
            var smrs = player.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            foreach (var smr in smrs)
            {
                Transform t = smr.transform;
                while (t != null && t.parent != player.transform)
                {
                    t = t.parent;
                }
                if (t != null && t != player.transform)
                {
                    return t;
                }
            }

            // 2. Try by normal MeshRenderer ancestor
            var mrs = player.GetComponentsInChildren<MeshRenderer>(true);
            foreach (var mr in mrs)
            {
                if (mr.transform == player.transform) continue;

                Transform t = mr.transform;
                while (t != null && t.parent != player.transform)
                {
                    t = t.parent;
                }
                if (t != null && t != player.transform)
                {
                    return t;
                }
            }

            // 3. Fallback to name search
            Transform[] ts = player.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < ts.Length; i++)
            {
                if (ts[i] != null && ts[i] != player.transform)
                {
                    string name = ts[i].name.ToLower();
                    if (name == "characterpreset" || name == "player" || name == "model" || name == "visual" || name == "visuals")
                    {
                        return ts[i];
                    }
                }
            }

            // 4. Fallback to Animator transform
            Animator anim = player.GetComponentInChildren<Animator>(true);
            if (anim != null && anim.transform != player.transform)
            {
                return anim.transform;
            }

            return null;
        }
    }
}
