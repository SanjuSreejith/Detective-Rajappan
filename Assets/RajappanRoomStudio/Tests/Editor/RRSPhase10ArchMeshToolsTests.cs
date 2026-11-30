using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio;
using RajappanRoomStudio.Editor;
using UnityEngine;

namespace RajappanRoomStudio.Tests.Editor
{
    public sealed class RRSPhase10ArchMeshToolsTests
    {
        private readonly List<Object> createdObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < createdObjects.Count; i++)
            {
                if (createdObjects[i] != null)
                {
                    Object.DestroyImmediate(createdObjects[i]);
                }
            }
            createdObjects.Clear();
        }

        private GameObject CreateWallObject(string name, Vector3 size, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            createdObjects.Add(go);

            Mesh mesh = RRSBoxMeshBuilder.BuildBoxMesh(size, new Vector3(0f, size.y * 0.5f, 0f), $"{name}_Mesh");
            createdObjects.Add(mesh);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            go.AddComponent<MeshRenderer>();
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            return go;
        }

        [Test]
        public void MeshCutting_WindowAndDoorAndRepeatedCuts_CreateRealOpeningsAndRestore()
        {
            GameObject wall = CreateWallObject("TestWall", new Vector3(6f, 3f, 0.2f), Vector3.zero);
            MeshFilter mf = wall.GetComponent<MeshFilter>();
            Mesh originalMesh = mf.sharedMesh;

            // 1. Cut Window
            var windowSpec = new RRSMeshCutSpec
            {
                OpeningKind = RRSMeshCutOpeningKind.Window,
                Width = 1.2f,
                Height = 1.1f,
                HorizontalOffset = -1.2f,
                VerticalOffset = 0.9f
            };
            RRSMeshCutResult winRes = RRSMeshCuttingUtility.CutRectangularOpening(mf, windowSpec);
            Assert.IsTrue(winRes.Success);
            Assert.IsNotNull(winRes.ResultingMesh);
            createdObjects.Add(winRes.ResultingMesh);
            Assert.AreNotSame(originalMesh, mf.sharedMesh, "Original mesh asset must be preserved.");
            Assert.Greater(winRes.TriangleCount, 12, "Cut wall with reveal faces should have more triangles than a 12-tri box.");
            Assert.AreEqual(mf.sharedMesh.vertexCount, mf.sharedMesh.normals.Length);
            Assert.AreEqual(mf.sharedMesh.vertexCount, mf.sharedMesh.uv.Length);

            // 2. Repeated cut: Door on same wall
            var doorSpec = new RRSMeshCutSpec
            {
                OpeningKind = RRSMeshCutOpeningKind.Door,
                Width = 1.0f,
                Height = 2.1f,
                HorizontalOffset = 1.2f,
                VerticalOffset = 0f
            };
            RRSMeshCutResult doorRes = RRSMeshCuttingUtility.CutRectangularOpening(mf, doorSpec);
            Assert.IsTrue(doorRes.Success);
            createdObjects.Add(doorRes.ResultingMesh);
            Assert.Greater(doorRes.TriangleCount, winRes.TriangleCount);

            // 3. Restore original
            Assert.IsTrue(RRSMeshCuttingUtility.RestoreOriginalMesh(mf));
            Assert.AreSame(originalMesh, mf.sharedMesh);
            Assert.AreSame(originalMesh, wall.GetComponent<MeshCollider>().sharedMesh);
        }

        [Test]
        public void MeshCutting_ProtectsManualContainers()
        {
            var manualContainer = new GameObject(RRSRoomRoot.ManualFurnitureName);
            createdObjects.Add(manualContainer);
            GameObject prop = CreateWallObject("ManualProp", new Vector3(1f, 1f, 1f), Vector3.zero);
            prop.transform.SetParent(manualContainer.transform, false);

            RRSMeshCutResult res = RRSMeshCuttingUtility.CutRectangularOpening(
                prop.GetComponent<MeshFilter>(),
                new RRSMeshCutSpec());

            Assert.IsFalse(res.Success);
            StringAssert.Contains("protected", res.Message.ToLowerInvariant());
        }

        [Test]
        public void MeshMerge_ExcludesManualAndLights_PreservesMaterialsAndSplitsChunks()
        {
            var matA = new Material(Shader.Find("Standard"));
            var matB = new Material(Shader.Find("Standard"));
            createdObjects.Add(matA);
            createdObjects.Add(matB);

            GameObject w1 = CreateWallObject("Seg1", new Vector3(2f, 3f, 0.2f), Vector3.zero);
            w1.GetComponent<MeshRenderer>().sharedMaterial = matA;
            GameObject w2 = CreateWallObject("Seg2", new Vector3(2f, 3f, 0.2f), new Vector3(2f, 0f, 0f));
            w2.GetComponent<MeshRenderer>().sharedMaterial = matB;

            var manualContainer = new GameObject(RRSRoomRoot.ManualPropsName);
            createdObjects.Add(manualContainer);
            GameObject manualObj = CreateWallObject("Prop", new Vector3(0.5f, 0.5f, 0.5f), Vector3.zero);
            manualObj.transform.SetParent(manualContainer.transform, false);

            var lightGo = new GameObject("LightObj");
            lightGo.AddComponent<Light>();
            createdObjects.Add(lightGo);

            RRSMergePreview preview = RRSMeshMergeUtility.BuildMergePreview(
                new[] { w1, w2, manualObj, lightGo },
                maxVerticesPerChunk: 24);
            Assert.AreEqual(2, preview.ValidObjectCount);
            Assert.AreEqual(2, preview.ExcludedObjectCount);
            Assert.AreEqual(2, preview.UniqueMaterialCount);
            Assert.AreEqual(2, preview.OutputChunkCount);

            RRSMergeResult res = RRSMeshMergeUtility.MergeMeshes(
                new[] { w1, w2, manualObj, lightGo },
                "MergedTest",
                maxVerticesPerChunk: 24);
            Assert.IsTrue(res.Success);
            createdObjects.Add(res.MergedRoot);
            Assert.AreEqual(2, res.MergedObjectCount);
            Assert.AreEqual(2, res.OutputMeshCount);
        }

        [Test]
        public void UVToolkit_ContinuousWallUVs_Transform_Diagnose_AndRestore()
        {
            GameObject w1 = CreateWallObject("WallSeg1", new Vector3(2f, 3f, 0.2f), Vector3.zero);
            GameObject w2 = CreateWallObject("WallSeg2", new Vector3(2f, 3f, 0.2f), new Vector3(2f, 0f, 0f));
            MeshFilter mf1 = w1.GetComponent<MeshFilter>();
            MeshFilter mf2 = w2.GetComponent<MeshFilter>();
            Mesh orig1 = mf1.sharedMesh;

            int updated = RRSUVToolkitUtility.ApplyContinuousWallUVs(new[] { mf1, mf2 }, null, 1f);
            Assert.AreEqual(2, updated);
            createdObjects.Add(mf1.sharedMesh);
            createdObjects.Add(mf2.sharedMesh);

            RRSUVDiagnosticReport diag = RRSUVToolkitUtility.DiagnoseUVs(new[] { mf1, mf2 });
            Assert.AreEqual(2, diag.InspectedMeshCount);
            Assert.AreEqual(0, diag.Issues.Count);

            Assert.IsTrue(RRSUVToolkitUtility.RestoreOriginalUVs(mf1));
            Assert.AreSame(orig1, mf1.sharedMesh);
        }

        [Test]
        public void MeshOptimization_AnalyzeCombineAndRestoreOriginalStructure()
        {
            var roomGo = new GameObject("RRS_Room_OptTest");
            createdObjects.Add(roomGo);
            var genStruct = new GameObject(RRSRoomRoot.GeneratedStructureName);
            genStruct.transform.SetParent(roomGo.transform, false);

            GameObject w1 = CreateWallObject("Wall_North_1", new Vector3(2f, 3f, 0.2f), Vector3.zero);
            w1.transform.SetParent(genStruct.transform, false);
            GameObject w2 = CreateWallObject("Wall_South_1", new Vector3(2f, 3f, 0.2f), new Vector3(0f, 0f, -4f));
            w2.transform.SetParent(genStruct.transform, false);

            var root = roomGo.AddComponent<RRSRoomRoot>();
            root.Initialize(null, genStruct.transform, null, null, null, null);

            RRSConstructionAnalysisReport report = RRSMeshOptimizationUtility.AnalyzeRoomConstruction(root);
            Assert.AreEqual(2, report.RendererCount);
            Assert.AreEqual(24, report.TriangleCount);

            RRSOptimizationResult optRes = RRSMeshOptimizationUtility.GenerateOptimizedCopy(root, RRSOptimizeCategory.Walls, deactivateSources: true);
            Assert.IsTrue(optRes.Success);
            Assert.IsFalse(w1.activeSelf);
            Assert.IsFalse(w2.activeSelf);

            RRSMeshOptimizationUtility.RestoreOriginalStructure(root);
            Assert.IsTrue(w1.activeSelf);
            Assert.IsTrue(w2.activeSelf);
            Assert.IsNull(roomGo.transform.Find($"{RRSMeshOptimizationUtility.OptimizedCopyName}_{RRSOptimizeCategory.Walls}"));
        }
    }
}
