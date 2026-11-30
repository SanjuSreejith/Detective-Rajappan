using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace RajappanRoomStudio.Editor
{
    /// <summary>
    /// Editor UI panel for Phase 5D Room Connections & Doorway Planning.
    /// Runs explicitly on demand via Analyze Connections.
    /// </summary>
    public sealed class RRSConnectionsPanel
    {
        private readonly RRSSceneViewLayoutOverlay layoutOverlay;
        private readonly Action<RoomDefinition> onLoadRoomRequested;

        private RoomConnectivityGraph currentGraph;
        private Label summaryLabel;
        private VisualElement resultsContainer;
        private Button clearButton;

        public RRSConnectionsPanel(
            RRSSceneViewLayoutOverlay layoutOverlay,
            Action<RoomDefinition> onLoadRoomRequested)
        {
            this.layoutOverlay = layoutOverlay;
            this.onLoadRoomRequested = onLoadRoomRequested;
        }

        public VisualElement Build(VisualElement panel)
        {
            var buttonRow = new VisualElement();
            buttonRow.style.flexDirection = FlexDirection.Row;
            buttonRow.style.marginBottom = 6f;

            var analyzeBtn = new Button(RunAnalysis) { text = "Analyze Connections" };
            analyzeBtn.style.flexGrow = 1f;
            analyzeBtn.style.marginRight = 4f;
            buttonRow.Add(analyzeBtn);

            clearButton = new Button(ClearResults) { text = "Clear" };
            clearButton.style.width = 72f;
            buttonRow.Add(clearButton);

            panel.Add(buttonRow);

            var showConnToggle = new Toggle("Show Connections in SceneView")
            {
                value = layoutOverlay == null || layoutOverlay.ShowConnections
            };
            showConnToggle.style.marginBottom = 6f;
            showConnToggle.RegisterValueChangedCallback(evt =>
            {
                if (layoutOverlay != null)
                {
                    layoutOverlay.ShowConnections = evt.newValue;
                }
            });
            panel.Add(showConnToggle);

            summaryLabel = new Label("Click 'Analyze Connections' to inspect doorway connectivity across scene rooms.");
            summaryLabel.style.fontSize = 11f;
            summaryLabel.style.whiteSpace = WhiteSpace.Normal;
            summaryLabel.style.marginBottom = 4f;
            panel.Add(summaryLabel);

            resultsContainer = new VisualElement();
            panel.Add(resultsContainer);

            clearButton.SetEnabled(false);
            return panel;
        }

        public void RunAnalysis()
        {
            currentGraph = RRSRoomConnectivityUtility.AnalyzeSceneConnections(SceneManager.GetActiveScene());
            layoutOverlay?.SetConnectivityGraph(currentGraph);
            clearButton?.SetEnabled(true);
            RebuildResultsUI();
        }

        public void ClearResults()
        {
            currentGraph = null;
            layoutOverlay?.SetConnectivityGraph(null);
            clearButton?.SetEnabled(false);
            RebuildResultsUI();
        }

        private void RebuildResultsUI()
        {
            if (summaryLabel == null || resultsContainer == null)
            {
                return;
            }

            resultsContainer.Clear();

            if (currentGraph == null)
            {
                summaryLabel.text = "Click 'Analyze Connections' to inspect doorway connectivity across scene rooms.";
                summaryLabel.style.color = new Color(0.75f, 0.77f, 0.80f, 1f);
                return;
            }

            summaryLabel.text =
                $"Rooms: {currentGraph.TotalRoomCount} (Connected: {currentGraph.ConnectedRoomCount}, Isolated: {currentGraph.UnconnectedRoomCount}) | " +
                $"Connections: {currentGraph.Connections.Count} | Unmatched Doors: {currentGraph.UnmatchedDoors.Count}";
            summaryLabel.style.color = currentGraph.UnconnectedRoomCount > 0 || currentGraph.UnmatchedDoors.Count > 0
                ? new Color(0.96f, 0.78f, 0.35f, 1f)
                : new Color(0.45f, 0.85f, 0.55f, 1f);

            if (currentGraph.Connections.Count > 0)
            {
                AddSectionHeader($"Detected Connections ({currentGraph.Connections.Count})");
                for (int i = 0; i < currentGraph.Connections.Count; i++)
                {
                    RoomDoorConnection c = currentGraph.Connections[i];
                    string tag = c.IsAmbiguous ? " [Ambiguous]" : string.Empty;
                    string text = $"{c.DoorA.RoomRoot.name} ({c.DoorA.Opening.Wall}) ↔ {c.DoorB.RoomRoot.name} ({c.DoorB.Opening.Wall}) — dist {c.CenterDistance:0.00}m{tag}";
                    resultsContainer.Add(CreateConnectionRow(text, c.DoorA.RoomRoot, c.DoorB.RoomRoot));
                }
            }

            if (currentGraph.IsolatedRooms.Count > 0)
            {
                AddSectionHeader($"Isolated Rooms ({currentGraph.IsolatedRooms.Count})");
                for (int i = 0; i < currentGraph.IsolatedRooms.Count; i++)
                {
                    RRSRoomRoot room = currentGraph.IsolatedRooms[i];
                    resultsContainer.Add(CreateRoomActionRow($"{room.name} — no doorway connections detected.", room));
                }
            }

            if (currentGraph.UnmatchedDoors.Count > 0)
            {
                AddSectionHeader($"Unmatched Doors ({currentGraph.UnmatchedDoors.Count})");
                for (int i = 0; i < currentGraph.UnmatchedDoors.Count; i++)
                {
                    RoomDoorEndpoint d = currentGraph.UnmatchedDoors[i];
                    resultsContainer.Add(CreateRoomActionRow(
                        $"{d.RoomRoot.name} — {d.Opening.Wall} door (offset {d.Opening.HorizontalOffset:0.00}m) is unmatched.",
                        d.RoomRoot));
                }
            }
        }

        private void AddSectionHeader(string title)
        {
            var lbl = new Label(title);
            lbl.style.unityFontStyleAndWeight = FontStyle.Bold;
            lbl.style.fontSize = 11f;
            lbl.style.marginTop = 5f;
            lbl.style.marginBottom = 2f;
            resultsContainer.Add(lbl);
        }

        private VisualElement CreateConnectionRow(string text, RRSRoomRoot roomA, RRSRoomRoot roomB)
        {
            var row = CreateRowBox(new Color(0.32f, 0.85f, 0.55f, 1f));
            var lbl = new Label(text);
            lbl.style.fontSize = 10f;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.marginBottom = 3f;
            row.Add(lbl);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.Add(CreateSelectButton("Select A", roomA));
            actions.Add(CreateSelectButton("Select B", roomB));
            row.Add(actions);
            return row;
        }

        private VisualElement CreateRoomActionRow(string text, RRSRoomRoot room)
        {
            var row = CreateRowBox(new Color(0.96f, 0.72f, 0.25f, 1f));
            var lbl = new Label(text);
            lbl.style.fontSize = 10f;
            lbl.style.whiteSpace = WhiteSpace.Normal;
            lbl.style.marginBottom = 3f;
            row.Add(lbl);

            var actions = new VisualElement();
            actions.style.flexDirection = FlexDirection.Row;
            actions.Add(CreateSelectButton("Select", room));
            var pingBtn = new Button(() =>
            {
                if (room != null) EditorGUIUtility.PingObject(room.gameObject);
            })
            { text = "Ping" };
            pingBtn.style.fontSize = 10f;
            pingBtn.style.height = 18f;
            actions.Add(pingBtn);

            row.Add(actions);
            return row;
        }

        private Button CreateSelectButton(string label, RRSRoomRoot room)
        {
            var btn = new Button(() =>
            {
                if (room == null) return;
                Selection.activeGameObject = room.gameObject;
                EditorGUIUtility.PingObject(room.gameObject);
                if (room.RoomDefinition != null)
                {
                    onLoadRoomRequested?.Invoke(room.RoomDefinition);
                }
            })
            { text = label };
            btn.style.fontSize = 10f;
            btn.style.height = 18f;
            btn.style.marginRight = 4f;
            return btn;
        }

        private static VisualElement CreateRowBox(Color borderColor)
        {
            var box = new VisualElement();
            box.style.backgroundColor = new Color(0.15f, 0.15f, 0.16f, 1f);
            box.style.borderLeftWidth = 3f;
            box.style.borderLeftColor = borderColor;
            box.style.borderTopLeftRadius = 3f;
            box.style.borderTopRightRadius = 3f;
            box.style.borderBottomLeftRadius = 3f;
            box.style.borderBottomRightRadius = 3f;
            box.style.paddingLeft = 8f;
            box.style.paddingRight = 8f;
            box.style.paddingTop = 4f;
            box.style.paddingBottom = 4f;
            box.style.marginBottom = 3f;
            return box;
        }
    }
}
