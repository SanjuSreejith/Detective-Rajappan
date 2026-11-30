using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Result returned when attempting to create or locate a room hierarchy in a scene.
    /// </summary>
    public readonly struct RoomRootResult
    {
        public bool Success { get; }
        public bool CreatedNew { get; }
        public bool AlreadyExisted { get; }
        public RRSRoomRoot RoomRoot { get; }
        public string Message { get; }

        public RoomRootResult(
            bool success,
            bool createdNew,
            bool alreadyExisted,
            RRSRoomRoot roomRoot,
            string message)
        {
            Success = success;
            CreatedNew = createdNew;
            AlreadyExisted = alreadyExisted;
            RoomRoot = roomRoot;
            Message = message;
        }
    }

    /// <summary>
    /// Focused utility for creating, locating, and selecting <see cref="RRSRoomRoot"/> hierarchies safely.
    /// Never modifies or deletes unrelated scene objects or existing room roots.
    /// </summary>
    public static class RoomRootManager
    {
        public const string RoomPrefix = "RRS_Room_";

        /// <summary>
        /// Builds the standardized hierarchy name for a <see cref="RoomDefinition"/>.
        /// </summary>
        public static string BuildRootName(RoomDefinition definition)
        {
            string rawName = definition != null ? definition.RoomName : string.Empty;
            string trimmed = string.IsNullOrWhiteSpace(rawName) ? "Unnamed" : rawName.Trim();
            return $"{RoomPrefix}{trimmed}";
        }

        /// <summary>
        /// Searches the active scene for an existing <see cref="RRSRoomRoot"/> linked to <paramref name="definition"/>.
        /// </summary>
        public static RRSRoomRoot FindRoomRoot(RoomDefinition definition)
        {
            return FindRoomRoot(definition, SceneManager.GetActiveScene());
        }

        /// <summary>
        /// Searches <paramref name="targetScene"/> for an existing <see cref="RRSRoomRoot"/> linked to <paramref name="definition"/>.
        /// </summary>
        public static RRSRoomRoot FindRoomRoot(RoomDefinition definition, Scene targetScene)
        {
            if (definition == null || !targetScene.IsValid() || !targetScene.isLoaded)
            {
                return null;
            }

            GameObject[] rootObjects = targetScene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                RRSRoomRoot[] candidates = rootObjects[i].GetComponentsInChildren<RRSRoomRoot>(true);
                for (int j = 0; j < candidates.Length; j++)
                {
                    if (candidates[j] != null && candidates[j].Matches(definition))
                    {
                        return candidates[j];
                    }
                }
            }

            return null;
        }

        /// <summary>
        /// Collects all <see cref="RRSRoomRoot"/> components in the active scene into <paramref name="results"/>.
        /// </summary>
        public static void FindAllRoomRootsInScene(List<RRSRoomRoot> results)
        {
            FindAllRoomRootsInScene(SceneManager.GetActiveScene(), results);
        }

        /// <summary>
        /// Collects all <see cref="RRSRoomRoot"/> components in <paramref name="targetScene"/> into <paramref name="results"/>.
        /// </summary>
        public static void FindAllRoomRootsInScene(Scene targetScene, List<RRSRoomRoot> results)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                return;
            }

            GameObject[] rootObjects = targetScene.GetRootGameObjects();
            for (int i = 0; i < rootObjects.Length; i++)
            {
                RRSRoomRoot[] candidates = rootObjects[i].GetComponentsInChildren<RRSRoomRoot>(true);
                for (int j = 0; j < candidates.Length; j++)
                {
                    if (candidates[j] != null)
                    {
                        results.Add(candidates[j]);
                    }
                }
            }
        }

        /// <summary>
        /// Selects, pings, and frames <paramref name="roomRoot"/> in the active SceneView.
        /// </summary>
        public static void FocusRoomInSceneView(RRSRoomRoot roomRoot)
        {
            if (roomRoot == null)
            {
                return;
            }

            SelectAndPing(roomRoot.gameObject);
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.FrameSelected();
            }
        }

        /// <summary>
        /// Creates a new <see cref="RRSRoomRoot"/> and its standard containers in the active scene,
        /// or selects the existing root without creating a duplicate.
        /// </summary>
        public static RoomRootResult CreateRoomInScene(RoomDefinition definition, bool selectInEditor = true)
        {
            return CreateRoomInScene(definition, SceneManager.GetActiveScene(), selectInEditor);
        }

        /// <summary>
        /// Creates a new <see cref="RRSRoomRoot"/> and its standard containers in <paramref name="targetScene"/>,
        /// or selects the existing root without creating a duplicate.
        /// </summary>
        public static RoomRootResult CreateRoomInScene(
            RoomDefinition definition,
            Scene targetScene,
            bool selectInEditor = true)
        {
            if (definition == null)
            {
                return new RoomRootResult(
                    false,
                    false,
                    false,
                    null,
                    "No RoomDefinition selected. Select or create a RoomDefinition asset first.");
            }

            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                return new RoomRootResult(
                    false,
                    false,
                    false,
                    null,
                    "Target scene is invalid or not loaded.");
            }

            RRSRoomRoot existing = FindRoomRoot(definition, targetScene);
            if (existing != null)
            {
                if (selectInEditor)
                {
                    SelectAndPing(existing.gameObject);
                }

                return new RoomRootResult(
                    true,
                    false,
                    true,
                    existing,
                    $"A room root for '{definition.RoomName}' already exists ('{existing.name}'). Selected existing root instead of creating a duplicate.");
            }

            string rootName = BuildRootName(definition);
            var rootGo = new GameObject(rootName);
            if (rootGo.scene != targetScene)
            {
                SceneManager.MoveGameObjectToScene(rootGo, targetScene);
            }

            Transform generatedStructure = CreateChildContainer(rootGo.transform, RRSRoomRoot.GeneratedStructureName);
            Transform manualFurniture = CreateChildContainer(rootGo.transform, RRSRoomRoot.ManualFurnitureName);
            Transform manualProps = CreateChildContainer(rootGo.transform, RRSRoomRoot.ManualPropsName);
            Transform manualClues = CreateChildContainer(rootGo.transform, RRSRoomRoot.ManualCluesName);
            Transform manualLighting = CreateChildContainer(rootGo.transform, RRSRoomRoot.ManualLightingName);

            var roomRoot = rootGo.AddComponent<RRSRoomRoot>();
            roomRoot.Initialize(
                definition,
                generatedStructure,
                manualFurniture,
                manualProps,
                manualClues,
                manualLighting);

            Undo.IncrementCurrentGroup();
            Undo.RegisterCreatedObjectUndo(rootGo, $"Create RRS Room ({definition.RoomName})");
            EditorSceneManager.MarkSceneDirty(targetScene);

            if (selectInEditor)
            {
                SelectAndPing(rootGo);
            }

            return new RoomRootResult(
                true,
                true,
                false,
                roomRoot,
                $"Created room root '{rootName}' in scene '{targetScene.name}'.");
        }

        /// <summary>
        /// Locates and selects the existing <see cref="RRSRoomRoot"/> for <paramref name="definition"/> in the active scene.
        /// </summary>
        public static RoomRootResult SelectExistingRoom(RoomDefinition definition, bool selectInEditor = true)
        {
            return SelectExistingRoom(definition, SceneManager.GetActiveScene(), selectInEditor);
        }

        /// <summary>
        /// Locates and selects the existing <see cref="RRSRoomRoot"/> for <paramref name="definition"/> in <paramref name="targetScene"/>.
        /// </summary>
        public static RoomRootResult SelectExistingRoom(
            RoomDefinition definition,
            Scene targetScene,
            bool selectInEditor = true)
        {
            if (definition == null)
            {
                return new RoomRootResult(
                    false,
                    false,
                    false,
                    null,
                    "No RoomDefinition selected.");
            }

            RRSRoomRoot existing = FindRoomRoot(definition, targetScene);
            if (existing == null)
            {
                return new RoomRootResult(
                    false,
                    false,
                    false,
                    null,
                    $"No room root found in the active scene for '{definition.RoomName}'.");
            }

            if (selectInEditor)
            {
                SelectAndPing(existing.gameObject);
            }

            return new RoomRootResult(
                true,
                false,
                true,
                existing,
                $"Selected existing room root '{existing.name}'.");
        }

        private static Transform CreateChildContainer(Transform parent, string containerName)
        {
            var child = new GameObject(containerName);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private static void SelectAndPing(GameObject target)
        {
            if (target == null) return;
            Selection.activeGameObject = target;
            EditorGUIUtility.PingObject(target);
        }
    }
}
