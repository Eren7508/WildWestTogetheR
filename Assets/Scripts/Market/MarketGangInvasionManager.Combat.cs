using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public partial class MarketGangInvasionManager
    {
        public void StartCombatAttack(MarketCustomerAgent leader, int score, ulong? offenderNetworkObjectId = null)
        {
            if (state != InvasionState.None && state != InvasionState.Completed)
            {
                Destroy(leader.gameObject);
                return;
            }

            leaderAgent = leader;

            if (offenderNetworkObjectId.HasValue)
            {
                offendingPlayer = FindPlayerByNetworkId(offenderNetworkObjectId.Value);
            }
            else
            {
                offendingPlayer = FindClosestPlayer(leader.transform.position);
            }

            if (offendingPlayer == null)
            {
                Destroy(leader.gameObject);
                return;
            }

            // Setup leader
            invaders.Clear();
            invaders.Add(leader);
            invaderProgress.Clear();
            invaderProgress.Add(0);
            invaderTargets.Clear();
            invaderTargets.Add(Vector3.zero);

            leader.SetExternalOverride(true);
            leader.isInCombat = true;
            EquipRandomWeapon(leader);

            // Disable standard trigger collider
            CapsuleCollider leaderCap = leader.GetComponent<CapsuleCollider>();
            if (leaderCap != null) leaderCap.isTrigger = true;

            // Count calculations based on relationship score:
            // score in [-10, 0) -> 2 total enemies (leader + 1 follower)
            // decreases by 10 points -> +1 follower
            // score = -100 -> 11 total enemies (leader + 10 followers)
            int totalEnemies = 2;
            if (score < 0)
            {
                int decrease = Mathf.Abs(score) - 1;
                int extra = decrease / 10;
                totalEnemies = 2 + extra;
            }
            totalEnemies = Mathf.Clamp(totalEnemies, 2, 11);
            int numFollowers = totalEnemies - 1;

            combatAIs.Clear();

            state = InvasionState.CombatAttack;
            spawningFinished = false;

            StartCoroutine(SpawnCombatFollowersCoroutine(leader, numFollowers));
        }

        private System.Collections.IEnumerator SpawnCombatFollowersCoroutine(MarketCustomerAgent leader, int numFollowers)
        {
            System.Random prng = new System.Random();

            for (int i = 0; i < numFollowers; i++)
            {
                yield return new WaitForSeconds(0.4f);

                if (leader == null) break;

                Vector3 spawnPos = (marketSpawnPoint != null) ? marketSpawnPoint.position : leader.transform.position;
                Vector3 offset = Random.insideUnitSphere * 0.5f;
                offset.y = 0f;

                GameObject clone = Instantiate(leader.gameObject, spawnPos + offset, Quaternion.identity);
                MarketCustomerAgent agent = clone.GetComponent<MarketCustomerAgent>();
                if (agent != null)
                {
                    agent.isBanned = false;
                    agent.SetExternalOverride(true);
                    agent.isInCombat = true;
                    EquipRandomWeapon(agent);

                    CapsuleCollider agentCap = agent.GetComponent<CapsuleCollider>();
                    if (agentCap != null) agentCap.isTrigger = true;

                    // Remove interaction canvas to avoid duplicate prompts
                    var interaction = clone.GetComponent<MarketCustomerInteraction>();
                    if (interaction != null) Destroy(interaction);

                    invaders.Add(agent);
                    invaderProgress.Add(0);
                    invaderTargets.Add(Vector3.zero);
                }
            }

            spawningFinished = true;
        }

        private void EquipRandomWeapon(MarketCustomerAgent agent)
        {
            if (agent == null) return;

            bool isTwoHanded = Random.value > 0.5f;
            GameObject prefab = null;

            if (isTwoHanded && twoHandedWeaponPrefabs != null && twoHandedWeaponPrefabs.Count > 0)
            {
                prefab = twoHandedWeaponPrefabs[Random.Range(0, twoHandedWeaponPrefabs.Count)];
            }
            else if (oneHandedWeaponPrefabs != null && oneHandedWeaponPrefabs.Count > 0)
            {
                prefab = oneHandedWeaponPrefabs[Random.Range(0, oneHandedWeaponPrefabs.Count)];
                isTwoHanded = false;
            }
            else if (twoHandedWeaponPrefabs != null && twoHandedWeaponPrefabs.Count > 0)
            {
                prefab = twoHandedWeaponPrefabs[Random.Range(0, twoHandedWeaponPrefabs.Count)];
                isTwoHanded = true;
            }

            if (prefab != null)
            {
                agent.SpawnCombatWeapon(isTwoHanded, prefab);
            }
            else
            {
                agent.SpawnStick();
            }
        }

        private void UpdateCombatAttackState()
        {
            if (offendingPlayer == null)
            {
                offendingPlayer = FindClosestPlayer(transform.position);
                if (offendingPlayer == null) return;
            }

            // Sync AI list
            for (int i = combatAIs.Count - 1; i >= 0; i--)
            {
                if (combatAIs[i].agent == null)
                {
                    combatAIs.RemoveAt(i);
                }
            }

            for (int i = 0; i < invaders.Count; i++)
            {
                var agent = invaders[i];
                if (agent == null) continue;

                bool exists = false;
                for (int j = 0; j < combatAIs.Count; j++)
                {
                    if (combatAIs[j].agent == agent)
                    {
                        exists = true;
                        break;
                    }
                }

                if (!exists)
                {
                    var ai = new InvaderCombatAI
                    {
                        agent = agent,
                        role = ChooseRandomRole()
                    };
                    ai.state = (ai.role == "Direct") ? EnemyCombatState.DirectChasing : EnemyCombatState.MovingToEntryWaypoint;
                    combatAIs.Add(ai);
                }
            }

            MarketCombatZone activeZone = GetActiveCombatZone(offendingPlayer.transform.position);

            // Update individual AIs
            for (int i = 0; i < combatAIs.Count; i++)
            {
                var ai = combatAIs[i];
                UpdateSingleCombatAI(ai, activeZone);
            }
        }

        private string ChooseRandomRole()
        {
            float r = Random.value;
            if (r < 0.40f) return "Cover";
            if (r < 0.70f) return "Direct";
            return "Mixed";
        }

        private MarketCombatZone GetActiveCombatZone(Vector3 playerPos)
        {
            if (combatZones == null) return null;

            for (int i = 0; i < combatZones.Count; i++)
            {
                var zone = combatZones[i];
                if (zone == null) continue;
                if (zone.zoneCollider != null && zone.zoneCollider.bounds.Contains(playerPos))
                {
                    return zone;
                }
            }
            return null;
        }

        private void UpdateSingleCombatAI(InvaderCombatAI ai, MarketCombatZone activeZone)
        {
            ai.stateTimer -= Time.deltaTime;
            ai.shootCooldownTimer -= Time.deltaTime;

            int agentIndex = invaders.IndexOf(ai.agent);
            if (agentIndex < 0) return;

            Vector3 agentPos = ai.agent.transform.position;
            Vector3 playerPos = offendingPlayer.transform.position;
            float distToPlayer = Vector3.Distance(agentPos, playerPos);

            switch (ai.state)
            {
                case EnemyCombatState.DirectChasing:
                    ai.agent.isInCombat = true;
                    ai.agent.combatIsAiming = false;
                    ai.agent.combatIsCovered = false;
                    ai.agent.combatIsShootingFromCover = false;

                    // Re-enable NavMeshAgent movement rotation
                    UnityEngine.AI.NavMeshAgent nav = ai.agent.GetComponent<UnityEngine.AI.NavMeshAgent>();
                    if (nav != null && nav.enabled) nav.updateRotation = true;

                    SetInvaderDestination(agentIndex, playerPos);

                    if (distToPlayer <= 12f && HasLineOfSight(agentPos, playerPos, offendingPlayer.transform))
                    {
                        ai.state = EnemyCombatState.DirectShooting;
                        ai.stateTimer = Random.Range(2.5f, 5.0f);
                        ai.agent.SetExternalDestination(agentPos); // Stop movement
                    }
                    else if ((ai.role == "Cover" || ai.role == "Mixed") && activeZone != null && activeZone.coverPoints.Count > 0)
                    {
                        ai.state = EnemyCombatState.MovingToEntryWaypoint;
                        ai.currentCover = GetRandomCoverPointInZone(activeZone);
                        ai.currentEntryIndex = 0;
                    }
                    break;

                case EnemyCombatState.DirectShooting:
                    ai.agent.isInCombat = true;
                    ai.agent.combatIsAiming = true;
                    ai.agent.combatIsCovered = false;
                    ai.agent.combatIsShootingFromCover = false;

                    // Rotate to face player
                    Vector3 lookDir = playerPos - agentPos;
                    lookDir.y = 0f;
                    if (lookDir.sqrMagnitude > 0.001f)
                    {
                        ai.agent.transform.rotation = Quaternion.LookRotation(lookDir.normalized);
                    }

                    ai.agent.SetExternalDestination(agentPos); // Stop

                    if (ai.shootCooldownTimer <= 0f)
                    {
                        ShootBullet(ai.agent);
                        ai.shootCooldownTimer = Random.Range(0.6f, 1.2f);
                    }

                    if (ai.stateTimer <= 0f || !HasLineOfSight(agentPos, playerPos, offendingPlayer.transform))
                    {
                        ai.state = EnemyCombatState.DirectChasing;
                    }
                    break;

                case EnemyCombatState.MovingToEntryWaypoint:
                    ai.agent.isInCombat = true;
                    ai.agent.combatIsAiming = false;
                    ai.agent.combatIsCovered = false;
                    ai.agent.combatIsShootingFromCover = false;

                    if (activeZone == null || activeZone.coverPoints.Count == 0)
                    {
                        ai.state = EnemyCombatState.DirectChasing;
                        break;
                    }

                    if (ai.currentCover == null || !activeZone.coverPoints.Contains(ai.currentCover))
                    {
                        ai.currentCover = GetRandomCoverPointInZone(activeZone);
                        ai.currentEntryIndex = 0;
                    }

                    if (ai.currentCover != null)
                    {
                        if (ai.currentCover.entryWaypoints != null && ai.currentEntryIndex < ai.currentCover.entryWaypoints.Count)
                        {
                            Transform entryWp = ai.currentCover.entryWaypoints[ai.currentEntryIndex];
                            if (entryWp != null)
                            {
                                SetInvaderDestination(agentIndex, entryWp.position);
                                if (Vector3.Distance(agentPos, entryWp.position) <= 1.0f)
                                {
                                    ai.currentEntryIndex++;
                                }
                            }
                            else
                            {
                                ai.currentEntryIndex++;
                            }
                        }
                        else
                        {
                            ai.state = EnemyCombatState.MovingToCoverPoint;
                        }
                    }
                    break;

                case EnemyCombatState.MovingToCoverPoint:
                    ai.agent.isInCombat = true;
                    ai.agent.combatIsAiming = false;
                    ai.agent.combatIsCovered = false;
                    ai.agent.combatIsShootingFromCover = false;

                    if (ai.currentCover == null || ai.currentCover.coverTransform == null)
                    {
                        ai.state = EnemyCombatState.DirectChasing;
                        break;
                    }

                    SetInvaderDestination(agentIndex, ai.currentCover.coverTransform.position);

                    if (Vector3.Distance(agentPos, ai.currentCover.coverTransform.position) <= 0.8f)
                    {
                        ai.state = EnemyCombatState.InCoverIdle;
                        ai.stateTimer = Random.Range(3.0f, 6.0f);
                        ai.agent.SetExternalDestination(agentPos);
                    }
                    break;

                case EnemyCombatState.InCoverIdle:
                    ai.agent.isInCombat = true;
                    ai.agent.combatIsAiming = false;
                    ai.agent.combatIsCovered = true;
                    ai.agent.combatIsShootingFromCover = false;

                    ai.agent.SetExternalDestination(agentPos); // Stop

                    // Look in cover rotation direction to hide
                    if (ai.currentCover != null && ai.currentCover.coverTransform != null)
                    {
                        ai.agent.transform.rotation = ai.currentCover.coverTransform.rotation;
                    }

                    if (ai.stateTimer <= 0f)
                    {
                        ai.state = EnemyCombatState.InCoverShooting;
                        ai.stateTimer = Random.Range(2.0f, 4.0f);
                    }
                    break;

                case EnemyCombatState.InCoverShooting:
                    ai.agent.isInCombat = true;
                    ai.agent.combatIsAiming = true;
                    ai.agent.combatIsCovered = true;
                    ai.agent.combatIsShootingFromCover = true;

                    ai.agent.SetExternalDestination(agentPos); // Stop

                    // Look at player to shoot
                    Vector3 lookDirCover = playerPos - agentPos;
                    lookDirCover.y = 0f;
                    if (lookDirCover.sqrMagnitude > 0.001f)
                    {
                        ai.agent.transform.rotation = Quaternion.LookRotation(lookDirCover.normalized);
                    }

                    if (ai.shootCooldownTimer <= 0f)
                    {
                        ShootBullet(ai.agent);
                        ai.shootCooldownTimer = Random.Range(0.8f, 1.4f);
                    }

                    if (ai.stateTimer <= 0f)
                    {
                        if (ai.role == "Mixed" && Random.value > 0.5f)
                        {
                            ai.state = EnemyCombatState.DirectChasing;
                        }
                        else
                        {
                            ai.state = EnemyCombatState.InCoverIdle;
                            ai.stateTimer = Random.Range(3.0f, 6.0f);
                        }
                    }
                    break;
            }
        }

        private MarketCoverPoint GetRandomCoverPointInZone(MarketCombatZone zone)
        {
            if (zone == null || zone.coverPoints == null || zone.coverPoints.Count == 0) return null;
            return zone.coverPoints[Random.Range(0, zone.coverPoints.Count)];
        }

        private void ShootBullet(MarketCustomerAgent agent)
        {
            if (bulletPrefab == null) return;

            Transform nozzle = agent.transform;
            Transform gun = agent.transform.Find("SpawnedWeaponInstance");
            if (gun != null) nozzle = gun;

            Vector3 spawnPos = nozzle.position + nozzle.forward * 0.5f;
            Vector3 targetPos = offendingPlayer.transform.position + Vector3.up * 1.0f; // Target player's chest area
            Vector3 dir = (targetPos - spawnPos).normalized;

            GameObject bullet = Instantiate(bulletPrefab, spawnPos, Quaternion.LookRotation(dir));
            MarketBullet bulletScript = bullet.GetComponent<MarketBullet>();
            if (bulletScript == null)
            {
                bulletScript = bullet.AddComponent<MarketBullet>();
            }
            bulletScript.Initialize(dir);
        }
    }
}
