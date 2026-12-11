using System.Collections.Generic;
using UnityEngine;

namespace Market
{
    public partial class MarketGangInvasionManager
    {
        private bool HasLineOfSight(Vector3 from, Vector3 to, Transform targetTransform)
        {
            return CheckLineOfSightAtHeight(from, to, 0.3f, targetTransform) &&
                   CheckLineOfSightAtHeight(from, to, 0.9f, targetTransform) &&
                   CheckLineOfSightAtHeight(from, to, 1.5f, targetTransform);
        }

        private bool CheckLineOfSightAtHeight(Vector3 from, Vector3 to, float heightOffset, Transform targetTransform)
        {
            Vector3 start = from + Vector3.up * heightOffset;
            Vector3 end = to + Vector3.up * heightOffset;

            if (Physics.Linecast(start, end, out RaycastHit hit))
            {
                if (!hit.collider.isTrigger)
                {
                    if (targetTransform != null && hit.collider.transform.root == targetTransform.root)
                    {
                        return true;
                    }
                    return false;
                }
            }
            return true;
        }

        private Transform GetClosestWaypoint(Vector3 position)
        {
            List<Transform> allWps = new List<Transform>();
            if (mainStoreWaypoints != null) allWps.AddRange(mainStoreWaypoints);
            if (room1Waypoints != null) allWps.AddRange(room1Waypoints);
            if (room2Waypoints != null) allWps.AddRange(room2Waypoints);
            if (room1DoorWaypoint != null) allWps.Add(room1DoorWaypoint);
            if (room2DoorWaypoint != null) allWps.Add(room2DoorWaypoint);

            return GetClosestTransformInRoom(position, allWps);
        }

        private void UpdatePlayerWaypointTrails()
        {
            List<Transform> allWps = GetAllWaypoints();
            if (allWps.Count == 0) return;

            if (offendingPlayer != null)
            {
                Transform closest = GetClosestTransformInSpecificZone(offendingPlayer.transform.position, offendingPlayerZone, allWps, offendingPlayer.transform);
                if (closest != null && closest != offendingPlayerClosestWp)
                {
                    offendingPlayerClosestWp = closest;
                    grabberReplanTimer = 0f;
                    backupReplanTimer = 0f;
                }
            }

            if (bystanderPlayer != null)
            {
                Transform closest = GetClosestTransformInSpecificZone(bystanderPlayer.transform.position, bystanderPlayerZone, allWps, bystanderPlayer.transform);
                if (closest != null && closest != bystanderPlayerClosestWp)
                {
                    bystanderPlayerClosestWp = closest;
                    warningReplanTimer = 0f;
                }
            }
        }

        private Vector3 GetGrabberTarget()
        {
            if (offendingPlayer != null && grabberAgent != null)
            {
                if (HasLineOfSight(grabberAgent.transform.position, offendingPlayer.transform.position, offendingPlayer.transform))
                {
                    return offendingPlayer.transform.position;
                }
            }
            if (offendingPlayerClosestWp != null)
            {
                return offendingPlayerClosestWp.position;
            }
            return offendingPlayer != null ? offendingPlayer.transform.position : transform.position;
        }

        private Vector3 GetWarningTarget()
        {
            if (bystanderPlayer != null && warningAgent != null)
            {
                if (HasLineOfSight(warningAgent.transform.position, bystanderPlayer.transform.position, bystanderPlayer.transform))
                {
                    return bystanderPlayer.transform.position;
                }
            }
            if (bystanderPlayerClosestWp != null)
            {
                return bystanderPlayerClosestWp.position;
            }
            return bystanderPlayer != null ? bystanderPlayer.transform.position : transform.position;
        }

        private Vector3 GetBackupTarget()
        {
            if (offendingPlayer != null && backupAgent != null)
            {
                if (HasLineOfSight(backupAgent.transform.position, offendingPlayer.transform.position, offendingPlayer.transform))
                {
                    return offendingPlayer.transform.position;
                }
            }
            if (offendingPlayerClosestWp != null)
            {
                return offendingPlayerClosestWp.position;
            }
            return offendingPlayer != null ? offendingPlayer.transform.position : transform.position;
        }

