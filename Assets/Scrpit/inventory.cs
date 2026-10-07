using System.Collections.Generic;

public static class InventoryManager
{
    private static Dictionary<string, int> itemCounts = new Dictionary<string, int>();

    public static void AddItem(string tag)
    {
        if (itemCounts.ContainsKey(tag))
            itemCounts[tag]++;
        else
            itemCounts[tag] = 1;
    }

    public static int GetCount(string tag)
    {
        return itemCounts.ContainsKey(tag) ? itemCounts[tag] : 0;
    }

    // Optional: remove an item (if you ever drop)
    public static void RemoveItem(string tag)
    {
        if (itemCounts.ContainsKey(tag) && itemCounts[tag] > 0)
            itemCounts[tag]--;
    }

    // Reset all counts
    public static void ResetInventory()
    {
        itemCounts.Clear();
    }
}