using System.Collections.Generic;
using NUnit.Framework;
using RajappanRoomStudio.Editor;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Tests.Editor
{
    public class RRSPhase6AUITests
    {
        private readonly List<Object> createdAssets = new List<Object>();
        private readonly List<GameObject> createdSceneObjects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = createdSceneObjects.Count - 1; i >= 0; i--)
            {
                if (createdSceneObjects[i] != null)
                {
                    Object.DestroyImmediate(createdSceneObjects[i]);
                }
            }

            createdSceneObjects.Clear();

            for (int i = createdAssets.Count - 1; i >= 0; i--)
            {
                if (createdAssets[i] != null)
                {
                    Object.DestroyImmediate(createdAssets[i]);
                }
            }

            createdAssets.Clear();
        }

        [Test]
        public void RRSUIStyles_CreatesConsistentCardsButtonsAndBadges()
        {
            VisualElement card = RRSUIStyles.CreateCard("Test Card", "Subtitle");
            Assert.IsNotNull(card);
            Assert.AreEqual(2, card.childCount);

            Button primary = RRSUIStyles.CreatePrimaryButton("Primary", null);
            Button secondary = RRSUIStyles.CreateSecondaryButton("Secondary", null);
            Label badge = RRSUIStyles.CreateBadge("v0.1", RRSUIStyles.CardBg, RRSUIStyles.PrimaryText);
            HelpBox empty = RRSUIStyles.CreateEmptyState("Empty");

            Assert.AreEqual("Primary", primary.text);
            Assert.AreEqual("Secondary", secondary.text);
            Assert.AreEqual("v0.1", badge.text);
            Assert.AreEqual("Empty", empty.text);
        }

        [Test]
        public void RRSOverviewPanel_BuildsAndRefreshesWithoutErrorsInEmptyAndPopulatedStates()
        {
            RRSStudioSection navigated = RRSStudioSection.Overview;
            var panel = new RRSOverviewPanel(
                null,
                null,
                s => navigated = s,
                null,
                null);

            VisualElement root = panel.Build();
            Assert.IsNotNull(root);
            Assert.AreEqual(3, root.childCount);

            panel.Refresh(null);

            RoomDefinition def = ScriptableObject.CreateInstance<RoomDefinition>();
            def.name = "TestOverviewRoom";
            def.RoomName = "TestOverviewRoom";
            createdAssets.Add(def);

            panel.Refresh(def);
            Assert.AreEqual(RRSStudioSection.Overview, navigated);
        }

        [Test]
        public void RajappanRoomStudioWindow_OpensNavigatesAllSectionsAndClosesCleanly()
        {
            RajappanRoomStudioWindow window = EditorWindow.GetWindow<RajappanRoomStudioWindow>();
            Assert.IsNotNull(window);

            window.SelectSection(RRSStudioSection.Room);
            Assert.AreEqual(RRSStudioSection.Room, window.ActiveSection);

            window.SelectSection(RRSStudioSection.Openings);
            Assert.AreEqual(RRSStudioSection.Openings, window.ActiveSection);

            window.SelectSection(RRSStudioSection.Furniture);
            Assert.AreEqual(RRSStudioSection.Furniture, window.ActiveSection);

            window.SelectSection(RRSStudioSection.Layout);
            Assert.AreEqual(RRSStudioSection.Layout, window.ActiveSection);

            window.SelectSection(RRSStudioSection.Analysis);
            Assert.AreEqual(RRSStudioSection.Analysis, window.ActiveSection);

            window.SelectSection(RRSStudioSection.Overview);
            Assert.AreEqual(RRSStudioSection.Overview, window.ActiveSection);

            window.Close();
        }
    }
}
