using System;
using System.Collections.Generic;

public enum DiaryEntryType
{
    ClueDiscovery,
    SystemDeduction,
    InvestigationReflection,
    Accusation,
    CaseMilestone
}

[Serializable]
public class DiaryEntry
{
    public string entryId;
    public string eventKey;
    public DiaryEntryType entryType;

    public string title;
    public string bodyText;

    public string timestamp;
    public long order;

    public List<string> linkedClueIds = new List<string>();
    public string linkedSuspectId;

    public bool isImportant;
}

[Serializable]
public class DiarySaveData
{
    public List<DiaryEntry> entries = new List<DiaryEntry>();
}