using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public partial class MarketGangInvasionManager
    {
        private void UpdateInvasionState()
        {
            switch (state)
            {
                case InvasionState.MarchingToLineup:
                    bool allLineupArrived = true;
                    for (int i = 0; i < invaders.Count; i++)
                    {
                        if (invaders[i] == null) continue;

                        // Ensure invaderProgress is synchronized
                        while (invaderProgress.Count <= i)
                        {
                            invaderProgress.Add(0);
                        }
                        while (invaderTargets.Count <= i)
                        {
                            invaderTargets.Add(Vector3.zero);
                        }

                        if (invaderProgress[i] == 0)
                        {
                            allLineupArrived = false;
                            float dist = Vector3.Distance(invaders[i].transform.position, entryPoint.position);
                            if (dist <= 1.2f)
                            {
                                invaderProgress[i] = 1;
                                SetInvaderDestination(i, GetLineupPosition(i));
                            }
                            else
                            {
                                SetInvaderDestination(i, entryPoint.position);
                            }
                        }
                        else if (invaderProgress[i] == 1)
                        {
                            allLineupArrived = false;
                            float dist = Vector3.Distance(invaders[i].transform.position, GetLineupPosition(i));
                            if (dist <= 1.0f)
                            {
                                invaderProgress[i] = 2;
                                invaders[i].SetExternalDestination(invaders[i].transform.position);
                                invaderTargets[i] = invaders[i].transform.position;
                            }
                            else
                            {
                                SetInvaderDestination(i, GetLineupPosition(i));
                            }
                        }
                    }

                    if (spawningFinished && allLineupArrived)
                    {
                        PreassignRingPositions();
                        state = InvasionState.LeaderStepForward;
                        if (leaderAgent != null)
                        {
                            int leaderIdx = invaders.IndexOf(leaderAgent);
                            if (leaderIdx >= 0)
                            {
                                SetInvaderDestination(leaderIdx, GetLeaderStepForwardPosition());
                            }
                        }
                    }
                    break;

                case InvasionState.LeaderStepForward:
                    if (leaderAgent == null || Vector3.Distance(leaderAgent.transform.position, GetLeaderStepForwardPosition()) <= 0.8f)
                    {
                        if (leaderAgent != null)
                        {
                            leaderAgent.SetExternalDestination(leaderAgent.transform.position);
                            int leaderIdx = invaders.IndexOf(leaderAgent);
                            if (leaderIdx >= 0) invaderTargets[leaderIdx] = leaderAgent.transform.position;
                        }

                        // Leader dialogue bubble
                        leaderCanvas = CreateFloatingCanvas(leaderAgent.transform, "Gel buraya seni korkak! Beni bu marketten yasaklayıp kurtulabileceğini mi sandın?!");

                        state = InvasionState.Countdown;
                        countdownTimer = 5f;
                        InitializeChaseSpeeds();

                        // Reset dialogue/grab states
                        bystanderAccepted = false;
                        bystanderRejected = false;
                        isBystanderDialogueActive = false;
                        inBystanderParting = false;
                        bystanderPartingTimer = 0f;
                        isCarryingBystander = false;
                        bystanderCarrier = null;
                        warningDashing = false;
                        warningReturningToEmpty = false;
                        warningDashTimer = 0f;
                        warningReplanTimer = 0f;

                        warningState = WarningState.None;
                        if (bystanderOptionCanvas != null) Destroy(bystanderOptionCanvas.gameObject);
                        bystanderOptionCanvas = null;
                        if (warningCanvas != null) Destroy(warningCanvas.gameObject);
                        warningCanvas = null;

                        grabBackupTimer = 20.0f;
                        backupChasing = false;
                        backupAgent = null;
                        backupDashing = false;
                        backupReturningToEmpty = false;
                        backupDashTimer = 0f;
                        backupReplanTimer = 0f;

                        playerCarrier = null;
                        hasOffendingPlayerBeenGrabbed = false;
                        hasBystanderPlayerBeenGrabbed = false;

                        offendingPlayerInPreGrab = false;
                        offendingPlayerPreGrabTimer = 0f;
                        offendingPlayerPreGrabChaser = null;
                        offendingPlayerHitTriggered = false;
                        bystanderPlayerInPreGrab = false;
                        bystanderPlayerPreGrabTimer = 0f;
                        bystanderPlayerPreGrabChaser = null;
                        bystanderPlayerHitTriggered = false;

                        // Select grabber (second member)
                        if (invaders.Count > 1) grabberAgent = invaders[1];
                        else grabberAgent = leaderAgent;

                        // Select bystander to threaten
                        bystanderPlayer = FindBystanderPlayer(offendingPlayer);
                        if (bystanderPlayer != null)
                        {
                            bystanderPlayerZone = DetectRoom(bystanderPlayer.transform.position);
                        }
                        else
                        {
                            bystanderPlayerZone = 0;
                        }

                        if (bystanderPlayer != null && invaders.Count > 2)
                        {
                            warningAgent = invaders[2];
                            int warningIdx = invaders.IndexOf(warningAgent);
                            if (warningIdx >= 0)
                            {
                                SetInvaderDestination(warningIdx, bystanderPlayer.transform.position);
                            }
                            warningState = WarningState.WalkingToBystander;
                        }
                        else
                        {
                            warningState = WarningState.None;
                        }

                        // Send grabber to offending player
                        if (grabberAgent != null && offendingPlayer != null)
                        {
                            int grabberIdx = invaders.IndexOf(grabberAgent);
                            if (grabberIdx >= 0)
                            {
                                SetInvaderDestination(grabberIdx, offendingPlayer.transform.position);
                            }
                        }
                    }
                    break;

                case InvasionState.Countdown:
                    countdownTimer -= Time.deltaTime;

                    // Update pre-grab hit timers
                    if (offendingPlayerInPreGrab)
                    {
                        if (!offendingPlayerHitTriggered)
                        {
                            offendingPlayerPreGrabTimer -= Time.deltaTime;
                            if (offendingPlayerPreGrabChaser != null && offendingPlayer != null)
                            {
                                // Rotate chaser to face player
                                Vector3 dir = offendingPlayer.transform.position - offendingPlayerPreGrabChaser.transform.position;
                                dir.y = 0f;
                                if (dir.sqrMagnitude > 0.001f)
                                {
                                    offendingPlayerPreGrabChaser.transform.rotation = Quaternion.LookRotation(dir.normalized);
                                }

                                // Stop chaser movement during swing
                                offendingPlayerPreGrabChaser.SetExternalDestination(offendingPlayerPreGrabChaser.transform.position);
                                int chaserIdx = invaders.IndexOf(offendingPlayerPreGrabChaser);
                                if (chaserIdx >= 0)
                                {
                                    invaderTargets[chaserIdx] = offendingPlayerPreGrabChaser.transform.position;
                                }
                            }

                            if (offendingPlayerPreGrabTimer <= 0f)
                            {
                                // Hit connects! Trigger ragdoll and launch!
                                offendingPlayerHitTriggered = true;

                                if (offendingPlayer != null && offendingPlayerPreGrabChaser != null)
                                {
                                    // Disable NetworkTransforms to allow manual trajectory update
                                    TogglePlayerNetworkTransforms(offendingPlayer, false);

                                    // Calculate launch direction and starting velocity
                                    Vector3 pushDir = offendingPlayerPreGrabChaser.transform.forward;
                                    pushDir.y = 0f;
                                    pushDir.Normalize();
                                    float randHorizontal = Random.Range(6.5f, 11.5f);
                                    float randVertical = Random.Range(4.5f, 7.5f);
                                    Vector3 pushForce = pushDir * randHorizontal + Vector3.up * randVertical;

                                    // Set launch trajectory variables
                                    offendingPlayerLaunchActive = true;
                                    offendingPlayerLaunchVelocity = pushForce;
                                    offendingPlayerLaunchTimer = 2.5f; // Fallback max duration
                                    offendingPlayerOriginalY = offendingPlayer.transform.position.y;

                                    // Ragdoll player with push force
                                    SetPlayerRagdoll(offendingPlayer, true, pushForce: pushForce);
                                }
                            }
                        }
                        else
                        {
                            // We are in Phase 2: Chaser walks to the player's landing position
                            if (offendingPlayerPreGrabChaser != null && offendingPlayer != null)
                            {
                                phase2ReplanTimer -= Time.deltaTime;
                                if (phase2ReplanTimer <= 0f)
                                {
                                    phase2ReplanTimer = 0.3f;
                                    int chaserIdx = invaders.IndexOf(offendingPlayerPreGrabChaser);
                                    if (chaserIdx >= 0)
                                    {
                                        // Walk to player
                                        SetInvaderDestination(chaserIdx, offendingPlayer.transform.position);
                                    }
                                }

                                float distToRagdoll = Vector3.Distance(offendingPlayerPreGrabChaser.transform.position, offendingPlayer.transform.position);
                                if (distToRagdoll <= 1.2f && !offendingPlayerLaunchActive)
                                {
                                    // Arrived next to ragdoll! Carry player.
                                    offendingPlayerInPreGrab = false;
                                    isCarryingPlayer = true;
                                    hasOffendingPlayerBeenGrabbed = true;
                                    playerCarrier = offendingPlayerPreGrabChaser;

                                    // Re-enable NetworkTransforms and restore ragdoll for carry
                                    TogglePlayerNetworkTransforms(offendingPlayer, true);
                                    offendingPlayer.enabled = false; // Freeze player controls
                                    SetPlayerRagdoll(offendingPlayer, false, snapToDropPoint: false);

                                    offendingPlayerPreGrabChaser.StopHittingAnimation();
                                    int chaserIdx2 = invaders.IndexOf(offendingPlayerPreGrabChaser);
                                    if (chaserIdx2 >= 0)
                                    {
                                        SetInvaderDestination(chaserIdx2, GetHostageDropPoint());
                                    }
                                }
                            }
                        }
                    }

                    if (bystanderPlayerInPreGrab)
                    {
                        if (!bystanderPlayerHitTriggered)
                        {
                            bystanderPlayerPreGrabTimer -= Time.deltaTime;
                            if (bystanderPlayerPreGrabChaser != null && bystanderPlayer != null)
                            {
                                // Rotate chaser to face player
                                Vector3 dir = bystanderPlayer.transform.position - bystanderPlayerPreGrabChaser.transform.position;
                                dir.y = 0f;
                                if (dir.sqrMagnitude > 0.001f)
                                {
                                    bystanderPlayerPreGrabChaser.transform.rotation = Quaternion.LookRotation(dir.normalized);
                                }

                                // Stop chaser movement during swing
                                bystanderPlayerPreGrabChaser.SetExternalDestination(bystanderPlayerPreGrabChaser.transform.position);
                                int chaserIdx = invaders.IndexOf(bystanderPlayerPreGrabChaser);
                                if (chaserIdx >= 0)
                                {
                                    invaderTargets[chaserIdx] = bystanderPlayerPreGrabChaser.transform.position;
                                }
                            }

                            if (bystanderPlayerPreGrabTimer <= 0f)
                            {
                                // Hit connects! Trigger ragdoll and launch!
                                bystanderPlayerHitTriggered = true;

                                if (bystanderPlayer != null && bystanderPlayerPreGrabChaser != null)
                                {
                                    // Disable NetworkTransforms to allow manual trajectory update
                                    TogglePlayerNetworkTransforms(bystanderPlayer, false);

                                    // Calculate launch direction and starting velocity
                                    Vector3 pushDir = bystanderPlayerPreGrabChaser.transform.forward;
                                    pushDir.y = 0f;
                                    pushDir.Normalize();
                                    float randHorizontal = Random.Range(6.5f, 11.5f);
                                    float randVertical = Random.Range(4.5f, 7.5f);
                                    Vector3 pushForce = pushDir * randHorizontal + Vector3.up * randVertical;

                                    // Set launch trajectory variables
                                    bystanderPlayerLaunchActive = true;
                                    bystanderPlayerLaunchVelocity = pushForce;
                                    bystanderPlayerLaunchTimer = 2.5f; // Fallback max duration
                                    bystanderPlayerOriginalY = bystanderPlayer.transform.position.y;

                                    // Ragdoll player with push force
                                    SetPlayerRagdoll(bystanderPlayer, true, pushForce: pushForce);
                                }
                            }
                        }
                        else
                        {
                            // We are in Phase 2: Chaser walks to the bystander's landing position
                            if (bystanderPlayerPreGrabChaser != null && bystanderPlayer != null)
                            {
                                phase2ReplanTimer -= Time.deltaTime;
                                if (phase2ReplanTimer <= 0f)
                                {
                                    phase2ReplanTimer = 0.3f;
                                    int chaserIdx = invaders.IndexOf(bystanderPlayerPreGrabChaser);
                                    if (chaserIdx >= 0)
                                    {
                                        // Walk to bystander
                                        SetInvaderDestination(chaserIdx, bystanderPlayer.transform.position);
                                    }
                                }

                                float distToRagdoll = Vector3.Distance(bystanderPlayerPreGrabChaser.transform.position, bystanderPlayer.transform.position);
                                if (distToRagdoll <= 1.2f && !bystanderPlayerLaunchActive)
                                {
                                    // Arrived next to ragdoll! Carry bystander.
                                    bystanderPlayerInPreGrab = false;
                                    isCarryingBystander = true;
                                    hasBystanderPlayerBeenGrabbed = true;
                                    bystanderCarrier = bystanderPlayerPreGrabChaser;

                                    // Re-enable NetworkTransforms and restore ragdoll for carry
                                    TogglePlayerNetworkTransforms(bystanderPlayer, true);
                                    bystanderPlayer.enabled = false; // Freeze bystander controls
                                    SetPlayerRagdoll(bystanderPlayer, false, snapToDropPoint: false);

                                    bystanderPlayerPreGrabChaser.StopHittingAnimation();
                                    int chaserIdx2 = invaders.IndexOf(bystanderPlayerPreGrabChaser);
                                    if (chaserIdx2 >= 0)
                                    {
                                        SetInvaderDestination(chaserIdx2, GetHostageDropPoint());
                                    }
                                }
                            }
                        }
                    }

                    // Chase speed acceleration loop
                    if (!isCarryingPlayer && !isCarryingBystander && !offendingPlayerInPreGrab && !bystanderPlayerInPreGrab)
                    {
                        chaseSpeedTimer += Time.deltaTime;
                        if (chaseSpeedTimer >= 10.0f)
                        {
                            chaseSpeedTimer -= 10.0f;
                            currentSpeedMultiplier += 0.10f; // 10% increase of base speed
                            UpdateChaserSpeeds();
                        }
                    }

                    // If player is already carried by someone else, return other chasers to lineup
                    if (isCarryingPlayer)
                    {
                        if (grabberAgent != null && grabberAgent != playerCarrier)
                        {
                            int grabberIdx = invaders.IndexOf(grabberAgent);
                            if (grabberIdx >= 0)
                            {
                                SetInvaderDestination(grabberIdx, GetLineupPosition(grabberIdx));
                            }
                        }
                        if (backupAgent != null && backupAgent != playerCarrier)
                        {
                            int backupIdx = invaders.IndexOf(backupAgent);
                            if (backupIdx >= 0)
                            {
                                SetInvaderDestination(backupIdx, GetLineupPosition(backupIdx));
                            }
                        }
                    }
                    if (isCarryingBystander)
                    {
                        ResetAllChaserSpeeds();
                        if (warningAgent != null && warningAgent != bystanderCarrier)
                        {
                            int warningIdx = invaders.IndexOf(warningAgent);
                            if (warningIdx >= 0)
                            {
                                SetInvaderDestination(warningIdx, GetLineupPosition(warningIdx));
                            }
                        }
                    }

                    UpdateBystanderWarning();

                    // 1. Grabber walks to player and grabs
                    if (grabberAgent != null && offendingPlayer != null && !isCarryingPlayer && !offendingPlayerInPreGrab)
                    {
                        float dist = Vector3.Distance(grabberAgent.transform.position, offendingPlayer.transform.position);
                        int grabberIdx = invaders.IndexOf(grabberAgent);

                        if (dist <= 1.2f && !hasOffendingPlayerBeenGrabbed)
                        {
                            offendingPlayerInPreGrab = true;
                            offendingPlayerPreGrabTimer = grabberAgent != null ? grabberAgent.GetHittingAnimationDuration() : 1.2f;
                            offendingPlayerPreGrabChaser = grabberAgent;
                            offendingPlayerHitTriggered = false;
                            grabberDashing = false;

                            // Face player
                            Vector3 dir = offendingPlayer.transform.position - grabberAgent.transform.position;
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f)
                            {
                                grabberAgent.transform.rotation = Quaternion.LookRotation(dir.normalized);
                            }

                            // Play hit animation once
                            grabberAgent.PlayHittingAnimationOnce();
                        }
                        else if (isReturningToEmpty)
                        {
                            // Walk to the nearest empty waypoint
                            Transform nearestWp = GetClosestWaypoint(grabberAgent.transform.position);
                            Vector3 targetPos = nearestWp != null ? nearestWp.position : grabberAgent.transform.position;
                            
                            float distToWp = Vector3.Distance(grabberAgent.transform.position, targetPos);
                            if (distToWp <= 1.0f)
                            {
                                isReturningToEmpty = false;
                            }
                            else
                            {
                                if (grabberIdx >= 0)
                                {
                                    SetInvaderDestination(grabberIdx, targetPos);
                                }
                            }
                        }
                        else if (grabberDashing)
                        {
                            grabberDashTimer -= Time.deltaTime;

                            // Dash directly to player
                            if (dist <= 1.2f)
                            {
                                isCarryingPlayer = true;
                                hasOffendingPlayerBeenGrabbed = true;
                                playerCarrier = grabberAgent;
                                offendingPlayer.enabled = false; // Freeze player controls
                                grabberDashing = false;
                                if (grabberIdx >= 0)
                                {
                                    SetInvaderDestination(grabberIdx, GetHostageDropPoint());
                                }
                            }
                            else if (grabberDashTimer <= 0f || !CanAgentDash(grabberAgent, offendingPlayer.transform.position, offendingPlayerZone))
                            {
                                // Dash timed out or room boundary crossed! Cancel dash and return to nearest empty
                                grabberDashing = false;
                                isReturningToEmpty = true;
                                Debug.Log("[MarketGangInvasionManager] Grabber dash timed out or room boundary crossed. Returning to nearest empty.");
                            }
                            else
                            {
                                // Walk directly to player (bypass waypoint path)
                                // Only call SetExternalDestination if the player has moved significantly (> 0.2m)
                                if (grabberIdx >= 0)
                                {
                                    float distToLastTarget = Vector3.Distance(invaderTargets[grabberIdx], offendingPlayer.transform.position);
                                    if (distToLastTarget > 0.2f)
                                    {
                                        grabberAgent.SetExternalDestination(offendingPlayer.transform.position);
                                        invaderTargets[grabberIdx] = offendingPlayer.transform.position;
                                    }
                                }
                            }
                        }
                        else
                        {
                            // Normal chase via waypoint path
                            float dashRange = grabberAgent != null ? grabberAgent.GrabberDashRange : 4.0f;
                            if (dist <= dashRange && CanAgentDash(grabberAgent, offendingPlayer.transform.position, offendingPlayerZone))
                            {
                                // Close enough, trigger dash!
                                grabberDashing = true;
                                grabberDashTimer = 5.0f;
                                Debug.Log($"[MarketGangInvasionManager] Grabber close to player (within {dashRange}m). Initiating 5-second dash!");
                            }
                            else
                            {
                                 grabberReplanTimer -= Time.deltaTime;
                                 if (grabberReplanTimer <= 0f)
                                 {
                                     grabberReplanTimer = 0.5f; // Replan path every 0.5 seconds
                                     if (grabberIdx >= 0)
                                     {
                                         Vector3 target = GetGrabberTarget();
                                         SetInvaderDestination(grabberIdx, target, 0.5f);
                                     }
                                 }
                            }
                        }
                    }

                    // 2. Warning agent chase & grab logic (when bystander rejects)
                    if (warningAgent != null && bystanderPlayer != null && bystanderRejected && !inBystanderParting && !isCarryingBystander && !bystanderPlayerInPreGrab)
                    {
                        float dist = Vector3.Distance(warningAgent.transform.position, bystanderPlayer.transform.position);
                        int warningIdx = invaders.IndexOf(warningAgent);

                        if (dist <= 1.2f && !hasBystanderPlayerBeenGrabbed)
                        {
                            bystanderPlayerInPreGrab = true;
                            bystanderPlayerPreGrabTimer = warningAgent != null ? warningAgent.GetHittingAnimationDuration() : 1.2f;
                            bystanderPlayerPreGrabChaser = warningAgent;
                            bystanderPlayerHitTriggered = false;
                            warningDashing = false;

                            // Face player
                            Vector3 dir = bystanderPlayer.transform.position - warningAgent.transform.position;
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f)
                            {
                                warningAgent.transform.rotation = Quaternion.LookRotation(dir.normalized);
                            }

                            // Play hit animation once
                            warningAgent.PlayHittingAnimationOnce();
                        }
                        else if (warningReturningToEmpty)
                        {
                            Transform nearestWp = GetClosestWaypoint(warningAgent.transform.position);
                            Vector3 targetPos = nearestWp != null ? nearestWp.position : warningAgent.transform.position;
                            
                            float distToWp = Vector3.Distance(warningAgent.transform.position, targetPos);
                            if (distToWp <= 1.0f)
                            {
                                warningReturningToEmpty = false;
                            }
                            else
                            {
                                if (warningIdx >= 0)
                                {
                                    SetInvaderDestination(warningIdx, targetPos);
                                }
                            }
                        }
                        else if (warningDashing)
                        {
                            warningDashTimer -= Time.deltaTime;

                            if (dist <= 1.2f)
                            {
                                isCarryingBystander = true;
                                hasBystanderPlayerBeenGrabbed = true;
                                bystanderCarrier = warningAgent;
                                bystanderPlayer.enabled = false; // Freeze bystander controls
                                warningDashing = false;
                                if (warningIdx >= 0)
                                {
                                    SetInvaderDestination(warningIdx, GetHostageDropPoint());
                                }
                            }
                            else if (warningDashTimer <= 0f || !CanAgentDash(warningAgent, bystanderPlayer.transform.position, bystanderPlayerZone))
                            {
                                warningDashing = false;
                                warningReturningToEmpty = true;
                                Debug.Log("[MarketGangInvasionManager] Warning agent dash timed out or room boundary crossed. Returning to nearest empty.");
                            }
                            else
                            {
                                if (warningIdx >= 0)
                                {
                                    float distToLastTarget = Vector3.Distance(invaderTargets[warningIdx], bystanderPlayer.transform.position);
                                    if (distToLastTarget > 0.2f)
                                    {
                                        warningAgent.SetExternalDestination(bystanderPlayer.transform.position);
                                        invaderTargets[warningIdx] = bystanderPlayer.transform.position;
                                    }
                                }
                            }
                        }
                        else
                        {
                            float dashRange = warningAgent.GrabberDashRange;
                            if (dist <= dashRange && CanAgentDash(warningAgent, bystanderPlayer.transform.position, bystanderPlayerZone))
                            {
                                warningDashing = true;
                                warningDashTimer = 5.0f;
                                Debug.Log($"[MarketGangInvasionManager] Warning agent close to bystander (within {dashRange}m). Dashing!");
                            }
                            else
                            {
                                 warningReplanTimer -= Time.deltaTime;
                                 if (warningReplanTimer <= 0f)
                                 {
                                     warningReplanTimer = 0.5f;
                                     if (warningIdx >= 0)
                                     {
                                         Vector3 target = GetWarningTarget();
                                         SetInvaderDestination(warningIdx, target, 0.5f);
                                     }
                                 }
                            }
                        }
                    }

                    // 3. Backup helper chase & grab logic (after 20s timeout)
                    if (!hasOffendingPlayerBeenGrabbed && !bystanderAccepted)
                    {
                        grabBackupTimer -= Time.deltaTime;
                        if (grabBackupTimer <= 0f && !backupChasing)
                        {
                            if (invaders.Count > 3)
                            {
                                backupAgent = invaders[3];
                                backupChasing = true;
                                int backupIdx = invaders.IndexOf(backupAgent);
                                if (backupIdx >= 0)
                                {
                                    invaderTargets[backupIdx] = Vector3.zero; // trigger replan
                                }
                                Debug.Log("[MarketGangInvasionManager] Offending player not grabbed in 20 seconds. Activating backup chaser!");
                            }
                        }
                    }

                    if (backupAgent != null && offendingPlayer != null && backupChasing && !isCarryingPlayer && !offendingPlayerInPreGrab)
                    {
                        float dist = Vector3.Distance(backupAgent.transform.position, offendingPlayer.transform.position);
                        int backupIdx = invaders.IndexOf(backupAgent);

                        if (dist <= 1.2f && !hasOffendingPlayerBeenGrabbed)
                        {
                            offendingPlayerInPreGrab = true;
                            offendingPlayerPreGrabTimer = backupAgent != null ? backupAgent.GetHittingAnimationDuration() : 1.2f;
                            offendingPlayerPreGrabChaser = backupAgent;
                            offendingPlayerHitTriggered = false;
                            backupDashing = false;

                            // Face player
                            Vector3 dir = offendingPlayer.transform.position - backupAgent.transform.position;
                            dir.y = 0f;
                            if (dir.sqrMagnitude > 0.001f)
                            {
                                backupAgent.transform.rotation = Quaternion.LookRotation(dir.normalized);
                            }

                            // Play hit animation once
                            backupAgent.PlayHittingAnimationOnce();
                        }
                        else if (backupReturningToEmpty)
                        {
                            Transform nearestWp = GetClosestWaypoint(backupAgent.transform.position);
                            Vector3 targetPos = nearestWp != null ? nearestWp.position : backupAgent.transform.position;
                            
                            float distToWp = Vector3.Distance(backupAgent.transform.position, targetPos);
                            if (distToWp <= 1.0f)
                            {
                                backupReturningToEmpty = false;
                            }
                            else
                            {
                                if (backupIdx >= 0)
                                {
                                    SetInvaderDestination(backupIdx, targetPos);
                                }
                            }
                        }
                        else if (backupDashing)
                        {
                            backupDashTimer -= Time.deltaTime;

                            if (dist <= 1.2f)
                            {
                                isCarryingPlayer = true;
                                hasOffendingPlayerBeenGrabbed = true;
                                playerCarrier = backupAgent;
                                offendingPlayer.enabled = false;
                                backupDashing = false;
                                if (backupIdx >= 0)
                                {
                                    SetInvaderDestination(backupIdx, GetHostageDropPoint());
                                }
                            }
                            else if (backupDashTimer <= 0f || !CanAgentDash(backupAgent, offendingPlayer.transform.position, offendingPlayerZone))
                            {
                                backupDashing = false;
                                backupReturningToEmpty = true;
                                Debug.Log("[MarketGangInvasionManager] Backup helper dash timed out or room boundary crossed. Returning to nearest empty.");
                            }
                            else
                            {
                                if (backupIdx >= 0)
                                {
                                    float distToLastTarget = Vector3.Distance(invaderTargets[backupIdx], offendingPlayer.transform.position);
                                    if (distToLastTarget > 0.2f)
                                    {
                                        backupAgent.SetExternalDestination(offendingPlayer.transform.position);
                                        invaderTargets[backupIdx] = offendingPlayer.transform.position;
                                    }
                                }
                            }
                        }
                        else
                        {
                            float dashRange = backupAgent.GrabberDashRange;
                            if (dist <= dashRange && CanAgentDash(backupAgent, offendingPlayer.transform.position, offendingPlayerZone))
                            {
                                backupDashing = true;
                                backupDashTimer = 5.0f;
                                Debug.Log($"[MarketGangInvasionManager] Backup helper close to player (within {dashRange}m). Dashing!");
                            }
                            else
                            {
                                backupReplanTimer -= Time.deltaTime;
                                if (backupReplanTimer <= 0f)
                                {
                                    backupReplanTimer = 0.5f;
                                    if (backupIdx >= 0)
                                    {
                                        Vector3 target = GetBackupTarget();
                                        SetInvaderDestination(backupIdx, target, 0.5f);
                                    }
                                }
                            }
                        }
                    }

                    // Trigger circle/ring movement immediately when the player is grabbed
                    if (hasOffendingPlayerBeenGrabbed && !ringMovementTriggered)
                    {
                        PreassignRingPositions(); // Recalculate closest spots from current physical positions
                        ringMovementTriggered = true;
                        Debug.Log("[MarketGangInvasionManager] Player grabbed! Instructing other invaders to start forming the circle.");
                    }

                    if (ringMovementTriggered)
                    {
                        for (int i = 1; i < invaders.Count; i++)
                        {
                            if (invaders[i] == null) continue;
                            if (invaders[i] == playerCarrier || invaders[i] == bystanderCarrier) continue;

                            int ringIdx = (invaderRingIndices != null && i < invaderRingIndices.Length) ? invaderRingIndices[i] : -1;
                            if (ringIdx != -1)
                            {
                                SetInvaderDestination(i, GetRingPosition(ringIdx));
                            }
                        }
                    }

                    // 4. Transition to beating phase as soon as players are dropped at dropPoint (bypassing countdown timer)
                    bool offendingPlayerSettled = hasOffendingPlayerBeenGrabbed && (!isCarryingPlayer || (playerCarrier != null && Vector3.Distance(playerCarrier.transform.position, GetHostageDropPoint()) <= 0.8f));
                    bool bystanderPlayerSettled = !bystanderRejected || (hasBystanderPlayerBeenGrabbed && (!isCarryingBystander || (bystanderCarrier != null && Vector3.Distance(bystanderCarrier.transform.position, GetHostageDropPoint()) <= 0.8f)));

                    if (offendingPlayerSettled && bystanderPlayerSettled)
                    {
                        // Drop players
                        isCarryingPlayer = false;
                        isCarryingBystander = false;

                        if (offendingPlayer != null) offendingPlayer.enabled = true;
                        if (bystanderPlayer != null) bystanderPlayer.enabled = true;

                        CleanupAllDialogueBubbles();

                        state = InvasionState.MovingToRing;
                        if (leaderAgent != null)
                        {
                            leaderAgent.SetExternalDestination(leaderAgent.transform.position);
                            int leaderIdx = invaders.IndexOf(leaderAgent);
                            if (leaderIdx >= 0) invaderTargets[leaderIdx] = leaderAgent.transform.position;
                        }
                        for (int i = 1; i < invaders.Count; i++)
                        {
                            if (invaders[i] != null)
                            {
                                int ringIdx = (invaderRingIndices != null && i < invaderRingIndices.Length) ? invaderRingIndices[i] : -1;
                                if (ringIdx != -1)
                                {
                                    SetInvaderDestination(i, GetRingPosition(ringIdx));
                                }
                                else
                                {
                                    invaders[i].SetExternalDestination(invaders[i].transform.position);
                                    SetInvaderDestination(i, invaders[i].transform.position);
                                }
                            }
                        }
                    }
                    break;

                case InvasionState.MovingToRing:
                    bool ringAligned = true;
                    if (leaderAgent != null)
                    {
                        leaderAgent.SetExternalDestination(leaderAgent.transform.position);
                        int leaderIdx = invaders.IndexOf(leaderAgent);
                        if (leaderIdx >= 0) invaderTargets[leaderIdx] = leaderAgent.transform.position;
                    }
                    for (int i = 1; i < invaders.Count; i++)
                    {
                        if (invaders[i] == null) continue;
                        int ringIdx = (invaderRingIndices != null && i < invaderRingIndices.Length) ? invaderRingIndices[i] : -1;
                        if (ringIdx != -1)
                        {
                            Vector3 targetPos = GetRingPosition(ringIdx);
                            float dist = Vector3.Distance(invaders[i].transform.position, targetPos);
                            if (dist > 1.0f)
                            {
                                ringAligned = false;
                                SetInvaderDestination(i, targetPos);
                            }
                        }
                        else
                        {
                            invaders[i].SetExternalDestination(invaders[i].transform.position);
                            SetInvaderDestination(i, invaders[i].transform.position);
                        }
                    }

                    if (ringAligned)
                    {
                        for (int i = 0; i < invaders.Count; i++)
                        {
                            if (invaders[i] == null) continue;
                            invaders[i].SetExternalDestination(invaders[i].transform.position);
                            SetInvaderDestination(i, invaders[i].transform.position);

                            // Rotate towards the player
                            if (offendingPlayer != null)
                            {
                                Vector3 dir = offendingPlayer.transform.position - invaders[i].transform.position;
                                dir.y = 0f;
                                if (dir.sqrMagnitude > 0.001f)
                                {
                                    invaders[i].transform.rotation = Quaternion.LookRotation(dir.normalized);
                                }
                            }
                        }

                        // Play hitting animation on all active followers (skip index 0, which is the leader)
                        for (int i = 1; i < invaders.Count; i++)
                        {
                            if (invaders[i] != null)
                            {
                                invaders[i].PlayHittingAnimation();
                            }
                        }

                        // Ragdoll player(s)
                        if (hasOffendingPlayerBeenGrabbed && offendingPlayer != null)
                        {
                            SetPlayerRagdoll(offendingPlayer, true);
                        }
                        if (hasBystanderPlayerBeenGrabbed && bystanderPlayer != null)
                        {
                            SetPlayerRagdoll(bystanderPlayer, true);
                        }

                        state = InvasionState.BeatingPlayer;
                        countdownTimer = 5.0f; // Reuse countdownTimer for 5s beating duration
                    }
                    break;

                case InvasionState.BeatingPlayer:
                    countdownTimer -= Time.deltaTime;

                    if (invaders.Count > 1 && invaders[1] != null)
                    {
                        MarketSfxPlayer.PlayAtPoint(
                            invaders[1].transform.position,
                            "06_Sopa_Vurma_Stick_Hit",
                            null,
                            volume: 1.0f,
                            minDistance: 8f,
                            maxDistance: 35f,
                            cooldownKey: "gang_beating_stick_hit",
                            cooldownSeconds: 0.7f);
                    }

                    // Keep everyone looking at the center/drop point
                    for (int i = 0; i < invaders.Count; i++)
                    {
                        if (invaders[i] == null) continue;
                        Vector3 targetLook = GetHostageDropPoint();
                        Vector3 dir = targetLook - invaders[i].transform.position;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.001f)
                        {
                            invaders[i].transform.rotation = Quaternion.LookRotation(dir.normalized);
                        }
                    }

                    if (countdownTimer <= 0f)
                    {
                        // Restore player(s)
                        if (hasOffendingPlayerBeenGrabbed && offendingPlayer != null)
                        {
                            TogglePlayerNetworkTransforms(offendingPlayer, true);
                            SetPlayerRagdoll(offendingPlayer, false);
                        }
                        if (hasBystanderPlayerBeenGrabbed && bystanderPlayer != null)
                        {
                            TogglePlayerNetworkTransforms(bystanderPlayer, true);
                            SetPlayerRagdoll(bystanderPlayer, false);
                        }

                        // Stop hitting animations and restore speeds
                        for (int i = 0; i < invaders.Count; i++)
                        {
                            if (invaders[i] != null)
                            {
                                invaders[i].StopHittingAnimation();
                            }
                        }

                        // Reset invader progress and targets for exit routing
                        for (int i = 0; i < invaderProgress.Count; i++)
                        {
                            invaderProgress[i] = 0;
                        }
                        for (int i = 0; i < invaderTargets.Count; i++)
                        {
                            invaderTargets[i] = Vector3.zero;
                        }

                        state = InvasionState.ExitingStore;
                    }
                    break;

                case InvasionState.ExitingStore:
                    bool anyLeft = false;
                    for (int i = invaders.Count - 1; i >= 0; i--)
                    {
                        if (invaders[i] == null) continue;
                        anyLeft = true;

                        while (invaderProgress.Count <= i) invaderProgress.Add(0);

                        Vector3 destPoint = (marketEntryPoint != null) ? marketEntryPoint.position : transform.position;
                        if (invaderProgress[i] == 1)
                        {
                            destPoint = (marketSpawnPoint != null) ? marketSpawnPoint.position : destPoint;
                        }

                        float dist = Vector3.Distance(invaders[i].transform.position, destPoint);
                        if (dist <= 1.2f)
                        {
                            if (invaderProgress[i] == 0)
                            {
                                invaderProgress[i] = 1;
                                Vector3 nextDest = (marketSpawnPoint != null) ? marketSpawnPoint.position : invaders[i].transform.position;
                                SetInvaderDestination(i, nextDest);
                            }
                            else
                            {
                                Destroy(invaders[i].gameObject);
                                invaders[i] = null;
                            }
                        }
                        else
                        {
                            SetInvaderDestination(i, destPoint);
                        }
                    }

                    if (!anyLeft)
                    {
                        state = InvasionState.Completed;
                    }
                    break;

                case InvasionState.Completed:
                    break;

                case InvasionState.CombatAttack:
                    UpdateCombatAttackState();
                    break;
            }
        }

        private void PreassignRingPositions()
        {
            int followerCount = invaders.Count - 1;
            if (followerCount <= 0) return;

            invaderRingIndices = new int[invaders.Count];
            for (int i = 0; i < invaderRingIndices.Length; i++)
            {
                invaderRingIndices[i] = -1;
            }

            int maxRingCount = (ringWaypoints != null && ringWaypoints.Count > 0) ? ringWaypoints.Count : followerCount;
            HashSet<int> assignedRingSpots = new HashSet<int>();

            for (int i = 1; i < invaders.Count; i++)
            {
                if (invaders[i] == null) continue;

                Vector3 currentPos = invaders[i].transform.position;
                int bestSpotIndex = -1;
                float bestDist = float.PositiveInfinity;

                for (int r = 0; r < maxRingCount; r++)
                {
                    if (assignedRingSpots.Contains(r)) continue;

                    Vector3 ringPos = GetRingPosition(r);
                    float d = Vector3.Distance(currentPos, ringPos);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestSpotIndex = r;
                    }
                }

                if (bestSpotIndex != -1)
                {
                    invaderRingIndices[i] = bestSpotIndex;
                    assignedRingSpots.Add(bestSpotIndex);
                }
            }
        }

        private void InitializeChaseSpeeds()
        {
            currentSpeedMultiplier = 1.10f;
            chaseSpeedTimer = 0f;
            for (int i = 0; i < invaders.Count; i++)
            {
                if (invaders[i] != null)
                {
                    invaders[i].ResetSpeed();
                    invaders[i].IncreaseSpeed(currentSpeedMultiplier);
                }
            }
        }

        private void UpdateChaserSpeeds()
        {
            if (grabberAgent != null) grabberAgent.IncreaseSpeed(currentSpeedMultiplier);
            if (warningAgent != null) warningAgent.IncreaseSpeed(currentSpeedMultiplier);
            if (backupAgent != null) backupAgent.IncreaseSpeed(currentSpeedMultiplier);
        }

        private void ResetAllChaserSpeeds()
        {
            currentSpeedMultiplier = 1.0f;
            chaseSpeedTimer = 0f;
            for (int i = 0; i < invaders.Count; i++)
            {
                if (invaders[i] != null)
                {
                    invaders[i].ResetSpeed();
                }
            }
        }
    }
}
