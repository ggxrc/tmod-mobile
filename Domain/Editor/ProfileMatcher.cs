#nullable enable
using System;
using System.Collections.Generic;

namespace tModMobile.Domain.Editor;

public static class ProfileMatcher
{
    public static int SelectBestProfileIndex(
        IReadOnlyList<LayoutProfile> profiles,
        IReadOnlyCollection<string>? activeMods,
        int currentIndex)
    {
        if (profiles == null || profiles.Count == 0)
            return 0;

        int safeCurrent = currentIndex >= 0 && currentIndex < profiles.Count ? currentIndex : 0;

        var activeSet = new HashSet<string>(StringComparer.Ordinal);
        if (activeMods != null)
        {
            foreach (string? mod in activeMods)
            {
                if (!string.IsNullOrWhiteSpace(mod))
                    activeSet.Add(mod.Trim());
            }
        }

        int exactMatchIndex = -1;
        int bestSubsetIndex = -1;
        int bestSubsetCount = -1;
        int firstGlobalIndex = -1;

        for (int i = 0; i < profiles.Count; i++)
        {
            LayoutProfile profile = profiles[i];
            if (profile.Scope == ProfileScope.Global)
            {
                if (firstGlobalIndex < 0)
                    firstGlobalIndex = i;
                continue;
            }

            List<string> linked = LayoutProfileStore.NormalizeLinkedMods(profile.LinkedMods);
            if (linked.Count == 0)
            {
                if (firstGlobalIndex < 0)
                    firstGlobalIndex = i;
                continue;
            }

            bool allActive = true;
            for (int j = 0; j < linked.Count; j++)
            {
                if (!activeSet.Contains(linked[j]))
                {
                    allActive = false;
                    break;
                }
            }

            if (!allActive)
                continue;

            if (linked.Count == activeSet.Count)
            {
                if (exactMatchIndex < 0 || i == safeCurrent)
                    exactMatchIndex = i;
            }
            else if (linked.Count > bestSubsetCount || (linked.Count == bestSubsetCount && i == safeCurrent))
            {
                bestSubsetCount = linked.Count;
                bestSubsetIndex = i;
            }
        }

        if (exactMatchIndex >= 0)
            return exactMatchIndex;

        if (bestSubsetIndex >= 0)
            return bestSubsetIndex;

        if (profiles[safeCurrent].Scope == ProfileScope.Global)
            return safeCurrent;

        if (firstGlobalIndex >= 0)
            return firstGlobalIndex;

        return 0;
    }

    public static bool IsButtonModActive(string? modName, IReadOnlySet<string>? activeMods)
    {
        if (activeMods == null)
            return true;

        if (string.IsNullOrWhiteSpace(modName) || string.Equals(modName.Trim(), "Vanilla", StringComparison.Ordinal))
            return true;

        return activeMods.Contains(modName.Trim());
    }
}
