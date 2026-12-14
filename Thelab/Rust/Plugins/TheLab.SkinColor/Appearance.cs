using System;
using System.Collections.Generic;

namespace TheLab.SkinColor
{
    internal static class Appearance
    {
        // Unturned sends these three arrays in parallel. Never change the original inventory.
        internal static void FilterSkins(ref int[] items, ref string[] tags, ref string[] properties,
                                         Func<int, bool> shouldHide)
        {
            if (items == null || items.Length == 0) return;
            var kept = new List<int>(items.Length);
            var keptTags = new List<string>(items.Length);
            var keptProperties = new List<string>(items.Length);
            for (int i = 0; i < items.Length; i++)
            {
                if (shouldHide(items[i])) continue;
                kept.Add(items[i]);
                keptTags.Add(At(tags, i));
                keptProperties.Add(At(properties, i));
            }
            items = kept.ToArray();
            tags = keptTags.ToArray();
            properties = keptProperties.ToArray();
        }

        private static string At(string[] values, int index)
        {
            return values != null && index < values.Length ? values[index] ?? "" : "";
        }
    }
}
