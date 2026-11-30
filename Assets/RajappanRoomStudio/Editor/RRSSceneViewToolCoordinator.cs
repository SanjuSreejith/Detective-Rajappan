using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    public enum RRSSceneViewToolMode
    {
        None = 0,
        Layout = 1,
        Walls = 2,
        Openings = 3,
        Furniture = 4,
        Details = 5,
        Floor = 6,
        Ceiling = 7,
        WallSurfaces = 8,
        Lighting = 9
    }

    public static class RRSSceneViewStyles
    {
        public static readonly Color SelectedHighlight = new Color(1f, 0.92f, 0.35f, 1f);
        public static readonly Color PrimaryGuide = new Color(0.32f, 0.80f, 0.98f, 0.90f);
        public static readonly Color Warning = new Color(0.96f, 0.72f, 0.22f, 0.95f);
        public static readonly Color Error = new Color(0.95f, 0.28f, 0.24f, 0.95f);
        public static readonly Color Success = new Color(0.32f, 0.90f, 0.56f, 0.95f);
    }

    /// <summary>
    /// Coordinates active SceneView tools across Rajappan Room Studio so only one interactive
    /// SceneView tool owns handle input at a time, preventing handle conflicts and supporting Escape cancel.
    /// </summary>
    public sealed class RRSSceneViewToolCoordinator
    {
        private readonly Dictionary<RRSRoomRoot, bool> savedRoomStates = new Dictionary<RRSRoomRoot, bool>();
        private RRSSceneViewToolMode activeTool = RRSSceneViewToolMode.None;
        private bool isIsolated;

        public event Action<RRSSceneViewToolMode> ActiveToolChanged;

        public RRSSceneViewToolMode ActiveTool => activeTool;
        public bool IsRoomIsolated => isIsolated;

        public RRSSceneViewLayoutOverlay LayoutOverlay { get; set; }
        public RRSSceneViewWallOverlay WallOverlay { get; set; }
        public RRSSceneViewFurnitureOverlay FurnitureOverlay { get; set; }
        public RRSSceneViewDetailsOverlay DetailsOverlay { get; set; }
        public RRSSceneViewFloorOverlay FloorOverlay { get; set; }
        public RRSSceneViewCeilingOverlay CeilingOverlay { get; set; }
        public RRSSceneViewWallSurfaceOverlay WallSurfaceOverlay { get; set; }
        public RRSSceneViewLightingOverlay LightingOverlay { get; set; }

        public void ActivateTool(RRSSceneViewToolMode mode)
        {
            if (activeTool == mode)
            {
                return;
            }

            // Deactivate conflicting interactive tools first
            if (LayoutOverlay != null) LayoutOverlay.IsEnabled = (mode == RRSSceneViewToolMode.Layout);
            if (WallOverlay != null) WallOverlay.ShowWalls = (mode == RRSSceneViewToolMode.Walls);
            if (DetailsOverlay != null) DetailsOverlay.ShowDetailsHandles = (mode == RRSSceneViewToolMode.Details);
            if (FloorOverlay != null) FloorOverlay.ShowFloorPreview = (mode == RRSSceneViewToolMode.Floor);
            if (CeilingOverlay != null) CeilingOverlay.ShowCeilingPreview = (mode == RRSSceneViewToolMode.Ceiling);
            if (WallSurfaceOverlay != null) WallSurfaceOverlay.ShowSurfacePreview = (mode == RRSSceneViewToolMode.WallSurfaces);
            if (LightingOverlay != null) LightingOverlay.ShowLightingGuides = (mode == RRSSceneViewToolMode.Lighting);

            if (mode != RRSSceneViewToolMode.Furniture && FurnitureOverlay != null && FurnitureOverlay.IsActive)
            {
                FurnitureOverlay.CancelPlacement(notify: false);
            }

            activeTool = mode;
            ActiveToolChanged?.Invoke(activeTool);
            SceneView.RepaintAll();
        }

        public void DeactivateAllTools()
        {
            ActivateTool(RRSSceneViewToolMode.None);
        }

        public bool IsolateRoom(RRSRoomRoot targetRoom)
        {
            if (targetRoom == null)
            {
                return false;
            }

            RestoreAllRooms();

            var allRoots = new List<RRSRoomRoot>();
            RoomRootManager.FindAllRoomRootsInScene(targetRoom.gameObject.scene, allRoots);

            for (int i = 0; i < allRoots.Count; i++)
            {
                RRSRoomRoot r = allRoots[i];
                if (r == null) continue;
                savedRoomStates[r] = r.gameObject.activeSelf;
                if (r != targetRoom && r.gameObject.activeSelf)
                {
                    r.gameObject.SetActive(false);
                }
            }

            if (!targetRoom.gameObject.activeSelf)
            {
                targetRoom.gameObject.SetActive(true);
            }

            isIsolated = true;
            SceneView.RepaintAll();
            return true;
        }

        public void RestoreAllRooms()
        {
            foreach (KeyValuePair<RRSRoomRoot, bool> kvp in savedRoomStates)
            {
                if (kvp.Key != null && kvp.Key.gameObject != null)
                {
                    kvp.Key.gameObject.SetActive(kvp.Value);
                }
            }

            savedRoomStates.Clear();
            isIsolated = false;
            SceneView.RepaintAll();
        }

        public static bool ToggleContainerVisibility(RRSRoomRoot roomRoot, string containerName, bool visible)
        {
            if (roomRoot == null || string.IsNullOrEmpty(containerName))
            {
                return false;
            }

            Transform container = roomRoot.transform.Find(containerName);
            if (container == null)
            {
                return false;
            }

            Undo.RecordObject(container.gameObject, $"Toggle {containerName} Visibility");
            container.gameObject.SetActive(visible);
            return true;
        }
    }
}
