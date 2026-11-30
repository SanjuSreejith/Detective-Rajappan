using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    public enum ConnectivityWarningSeverity
    {
        Info,
        Warning
    }

    [Serializable]
    public sealed class RoomConnectionTolerances
    {
        public float MaxCenterDistance = 0.85f;
        public float MaxAngleDeviationDegrees = 20f;
        public float MinHorizontalOverlap = 0.30f;
        public float MaxVerticalOffsetDifference = 0.50f;
    }

    public sealed class RoomDoorEndpoint
    {
        public RRSRoomRoot RoomRoot { get; }
        public RoomOpening Opening { get; }
        public Vector3 WorldCenter { get; }
        public Vector3 WorldOutwardNormal { get; }
        public Vector3 WorldHorizontalAxis { get; }
        public float Width { get; }
        public float Height { get; }

        public RoomDoorEndpoint(
            RRSRoomRoot roomRoot,
            RoomOpening opening,
            Vector3 worldCenter,
            Vector3 worldOutwardNormal,
            Vector3 worldHorizontalAxis,
            float width,
            float height)
        {
            RoomRoot = roomRoot;
            Opening = opening;
            WorldCenter = worldCenter;
            WorldOutwardNormal = worldOutwardNormal;
            WorldHorizontalAxis = worldHorizontalAxis;
            Width = width;
            Height = height;
        }
    }

    public sealed class RoomDoorConnection
    {
        public RoomDoorEndpoint DoorA { get; }
        public RoomDoorEndpoint DoorB { get; }
        public float CenterDistance { get; }
        public float HorizontalOverlap { get; }
        public bool IsAmbiguous { get; }
        public int CandidateCount { get; }

        public RoomDoorConnection(
            RoomDoorEndpoint doorA,
            RoomDoorEndpoint doorB,
            float centerDistance,
            float horizontalOverlap,
            bool isAmbiguous,
            int candidateCount)
        {
            DoorA = doorA;
            DoorB = doorB;
            CenterDistance = centerDistance;
            HorizontalOverlap = horizontalOverlap;
            IsAmbiguous = isAmbiguous;
            CandidateCount = candidateCount;
        }
    }

    public sealed class RoomConnectivityWarning
    {
        public ConnectivityWarningSeverity Severity { get; }
        public RRSRoomRoot RoomRoot { get; }
        public RoomOpening Opening { get; }
        public string Message { get; }

        public RoomConnectivityWarning(
            ConnectivityWarningSeverity severity,
            RRSRoomRoot roomRoot,
            RoomOpening opening,
            string message)
        {
            Severity = severity;
            RoomRoot = roomRoot;
            Opening = opening;
            Message = message ?? string.Empty;
        }
    }

    public sealed class RoomConnectivityGraph
    {
        public List<RRSRoomRoot> Nodes { get; } = new List<RRSRoomRoot>();
        public List<RoomDoorConnection> Connections { get; } = new List<RoomDoorConnection>();
        public List<RoomDoorEndpoint> UnmatchedDoors { get; } = new List<RoomDoorEndpoint>();
        public List<RRSRoomRoot> IsolatedRooms { get; } = new List<RRSRoomRoot>();
        public List<RoomConnectivityWarning> Warnings { get; } = new List<RoomConnectivityWarning>();

        public int TotalRoomCount => Nodes.Count;
        public int ConnectedRoomCount => Nodes.Count - IsolatedRooms.Count;
        public int UnconnectedRoomCount => IsolatedRooms.Count;
    }

    /// <summary>
    /// Pure, non-destructive room connectivity detection and graph builder using existing
    /// RRSRoomRoot transforms and RoomOpening (Door) data.
    /// </summary>
    public static class RRSRoomConnectivityUtility
    {
        public static RoomConnectivityGraph AnalyzeSceneConnections(
            Scene scene,
            RoomConnectionTolerances tolerances = null)
        {
            var rooms = new List<RRSRoomRoot>();
            RoomRootManager.FindAllRoomRootsInScene(scene, rooms);
            return AnalyzeConnections(rooms, tolerances);
        }

        public static RoomConnectivityGraph AnalyzeConnections(
            IReadOnlyList<RRSRoomRoot> rooms,
            RoomConnectionTolerances tolerances = null)
        {
            var graph = new RoomConnectivityGraph();
            if (rooms == null || rooms.Count == 0)
            {
                return graph;
            }

            RoomConnectionTolerances tol = tolerances ?? new RoomConnectionTolerances();
            float minOppositeDot = -Mathf.Cos(Mathf.Clamp(tol.MaxAngleDeviationDegrees, 1f, 89f) * Mathf.Deg2Rad);

            var allDoors = new List<RoomDoorEndpoint>();
            for (int i = 0; i < rooms.Count; i++)
            {
                RRSRoomRoot root = rooms[i];
                if (root == null)
                {
                    continue;
                }

                graph.Nodes.Add(root);

                RoomDefinition def = root.RoomDefinition;
                if (def == null)
                {
                    graph.Warnings.Add(new RoomConnectivityWarning(
                        ConnectivityWarningSeverity.Warning,
                        root,
                        null,
                        $"'{root.name}' has no RoomDefinition assigned; doors could not be inspected."));
                    continue;
                }

                if (def.Openings == null || def.Openings.Count == 0)
                {
                    continue;
                }

                for (int o = 0; o < def.Openings.Count; o++)
                {
                    RoomOpening opening = def.Openings[o];
                    if (opening == null || opening.OpeningType != RoomOpeningType.Door)
                    {
                        continue; // Only doors form room connections; windows are ignored.
                    }

                    Vector3 localCenter = RRSSceneViewOpeningMath.GetOpeningCenterLocal(def, opening);
                    Vector3 localOutward = -RRSSceneViewOpeningMath.GetWallInwardNormal(opening.Wall);
                    Vector3 localHorizontal = RRSSceneViewOpeningMath.GetWallHorizontalAxis(opening.Wall);

                    Vector3 worldCenter = root.transform.TransformPoint(localCenter);
                    Vector3 worldOutward = root.transform.TransformDirection(localOutward);
                    worldOutward.y = 0f;
                    worldOutward = worldOutward.sqrMagnitude > 1e-6f ? worldOutward.normalized : Vector3.forward;

                    Vector3 worldHorizontal = root.transform.TransformDirection(localHorizontal);
                    worldHorizontal.y = 0f;
                    worldHorizontal = worldHorizontal.sqrMagnitude > 1e-6f ? worldHorizontal.normalized : Vector3.right;

                    allDoors.Add(new RoomDoorEndpoint(
                        root,
                        opening,
                        worldCenter,
                        worldOutward,
                        worldHorizontal,
                        Mathf.Max(0.1f, opening.Width),
                        Mathf.Max(0.1f, opening.Height)));
                }
            }

            // Collect best candidate for each door.
            var bestMatchByDoor = new Dictionary<RoomDoorEndpoint, (RoomDoorEndpoint target, float dist, float overlap, int count)>();

            for (int i = 0; i < allDoors.Count; i++)
            {
                RoomDoorEndpoint doorA = allDoors[i];
                RoomDoorEndpoint bestTarget = null;
                float bestDist = float.MaxValue;
                float bestOverlap = 0f;
                int candidateCount = 0;

                for (int j = 0; j < allDoors.Count; j++)
                {
                    if (i == j) continue;
                    RoomDoorEndpoint doorB = allDoors[j];
                    if (doorA.RoomRoot == doorB.RoomRoot)
                    {
                        continue; // Same room root cannot connect to itself.
                    }

                    if (!AreDoorsCompatible(doorA, doorB, tol, minOppositeDot, out float dist, out float overlap))
                    {
                        continue;
                    }

                    candidateCount++;
                    if (dist < bestDist)
                    {
                        bestDist = dist;
                        bestTarget = doorB;
                        bestOverlap = overlap;
                    }
                }

                if (bestTarget != null)
                {
                    bestMatchByDoor[doorA] = (bestTarget, bestDist, bestOverlap, candidateCount);
                }
            }

            var connectedDoorSet = new HashSet<RoomDoorEndpoint>();
            var connectedRoomSet = new HashSet<RRSRoomRoot>();
            var emittedPairs = new HashSet<(RoomDoorEndpoint, RoomDoorEndpoint)>();

            for (int i = 0; i < allDoors.Count; i++)
            {
                RoomDoorEndpoint doorA = allDoors[i];
                if (!bestMatchByDoor.TryGetValue(doorA, out var matchA))
                {
                    continue;
                }

                RoomDoorEndpoint doorB = matchA.target;
                if (!bestMatchByDoor.TryGetValue(doorB, out var matchB) || matchB.target != doorA)
                {
                    // Asymmetric ambiguity: only emit if neither side was already paired and A->B is valid,
                    // or wait until mutual/best pairing. If B prefers a closer door C, A stays unmatched or ambiguous.
                    if (bestMatchByDoor.TryGetValue(doorB, out var bChoice) && bChoice.target != doorA)
                    {
                        graph.Warnings.Add(new RoomConnectivityWarning(
                            ConnectivityWarningSeverity.Warning,
                            doorA.RoomRoot,
                            doorA.Opening,
                            $"Door on {doorA.Opening.Wall} wall of '{doorA.RoomRoot.name}' had an ambiguous candidate in '{doorB.RoomRoot.name}' which matched a closer doorway."));
                        continue;
                    }
                }

                // Canonical order so undirected pair isn't added twice.
                int indexA = allDoors.IndexOf(doorA);
                int indexB = allDoors.IndexOf(doorB);
                if (indexA > indexB && emittedPairs.Contains((doorB, doorA)))
                {
                    continue;
                }

                if (emittedPairs.Contains((doorA, doorB)) || emittedPairs.Contains((doorB, doorA)))
                {
                    continue;
                }

                emittedPairs.Add((doorA, doorB));
                bool isAmbiguous = matchA.count > 1 || (bestMatchByDoor.TryGetValue(doorB, out var mb) && mb.count > 1);
                int maxCandidates = Mathf.Max(matchA.count, bestMatchByDoor.TryGetValue(doorB, out var mb2) ? mb2.count : 1);

                graph.Connections.Add(new RoomDoorConnection(
                    doorA,
                    doorB,
                    matchA.dist,
                    matchA.overlap,
                    isAmbiguous,
                    maxCandidates));

                connectedDoorSet.Add(doorA);
                connectedDoorSet.Add(doorB);
                connectedRoomSet.Add(doorA.RoomRoot);
                connectedRoomSet.Add(doorB.RoomRoot);

                if (isAmbiguous)
                {
                    graph.Warnings.Add(new RoomConnectivityWarning(
                        ConnectivityWarningSeverity.Warning,
                        doorA.RoomRoot,
                        doorA.Opening,
                        $"Connection between '{doorA.RoomRoot.name}' and '{doorB.RoomRoot.name}' has {maxCandidates} plausible door candidates (using closest match)."));
                }
            }

            for (int i = 0; i < allDoors.Count; i++)
            {
                RoomDoorEndpoint door = allDoors[i];
                if (!connectedDoorSet.Contains(door))
                {
                    graph.UnmatchedDoors.Add(door);
                    graph.Warnings.Add(new RoomConnectivityWarning(
                        ConnectivityWarningSeverity.Info,
                        door.RoomRoot,
                        door.Opening,
                        $"Door on {door.Opening.Wall} wall of '{door.RoomRoot.name}' does not connect to any nearby room."));
                }
            }

            for (int i = 0; i < graph.Nodes.Count; i++)
            {
                RRSRoomRoot room = graph.Nodes[i];
                if (!connectedRoomSet.Contains(room))
                {
                    graph.IsolatedRooms.Add(room);
                    graph.Warnings.Add(new RoomConnectivityWarning(
                        ConnectivityWarningSeverity.Warning,
                        room,
                        null,
                        $"'{room.name}' has no detected doorway connections to other rooms."));
                }
            }

            return graph;
        }

        private static bool AreDoorsCompatible(
            RoomDoorEndpoint a,
            RoomDoorEndpoint b,
            RoomConnectionTolerances tol,
            float minOppositeDot,
            out float centerDistance,
            out float horizontalOverlap)
        {
            centerDistance = Vector3.Distance(a.WorldCenter, b.WorldCenter);
            horizontalOverlap = 0f;

            if (centerDistance > tol.MaxCenterDistance)
            {
                return false;
            }

            if (Mathf.Abs(a.WorldCenter.y - b.WorldCenter.y) > tol.MaxVerticalOffsetDifference)
            {
                return false;
            }

            // Doors must face roughly opposite outward directions to connect across a shared boundary.
            float normalDot = Vector3.Dot(a.WorldOutwardNormal, b.WorldOutwardNormal);
            if (normalDot > minOppositeDot)
            {
                return false;
            }

            // Compute 1D overlap along Door A's horizontal axis.
            Vector3 delta = b.WorldCenter - a.WorldCenter;
            delta.y = 0f;
            float lateralCenterOffset = Vector3.Dot(delta, a.WorldHorizontalAxis);
            float bProjectedHalfWidth = Mathf.Abs(Vector3.Dot(b.WorldHorizontalAxis, a.WorldHorizontalAxis)) * (b.Width * 0.5f);

            float minA = -a.Width * 0.5f;
            float maxA = a.Width * 0.5f;
            float minB = lateralCenterOffset - bProjectedHalfWidth;
            float maxB = lateralCenterOffset + bProjectedHalfWidth;

            horizontalOverlap = Mathf.Min(maxA, maxB) - Mathf.Max(minA, minB);
            return horizontalOverlap >= tol.MinHorizontalOverlap;
        }
    }
}
