using System.Collections.Generic;
using System.Linq;
using InvestigationDesigner.Editor;
using InvestigationDesigner.Runtime;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace InvestigationDesigner.Tests.Editor
{
    /// <summary>
    /// Phase 9 EditMode tests covering Case Designer, Safe Case Duplication, Board Designer,
    /// Suspect Unlock Service, Investigation Progression Service, Victory Evaluation Service,
    /// Centralized CaseDefinitionValidator, UI Window sections, and PlayerPrefs safety.
    /// </summary>
    public class Phase9CaseBoardProgressionTests
    {
        private const string TempFolder = "Assets/InvestigationDesigner/Tests/_TempPhase9";
        private readonly List<Object> tempObjects = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in tempObjects)
            {
                if (obj != null) Object.DestroyImmediate(obj);
            }
            tempObjects.Clear();

            if (AssetDatabase.IsValidFolder(TempFolder))
            {
                AssetDatabase.DeleteAsset(TempFolder);
                AssetDatabase.Refresh();
            }
        }

        private T Track<T>(T obj) where T : Object
        {
            tempObjects.Add(obj);
            return obj;
        }

        // 1, 2, 3. Create case, duplicate safely without corrupting source, preserve shared references
        [Test]
        public void CaseDesigner_CreateAndSafeDuplicate_ClonesOwnedAssetsAndPreservesSharedRefs()
        {
            var ctx = new InvestigationDesignerDataContext();
            ctx.Refresh();

            var created = ctx.CreateBlankCase(TempFolder);
            Assert.IsNotNull(created);
            Assert.IsNotNull(created.progression);
            Assert.IsNotNull(created.boardLayout);

            var sharedClue = Track(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            sharedClue.clueId = "SHARED_CLUE_9";
            created.clues.Add(sharedClue);

            var dup = ctx.DuplicateCaseSafely(created, TempFolder);
            Assert.IsNotNull(dup);
            Assert.AreNotEqual(created.caseId, dup.caseId);

            // Owned mutable assets are distinct instances
            Assert.AreNotSame(created.progression, dup.progression);
            Assert.AreNotSame(created.boardLayout, dup.boardLayout);

            // Intentional shared references are preserved
            Assert.AreEqual(1, dup.clues.Count);
            Assert.AreSame(sharedClue, dup.clues[0]);

            // Editing duplicate progression does not corrupt source progression
            dup.progression.culpritSuspectId = "OtherSuspect";
            Assert.AreNotEqual("OtherSuspect", created.progression.culpritSuspectId);
        }

        // 4 & 5. Detect duplicate case IDs & missing dependencies
        [Test]
        public void Validator_DetectsDuplicateCaseIdsAndMissingDependencies()
        {
            var c1 = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c1.caseId = "dup_case";
            var c2 = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c2.caseId = "dup_case";

            var issues = CaseDefinitionValidator.ValidateCase(c1, new[] { c1, c2 });
            Assert.IsTrue(issues.Any(i => i.code == "DUPLICATE_CASE_ID" && i.severity == CaseValidationSeverity.Error));
            Assert.IsTrue(issues.Any(i => i.code == "MISSING_PROGRESSION"));
            Assert.IsTrue(issues.Any(i => i.code == "MISSING_BOARD_LAYOUT"));
        }

        // 6, 7, 8. Preserve board indices 0-3, detect duplicate board indices & suspect/board mismatch
        [Test]
        public void Validator_PreservesLegacyBoards0To3_AndDetectsDuplicateOrMismatchedBoards()
        {
            var caseDef = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            caseDef.caseId = "board_val_case";
            caseDef.progression = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            caseDef.boardLayout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());

            var s0 = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s0.suspectId = "Sus0";
            s0.boardIndex = 0;

            var sDup = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            sDup.suspectId = "SusDup";
            sDup.boardIndex = 0; // Duplicate board index 0

            caseDef.suspects.Add(s0);
            caseDef.suspects.Add(sDup);
            caseDef.boardDefinitions.Add(new BoardDefinitionData
            {
                boardIndex = 2, // Mismatch with s0.boardIndex = 0
                assignedSuspectId = "Sus0"
            });

            var issues = CaseDefinitionValidator.ValidateCase(caseDef);
            Assert.IsTrue(issues.Any(i => i.code == "DUPLICATE_BOARD_INDEX"));
            Assert.IsTrue(issues.Any(i => i.code == "SUSPECT_BOARD_INDEX_MISMATCH"));
        }

        // 9, 10, 11. Shared visibility via ClueVisibilityService, strict ownership, locked boards
        [Test]
        public void BoardClueVisibility_PreservesOwnershipAndRespectsLockedBoards()
        {
            var caseDef = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            caseDef.defaultVisibilityPolicy = CaseVisibilityPolicy.AssignedSuspectOnly;

            var s0 = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s0.suspectId = "S0";
            s0.boardIndex = 0;
            s0.startsUnlocked = true;

            var sLocked = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            sLocked.suspectId = "S3";
            sLocked.boardIndex = 3;
            sLocked.startsUnlocked = false;

            var clueShared = Track(ScriptableObject.CreateInstance<ClueDefinitionSO>());
            clueShared.clueId = "C_SHARED";
            clueShared.assignedSuspectId = "S0";
            clueShared.assignedBoardIndex = 0;
            clueShared.visibilityOverride = ClueVisibilityOverride.ShowOnAllSuspectBoards;
            clueShared.authoringStatus = AuthoringStatus.Complete;

            caseDef.suspects.AddRange(new[] { s0, sLocked });
            caseDef.clues.Add(clueShared);

            var adapter = new InvestigationRuntimeAdapter();
            Assert.IsTrue(adapter.Initialize(caseDef, emitConsoleLogs: false));

            // Strict ownership stays board 0
            Assert.IsTrue(adapter.IsClueOwnedByBoard("C_SHARED", 0));
            Assert.IsFalse(adapter.IsClueOwnedByBoard("C_SHARED", 1));

            // Locked board 3 blocks eligibility until unlocked
            Assert.IsFalse(adapter.IsClueEligibleForBoard("C_SHARED", 3, isFourthBoardUnlocked: false));
            Assert.IsTrue(adapter.IsClueEligibleForBoard("C_SHARED", 3, isFourthBoardUnlocked: true));
        }

        // 12, 13, 14, 15, 16, 17. Suspect unlock conditions (clue, deduction, All, Any, manual, 4th suspect legacy compat)
        [Test]
        public void SuspectUnlockService_SupportsAllAnyClueDeductionManualAndLegacy4thBoard()
        {
            // All-condition logic: Clue + Deduction
            var suspAll = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            suspAll.suspectId = "S_ALL";
            suspAll.startsUnlocked = false;
            suspAll.unlockLogicMode = ConditionLogicMode.All;
            suspAll.unlockConditions = new List<DialogueCondition>
            {
                new DialogueCondition { conditionType = "ClueDiscovered", targetId = "C1" },
                new DialogueCondition { conditionType = "DeductionCompleted", targetId = "D1" }
            };

            var ctxPartial = new SuspectUnlockContext
            {
                discoveredClueIds = new HashSet<string> { "C1" },
                solvedDeductionIds = new HashSet<string>()
            };
            Assert.IsFalse(SuspectUnlockService.IsSuspectUnlocked(suspAll, ctxPartial));

            ctxPartial.solvedDeductionIds.Add("D1");
            Assert.IsTrue(SuspectUnlockService.IsSuspectUnlocked(suspAll, ctxPartial));

            // Any-condition logic
            var suspAny = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            suspAny.suspectId = "S_ANY";
            suspAny.startsUnlocked = false;
            suspAny.unlockLogicMode = ConditionLogicMode.Any;
            suspAny.unlockConditions = new List<DialogueCondition>
            {
                new DialogueCondition { conditionType = "ClueDiscovered", targetId = "C_MISSING" },
                new DialogueCondition { conditionType = "DeductionCompleted", targetId = "D1" }
            };
            Assert.IsTrue(SuspectUnlockService.IsSuspectUnlocked(suspAny, ctxPartial));

            // Manual unlock
            var suspManual = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            suspManual.suspectId = "S_MAN";
            suspManual.startsUnlocked = false;
            suspManual.manualUnlockAllowed = true;
            Assert.IsTrue(SuspectUnlockService.IsSuspectUnlocked(suspManual, new SuspectUnlockContext
            {
                manuallyUnlockedSuspectIds = new HashSet<string> { "S_MAN" }
            }));

            // Legacy 4th suspect backward-compatible threshold check
            var susp4 = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            susp4.suspectId = "YoungestSonPhoto";
            susp4.startsUnlocked = false;
            susp4.unlockThresholdPercent = 60f;
            susp4.prerequisiteBoardIndices = new List<int> { 0, 1, 2 };
            Assert.IsFalse(SuspectUnlockService.IsSuspectUnlocked(susp4, new SuspectUnlockContext
            {
                getBoardCorrectnessPercent = b => b == 0 ? 50f : 80f
            }));
            Assert.IsTrue(SuspectUnlockService.IsSuspectUnlocked(susp4, new SuspectUnlockContext
            {
                getBoardCorrectnessPercent = _ => 60f
            }));
        }

        // 18, 19, 20, 21, 22, 23, 26. Progression stage entry, completion, auto/manual transitions, All/Any, history
        [Test]
        public void ProgressionService_EvaluatesEntryCompletionAutoManualAndHistory()
        {
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.stages = new List<InvestigationStageData>
            {
                new InvestigationStageData
                {
                    stageId = "st_1",
                    stageTitle = "Collect Clues",
                    orderIndex = 0,
                    enabled = true,
                    transitionMode = StageTransitionMode.Automatic,
                    conditionLogicMode = ConditionLogicMode.All,
                    requiredClueIds = new List<string> { "B_MC-1" },
                    nextStageIds = new List<string> { "st_2" }
                },
                new InvestigationStageData
                {
                    stageId = "st_2",
                    stageTitle = "Accusation",
                    orderIndex = 1,
                    enabled = true,
                    transitionMode = StageTransitionMode.Manual,
                    conditionLogicMode = ConditionLogicMode.Any,
                    entryConditions = new List<DialogueCondition>
                    {
                        new DialogueCondition { conditionType = "ClueDiscovered", targetId = "B_MC-1" }
                    },
                    nextStageIds = new List<string> { "st_3" }
                },
                new InvestigationStageData
                {
                    stageId = "st_3",
                    stageTitle = "Resolution",
                    orderIndex = 2,
                    enabled = true,
                    transitionMode = StageTransitionMode.Manual
                }
            };

            var svc = new InvestigationProgressionService(prog);
            Assert.AreEqual("st_1", svc.CurrentStageId);

            var ctx = new SuspectUnlockContext { discoveredClueIds = new HashSet<string>() };
            Assert.IsFalse(svc.TryEvaluateAutomaticTransition(ctx, out _));

            ctx.discoveredClueIds.Add("B_MC-1");
            Assert.IsTrue(svc.TryEvaluateAutomaticTransition(ctx, out string nextId));
            Assert.AreEqual("st_2", nextId);
            Assert.AreEqual(1, svc.TransitionHistory.Count);

            // Manual transition from st_2 -> st_3
            Assert.IsTrue(svc.TryManualTransition("st_3", ctx, out _));
            Assert.AreEqual("st_3", svc.CurrentStageId);
            Assert.AreEqual(2, svc.TransitionHistory.Count);

            // Loop back to st_1 prevented
            Assert.IsFalse(svc.TryManualTransition("st_1", ctx, out string loopErr));
            Assert.AreEqual("STAGE_LOOP_PREVENTED", loopErr);
        }

        // 24 & 25. Circular stage transition & unreachable stage detection
        [Test]
        public void Validator_DetectsCircularAndUnreachableStages()
        {
            var caseDef = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            caseDef.caseId = "stage_diag_case";
            caseDef.boardLayout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.stages = new List<InvestigationStageData>
            {
                new InvestigationStageData { stageId = "A", orderIndex = 0, enabled = true, nextStageIds = new List<string> { "B" } },
                new InvestigationStageData { stageId = "B", orderIndex = 1, enabled = true, nextStageIds = new List<string> { "A" } },
                new InvestigationStageData { stageId = "ORPHAN", orderIndex = 2, enabled = true }
            };
            caseDef.progression = prog;

            var issues = CaseDefinitionValidator.ValidateCase(caseDef);
            Assert.IsTrue(issues.Any(i => i.code == "CIRCULAR_STAGE_TRANSITION"));
            Assert.IsTrue(issues.Any(i => i.code == "UNREACHABLE_STAGE"));
        }

        // 27, 28, 29, 30, 31, 32, 33, 34. Victory evaluation across all 3 modes + legacy fallback
        [Test]
        public void VictoryEvaluationService_HandlesAll3ModesAccusationDuplicateGuardAndLegacyFallback()
        {
            var caseDef = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            caseDef.progression = prog;

            var d1 = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            d1.deductionId = "d1";
            d1.requiredForVictory = true;
            var d2 = Track(ScriptableObject.CreateInstance<DeductionRuleSO>());
            d2.deductionId = "d2";
            d2.requiredForVictory = false;
            caseDef.deductions.AddRange(new[] { d1, d2 });

            prog.culpritSuspectId = "CulpritPhoto";
            prog.requireTargetSuspectAccused = true;

            // Mode 1: MinimumDeductionCount
            prog.victoryMode = VictoryRuleMode.MinimumDeductionCount;
            prog.requiredDeductionsForVictory = 2;
            prog.useMinimumDeductionCount = true;
            var solved = new HashSet<string> { "d1", "d2" };

            Assert.IsFalse(VictoryEvaluationService.Evaluate(caseDef, solved, "WrongSuspect").isVictoryAchieved);
            Assert.IsTrue(VictoryEvaluationService.Evaluate(caseDef, solved, "CulpritPhoto").isVictoryAchieved);
            Assert.IsFalse(VictoryEvaluationService.Evaluate(caseDef, solved, "CulpritPhoto", alreadyTriggered: true).isVictoryAchieved);

            // Mode 2: AllRequiredDeductions (only d1 is requiredForVictory=true)
            prog.victoryMode = VictoryRuleMode.AllRequiredDeductions;
            Assert.IsTrue(VictoryEvaluationService.Evaluate(caseDef, new HashSet<string> { "d1" }, "CulpritPhoto").isVictoryAchieved);
            Assert.IsFalse(VictoryEvaluationService.Evaluate(caseDef, new HashSet<string> { "d2" }, "CulpritPhoto").isVictoryAchieved);

            // Mode 3: SpecificRequiredDeductionIds
            prog.victoryMode = VictoryRuleMode.SpecificRequiredDeductionIds;
            prog.requiredDeductionIds = new List<string> { "d2" };
            Assert.IsTrue(VictoryEvaluationService.Evaluate(caseDef, new HashSet<string> { "d2" }, "CulpritPhoto").isVictoryAchieved);
            prog.requiredDeductionIds.Clear();
            Assert.IsFalse(VictoryEvaluationService.Evaluate(caseDef, solved, "CulpritPhoto").isVictoryAchieved);

            // Legacy fallback when CaseDefinitionSO or progression is null: exact == 10 && YoungestSonPhoto
            var ten = new HashSet<string>();
            for (int i = 0; i < 10; i++) ten.Add($"k{i}");
            var legOk = VictoryEvaluationService.Evaluate(null, ten, "YoungestSonPhoto");
            Assert.IsTrue(legOk.isVictoryAchieved);
            Assert.IsTrue(legOk.usedLegacyFallback);

            ten.Add("k10"); // 11 != 10 in legacy mode
            Assert.IsFalse(VictoryEvaluationService.Evaluate(null, ten, "YoungestSonPhoto").isVictoryAchieved);
        }

        // UI sections open cleanly without errors
        [Test]
        public void Window_SwitchesToCasesBoardProgressionAndValidatorSections_WithoutErrors()
        {
            var wnd = EditorWindow.GetWindow<InvestigationDesignerWindow>();
            try
            {
                wnd.SwitchSection("Cases");
                wnd.SwitchSection("Board Designer");
                wnd.SwitchSection("Progression");
                wnd.SwitchSection("Validator");
                Assert.NotNull(wnd.rootVisualElement);
            }
            finally
            {
                wnd.Close();
            }
        }

        [Test]
        public void BoardLayoutConfig_ResetToDefaults_RestoresLegacyDimensions()
        {
            var layout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());
            layout.boardSize = new Vector2(100f, 100f);
            layout.boardScale = 0.5f;
            layout.ResetToDefaults();

            Assert.AreEqual(new Vector2(900f, 500f), layout.boardSize);
            Assert.AreEqual(1.2837f, layout.boardScale, 0.0001f);
        }

        [Test]
        public void Validator_FlagsMissingCaseIdAndNullSuspectEntry()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = "";
            c.suspects.Add(null);

            var issues = CaseDefinitionValidator.ValidateCase(c);
            Assert.IsTrue(issues.Any(i => i.code == "MISSING_CASE_ID" && i.severity == CaseValidationSeverity.Error));
            Assert.IsTrue(issues.Any(i => i.code == "NULL_SUSPECT_REF" && i.severity == CaseValidationSeverity.Warning));
        }

        [Test]
        public void Validator_FlagsDuplicateBoardDefinitionsAndUnknownBoardSuspect()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = "board_dup";
            c.progression = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            c.boardLayout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());
            c.boardDefinitions.Add(new BoardDefinitionData { boardIndex = 0, assignedSuspectId = "Ghost" });
            c.boardDefinitions.Add(new BoardDefinitionData { boardIndex = 0, assignedSuspectId = "" });

            var issues = CaseDefinitionValidator.ValidateCase(c);
            Assert.IsTrue(issues.Any(i => i.code == "DUPLICATE_BOARD_DEF_INDEX"));
            Assert.IsTrue(issues.Any(i => i.code == "UNKNOWN_BOARD_SUSPECT"));
            Assert.IsTrue(issues.Any(i => i.code == "MISSING_BOARD_SUSPECT"));
        }

        [Test]
        public void Validator_FlagsMissingBoardLayoutOnBoardDefinition()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = "no_layout";
            c.progression = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            c.boardLayout = null;
            c.boardDefinitions.Add(new BoardDefinitionData { boardIndex = 0, layoutOverride = null });

            var issues = CaseDefinitionValidator.ValidateCase(c);
            Assert.IsTrue(issues.Any(i => i.code == "MISSING_BOARD_LAYOUT_REF"));
        }

        [Test]
        public void Validator_FlagsAuthoringOnlyBackgroundSpriteCompatibilityNote()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = "bg_note";
            c.progression = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            var layout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());
            layout.backgroundSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), Vector2.zero);
            Track(layout.backgroundSprite);
            c.boardLayout = layout;

            var issues = CaseDefinitionValidator.ValidateCase(c);
            Assert.IsTrue(issues.Any(i => i.code == "AUTHORING_ONLY_BOARD_BG" && i.category == "RuntimeCompatibility"));
        }

        [Test]
        public void Validator_FlagsDialogueSuspectMismatchEmptyGroupAndBadIdleRef()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = "dlg_val";
            c.progression = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            c.boardLayout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());

            var g = Track(ScriptableObject.CreateInstance<DialogueGroupSO>());
            g.groupId = "empty_bad";
            g.associatedSuspectId = "MissingSuspect";
            g.enabled = true;
            c.dialogueGroups.Add(g);

            c.idleDialogueConfig.enabled = true;
            c.idleDialogueConfig.defaultIdleGroupId = "nonexistent_idle";

            var issues = CaseDefinitionValidator.ValidateCase(c);
            Assert.IsTrue(issues.Any(i => i.code == "INVALID_DIALOGUE_SUSPECT"));
            Assert.IsTrue(issues.Any(i => i.code == "EMPTY_ENABLED_DIALOGUE_GROUP"));
            Assert.IsTrue(issues.Any(i => i.code == "INVALID_IDLE_GROUP_REF"));
        }

        [Test]
        public void Validator_FlagsUnknownVictoryDeductionIdAndInvalidFinalStage()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            c.caseId = "vic_val";
            c.boardLayout = Track(ScriptableObject.CreateInstance<BoardLayoutConfigSO>());
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.victoryMode = VictoryRuleMode.SpecificRequiredDeductionIds;
            prog.requiredDeductionIds = new List<string> { "missing_ded" };
            prog.finalStageId = "missing_stage";
            prog.stages.Add(new InvestigationStageData { stageId = "st_1", enabled = true });
            c.progression = prog;

            var issues = CaseDefinitionValidator.ValidateCase(c);
            Assert.IsTrue(issues.Any(i => i.code == "UNKNOWN_VICTORY_DEDUCTION"));
            Assert.IsTrue(issues.Any(i => i.code == "INVALID_FINAL_STAGE"));
        }

        [Test]
        public void SuspectUnlockService_EvaluatesStageEventSuspectAndDependencies()
        {
            var s = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s.suspectId = "TargetS";
            s.startsUnlocked = false;
            s.unlockDependencies = new List<string> { "PrereqS" };
            s.unlockLogicMode = ConditionLogicMode.All;
            s.unlockConditions = new List<DialogueCondition>
            {
                new DialogueCondition { conditionType = "InvestigationStageReached", targetId = "stage_2" },
                new DialogueCondition { conditionType = "EventOccurred", targetId = "evt_reveal" }
            };

            var ctx = new SuspectUnlockContext
            {
                unlockedSuspectIds = new HashSet<string>(),
                occurredEventIds = new HashSet<string> { "evt_reveal" },
                currentStageId = "stage_2"
            };
            Assert.IsFalse(SuspectUnlockService.IsSuspectUnlocked(s, ctx));

            ctx.unlockedSuspectIds.Add("PrereqS");
            Assert.IsTrue(SuspectUnlockService.IsSuspectUnlocked(s, ctx));
        }

        [Test]
        public void ProgressionService_SupportsMinimumSolvedDeductionsAndUnlocksSuspectsOnEntry()
        {
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.stages = new List<InvestigationStageData>
            {
                new InvestigationStageData
                {
                    stageId = "s1",
                    orderIndex = 0,
                    enabled = true,
                    minimumSolvedDeductions = 2,
                    transitionMode = StageTransitionMode.Automatic,
                    nextStageIds = new List<string> { "s2" }
                },
                new InvestigationStageData
                {
                    stageId = "s2",
                    orderIndex = 1,
                    enabled = true,
                    unlockedSuspectIds = new List<string> { "YoungestSonPhoto" }
                }
            };

            var svc = new InvestigationProgressionService(prog);
            var ctx = new SuspectUnlockContext
            {
                solvedDeductionIds = new HashSet<string> { "d1" },
                unlockedSuspectIds = new HashSet<string>()
            };
            Assert.IsFalse(svc.TryEvaluateAutomaticTransition(ctx, out _));

            ctx.solvedDeductionIds.Add("d2");
            Assert.IsTrue(svc.TryEvaluateAutomaticTransition(ctx, out string toId));
            Assert.AreEqual("s2", toId);
            Assert.IsTrue(ctx.unlockedSuspectIds.Contains("YoungestSonPhoto"));
        }

        [Test]
        public void ProgressionService_AnyConditionMode_AdvancesWhenSingleRequirementMet()
        {
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.stages = new List<InvestigationStageData>
            {
                new InvestigationStageData
                {
                    stageId = "s1",
                    orderIndex = 0,
                    enabled = true,
                    conditionLogicMode = ConditionLogicMode.Any,
                    requiredClueIds = new List<string> { "C_A", "C_B" },
                    transitionMode = StageTransitionMode.Automatic,
                    nextStageIds = new List<string> { "s2" }
                },
                new InvestigationStageData { stageId = "s2", orderIndex = 1, enabled = true }
            };

            var svc = new InvestigationProgressionService(prog);
            var ctx = new SuspectUnlockContext { discoveredClueIds = new HashSet<string> { "C_B" } };
            Assert.IsTrue(svc.TryEvaluateAutomaticTransition(ctx, out string nextId));
            Assert.AreEqual("s2", nextId);
        }

        [Test]
        public void VictoryEvaluationService_SupportsOptionalAccusationExactCountAndFinalStageGate()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.requireTargetSuspectAccused = false;
            prog.victoryMode = VictoryRuleMode.MinimumDeductionCount;
            prog.requiredDeductionsForVictory = 2;
            prog.useMinimumDeductionCount = false; // Exact == 2
            prog.finalStageId = "final_st";
            c.progression = prog;

            var solved = new HashSet<string> { "d1", "d2" };
            // Wrong stage fails
            var wrongStage = VictoryEvaluationService.Evaluate(c, solved, "", currentStageId: "early_st");
            Assert.IsFalse(wrongStage.isVictoryAchieved);
            Assert.IsTrue(wrongStage.failureReason.StartsWith("FINAL_STAGE_NOT_REACHED"));

            // Exact count + right stage succeeds even without accusation when requireTargetSuspectAccused=false
            Assert.IsTrue(VictoryEvaluationService.Evaluate(c, solved, "", currentStageId: "final_st").isVictoryAchieved);

            // 3 != 2 fails when useMinimumDeductionCount=false
            solved.Add("d3");
            Assert.IsFalse(VictoryEvaluationService.Evaluate(c, solved, "", currentStageId: "final_st").isVictoryAchieved);
        }

        [Test]
        public void VictoryEvaluationService_AllRequiredDeductions_FailsWhenNoRequiredRulesExist()
        {
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            var prog = Track(ScriptableObject.CreateInstance<InvestigationProgressionSO>());
            prog.victoryMode = VictoryRuleMode.AllRequiredDeductions;
            prog.requireTargetSuspectAccused = false;
            c.progression = prog;

            var res = VictoryEvaluationService.Evaluate(c, new HashSet<string> { "d1" }, "");
            Assert.IsFalse(res.isVictoryAchieved);
            Assert.AreEqual("NO_REQUIRED_DEDUCTIONS_DEFINED", res.failureReason);
        }

        [Test]
        public void DataContext_EnsureBoardDefinitionsFromSuspects_PreservesIndices()
        {
            var ctx = new InvestigationDesignerDataContext();
            var c = Track(ScriptableObject.CreateInstance<CaseDefinitionSO>());
            var s0 = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s0.suspectId = "EldestSonPhoto";
            s0.boardIndex = 0;
            var s3 = Track(ScriptableObject.CreateInstance<SuspectDefinitionSO>());
            s3.suspectId = "YoungestSonPhoto";
            s3.boardIndex = 3;
            s3.startsUnlocked = false;
            c.suspects.AddRange(new[] { s0, s3 });

            ctx.EnsureBoardDefinitionsFromSuspects(c);
            Assert.AreEqual(2, c.boardDefinitions.Count);
            Assert.AreEqual(0, c.boardDefinitions[0].boardIndex);
            Assert.AreEqual(3, c.boardDefinitions[1].boardIndex);
            Assert.IsFalse(c.boardDefinitions[1].startsUnlocked);
        }
    }
}
