namespace InvestigationDesigner.Runtime
{
    public enum ClueCategory
    {
        MainClue = 0, // MC
        Clue = 1,     // C
        Useless = 2,  // UC
        Suspect = 3   // Suspect portrait
    }

    public enum AuthoringStatus
    {
        Complete = 0,
        NeedsAuthoring = 1
    }

    public enum CaseVisibilityPolicy
    {
        AssignedSuspectOnly = 0,
        ShowAllByDefault = 1
    }

    public enum ClueVisibilityOverride
    {
        UseCaseDefault = 0,
        AssignedSuspectOnly = 1,
        ShowOnAllSuspectBoards = 2
    }

    public enum DialoguePlaybackMode
    {
        Random = 0,
        Sequential = 1,
        ShuffleBag = 2,
        RandomNoImmediateRepeat = 3,
        WeightedRandom = 4,
        FixedSequence = 5
    }

    public enum DialogueArraySelectionPolicy
    {
        AlwaysRepeatSame = 0,
        PlayOnce = 1,
        MoveToNext = 2,
        RandomSelect = 3,
        ByMistakeThreshold = 4,
        BySuspect = 5,
        ByInvestigationStage = 6,
        ByCondition = 7
    }

    public enum DialogueResetPolicy
    {
        OnSuspectSwitch = 0,
        OnCaseSwitch = 1,
        OnBoardReopen = 2,
        WhenAllLinesPlayed = 3,
        Never = 4,
        PreserveAcrossSessions = 5
    }

    public enum DialogueTriggerType
    {
        CorrectConnection = 0,
        FirstMistake = 1,
        RepeatedMistakes = 2,
        Frustration = 3,
        RepeatedSamePair = 4,
        NewClueDiscovery = 5,
        NewDeductionDiscovery = 6,
        SuspectSwitch = 7,
        IdleInvestigation = 8,
        BoardOpen = 9,
        BoardClose = 10,
        SpecialCondition = 11,
        IncorrectConnection = 12,
        StrongFrustration = 13,
        InvestigationStageChanged = 14,
        SuspectUnlocked = 15,
        ConnectionRemoved = 16
    }

    public enum DialoguePriorityLevel
    {
        CriticalStory = 0,
        DeductionCompletion = 1,
        CorrectConnection = 2,
        MistakeReaction = 3,
        Idle = 4
    }

    public enum MistakeScope
    {
        Global = 0,
        PerSuspectBoard = 1,
        PerSuspectId = 2,
        IndependentGlobalAndPerSuspect = 3
    }

    public enum MistakeCountingBehavior
    {
        CountAllAttempts = 0,
        IgnoreRepeatedSamePair = 1,
        CountRepeatedAfterCooldown = 2
    }

    public enum DialogueRepeatPolicy
    {
        RepeatIndefinitely = 0,
        PlayOncePerCase = 1,
        PlayOncePerSuspect = 2,
        PlayOncePerBoardSession = 3,
        PlayOncePerInvestigationSession = 4,
        PlayOnceUntilReset = 5,
        ManualResetOnly = 6
    }

    public enum DialogueInterruptionPolicy
    {
        NeverInterrupt = 0,
        InterruptIfHigherPriority = 1,
        AlwaysQueue = 2,
        ReplaceSameGroup = 3,
        DiscardIfSameGroupActive = 4
    }

    public enum DialoguePlaybackState
    {
        Idle = 0,
        Playing = 1,
        PausedByStory = 2,
        Cancelled = 3
    }

    public enum InvestigationNodeType
    {
        Clue = 0,
        Suspect = 1,
        Connection = 2,
        Deduction = 3,
        Condition = 4,
        Dialogue = 5,
        Event = 6,
        Progression = 7
    }

    public enum ConditionLogicMode
    {
        All = 0,
        Any = 1
    }

    public enum StageTransitionMode
    {
        Automatic = 0,
        Manual = 1
    }
}
