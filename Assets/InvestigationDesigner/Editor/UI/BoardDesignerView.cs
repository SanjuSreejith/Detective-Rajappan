using System;
using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Runtime;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace InvestigationDesigner.Editor
{
    /// <summary>
    /// Phase 9 Board Designer inside InvestigationDesignerWindow:
    /// - Board Browser (indices 0..3+ preserved)
    /// - Board Configuration & BoardLayoutConfigSO authoring
    /// - Cross-Board Clue Visibility Overview powered by ClueVisibilityService
    /// </summary>
    public class BoardDesignerView : VisualElement
    {
        private readonly InvestigationDesignerDataContext context;
        private readonly Action onDirtyStateChanged;

        private ListView boardListView;
        private ScrollView inspectorScroll;
        private ScrollView visibilityScroll;
        private int selectedBoardArrayIndex = -1;

        public BoardDesignerView(InvestigationDesignerDataContext context, Action onDirtyStateChanged = null)
        {
            this.context = context;
            this.onDirtyStateChanged = onDirtyStateChanged;
            style.flexGrow = 1;

            if (context.ActiveCase != null && (context.ActiveCase.boardDefinitions == null || context.ActiveCase.boardDefinitions.Count == 0))
            {
                context.EnsureBoardDefinitionsFromSuspects(context.ActiveCase);
            }

            BuildUI();
            RefreshList();
        }

        private void BuildUI()
        {
            var split = new TwoPaneSplitView(0, 290, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            Add(split);

            // LEFT: Board Browser
            var leftPane = new VisualElement { style = { paddingLeft = 8, paddingRight = 8, paddingTop = 8 } };
            var topRow = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, alignItems = Align.Center, marginBottom = 6 } };
            topRow.Add(new Label("Boards Browser") { style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13 } });

            var btnBar = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            btnBar.Add(new Button(() =>
            {
                if (context.ActiveCase == null) return;
                Undo.RecordObject(context.ActiveCase, "Add Board Definition");
                int nextIdx = context.ActiveCase.boardDefinitions.Count == 0
                    ? 0
                    : context.ActiveCase.boardDefinitions.Max(b => b != null ? b.boardIndex : 0) + 1;
                context.ActiveCase.boardDefinitions.Add(new BoardDefinitionData
                {
                    boardIndex = nextIdx,
                    boardId = $"board_{nextIdx}",
                    displayName = $"Board {nextIdx}",
                    startsUnlocked = true,
                    layoutOverride = context.ActiveCase.boardLayout
                });
                EditorUtility.SetDirty(context.ActiveCase);
                RefreshList();
                selectedBoardArrayIndex = context.ActiveCase.boardDefinitions.Count - 1;
                RebuildInspectorAndOverview();
                onDirtyStateChanged?.Invoke();
            })
            { text = "+ Add" });
            topRow.Add(btnBar);
            leftPane.Add(topRow);

            boardListView = new ListView { fixedItemHeight = 46, selectionType = SelectionType.Single };
            boardListView.style.flexGrow = 1;
            boardListView.makeItem = () =>
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center, paddingLeft = 6, paddingRight = 6 } };
                var title = new Label { name = "title", style = { flexGrow = 1, unityFontStyleAndWeight = FontStyle.Bold, fontSize = 11 } };
                var badge = new Label { name = "badge" };
                row.Add(title);
                row.Add(badge);
                return row;
            };
            boardListView.bindItem = (el, idx) =>
            {
                var boards = context.ActiveCase?.boardDefinitions;
                if (boards == null || idx < 0 || idx >= boards.Count) return;
                var bd = boards[idx];
                int clueCnt = context.AllClues.Count(c => c != null && !c.isSuspect && c.assignedBoardIndex == bd.boardIndex);
                int dedCnt = context.AllDeductions.Count(d => d != null && d.boardIndex == bd.boardIndex);
                el.Q<Label>("title").text = $"Board {bd.boardIndex}: {bd.displayName}\nSuspect: {bd.assignedSuspectId} • C:{clueCnt} D:{dedCnt}";

                var badge = el.Q<Label>("badge");
                badge.RemoveFromClassList("id-badge-ok");
                badge.RemoveFromClassList("id-badge-warning");
                badge.text = bd.startsUnlocked ? "OPEN" : "LOCKED";
                badge.AddToClassList(bd.startsUnlocked ? "id-badge-ok" : "id-badge-warning");
            };
            boardListView.selectionChanged += _ =>
            {
                selectedBoardArrayIndex = boardListView.selectedIndex;
                RebuildInspectorAndOverview();
            };
            leftPane.Add(boardListView);
            split.Add(leftPane);

            // RIGHT SPLIT: Inspector + Cross-Board Clue Overview
            var rightSplit = new TwoPaneSplitView(1, 300, TwoPaneSplitViewOrientation.Horizontal);
            rightSplit.style.flexGrow = 1;

            inspectorScroll = new ScrollView { style = { flexGrow = 1, paddingLeft = 14, paddingRight = 14, paddingTop = 10 } };
            visibilityScroll = new ScrollView { style = { paddingLeft = 10, paddingRight = 10, paddingTop = 10, backgroundColor = new Color(0.14f, 0.14f, 0.15f) } };

            rightSplit.Add(inspectorScroll);
            rightSplit.Add(visibilityScroll);
            split.Add(rightSplit);
        }

        public void RefreshList()
        {
            if (boardListView == null) return;
            var boards = context.ActiveCase?.boardDefinitions ?? new List<BoardDefinitionData>();
            boardListView.itemsSource = boards;
            boardListView.Rebuild();

            if (selectedBoardArrayIndex < 0 && boards.Count > 0)
                selectedBoardArrayIndex = 0;
            if (selectedBoardArrayIndex >= boards.Count)
                selectedBoardArrayIndex = boards.Count - 1;

            if (selectedBoardArrayIndex >= 0 && selectedBoardArrayIndex < boards.Count)
                boardListView.SetSelectionWithoutNotify(new[] { selectedBoardArrayIndex });

            RebuildInspectorAndOverview();
        }

        public void RebuildInspectorAndOverview()
        {
            inspectorScroll.Clear();
            visibilityScroll.Clear();

            var activeCase = context.ActiveCase;
            if (activeCase == null || activeCase.boardDefinitions == null ||
                selectedBoardArrayIndex < 0 || selectedBoardArrayIndex >= activeCase.boardDefinitions.Count)
            {
                inspectorScroll.Add(new Label("Select a board definition or click '+ Add' to configure a board.")
                {
                    style = { color = new Color(0.68f, 0.68f, 0.68f), marginTop = 20 }
                });
                return;
            }

            BoardDefinitionData bd = activeCase.boardDefinitions[selectedBoardArrayIndex];
            var hdr = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 8 } };
            hdr.Add(new Label($"Board {bd.boardIndex}: {bd.displayName}").WithClass("id-pane-header"));
            hdr.Add(new Button(() =>
            {
                Undo.RecordObject(activeCase, "Remove Board Definition");
                activeCase.boardDefinitions.RemoveAt(selectedBoardArrayIndex);
                selectedBoardArrayIndex = Mathf.Min(selectedBoardArrayIndex, activeCase.boardDefinitions.Count - 1);
                EditorUtility.SetDirty(activeCase);
                RefreshList();
                onDirtyStateChanged?.Invoke();
            })
            { text = "Remove Board" });
            inspectorScroll.Add(hdr);

            var caseSo = new SerializedObject(activeCase);
            var bdProp = caseSo.FindProperty($"boardDefinitions.Array.data[{selectedBoardArrayIndex}]");
            if (bdProp != null)
            {
                var cfgBox = CreateBox("1. Board Configuration");
                void BindSub(string name, string label)
                {
                    var p = bdProp.FindPropertyRelative(name);
                    if (p == null) return;
                    var f = new PropertyField(p, label);
                    f.Bind(caseSo);
                    f.RegisterValueChangeCallback(_ =>
                    {
                        EditorUtility.SetDirty(activeCase);
                        RefreshList();
                        onDirtyStateChanged?.Invoke();
                    });
                    cfgBox.Add(f);
                }

                BindSub("boardIndex", "Board Index (Legacy 0..3 Preserved)");
                BindSub("boardId", "Board ID");
                BindSub("displayName", "Display Name");
                BindSub("assignedSuspectId", "Assigned Suspect ID");
                BindSub("startsUnlocked", "Starts Unlocked");
                BindSub("unlockLogicMode", "Unlock Condition Logic");
                BindSub("unlockConditions", "Unlock Conditions");
                BindSub("layoutOverride", "Board Layout SO");
                BindSub("progressionStageId", "Linked Progression Stage ID");
                BindSub("boardDialogueGroupIds", "Board Dialogue Group IDs");
                BindSub("clueFilterNote", "Board Clue Filtering Notes");
                inspectorScroll.Add(cfgBox);
            }

            // 2. Board Layout Authoring
            BoardLayoutConfigSO layout = bd.layoutOverride != null ? bd.layoutOverride : activeCase.boardLayout;
            var layoutBox = CreateBox("2. Board Layout Authoring");
            if (layout == null)
            {
                layoutBox.Add(new Label("No BoardLayoutConfigSO assigned.") { style = { color = new Color(0.75f, 0.75f, 0.75f) } });
                layoutBox.Add(new Button(() =>
                {
                    var created = context.CreateBlankBoardLayout();
                    Undo.RecordObject(activeCase, "Assign Board Layout");
                    bd.layoutOverride = created;
                    EditorUtility.SetDirty(activeCase);
                    RebuildInspectorAndOverview();
                    onDirtyStateChanged?.Invoke();
                })
                { text = "+ Create Board Layout SO" });
            }
            else
            {
                var topLayout = new VisualElement { style = { flexDirection = FlexDirection.Row, justifyContent = Justify.SpaceBetween, marginBottom = 6 } };
                topLayout.Add(new Label($"Layout Asset: {layout.name}") { style = { fontSize = 11, color = new Color(0.8f, 0.85f, 0.9f) } });
                var lBtns = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                lBtns.Add(new Button(() =>
                {
                    Undo.RecordObject(layout, "Reset Board Layout To Defaults");
                    layout.ResetToDefaults();
                    EditorUtility.SetDirty(layout);
                    RebuildInspectorAndOverview();
                    onDirtyStateChanged?.Invoke();
                })
                { text = "Reset To Defaults" });
                lBtns.Add(new Button(() => EditorGUIUtility.PingObject(layout)) { text = "Ping SO" });
                topLayout.Add(lBtns);
                layoutBox.Add(topLayout);

                var lSo = new SerializedObject(layout);
                void BindLayout(string propName, string label)
                {
                    var p = lSo.FindProperty(propName);
                    if (p == null) return;
                    var f = new PropertyField(p, label);
                    f.Bind(lSo);
                    f.RegisterValueChangeCallback(_ =>
                    {
                        EditorUtility.SetDirty(layout);
                        onDirtyStateChanged?.Invoke();
                    });
                    layoutBox.Add(f);
                }

                BindLayout("defaultBoardTitle", "Board Title");
                BindLayout("boardSize", "Board Size (px)");
                BindLayout("boardScale", "Board Scale");
                BindLayout("suspectCardSize", "Suspect Card Size");
                BindLayout("clueCardSize", "Clue Card Size");
                BindLayout("bagCardSize", "Bag Card Size");
                BindLayout("defaultSuspectPosition", "Default Suspect Position");
                BindLayout("defaultCardPositions", "Default Card Positions");
                BindLayout("bagTraySize", "Bag Tray Size");
                BindLayout("finalSuspectSlotAnchoredPos", "Accusation Slot Position");
                BindLayout("finalSuspectSlotSize", "Accusation Slot Size");
                BindLayout("stickyNotes", "Sticky Notes");
                BindLayout("backgroundSprite", "Background Sprite (Authoring-Only)");
                BindLayout("pinLayoutNote", "Pin Layout Note (Authoring-Only)");
            }
            inspectorScroll.Add(layoutBox);

            // 3. Cross-Board Clue Visibility Overview (via ClueVisibilityService)
            BuildCrossBoardVisibilityPanel(activeCase, bd);
        }

        private void BuildCrossBoardVisibilityPanel(CaseDefinitionSO activeCase, BoardDefinitionData bd)
        {
            visibilityScroll.Add(new Label($"Cross-Board Clue Overview (Board {bd.boardIndex})")
            {
                style = { unityFontStyleAndWeight = FontStyle.Bold, fontSize = 13, marginBottom = 6 }
            });
            visibilityScroll.Add(new Label("Computed via ClueVisibilityService. Visibility never alters clue ownership or deduction correctness.")
            {
                style = { fontSize = 10, color = new Color(0.75f, 0.8f, 0.85f), whiteSpace = WhiteSpace.Normal, marginBottom = 8 }
            });

            var suspectMap = (activeCase.suspects ?? new List<SuspectDefinitionSO>())
                .Where(s => s != null && !string.IsNullOrEmpty(s.suspectId))
                .GroupBy(s => s.suspectId)
                .ToDictionary(g => g.Key, g => g.First());

            var owned = new List<ClueDefinitionSO>();
            var sharedVisible = new List<ClueDefinitionSO>();
            var hiddenOtherBoard = new List<ClueDefinitionSO>();
            var draftExcluded = new List<ClueDefinitionSO>();

            foreach (var clue in context.AllClues)
            {
                if (clue == null || clue.isSuspect) continue;
                if (clue.authoringStatus == AuthoringStatus.NeedsAuthoring)
                {
                    draftExcluded.Add(clue);
                    continue;
                }

                int ownerBoard = ClueVisibilityService.ResolveOwnerBoardIndex(clue, suspectMap);
                var effVis = ClueVisibilityService.ResolveEffectiveVisibility(clue, activeCase);

                if (ownerBoard == bd.boardIndex)
                    owned.Add(clue);
                else if (effVis == EffectiveClueVisibility.ShowOnAllSuspectBoards)
                    sharedVisible.Add(clue);
                else
                    hiddenOtherBoard.Add(clue);
            }

            void AddClueListCard(string header, List<ClueDefinitionSO> items, Color accent)
            {
                var card = CreateBox($"{header} ({items.Count})");
                card.style.borderLeftWidth = 3;
                card.style.borderLeftColor = accent;
                if (items.Count == 0)
                {
                    card.Add(new Label("None") { style = { fontSize = 10.5f, color = new Color(0.65f, 0.65f, 0.65f) } });
                }
                else
                {
                    foreach (var c in items.Take(20))
                    {
                        card.Add(new Label($"• {c.clueId} ({c.displayName}) [Owner: {c.assignedSuspectId}]")
                        {
                            style = { fontSize = 10.5f, whiteSpace = WhiteSpace.Normal }
                        });
                    }
                    if (items.Count > 20)
                        card.Add(new Label($"... and {items.Count - 20} more") { style = { fontSize = 10, color = new Color(0.7f, 0.7f, 0.7f) } });
                }
                visibilityScroll.Add(card);
            }

            if (!bd.startsUnlocked)
            {
                var lockWarn = CreateBox("Board Locked By Default");
                lockWarn.Add(new Label("This board starts locked; clues are inaccessible until its unlock conditions are satisfied.")
                {
                    style = { fontSize = 10.5f, color = new Color(1f, 0.8f, 0.4f), whiteSpace = WhiteSpace.Normal }
                });
                visibilityScroll.Add(lockWarn);
            }

            AddClueListCard("Owned Clues", owned, new Color(0.4f, 0.85f, 0.55f));
            AddClueListCard("Shared-Visible (Not Owned By This Board)", sharedVisible, new Color(0.45f, 0.75f, 1f));
            AddClueListCard("Hidden (Owned By Other Boards)", hiddenOtherBoard, new Color(0.55f, 0.55f, 0.58f));
            AddClueListCard("Excluded Draft Clues (NeedsAuthoring)", draftExcluded, new Color(0.95f, 0.7f, 0.3f));
        }

        private static VisualElement CreateBox(string title)
        {
            var box = new VisualElement();
            box.AddToClassList("id-card-box");
            box.Add(new Label(title) { style = { unityFontStyleAndWeight = FontStyle.Bold, marginBottom = 6, color = new Color(0.92f, 0.85f, 0.6f) } });
            return box;
        }
    }
}
