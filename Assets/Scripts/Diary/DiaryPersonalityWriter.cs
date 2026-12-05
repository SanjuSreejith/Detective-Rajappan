using UnityEngine;

public static class DiaryPersonalityWriter
{
    public static string WriteClueDiscovery(
        string clueName,
        string location,
        string description)
    {
        string opening = "Another piece of the puzzle.";

        if (!string.IsNullOrEmpty(location))
        {
            opening = $"Found at {location}. {opening}";
        }

        if (string.IsNullOrEmpty(description))
        {
            return $"{opening} {clueName} might be worth looking into.";
        }

        return $"{opening}\n\n{description}\n\n" +
               "I should keep this in mind. Something tells me " +
               "there is more to this than meets the eye.";
    }

    public static string WriteDeduction(
        string deductionNarrative)
    {
        if (string.IsNullOrWhiteSpace(deductionNarrative))
            return "These details seem to fit together. " +
                   "Still, I should examine the evidence carefully.";

        return deductionNarrative;
    }

    public static string WriteUncertainObservation(string observation)
    {
        return $"Interesting... {observation}\n\n" +
               "But I wouldn't call this proof just yet.";
    }

    public static string WriteFailedDeduction()
    {
        return "No. Something doesn't add up here. " +
               "I might be forcing the evidence to tell me " +
               "what I want to hear. Better look again.";
    }
}