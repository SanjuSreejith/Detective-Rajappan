using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RajappanRoomStudio.Editor
{
    public sealed class RoomFootprintInfo
    {
        public RRSRoomRoot RoomRoot { get; }
        public RoomDefinition RoomDefinition { get; }
        public string DisplayName { get; }
        public bool HasValidDefinition { get; }
        public float Width { get; }
        public float Length { get; }
        public Vector3 WorldCenter { get; }
        public Vector3 RightAxis { get; }
        public Vector3 ForwardAxis { get; }
        public Vector3[] WorldCorners { get; }

        public RoomFootprintInfo(
            RRSRoomRoot roomRoot,
            RoomDefinition roomDefinition,
            string displayName,
            bool hasValidDefinition,
            float width,
            float length,
            Vector3 worldCenter,
            Vector3 rightAxis,
            Vector3 forwardAxis,
            Vector3[] worldCorners)
        {
            RoomRoot = roomRoot;
            RoomDefinition = roomDefinition;
            DisplayName = displayName;
            HasValidDefinition = hasValidDefinition;
            Width = width;
            Length = length;
            WorldCenter = worldCenter;
            RightAxis = rightAxis;
            ForwardAxis = forwardAxis;
            WorldCorners = worldCorners;
        }
    }

    public readonly struct RoomSpatialConflict
    {
        public RRSRoomRoot RoomA { get; }
        public RRSRoomRoot RoomB { get; }
        public bool IsOverlap { get; }
        public float SeparationDistance { get; }
        public string Message { get; }

        public RoomSpatialConflict(
            RRSRoomRoot roomA,
            RRSRoomRoot roomB,
            bool isOverlap,
            float separationDistance,
            string message)
        {
            RoomA = roomA;
            RoomB = roomB;
            IsOverlap = isOverlap;
            SeparationDistance = separationDistance;
            Message = message;
        }
    }

    /// <summary>
    /// Pure spatial layout calculations, snapping wrappers, and 2D SAT footprint conflict detection
    /// for Phase 5C multi-room SceneView planning.
    /// </summary>
    public static class RRSLayoutPlannerUtility
    {
        private const float OverlapEpsilon = 0.01f;

        public static RoomFootprintInfo ComputeRoomFootprint(RRSRoomRoot root)
        {
            if (root == null)
            {
                return null;
            }

            RoomDefinition def = root.RoomDefinition;
            bool hasDef = def != null;
            float width = hasDef ? Mathf.Max(0.5f, def.Width) : RoomDefinition.DefaultWidth;
            float length = hasDef ? Mathf.Max(0.5f, def.Length) : RoomDefinition.DefaultLength;
            string displayName = hasDef && !string.IsNullOrWhiteSpace(def.RoomName)
                ? def.RoomName
                : root.name;

            Transform t = root.transform;
            Vector3 pos = t.position;
            float yaw = t.eulerAngles.y;
            Quaternion flatRot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 right = flatRot * Vector3.right;
            Vector3 forward = flatRot * Vector3.forward;

            float halfW = width * 0.5f;
            float halfL = length * 0.5f;

            Vector3[] corners =
            {
                pos - right * halfW - forward * halfL,
                pos + right * halfW - forward * halfL,
                pos + right * halfW + forward * halfL,
                pos - right * halfW + forward * halfL
            };

            return new RoomFootprintInfo(
                root,
                def,
                displayName,
                hasDef,
                width,
                length,
                pos,
                right,
                forward,
                corners);
        }

        public static void CheckRoomSpatialConflicts(
            IReadOnlyList<RoomFootprintInfo> footprints,
            List<RoomSpatialConflict> results,
            float minClearanceMargin = 0f)
        {
            if (results == null)
            {
                return;
            }

            results.Clear();
            if (footprints == null || footprints.Count < 2)
            {
                return;
            }

            float margin = Mathf.Max(0f, minClearanceMargin);

            for (int i = 0; i < footprints.Count; i++)
            {
                RoomFootprintInfo a = footprints[i];
                if (a == null || a.RoomRoot == null) continue;

                for (int j = i + 1; j < footprints.Count; j++)
                {
                    RoomFootprintInfo b = footprints[j];
                    if (b == null || b.RoomRoot == null) continue;

                    if (CheckOrientedRectPair(a, b, margin, out bool isOverlap, out float separation))
                    {
                        string msg = isOverlap
                            ? $"'{a.DisplayName}' overlaps '{b.DisplayName}'."
                            : $"'{a.DisplayName}' is within {separation:0.00}m of '{b.DisplayName}' (min gap {margin:0.00}m).";

                        results.Add(new RoomSpatialConflict(
                            a.RoomRoot,
                            b.RoomRoot,
                            isOverlap,
                            separation,
                            msg));
                    }
                }
            }
        }

        public static bool IsWorldPointInsideFootprint(RoomFootprintInfo footprint, Vector3 worldPoint)
        {
            if (footprint == null)
            {
                return false;
            }

            Vector3 delta = worldPoint - footprint.WorldCenter;
            delta.y = 0f;

            float projX = Vector3.Dot(delta, footprint.RightAxis);
            float projZ = Vector3.Dot(delta, footprint.ForwardAxis);

            return Mathf.Abs(projX) <= footprint.Width * 0.5f &&
                   Mathf.Abs(projZ) <= footprint.Length * 0.5f;
        }

        public static Vector3 SnapRoomWorldPositionXZ(Vector3 worldPos, bool enableGridSnap, float gridSize)
        {
            Vector3 snapped = RRSFurniturePlacementUtility.SnapLocalPosition(worldPos, enableGridSnap, gridSize);
            snapped.y = worldPos.y;
            return snapped;
        }

        public static Quaternion SnapRoomWorldRotation(Quaternion worldRot, bool enableRotationSnap, float rotationIncrement)
        {
            return RRSFurniturePlacementUtility.SnapLocalRotation(worldRot, enableRotationSnap, rotationIncrement);
        }

        public static void MoveRoomRootWithUndo(RRSRoomRoot root, Vector3 newWorldPosition, bool preserveHeight = true)
        {
            if (root == null)
            {
                return;
            }

            if (preserveHeight)
            {
                newWorldPosition.y = root.transform.position.y;
            }

            if ((root.transform.position - newWorldPosition).sqrMagnitude <= 1e-8f)
            {
                return;
            }

            Undo.RecordObject(root.transform, $"Move Room ({root.name})");
            root.transform.position = newWorldPosition;
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        public static void RotateRoomRootWithUndo(RRSRoomRoot root, Quaternion newWorldRotation)
        {
            if (root == null)
            {
                return;
            }

            if (Quaternion.Angle(root.transform.rotation, newWorldRotation) <= 0.001f)
            {
                return;
            }

            Undo.RecordObject(root.transform, $"Rotate Room ({root.name})");
            root.transform.rotation = newWorldRotation;
            EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        }

        private static bool CheckOrientedRectPair(
            RoomFootprintInfo a,
            RoomFootprintInfo b,
            float clearanceMargin,
            out bool isOverlap,
            out float separationDistance)
        {
            isOverlap = false;
            separationDistance = 0f;

            Vector3[] axes =
            {
                a.RightAxis,
                a.ForwardAxis,
                b.RightAxis,
                b.ForwardAxis
            };

            float maxSignedGap = float.NegativeInfinity;

            for (int i = 0; i < axes.Length; i++)
            {
                Vector3 axis = axes[i];
                ProjectCorners(a.WorldCorners, axis, out float minA, out float maxA);
                ProjectCorners(b.WorldCorners, axis, out float minB, out float maxB);

                float gap = Mathf.Max(minB - maxA, minA - maxB);
                if (gap > maxSignedGap)
                {
                    maxSignedGap = gap;
                }
            }

            // Negative signed gap means penetration; > -OverlapEpsilon means touching or separated.
            if (maxSignedGap < -OverlapEpsilon)
            {
                isOverlap = true;
                separationDistance = 0f;
                return true;
            }

            if (clearanceMargin > OverlapEpsilon && maxSignedGap < clearanceMargin - OverlapEpsilon)
            {
                isOverlap = false;
                separationDistance = Mathf.Max(0f, maxSignedGap);
                return true;
            }

            return false;
        }

        private static void ProjectCorners(Vector3[] corners, Vector3 axis, out float min, out float max)
        {
            min = Vector3.Dot(corners[0], axis);
            max = min;
            for (int i = 1; i < corners.Length; i++)
            {
                float proj = Vector3.Dot(corners[i], axis);
                if (proj < min) min = proj;
                if (proj > max) max = proj;
            }
        }
    }
}
