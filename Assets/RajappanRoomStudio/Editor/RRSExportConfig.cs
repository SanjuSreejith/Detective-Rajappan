using System;
using System.Collections.Generic;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public enum RRSExportMode
    {
        SceneHierarchy = 0,
        PrefabAsset = 1,
        DuplicateCopy = 2
    }

    public enum RRSExportTargetScope
    {
        ActiveRoom = 0,
        SelectedRooms = 1,
        ActiveHouse = 2
    }

    /// <summary>
    /// Configuration for Phase 8B non-destructive room and house export.
    /// Defaults are safe and preserve generated and manual content.
    /// </summary>
    [Serializable]
    public sealed class RRSExportConfig
    {
        public const string DefaultExportFolder = "Assets/RajappanRoomStudio/Exports";

        public RRSExportMode ExportMode = RRSExportMode.SceneHierarchy;
        public RRSExportTargetScope TargetScope = RRSExportTargetScope.ActiveRoom;
        public string ExportName = "RRS_Export";
        public string DestinationFolder = DefaultExportFolder;

        public bool PreserveRoomRoots = true;
        public bool IncludeGeneratedContent = true;
        public bool IncludeManualContent = true;
        public bool IncludeFurnitureAndDecorations = true;
        public bool IncludeLighting = true;
        public bool SimplifyHierarchy = false;

        public List<RRSRoomRoot> SelectedRooms { get; } = new List<RRSRoomRoot>();
        public HouseDefinition TargetHouse { get; set; }
    }
}
