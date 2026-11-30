using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSFurnitureCatalogTests
    {
        private const string TempFolder = "Assets/RajappanRoomStudio/_TempCatalogTest";
        private readonly List<string> createdAssetPaths = new List<string>();

        [TearDown]
        public void TearDown()
        {
            for (int i = createdAssetPaths.Count - 1; i >= 0; i--)
            {
                AssetDatabase.DeleteAsset(createdAssetPaths[i]);
            }

            createdAssetPaths.Clear();

            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
            }
        }

        private GameObject CreateTempPrefab(string fileName, out string assetPath)
        {
            if (!AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.CreateFolder("Assets/RajappanRoomStudio", "_TempCatalogTest");
            }

            assetPath = $"{TempFolder}/{fileName}.prefab";
            var go = new GameObject(fileName);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, assetPath);
            Object.DestroyImmediate(go);
            createdAssetPaths.Add(assetPath);
            return prefab;
        }

        [Test]
        public void ShouldExcludeAssetPath_ExcludesNonFurnitureAndNonAssetsPaths()
        {
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Packages/com.unity.ugui/Test.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Editor/Tool.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Scripts/MyScript.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Materials/Mat.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Scenes/Door_test_cube.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Prefabs/Player Variant.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Prefabs/TextCanvas.prefab"));
            Assert.IsTrue(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/RealisticRain/Prefabs/VFX/VFX_Realistic_Rain_Lit.prefab"));

            Assert.IsFalse(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Prefabs/safe.prefab"));
            Assert.IsFalse(RRSFurnitureCatalog.ShouldExcludeAssetPath("Assets/Furniture/TeakChair.prefab"));
        }

        [Test]
        public void CategorizePrefab_MapsKeywordsAndFallsBackToMiscellaneous()
        {
            Assert.AreEqual(RRSFurnitureCategory.Seating, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/WeavedChair.prefab", "WeavedChair"));
            Assert.AreEqual(RRSFurnitureCategory.Tables, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/DrawerMesha.prefab", "DrawerMesha"));
            Assert.AreEqual(RRSFurnitureCategory.Beds, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/GothicBed.prefab", "GothicBed"));
            Assert.AreEqual(RRSFurnitureCategory.Storage, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/safe.prefab", "safe"));
            Assert.AreEqual(RRSFurnitureCategory.Lighting, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/Petrolmax.prefab", "Petrolmax"));
            Assert.AreEqual(RRSFurnitureCategory.Kitchen, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/Ammikall.prefab", "Ammikall"));
            Assert.AreEqual(RRSFurnitureCategory.Decorations, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/TransistorRadio.prefab", "TransistorRadio"));
            Assert.AreEqual(RRSFurnitureCategory.Miscellaneous, RRSFurnitureCatalog.CategorizePrefab("Assets/Prefabs/UnknownProp.prefab", "UnknownProp"));
        }

        [Test]
        public void RefreshAndFilter_DiscoversNewPrefabsFiltersByCategoryAndSearchAndHandlesDeletion()
        {
            GameObject chairPrefab = CreateTempPrefab("TestWeavedChair", out string chairPath);
            GameObject deskPrefab = CreateTempPrefab("TestWritingDesk", out string deskPath);
            Assert.IsNotNull(chairPrefab);
            Assert.IsNotNull(deskPrefab);

            var catalog = new RRSFurnitureCatalog();
            catalog.Refresh();

            Assert.IsTrue(catalog.HasScanned);
            List<RRSFurnitureCatalogEntry> seating = catalog.Filter(RRSFurnitureCategory.Seating, "TestWeaved");
            Assert.AreEqual(1, seating.Count);
            Assert.AreSame(chairPrefab, seating[0].Prefab);

            List<RRSFurnitureCatalogEntry> allMatchingTest = catalog.Filter(RRSFurnitureCategory.All, "Test");
            Assert.GreaterOrEqual(allMatchingTest.Count, 2);

            // Delete one prefab and refresh -> deleted asset is removed cleanly.
            AssetDatabase.DeleteAsset(chairPath);
            createdAssetPaths.Remove(chairPath);
            catalog.Refresh();

            List<RRSFurnitureCatalogEntry> afterDelete = catalog.Filter(RRSFurnitureCategory.Seating, "TestWeaved");
            Assert.AreEqual(0, afterDelete.Count);

            List<RRSFurnitureCatalogEntry> deskAfterDelete = catalog.Filter(RRSFurnitureCategory.Tables, "TestWritingDesk");
            Assert.AreEqual(1, deskAfterDelete.Count);
            Assert.AreSame(deskPrefab, deskAfterDelete[0].Prefab);
            Assert.IsTrue(File.Exists(deskPath));
        }
    }
}
