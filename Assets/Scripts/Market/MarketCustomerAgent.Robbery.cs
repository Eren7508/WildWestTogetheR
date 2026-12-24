using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public partial class MarketCustomerAgent
    {
        private void StartRobbery()
        {
            state = State.Disabled;
            hasDestination = false;
            if (agent != null && agent.enabled)
            {
                if (agent.isOnNavMesh) agent.isStopped = true;
                agent.updateRotation = false;
            }

            if (checkoutQueue != null)
            {
                Transform slot0 = checkoutQueue.GetSlotTransform(0);
                if (slot0 != null)
                {
                    transform.rotation = slot0.rotation;
                }
            }

            robberyPhase = RobberyPhase.PullingGun;
            robberyDemandAmount = Mathf.Round(MarketPaymentUI.CashUsd * 0.20f);

            string robberyState = ResolveStateName(new List<string> { "Head|robbery", "robbery", "Robbery" });
            if (!string.IsNullOrEmpty(robberyState))
            {
                animator.speed = 1f;
                animator.Play(robberyState, 0, 0f);
            }

            Debug.Log("[MarketCustomerAgent] Robbery started! Customer begins pulling out a revolver.");

            MarketSfxPlayer.PlayAtPoint(
                transform.position,
                "12_Ofkeli_Homurtu_Angry_Grunt",
                null,
                volume: 0.85f,
                minDistance: 2f,
                maxDistance: 20f,
                cooldownKey: $"robbery_grunt_{GetInstanceID()}",
                cooldownSeconds: 1.0f);
        }

        private void UpdateRobbery()
        {
            if (robberyPhase != RobberyPhase.RagdollDead && checkoutQueue != null)
            {
                Transform slot0 = checkoutQueue.GetSlotTransform(0);
                if (slot0 != null)
                {
                    float turnSpeed = directTurnSpeed > 0f ? directTurnSpeed : 720f;
                    transform.rotation = Quaternion.RotateTowards(
                        transform.rotation,
                        slot0.rotation,
                        turnSpeed * Time.deltaTime
                    );
                }
            }

            if (animator == null) return;

            AnimatorStateInfo stateInfo = animator.GetCurrentAnimatorStateInfo(0);

            switch (robberyPhase)
            {
                case RobberyPhase.PullingGun:
                    if (spawnedGunInstance == null)
                    {
                        float currentFrame = 0f;
                        var clipInfo = animator.GetCurrentAnimatorClipInfo(0);
                        if (clipInfo != null && clipInfo.Length > 0 && clipInfo[0].clip != null)
                        {
                            AnimationClip clip = clipInfo[0].clip;
                            currentFrame = (stateInfo.normalizedTime * clip.length) * clip.frameRate;
                        }
                        else
                        {
                            currentFrame = (stateInfo.normalizedTime * stateInfo.length) * 30f;
                        }

                        if (currentFrame >= 96f)
                        {
                            SpawnGun();
                        }
                    }

                    if (stateInfo.normalizedTime >= 0.95f)
                    {
                        // Safe fallback in case animation finished before spawning
                        if (spawnedGunInstance == null)
                        {
                            SpawnGun();
                        }

                        robberyPhase = RobberyPhase.DecidingOutcome;
                        Debug.Log("[MarketCustomerAgent] Robber pointing gun, waiting for player dialogue choice.");
                    }
                    break;

                case RobberyPhase.DecidingOutcome:
                    break;

                case RobberyPhase.Surrendering:
                    if (stateInfo.normalizedTime >= 0.95f)
                    {
                        string trembleState = ResolveStateName(new List<string> { "Head|tremble", "tremble", "Tremble" });
                        if (!string.IsNullOrEmpty(trembleState))
                        {
                            animator.speed = 1f;
                            animator.Play(trembleState, 0, 0.5f);
                        }
                        robberyPhase = RobberyPhase.Trembling;
                        phaseTimer = Time.time + 3.0f;
                        Debug.Log("[MarketCustomerAgent] Robber is trembling with hands up. Outcome chosen in 3 seconds.");
                    }
                    break;

                case RobberyPhase.Trembling:
                    break;

                case RobberyPhase.ReversingSurrender:
                    {
                        string trembleState = ResolveStateName(new List<string> { "Head|tremble", "tremble", "Tremble" });
                        if (!string.IsNullOrEmpty(trembleState) && animator != null)
                        {
                            reverseProgress -= Time.deltaTime / reverseDuration;
                            if (reverseProgress < 0f) reverseProgress = 0f;
                            animator.Play(trembleState, 0, reverseProgress);
                        }
                        else
                        {
                            reverseProgress = 0f;
                        }

                        if (reverseProgress <= 0f)
                        {
                            if (animator != null)
                            {
                                animator.speed = 0f; // Keep frozen for the next reverse phase
                            }
                            reverseProgress = 0.99f;
                            reverseDuration = GetClipLength("robbery", 3.5f);
                            robberyPhase = RobberyPhase.ReversingGun;
                            Debug.Log("[MarketCustomerAgent] Reversing gun pull animation.");
                        }
                    }
                    break;

                case RobberyPhase.ReversingGun:
                    {
                        string robberyState = ResolveStateName(new List<string> { "Head|robbery", "robbery", "Robbery" });
                        if (!string.IsNullOrEmpty(robberyState) && animator != null)
                        {
                            reverseProgress -= Time.deltaTime / reverseDuration;
                            if (reverseProgress < 0f) reverseProgress = 0f;
                            animator.Play(robberyState, 0, reverseProgress);
                        }
                        else
                        {
                            reverseProgress = 0f;
                        }

                        if (reverseProgress <= 0f)
                        {
                            DestroyGun();
                            if (animator != null)
                            {
                                animator.speed = 1f; // Reset speed back to normal
                                string idleState = ResolveStateName(new List<string> { "Head|Idle", "Idle", "Idle_001 (1)", "Head|Idle (1)" });
                                if (!string.IsNullOrEmpty(idleState))
                                {
                                    animator.Play(idleState, 0, 0f);
                                }
                            }

                            if (robberBacksDownToNormalCustomer)
                            {
                                robberyPhase = RobberyPhase.None;
                                isRobber = false;
                                state = State.InCheckoutQueue;
                                if (agent != null && agent.enabled && agent.isOnNavMesh)
                                {
                                    agent.isStopped = true;
                                }
                                Debug.Log("[MarketCustomerAgent] Robber backed down and returned to checkout queue as a normal customer.");
                            }
                            else
                            {
                                robberyPhase = RobberyPhase.Exiting;
                                state = State.ToExit;
                                isRobber = false;
                                BeginExit();
                                Debug.Log("[MarketCustomerAgent] Robber leaves peacefuly.");
                            }
                        }
                    }
                    break;

                case RobberyPhase.Exiting:
                    robberyPhase = RobberyPhase.None;
                    break;

                case RobberyPhase.RagdollDead:
                    break;
            }
        }

        private void TriggerRagdollDeath()
        {
            robberyPhase = RobberyPhase.RagdollDead;
            state = State.Disabled;
            isRobber = false;
            hasDestination = false;

            if (checkoutQueue != null)
            {
                checkoutQueue.ReleaseCustomer(this);
                checkoutQueue = null;
                checkoutSlotIndex = -1;
            }

            if (agent != null)
            {
                agent.enabled = false;
            }

            Animator[] allAnimators = GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < allAnimators.Length; i++)
            {
                if (allAnimators[i] != null)
                {
                    allAnimators[i].enabled = false;
                }
            }

            Vector3 dropForce = new Vector3(Random.Range(-2f, 2f), Random.Range(2f, 5f), Random.Range(-2f, 2f));

            if (spawnedGunInstance != null)
            {
                spawnedGunInstance.transform.SetParent(null);
                Rigidbody gunRb = spawnedGunInstance.GetComponent<Rigidbody>();
                if (gunRb == null) gunRb = spawnedGunInstance.AddComponent<Rigidbody>();
                gunRb.isKinematic = false;
                gunRb.useGravity = true;

                Collider gunCol = spawnedGunInstance.GetComponent<Collider>();
                if (gunCol == null) gunCol = spawnedGunInstance.AddComponent<BoxCollider>();
                gunCol.enabled = true;

                gunRb.AddForce(dropForce, ForceMode.Impulse);
            }

            if (spawnedStickInstance != null)
            {
                spawnedStickInstance.transform.SetParent(null);
                Rigidbody stickRb = spawnedStickInstance.GetComponent<Rigidbody>();
                if (stickRb == null) stickRb = spawnedStickInstance.AddComponent<Rigidbody>();
                stickRb.isKinematic = false;
                stickRb.useGravity = true;

                Collider stickCol = spawnedStickInstance.GetComponent<Collider>();
                if (stickCol == null) stickCol = spawnedStickInstance.AddComponent<BoxCollider>();
                stickCol.enabled = true;

                stickRb.AddForce(dropForce, ForceMode.Impulse);
            }

            Rigidbody rootRb = GetComponent<Rigidbody>();
            if (rootRb == null) rootRb = gameObject.AddComponent<Rigidbody>();

            Collider rootCol = GetComponent<Collider>();

            Rigidbody[] childRbs = GetComponentsInChildren<Rigidbody>(true);
            int childRbCount = 0;
            for (int i = 0; i < childRbs.Length; i++)
            {
                if (childRbs[i] != null && childRbs[i] != rootRb)
                {
                    childRbCount++;
                }
            }

            bool hasRagdoll = childRbCount > 0;

            Vector3 force = new Vector3(
                Random.Range(-15f, 15f),
                Random.Range(8f, 16f),
                Random.Range(-15f, 15f)
            );

            // Detach and fly cosmetics (hats, hair, glasses, etc.)
            CustomerAppearanceRandomizer cosmeticRandomizer = GetComponent<CustomerAppearanceRandomizer>();
            if (cosmeticRandomizer != null)
            {
                cosmeticRandomizer.DetachAndFlyAccessories(force * 0.75f);
            }

            if (hasRagdoll)
            {
                if (rootRb != null)
                {
                    rootRb.isKinematic = true;
                    rootRb.useGravity = false;
                }
                if (rootCol != null)
                {
                    rootCol.enabled = false;
                }

                Rigidbody hipsRb = null;
                for (int i = 0; i < childRbs.Length; i++)
                {
                    Rigidbody rb = childRbs[i];
                    if (rb == null || rb == rootRb) continue;
                    rb.isKinematic = false;
                    rb.useGravity = true;

                    Collider col = rb.GetComponent<Collider>();
                    if (col != null) col.enabled = true;

                    string nameLower = rb.name.ToLower();
                    if (hipsRb == null && (nameLower.Contains("hips") || nameLower.Contains("pelvis") || nameLower.Contains("root") || nameLower.Contains("spine") || nameLower.Contains("bip001")))
                    {
                        hipsRb = rb;
                    }
                }

                if (hipsRb == null && childRbs.Length > 0)
                {
                    for (int i = 0; i < childRbs.Length; i++)
                    {
                        if (childRbs[i] != null && childRbs[i] != rootRb)
                        {
                            hipsRb = childRbs[i];
                            break;
                        }
                    }
                }

                if (hipsRb != null)
                {
                    hipsRb.AddForce(force, ForceMode.Impulse);
                    hipsRb.AddTorque(new Vector3(Random.Range(-50f, 50f), Random.Range(-50f, 50f), Random.Range(-50f, 50f)), ForceMode.Impulse);
                }
            }
            else
            {
                // Fallback: apply force directly to root Rigidbody
                if (rootRb != null)
                {
                    rootRb.isKinematic = false;
                    rootRb.useGravity = true;
                    if (rootCol != null)
                    {
                        rootCol.enabled = true;
                    }

                    rootRb.AddForce(force, ForceMode.Impulse);
                    rootRb.AddTorque(new Vector3(Random.Range(-50f, 50f), Random.Range(-50f, 50f), Random.Range(-50f, 50f)), ForceMode.Impulse);
                }
            }

            Debug.Log("[MarketCustomerAgent] Robber shot! Ragdoll activated. (HasRagdoll: " + hasRagdoll + ")");
        }

        private void SpawnGun()
        {
            if (revolverPrefab == null) return;

            Transform existing = FindChildRecursive(transform, "SpawnedGunInstance");
            if (existing != null)
            {
                DestroyImmediate(existing.gameObject);
            }

            if (spawnedGunInstance != null) return;

            Transform hand = handBoneOverride;
            if (hand == null)
            {
                if (!string.IsNullOrEmpty(handBoneName))
                {
                    hand = FindChildRecursive(transform, handBoneName);
                }
            }

            if (hand == null)
            {
                string[] commonNames = { 
                    "Hand2", "Hand1", "RightHand", "mixamorig:RightHand", 
                    "mixamorig:Hand_R", "hand_R", "Hand_R", "Bip001 R Hand", 
                    "R_hand", "right_hand", "Hand.R" 
                };
                foreach (string name in commonNames)
                {
                    hand = FindChildRecursive(transform, name);
                    if (hand != null) break;
                }
            }

            if (hand == null)
            {
                hand = FindHandBoneDynamically(transform);
            }

            if (hand == null) hand = transform;

            spawnedGunInstance = Instantiate(revolverPrefab, hand);
            spawnedGunInstance.name = "SpawnedGunInstance";
            spawnedGunInstance.transform.localPosition = revolverPositionOffset;
            spawnedGunInstance.transform.localRotation = Quaternion.Euler(revolverRotationOffset);

            // Disable physics/colliders while attached to the hand to prevent joint warping
            foreach (var rb in spawnedGunInstance.GetComponentsInChildren<Rigidbody>(true))
            {
                rb.isKinematic = true;
                rb.useGravity = false;
            }
            foreach (var col in spawnedGunInstance.GetComponentsInChildren<Collider>(true))
            {
                col.enabled = false;
            }
            foreach (var joint in spawnedGunInstance.GetComponentsInChildren<Joint>(true))
            {
                Destroy(joint);
            }
            
            // Match the prefab scale by compensating for hand bone scaling
            Vector3 prefabScale = revolverPrefab.transform.localScale;
            Vector3 handScale = hand.lossyScale;
            spawnedGunInstance.transform.localScale = new Vector3(
                handScale.x > 0.0001f ? prefabScale.x / handScale.x : prefabScale.x,
                handScale.y > 0.0001f ? prefabScale.y / handScale.y : prefabScale.y,
                handScale.z > 0.0001f ? prefabScale.z / handScale.z : prefabScale.z
            );

            // Set the robber quote when the gun is spawned
            if (RobberQuotes != null && RobberQuotes.Length > 0)
            {
                string rawQuote = RobberQuotes[Random.Range(0, RobberQuotes.Length)];
                RobberQuote = rawQuote.Replace("{Gang}", gang.ToString());
            }

            // Force show robbery UI
            MarketPaymentUI paymentUI = FindObjectOfType<MarketPaymentUI>();
            if (paymentUI != null)
            {
                paymentUI.ForceShowRobbery(this);
            }
        }

        public void ResolveRobberyThreatenSuccess()
        {
            robberyPhase = RobberyPhase.Trembling;
            string trembleState = ResolveStateName(new List<string> { "Head|tremble", "tremble", "Tremble" });
            if (!string.IsNullOrEmpty(trembleState) && animator != null)
            {
                animator.speed = 1f;
                animator.Play(trembleState, 0, 0f);
            }
            Debug.Log("[MarketCustomerAgent] Threaten success! Robber is trembling with hands up.");
        }

        public void ResolveRobberyRegret(bool backToNormal)
        {
            robberBacksDownToNormalCustomer = backToNormal;

            if (animator != null)
            {
                animator.speed = 0f; // Freeze automatic updates
            }
            reverseProgress = 0.99f;
            reverseDuration = GetClipLength("robbery", 3.5f);
            robberyPhase = RobberyPhase.ReversingGun;
        }

        public void ResolveRobberyExecute()
        {
            TriggerRagdollDeath();
        }

        public void ResolveSkillCheck(bool success)
        {
            if (success)
            {
                TriggerRagdollDeath();
            }
            else
            {
                // Player failed skill check! Robber steals some money and flees
                float stolenAmt = robberyDemandAmount;
                MarketPaymentUI.TrySpendCashUsd(stolenAmt);
                Debug.Log($"[MarketCustomerAgent] Skill check failed! Robber stole ${stolenAmt} and fled.");

                // Exit peacefully
                DestroyGun();
                state = State.ToExit;
                isRobber = false;
                BeginExit();
            }
        }

        public void ResolveRobberySubmit()
        {
            float stolenAmt = robberyDemandAmount;
            MarketPaymentUI.TrySpendCashUsd(stolenAmt);
            Debug.Log($"[MarketCustomerAgent] Player bowed down. Robber took ${stolenAmt} and left.");

            if (animator != null)
            {
                animator.speed = 0f;
            }
            reverseProgress = 0.99f;
            reverseDuration = GetClipLength("robbery", 3.5f);
            robberyPhase = RobberyPhase.ReversingGun;
        }

        private Transform FindHandBoneDynamically(Transform parent)
        {
            string n = parent.name.ToLower();
            if (n.Contains("hand") && (n.EndsWith("_r") || n.EndsWith(".r") || n.Contains("right") || n.Contains("_right") || n.Contains("r_hand") || n.EndsWith("r")))
            {
                return parent;
            }
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform result = FindHandBoneDynamically(parent.GetChild(i));
                if (result != null) return result;
            }
            return null;
        }

        private void DestroyGun()
        {
            if (spawnedGunInstance != null)
            {
                Destroy(spawnedGunInstance);
                spawnedGunInstance = null;
            }
        }
    }
}
