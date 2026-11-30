using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    public sealed class HouseRoomStatus
    {
        public int Index { get; }
        public RoomDefinition RoomDefinition { get; }
        public RRSRoomRoot SceneRoot { get; }
        public bool IsMissingReference => RoomDefinition == null;
        public bool IsPresentInScene => SceneRoot != null;
        public int ConnectionCount { get; set; }
        public bool IsIsolated { get; set; }
        public int ValidationErrorCount { get; set; }
        public int ValidationWarningCount { get; set; }

        public HouseRoomStatus(int index, RoomDefinition roomDefinition, RRSRoomRoot sceneRoot)
        {
            Index = index;
            RoomDefinition = roomDefinition;
            SceneRoot = sceneRoot;
        }
    }

    public sealed class HouseOverviewSummary
    {
        public int TotalAssociatedEntries { get; set; }
        public int ValidRoomReferences { get; set; }
        public int MissingRoomReferences { get; set; }
        public int RoomsInScene { get; set; }
        public int RoomsAbsentFromScene { get; set; }
        public float TotalApproximateFloorArea { get; set; }
        public int ConnectedRoomCount { get; set; }
        public int IsolatedRoomCount { get; set; }
        public int DoorConnectionCount { get; set; }
        public int UnmatchedDoorCount { get; set; }
        public int SpatialConflictCount { get; set; }
        public Dictionary<RoomType, int> RoomTypeDistribution { get; } = new Dictionary<RoomType, int>();
        public List<HouseRoomStatus> RoomStatuses { get; } = new List<HouseRoomStatus>();
        public HouseValidationReport ValidationReport { get; set; }
    }

    /// <summary>
    /// Non-destructive editor manager for <see cref="HouseDefinition"/> creation, room association,
    /// overview metrics, layout integration, and optional scene hierarchy organization.
    /// </summary>
    public static class RRSHouseManager
    {
        public const string DefaultDataFolder = "Assets/RajappanRoomStudio/Data";
        public const string HouseRootPrefix = "RRS_House_";

        public static HouseDefinition CreateHouseAsset(string houseName, string folderPath = DefaultDataFolder)
        {
            EnsureFolderExists(folderPath);
            string safeName = string.IsNullOrWhiteSpace(houseName) ? "NewHouse" : houseName.Trim();
            string sanitized = SanitizeFileName(safeName);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(folderPath, $"{sanitized}.asset").Replace("\\", "/"));

            HouseDefinition house = ScriptableObject.CreateInstance<HouseDefinition>();
            house.HouseId = Guid.NewGuid().ToString("N");
            house.HouseName = safeName;
            house.Version = HouseDefinition.CurrentSchemaVersion;
            house.ToolVersion = RRSRoomRoot.CurrentToolVersion;

            AssetDatabase.CreateAsset(house, assetPath);
            Undo.RegisterCreatedObjectUndo(house, "Create HouseDefinition");
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            return house;
        }

        public static void SaveHouseAsset(HouseDefinition house)
        {
            if (house == null)
            {
                return;
            }

            EditorUtility.SetDirty(house);
            AssetDatabase.SaveAssets();
        }

        public static bool AssociateRoom(HouseDefinition house, RoomDefinition room)
        {
            if (house == null || room == null || house.ContainsRoom(room))
            {
                return false;
            }

            Undo.RecordObject(house, "Associate Room With House");
            bool added = house.AddRoom(room);
            if (added)
            {
                EditorUtility.SetDirty(house);
            }

            return added;
        }

        /// <summary>
        /// Removes the association to <paramref name="room"/> without deleting the RoomDefinition asset
        /// or any scene GameObjects.
        /// </summary>
        public static bool RemoveRoomAssociation(HouseDefinition house, RoomDefinition room)
        {
            if (house == null || room == null || !house.ContainsRoom(room))
            {
                return false;
            }

            Undo.RecordObject(house, "Remove Room Association From House");
            bool removed = house.RemoveRoom(room);
            if (removed)
            {
                EditorUtility.SetDirty(house);
            }

            return removed;
        }

        public static bool RemoveRoomAssociationAt(HouseDefinition house, int index)
        {
            if (house == null || index < 0 || index >= house.Rooms.Count)
            {
                return false;
            }

            Undo.RecordObject(house, "Remove Room Entry From House");
            bool removed = house.RemoveRoomAt(index);
            if (removed)
            {
                EditorUtility.SetDirty(house);
            }

            return removed;
        }

        public static RoomDefinition CreateAndAssociateRoom(
            HouseDefinition house,
            string roomName,
            RoomType roomType,
            bool createInScene = true,
            string folderPath = DefaultDataFolder)
        {
            EnsureFolderExists(folderPath);
            string finalName = string.IsNullOrWhiteSpace(roomName) ? "New Room" : roomName.Trim();
            string sanitized = SanitizeFileName(finalName);
            string assetPath = AssetDatabase.GenerateUniqueAssetPath(Path.Combine(folderPath, $"{sanitized}.asset").Replace("\\", "/"));

            RoomDefinition room = ScriptableObject.CreateInstance<RoomDefinition>();
            room.RoomId = Guid.NewGuid().ToString("N");
            room.RoomName = finalName;
            room.RoomType = roomType;

            if (house != null && house.Settings != null)
            {
                if (house.Settings.DefaultWallHeight > 0f) room.WallHeight = house.Settings.DefaultWallHeight;
                if (house.Settings.DefaultWallThickness > 0f) room.WallThickness = house.Settings.DefaultWallThickness;
                if (house.Settings.DefaultFloorThickness > 0f) room.FloorThickness = house.Settings.DefaultFloorThickness;
            }

            AssetDatabase.CreateAsset(room, assetPath);
            Undo.RegisterCreatedObjectUndo(room, "Create RoomDefinition");

            if (house != null)
            {
                AssociateRoom(house, room);
            }

            AssetDatabase.SaveAssets();

            if (createInScene && SceneManager.GetActiveScene().IsValid())
            {
                RoomRootManager.CreateRoomInScene(room, true);
            }

            return room;
        }

        public static DuplicateRoomResult DuplicateAssociatedRoom(
            HouseDefinition house,
            RRSRoomRoot sourceRoot,
            string requestedName,
            Vector3 offset)
        {
            DuplicateRoomResult result = RRSRoomDuplicationUtility.DuplicateRoom(sourceRoot, requestedName, offset);
            if (result.Success && house != null && result.DuplicatedDefinition != null)
            {
                AssociateRoom(house, result.DuplicatedDefinition);
            }

            return result;
        }

        public static HouseOverviewSummary BuildHouseSummary(
            HouseDefinition house,
            Scene targetScene,
            IReadOnlyList<RRSRoomRoot> cachedSceneRooms = null,
            bool includeValidation = true)
        {
            var summary = new HouseOverviewSummary();
            if (house == null)
            {
                return summary;
            }

            List<RRSRoomRoot> sceneRoots = new List<RRSRoomRoot>();
            if (cachedSceneRooms != null)
            {
                for (int i = 0; i < cachedSceneRooms.Count; i++)
                {
                    if (cachedSceneRooms[i] != null)
                    {
                        sceneRoots.Add(cachedSceneRooms[i]);
                    }
                }
            }
            else if (targetScene.IsValid() && targetScene.isLoaded)
            {
                RoomRootManager.FindAllRoomRootsInScene(targetScene, sceneRoots);
            }

            var defToRoot = new Dictionary<RoomDefinition, RRSRoomRoot>();
            for (int i = 0; i < sceneRoots.Count; i++)
            {
                RRSRoomRoot root = sceneRoots[i];
                if (root != null && root.RoomDefinition != null && !defToRoot.ContainsKey(root.RoomDefinition))
                {
                    defToRoot[root.RoomDefinition] = root;
                }
            }

            summary.TotalAssociatedEntries = house.Rooms.Count;
            var associatedSceneRoots = new List<RRSRoomRoot>();
            var footprints = new List<RoomFootprintInfo>();
            var seenRooms = new HashSet<RoomDefinition>();

            for (int i = 0; i < house.Rooms.Count; i++)
            {
                RoomDefinition room = house.Rooms[i];
                if (room == null)
                {
                    summary.MissingRoomReferences++;
                    summary.RoomStatuses.Add(new HouseRoomStatus(i, null, null));
                    continue;
                }

                summary.ValidRoomReferences++;
                defToRoot.TryGetValue(room, out RRSRoomRoot sceneRoot);
                var status = new HouseRoomStatus(i, room, sceneRoot);

                if (seenRooms.Add(room))
                {
                    summary.TotalApproximateFloorArea += Mathf.Max(0f, room.Width) * Mathf.Max(0f, room.Length);
                    summary.RoomTypeDistribution.TryGetValue(room.RoomType, out int count);
                    summary.RoomTypeDistribution[room.RoomType] = count + 1;

                    if (sceneRoot != null)
                    {
                        summary.RoomsInScene++;
                        associatedSceneRoots.Add(sceneRoot);
                        footprints.Add(RRSLayoutPlannerUtility.ComputeRoomFootprint(sceneRoot));
                    }
                    else
                    {
                        summary.RoomsAbsentFromScene++;
                    }
                }

                List<RoomValidationIssue> roomIssues = RoomDefinitionValidator.Validate(room);
                for (int r = 0; r < roomIssues.Count; r++)
                {
                    if (roomIssues[r].Severity == RoomValidationSeverity.Error) status.ValidationErrorCount++;
                    else if (roomIssues[r].Severity == RoomValidationSeverity.Warning) status.ValidationWarningCount++;
                }

                summary.RoomStatuses.Add(status);
            }

            if (associatedSceneRoots.Count >= 1)
            {
                RoomConnectivityGraph graph = RRSRoomConnectivityUtility.AnalyzeConnections(associatedSceneRoots);
                summary.ConnectedRoomCount = graph.ConnectedRoomCount;
                summary.IsolatedRoomCount = graph.UnconnectedRoomCount;
                summary.DoorConnectionCount = graph.Connections.Count;
                summary.UnmatchedDoorCount = graph.UnmatchedDoors.Count;

                for (int i = 0; i < summary.RoomStatuses.Count; i++)
                {
                    HouseRoomStatus st = summary.RoomStatuses[i];
                    if (st.SceneRoot == null) continue;

                    st.IsIsolated = graph.IsolatedRooms.Contains(st.SceneRoot);
                    int connCount = 0;
                    for (int c = 0; c < graph.Connections.Count; c++)
                    {
                        RoomDoorConnection conn = graph.Connections[c];
                        if (conn.DoorA.RoomRoot == st.SceneRoot || conn.DoorB.RoomRoot == st.SceneRoot)
                        {
                            connCount++;
                        }
                    }
                    st.ConnectionCount = connCount;
                }
            }

            if (footprints.Count >= 2)
            {
                var conflicts = new List<RoomSpatialConflict>();
                RRSLayoutPlannerUtility.CheckRoomSpatialConflicts(footprints, conflicts);
                summary.SpatialConflictCount = conflicts.Count;
            }

            if (includeValidation)
            {
                summary.ValidationReport = RRSHouseValidator.ValidateHouse(house, targetScene, sceneRoots);
            }

            return summary;
        }

        /// <summary>
        /// Optional, non-destructive hierarchy grouping. Preserves world transforms and supports Undo.
        /// Never reparents unrelated scene objects.
        /// </summary>
        public static GameObject OrganizeRoomsUnderHouseRoot(HouseDefinition house, IReadOnlyList<RRSRoomRoot> associatedRoots)
        {
            if (house == null || associatedRoots == null || associatedRoots.Count == 0)
            {
                return null;
            }

            Scene activeScene = SceneManager.GetActiveScene();
            if (!activeScene.IsValid() || !activeScene.isLoaded)
            {
                return null;
            }

            string rootName = $"{HouseRootPrefix}{(string.IsNullOrWhiteSpace(house.HouseName) ? "House" : house.HouseName.Trim())}";
            GameObject houseRoot = null;

            GameObject[] sceneRoots = activeScene.GetRootGameObjects();
            for (int i = 0; i < sceneRoots.Length; i++)
            {
                if (sceneRoots[i] != null && sceneRoots[i].name == rootName)
                {
                    houseRoot = sceneRoots[i];
                    break;
                }
            }

            if (houseRoot == null)
            {
                houseRoot = new GameObject(rootName);
                SceneManager.MoveGameObjectToScene(houseRoot, activeScene);
                Undo.RegisterCreatedObjectUndo(houseRoot, "Create House Root");
            }

            for (int i = 0; i < associatedRoots.Count; i++)
            {
                RRSRoomRoot rr = associatedRoots[i];
                if (rr == null || !house.ContainsRoom(rr.RoomDefinition))
                {
                    continue;
                }

                if (rr.transform.parent != houseRoot.transform)
                {
                    Undo.SetTransformParent(rr.transform, houseRoot.transform, true, "Group Room Under House Root");
                }
            }

            EditorSceneManager.MarkSceneDirty(activeScene);
            return houseRoot;
        }

        /// <summary>
        /// Safely unparents associated RRSRoomRoot objects back to scene root while preserving world transforms.
        /// </summary>
        public static void UnpackRoomsFromHouseRoot(GameObject houseRoot)
        {
            if (houseRoot == null)
            {
                return;
            }

            var childrenToUnparent = new List<Transform>();
            for (int i = 0; i < houseRoot.transform.childCount; i++)
            {
                Transform child = houseRoot.transform.GetChild(i);
                if (child != null && child.GetComponent<RRSRoomRoot>() != null)
                {
                    childrenToUnparent.Add(child);
                }
            }

            for (int i = 0; i < childrenToUnparent.Count; i++)
            {
                Undo.SetTransformParent(childrenToUnparent[i], null, true, "Unpack Room From House Root");
            }

            EditorSceneManager.MarkSceneDirty(houseRoot.scene);
        }

        private static void EnsureFolderExists(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string[] parts = folderPath.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }

        private static string SanitizeFileName(string rawName)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            string result = rawName;
            for (int i = 0; i < invalid.Length; i++)
            {
                result = result.Replace(invalid[i], '_');
            }
            return string.IsNullOrWhiteSpace(result) ? "HouseDefinition" : result;
        }
    }
}