        private int DetectRoom(Vector3 position)
        {
            float distMain = GetMinDistance(position, mainStoreWaypoints);
            float distR1 = GetMinDistance(position, room1Waypoints);
            float distR2 = GetMinDistance(position, room2Waypoints);

            if (distR1 < distMain && distR1 < distR2) return 1;
            if (distR2 < distMain && distR2 < distR1) return 2;
            return 0;
        }

        private float GetMinDistance(Vector3 position, List<Transform> list)
        {
            if (list == null || list.Count == 0) return float.PositiveInfinity;
            float best = float.PositiveInfinity;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                float d = Vector3.Distance(position, list[i].position);
                if (d < best) best = d;
            }
            return best;
        }

        private List<Transform> GetRoomWaypoints(int room)
        {
            if (room == 1) return room1Waypoints;
            if (room == 2) return room2Waypoints;
            return mainStoreWaypoints;
        }

        private Transform GetClosestTransform(Vector3 position, List<Transform> list)
        {
            if (list == null || list.Count == 0) return null;
            Transform closest = null;
            float best = float.PositiveInfinity;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                float d = Vector3.Distance(position, list[i].position);
                if (d < best)
                {
                    best = d;
                    closest = list[i];
                }
            }
            return closest;
        }

        private Transform GetClosestTransformInRoom(Vector3 position, List<Transform> allWps, Transform targetTransform = null)
        {
            int room = DetectRoom(position);
            Transform closest = null;
            float best = float.PositiveInfinity;

            // Phase 1: Try to find a valid waypoint that has line-of-sight to target
            if (targetTransform != null)
            {
                for (int i = 0; i < allWps.Count; i++)
                {
                    Transform wp = allWps[i];
                    if (wp == null) continue;

                    int wpGroup = GetWaypointGroup(wp);
                    bool isValid = false;
                    if (room == 1)
                    {
                        isValid = (wpGroup == 1 || wpGroup == 10);
                    }
                    else if (room == 2)
                    {
                        isValid = (wpGroup == 2 || wpGroup == 20);
                    }
                    else
                    {
                        isValid = (wpGroup == 0 || wpGroup == 10 || wpGroup == 20);
                    }

                    if (isValid && HasLineOfSight(wp.position, position, targetTransform))
                    {
                        float d = Vector3.Distance(position, wp.position);
                        if (d < best)
                        {
                            best = d;
                            closest = wp;
                        }
                    }
                }
            }

            // Phase 2: Fallback to any closest valid waypoint if no line-of-sight waypoint found
            if (closest == null)
            {
                best = float.PositiveInfinity;
                for (int i = 0; i < allWps.Count; i++)
                {
                    Transform wp = allWps[i];
                    if (wp == null) continue;

                    int wpGroup = GetWaypointGroup(wp);
                    bool isValid = false;
                    if (room == 1)
                    {
                        isValid = (wpGroup == 1 || wpGroup == 10);
                    }
                    else if (room == 2)
                    {
                        isValid = (wpGroup == 2 || wpGroup == 20);
                    }
                    else
                    {
                        isValid = (wpGroup == 0 || wpGroup == 10 || wpGroup == 20);
                    }

                    if (isValid)
                    {
                        float d = Vector3.Distance(position, wp.position);
                        if (d < best)
                        {
                            best = d;
                            closest = wp;
                        }
                    }
                }
            }

            if (closest == null)
            {
                closest = GetClosestTransform(position, allWps);
            }

            return closest;
        }

        private Transform GetClosestTransformInSpecificZone(Vector3 position, int zone, List<Transform> allWps, Transform targetTransform = null)
        {
            Transform closest = null;
            float best = float.PositiveInfinity;

            // Phase 1: Try to find a valid waypoint in specific zone that has line-of-sight to target
            if (targetTransform != null)
            {
                for (int i = 0; i < allWps.Count; i++)
                {
                    Transform wp = allWps[i];
                    if (wp == null) continue;

                    int wpGroup = GetWaypointGroup(wp);
                    bool isValid = false;
                    if (zone == 1)
                    {
                        isValid = (wpGroup == 1);
                    }
                    else if (zone == 2)
                    {
                        isValid = (wpGroup == 2);
                    }
                    else // Zone 0 (Main Store)
                    {
                        isValid = (wpGroup == 0);
                    }

                    if (isValid && HasLineOfSight(wp.position, position, targetTransform))
                    {
                        float d = Vector3.Distance(position, wp.position);
                        if (d < best)
                        {
                            best = d;
                            closest = wp;
                        }
                    }
                }
            }

            // Phase 2: Fallback to any closest valid waypoint in specific zone if no line-of-sight waypoint found
            if (closest == null)
            {
                best = float.PositiveInfinity;
                for (int i = 0; i < allWps.Count; i++)
                {
                    Transform wp = allWps[i];
                    if (wp == null) continue;

                    int wpGroup = GetWaypointGroup(wp);
                    bool isValid = false;
                    if (zone == 1)
                    {
                        isValid = (wpGroup == 1);
                    }
                    else if (zone == 2)
                    {
                        isValid = (wpGroup == 2);
                    }
                    else // Zone 0 (Main Store)
                    {
                        isValid = (wpGroup == 0);
                    }

                    if (isValid)
                    {
                        float d = Vector3.Distance(position, wp.position);
                        if (d < best)
                        {
                            best = d;
                            closest = wp;
                        }
                    }
                }
            }

            if (closest == null)
            {
                closest = GetClosestTransformInRoom(position, allWps, targetTransform);
            }

            return closest;
        }

        private Transform GetBestStartWaypoint(Vector3 start, Vector3 end, List<Transform> allWps, float maxConnectionDist, Vector3 agentForward, Transform targetTransform = null)
        {
            Transform closestWp = GetClosestTransformInRoom(start, allWps, targetTransform);
            if (closestWp == null) return null;

            float distToClosest = Vector3.Distance(start, closestWp.position);
            if (distToClosest < 1.0f)
            {
                return closestWp;
            }

            Vector3 toClosest = (closestWp.position - start).normalized;
            if (Vector3.Dot(toClosest, agentForward) < 0f)
            {
                Transform bestNeighbor = null;
                float bestDot = -2f;

                for (int i = 0; i < allWps.Count; i++)
                {
                    Transform neighbor = allWps[i];
                    if (neighbor == closestWp) continue;

                    if (!CanWaypointsConnect(closestWp, neighbor)) continue;

                    float distToClosestWp = Vector3.Distance(closestWp.position, neighbor.position);
                    if (distToClosestWp < maxConnectionDist)
                    {
                        Vector3 toNeighbor = (neighbor.position - start).normalized;
                        float dot = Vector3.Dot(toNeighbor, agentForward);
                        if (dot > 0.2f)
                        {
                            float distToAgent = Vector3.Distance(start, neighbor.position);
                            if (distToAgent < maxConnectionDist)
                            {
                                if (dot > bestDot)
                                {
                                    bestDot = dot;
                                    bestNeighbor = neighbor;
                                }
                            }
                        }
                    }
                }

                if (bestNeighbor != null)
                {
                    return bestNeighbor;
                }
            }

            return closestWp;
        }

        private bool CanAgentDash(MarketCustomerAgent agent, Vector3 targetPos, int targetZone)
        {
            if (agent == null) return false;

            Transform targetTransform = (offendingPlayer != null && Vector3.Distance(targetPos, offendingPlayer.transform.position) < 2.0f) ? offendingPlayer.transform :
                                        ((bystanderPlayer != null && Vector3.Distance(targetPos, bystanderPlayer.transform.position) < 2.0f) ? bystanderPlayer.transform : null);

            if (!HasLineOfSight(agent.transform.position, targetPos, targetTransform))
            {
                return false;
            }

            int agentRoom = DetectRoom(agent.transform.position);
            int targetRoom = targetZone;

            if (agentRoom == targetRoom)
            {
                return true;
            }

            if (targetRoom == 1)
            {
                if (room1DoorWaypoint != null && Vector3.Distance(agent.transform.position, room1DoorWaypoint.position) < 1.5f)
                {
                    return true;
                }
                return false;
            }

            if (targetRoom == 2)
            {
                if (room2DoorWaypoint != null && Vector3.Distance(agent.transform.position, room2DoorWaypoint.position) < 1.5f)
                {
                    return true;
                }
                return false;
            }

            if (targetRoom == 0 && agentRoom == 1)
            {
                if (room1DoorWaypoint != null && Vector3.Distance(agent.transform.position, room1DoorWaypoint.position) < 1.5f)
                {
                    return true;
                }
                return false;
            }

            if (targetRoom == 0 && agentRoom == 2)
            {
                if (room2DoorWaypoint != null && Vector3.Distance(agent.transform.position, room2DoorWaypoint.position) < 1.5f)
                {
                    return true;
                }
                return false;
            }

            return false;
        }

        private AisleInfo GetAisleForPosition(Vector3 position, Transform targetTransform = null)
        {
            var allWaypoints = FindObjectsByType<MarketWaypoint>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            if (allWaypoints == null || allWaypoints.Length == 0) return null;

            MarketWaypoint closest = null;
            float bestDist = float.PositiveInfinity;

            // Phase 1: Try to find a waypoint that has line-of-sight to target
            if (targetTransform != null)
            {
                foreach (var wp in allWaypoints)
                {
                    if (wp == null) continue;
                    if (HasLineOfSight(wp.WorldPosition, position, targetTransform))
                    {
                        float d = Vector3.Distance(position, wp.WorldPosition);
                        if (d < bestDist)
                        {
                            bestDist = d;
                            closest = wp;
                        }
                    }
                }
            }

            // Phase 2: Fallback to simple geometric distance if no line-of-sight waypoint found
            if (closest == null)
            {
                bestDist = float.PositiveInfinity;
                foreach (var wp in allWaypoints)
                {
                    if (wp == null) continue;
                    float d = Vector3.Distance(position, wp.WorldPosition);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        closest = wp;
                    }
                }
            }

            if (closest == null) return null;

            int aisleId = closest.AisleId;
            if (aisleId <= 0) return null;

            if (aisleId == 1) return reyon1;
            if (aisleId == 2) return reyon2;
            if (aisleId == 3) return reyon3;
            if (aisleId == 4) return reyon3Ust;

            return null;
        }

        private AisleEntryNode GetClosestEntryNode(Vector3 position, List<AisleEntryNode> list)
        {
            if (list == null || list.Count == 0) return null;
            AisleEntryNode closest = null;
            float best = float.PositiveInfinity;
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                float d = Vector3.Distance(position, list[i].transform.position);
                if (d < best)
                {
                    best = d;
                    closest = list[i];
                }
            }
            return closest;
        }

        private List<AisleEntryNode> FindAisleEntryPath(AisleEntryNode startNode, AisleEntryNode endNode)
        {
            if (startNode == null || endNode == null) return null;
            if (startNode == endNode) return new List<AisleEntryNode> { startNode };

            var openSet = new List<AisleEntryNode> { startNode };
            var cameFrom = new Dictionary<AisleEntryNode, AisleEntryNode>();
            var gScore = new Dictionary<AisleEntryNode, float>();
            var fScore = new Dictionary<AisleEntryNode, float>();

            var allNodes = new List<AisleEntryNode>(FindObjectsByType<AisleEntryNode>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));

            foreach (var node in allNodes)
            {
                gScore[node] = float.PositiveInfinity;
                fScore[node] = float.PositiveInfinity;
            }

            gScore[startNode] = 0f;
            fScore[startNode] = Vector3.Distance(startNode.transform.position, endNode.transform.position);

            while (openSet.Count > 0)
            {
                AisleEntryNode current = openSet[0];
                float minF = fScore[current];
                for (int i = 1; i < openSet.Count; i++)
                {
                    if (fScore[openSet[i]] < minF)
                    {
                        minF = fScore[openSet[i]];
                        current = openSet[i];
                    }
                }

                if (current == endNode)
                {
                    var path = new List<AisleEntryNode>();
                    AisleEntryNode temp = current;
                    while (temp != null)
                    {
                        path.Add(temp);
                        cameFrom.TryGetValue(temp, out temp);
                    }
                    path.Reverse();
                    return path;
                }

                openSet.Remove(current);

                var neighbors = current.ConnectedEntries;
                if (neighbors == null) continue;

                foreach (var neighbor in neighbors)
                {
                    if (neighbor == null) continue;

                    float dist = Vector3.Distance(current.transform.position, neighbor.transform.position);
                    float tentativeGScore = gScore[current] + dist;

                    if (!gScore.ContainsKey(neighbor) || tentativeGScore < gScore[neighbor])
                    {
                        cameFrom[neighbor] = current;
                        gScore[neighbor] = tentativeGScore;
                        fScore[neighbor] = tentativeGScore + Vector3.Distance(neighbor.transform.position, endNode.transform.position);

                        if (!openSet.Contains(neighbor))
                        {
                            openSet.Add(neighbor);
                        }
                    }
                }
            }

            return null;
        }

        private List<Vector3> FindWaypointPathWithAisles(Vector3 start, Vector3 end, Vector3 agentForward, int targetZone, Transform targetTransform = null)
        {
            AisleInfo startAisle = GetAisleForPosition(start, null);
            AisleInfo endAisle = GetAisleForPosition(end, targetTransform);

            if (startAisle == endAisle)
            {
                return FindWaypointPath(start, end, agentForward, targetZone, targetTransform);
            }

            // Case 1: Main Store to Aisle
            if (startAisle == null && endAisle != null)
            {
                AisleEntryNode endEntry = GetClosestEntryNode(start, endAisle.entryWaypoints);
                if (endEntry == null)
                {
                    return FindWaypointPath(start, end, agentForward, targetZone, targetTransform);
                }

                List<Vector3> path1 = FindWaypointPath(start, endEntry.transform.position, agentForward, 0, null);
                Vector3 entryForward = (end - endEntry.transform.position).normalized;
                List<Vector3> path2 = FindWaypointPath(endEntry.transform.position, end, entryForward, targetZone, targetTransform);

                List<Vector3> combined = new List<Vector3>();
                if (path1 != null)
                {
                    for (int i = 0; i < path1.Count - 1; i++)
                    {
                        combined.Add(path1[i]);
                    }
                }
                else
                {
                    combined.Add(start);
                }

                if (path2 != null)
                {
                    combined.AddRange(path2);
                }
                else
                {
                    combined.Add(endEntry.transform.position);
                    combined.Add(end);
                }

                return combined;
            }

            // Case 2: Aisle to Main Store
            if (startAisle != null && endAisle == null)
            {
                AisleEntryNode startEntry = GetClosestEntryNode(start, startAisle.entryWaypoints);
                if (startEntry == null)
                {
                    return FindWaypointPath(start, end, agentForward, targetZone, targetTransform);
                }

                List<Vector3> path1 = FindWaypointPath(start, startEntry.transform.position, agentForward, 0, null);
                Vector3 exitForward = (end - startEntry.transform.position).normalized;
                List<Vector3> path2 = FindWaypointPath(startEntry.transform.position, end, exitForward, targetZone, targetTransform);

                List<Vector3> combined = new List<Vector3>();
                if (path1 != null)
                {
                    for (int i = 0; i < path1.Count - 1; i++)
                    {
                        combined.Add(path1[i]);
                    }
                }
                else
                {
                    combined.Add(start);
                }

                if (path2 != null)
                {
                    combined.AddRange(path2);
                }
                else
                {
                    combined.Add(startEntry.transform.position);
                    combined.Add(end);
                }

                return combined;
            }

            // Case 3: Aisle to Aisle
            {
                AisleEntryNode startEntry = GetClosestEntryNode(start, startAisle.entryWaypoints);
                AisleEntryNode endEntry = GetClosestEntryNode(end, endAisle.entryWaypoints);

                if (startEntry == null || endEntry == null)
                {
                    return FindWaypointPath(start, end, agentForward, targetZone, targetTransform);
                }

                List<AisleEntryNode> entryPath = FindAisleEntryPath(startEntry, endEntry);
                if (entryPath == null || entryPath.Count == 0)
                {
                    return FindWaypointPath(start, end, agentForward, targetZone, targetTransform);
                }

                List<Vector3> finalPath = new List<Vector3>();
                Vector3 currentPos = start;

                for (int i = 0; i < entryPath.Count; i++)
                {
                    Vector3 nextPos = entryPath[i].transform.position;
                    Vector3 segmentForward = (i == 0) ? agentForward : (nextPos - currentPos).normalized;
                    int segmentZone = (i == entryPath.Count - 1) ? targetZone : 0;

                    List<Vector3> segment = FindWaypointPath(currentPos, nextPos, segmentForward, segmentZone, (i == entryPath.Count - 1) ? targetTransform : null);
                    if (segment != null)
                    {
                        for (int j = 0; j < segment.Count - 1; j++)
                        {
                            finalPath.Add(segment[j]);
                        }
                    }
                    else
                    {
                        finalPath.Add(currentPos);
                    }
                    currentPos = nextPos;
                }

                Vector3 finalForward = (end - currentPos).normalized;
                List<Vector3> finalSegment = FindWaypointPath(currentPos, end, finalForward, targetZone, targetTransform);
                if (finalSegment != null)
                {
                    finalPath.AddRange(finalSegment);
                }
                else
                {
                    finalPath.Add(currentPos);
                    finalPath.Add(end);
                }

                return finalPath;
            }
        }

        private List<Vector3> FindWaypointPathWithConnectionDistance(Vector3 start, Vector3 end, float maxConnectionDist, Vector3 agentForward, int targetZone, Transform targetTransform = null)
        {
            List<Transform> allWps = GetAllWaypoints();
            if (allWps.Count == 0) return null;

            Transform startWp = GetBestStartWaypoint(start, end, allWps, maxConnectionDist, agentForward, null);
            Transform endWp = GetClosestTransformInSpecificZone(end, targetZone, allWps, targetTransform);

            if (startWp == null || endWp == null) return null;

            if (startWp == endWp)
            {
                return new List<Vector3> { start, startWp.position, end };
            }

            var openSet = new List<Transform> { startWp };
            var cameFrom = new Dictionary<Transform, Transform>();
            var gScore = new Dictionary<Transform, float>();
            var fScore = new Dictionary<Transform, float>();

            for (int i = 0; i < allWps.Count; i++)
            {
                gScore[allWps[i]] = float.PositiveInfinity;
                fScore[allWps[i]] = float.PositiveInfinity;
            }

            gScore[startWp] = 0f;
            fScore[startWp] = Vector3.Distance(startWp.position, endWp.position);

            while (openSet.Count > 0)
            {
                Transform current = openSet[0];
                float minF = fScore[current];
                for (int i = 1; i < openSet.Count; i++)
                {
                    float f = fScore[openSet[i]];
                    if (f < minF)
                    {
                        minF = f;
                        current = openSet[i];
                    }
                }

                if (current == endWp)
                {
                    List<Vector3> path = new List<Vector3>();
                    path.Add(start);

                    List<Transform> wpPath = new List<Transform>();
                    Transform temp = current;
                    while (temp != null)
                    {
                        wpPath.Add(temp);
                        cameFrom.TryGetValue(temp, out temp);
                    }
                    wpPath.Reverse();

                    for (int i = 0; i < wpPath.Count; i++)
                    {
                        path.Add(wpPath[i].position);
                    }
                    return path;
                }

                openSet.Remove(current);

                for (int i = 0; i < allWps.Count; i++)
                {
                    Transform neighbor = allWps[i];
                    if (neighbor == current) continue;

                    if (!CanWaypointsConnect(current, neighbor)) continue;

                    float dist = Vector3.Distance(current.position, neighbor.position);
                    if (dist >= maxConnectionDist) continue;

                    float tentativeGScore = gScore[current] + dist;
                    if (tentativeGScore < gScore[neighbor])
                    {
                        cameFrom[neighbor] = current;
                        gScore[neighbor] = tentativeGScore;
                        fScore[neighbor] = tentativeGScore + Vector3.Distance(neighbor.position, endWp.position);

                        if (!openSet.Contains(neighbor))
                        {
                            openSet.Add(neighbor);
                        }
                    }
                }
            }

            return null;
        }

        private List<Vector3> FindWaypointPath(Vector3 start, Vector3 end, Vector3 agentForward, int targetZone, Transform targetTransform = null)
        {
            List<Vector3> path = FindWaypointPathWithConnectionDistance(start, end, 7.5f, agentForward, targetZone, targetTransform);
            if (path == null)
            {
                path = FindWaypointPathWithConnectionDistance(start, end, 15.0f, agentForward, targetZone, targetTransform);
            }
            if (path == null)
            {
                path = new List<Vector3> { start, end };
            }
            return path;
        }

        private List<Vector3> PlanInvasionPath(Vector3 start, Vector3 end, Vector3 agentForward, int targetZone, Transform targetTransform = null)
        {
            if (IsOutsidePoint(end))
            {
                return null;
            }
            return FindWaypointPathWithAisles(start, end, agentForward, targetZone, targetTransform);
        }

        private List<Transform> GetAllWaypoints()
        {
            List<Transform> wps = new List<Transform>();
            if (mainStoreWaypoints != null) wps.AddRange(mainStoreWaypoints);
            if (room1Waypoints != null) wps.AddRange(room1Waypoints);
            if (room2Waypoints != null) wps.AddRange(room2Waypoints);
            if (room1DoorWaypoint != null) wps.Add(room1DoorWaypoint);
            if (room2DoorWaypoint != null) wps.Add(room2DoorWaypoint);

            List<Transform> clean = new List<Transform>();
            for (int i = 0; i < wps.Count; i++)
            {
                if (wps[i] != null && !clean.Contains(wps[i]))
                {
                    clean.Add(wps[i]);
                }
            }
            return clean;
        }

        private int GetWaypointGroup(Transform wp)
        {
            if (wp == null) return -1;
            if (wp == room1DoorWaypoint) return 10;
            if (wp == room2DoorWaypoint) return 20;
            if (room1Waypoints != null && room1Waypoints.Contains(wp)) return 1;
            if (room2Waypoints != null && room2Waypoints.Contains(wp)) return 2;
            if (mainStoreWaypoints != null && mainStoreWaypoints.Contains(wp)) return 0;
            return -1;
        }

        private bool CanWaypointsConnect(Transform a, Transform b)
        {
            if (a == b) return false;
            int gA = GetWaypointGroup(a);
            int gB = GetWaypointGroup(b);

            if (gA == -1 || gB == -1) return true;

            if (gA == gB) return true;

            // Connection with Room 1 Door
            if (gA == 10 && gB == 0)
            {
                return room1DoorAccessEntries != null && room1DoorAccessEntries.Contains(b);
            }
            if (gB == 10 && gA == 0)
            {
                return room1DoorAccessEntries != null && room1DoorAccessEntries.Contains(a);
            }

            if (gA == 10 && gB == 1) return true;
            if (gB == 10 && gA == 1) return true;

            // Connection with Room 2 Door
            if (gA == 20 && gB == 0)
            {
                return room2DoorAccessEntries != null && room2DoorAccessEntries.Contains(b);
            }
            if (gB == 20 && gA == 0)
            {
                return room2DoorAccessEntries != null && room2DoorAccessEntries.Contains(a);
            }

            if (gA == 20 && gB == 2) return true;
            if (gB == 20 && gA == 2) return true;

            return false;
        }
    }
}
