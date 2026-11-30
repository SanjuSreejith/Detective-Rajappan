using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Shared validation and hierarchy helpers used across RRS geometry generators.
    /// </summary>
    internal static class RRSGenerationUtility
    {
        public static bool TryResolveGenerationContext(
            RoomDefinition definition,
            Scene targetScene,
            string actionLabel,
            out RRSRoomRoot roomRoot,
            out Transform generatedStructure,
            out string errorMessage)
        {
            roomRoot = null;
            generatedStructure = null;

            if (definition == null)
            {
                errorMessage = "No RoomDefinition selected. Select or create a RoomDefinition asset first.";
                return false;
            }

            if (!ValidateRoomDefinition(definition, actionLabel, out errorMessage))
            {
                return false;
            }

            if (!targetScene.IsValid() || !targetScene.isLoaded)
            {
                errorMessage = "Target scene is invalid or not loaded.";
                return false;
            }

            roomRoot = RoomRootManager.FindRoomRoot(definition, targetScene);
            if (roomRoot == null)
            {
                errorMessage = $"No room root found in the active scene for '{definition.RoomName}'. Create the room root under Scene Integration first.";
                return false;
            }

            generatedStructure = ResolveGeneratedStructure(roomRoot);
            if (generatedStructure == null)
            {
                errorMessage = $"Room root '{roomRoot.name}' is missing its '{RRSRoomRoot.GeneratedStructureName}' container.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        public static bool TryResolveGenerationContext(
            RRSRoomRoot roomRoot,
            string actionLabel,
            out RoomDefinition definition,
            out Transform generatedStructure,
            out string errorMessage)
        {
            definition = null;
            generatedStructure = null;

            if (roomRoot == null)
            {
                errorMessage = "RRSRoomRoot is null.";
                return false;
            }

            definition = roomRoot.RoomDefinition;
            if (definition == null)
            {
                errorMessage = $"Room root '{roomRoot.name}' has no RoomDefinition assigned.";
                return false;
            }

            if (!ValidateRoomDefinition(definition, actionLabel, out errorMessage))
            {
                return false;
            }

            generatedStructure = ResolveGeneratedStructure(roomRoot);
            if (generatedStructure == null)
            {
                errorMessage = $"Room root '{roomRoot.name}' is missing its '{RRSRoomRoot.GeneratedStructureName}' container.";
                return false;
            }

            errorMessage = string.Empty;
            return true;
        }

        public static bool ValidateRoomDefinition(RoomDefinition definition, string actionLabel, out string errorMessage)
        {
            List<RoomValidationIssue> issues = RoomDefinitionValidator.Validate(definition);
            for (int i = 0; i < issues.Count; i++)
            {
                if (issues[i].Severity == RoomValidationSeverity.Error)
                {
                    errorMessage = $"Cannot {actionLabel} due to validation error ({issues[i].Field}): {issues[i].Message}";
                    return false;
                }
            }

            errorMessage = string.Empty;
            return true;
        }

        public static Transform ResolveGeneratedStructure(RRSRoomRoot roomRoot)
        {
            if (roomRoot.GeneratedStructureRoot != null)
            {
                return roomRoot.GeneratedStructureRoot;
            }

            return roomRoot.transform.Find(RRSRoomRoot.GeneratedStructureName);
        }

        public static bool RemoveExistingChildContainers(Transform parent, string containerName)
        {
            bool removedAny = false;
            RRSRoomRoot ownerRoot = parent != null ? parent.GetComponentInParent<RRSRoomRoot>() : null;
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform child = parent.GetChild(i);
                if (child != null && child.name == containerName)
                {
                    if (ownerRoot != null)
                    {
                        RRSMeshCraftIntegration.PreserveCustomizedMeshCraftObjects(child, ownerRoot);
                    }
                    Undo.DestroyObjectImmediate(child.gameObject);
                    removedAny = true;
                }
            }

            return removedAny;
        }

        public static void ResetLocalTransform(Transform target)
        {
            target.localPosition = Vector3.zero;
            target.localRotation = Quaternion.identity;
            target.localScale = Vector3.one;
        }
    }
}
