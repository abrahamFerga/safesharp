namespace SafeSharp.Library;

/// <summary>
/// Searches for a string in a string with the two-way algorithm of Maxime Crochemore and Dominique Perrin (1991), written for this
/// project from its description. The time grows with the sum of both lengths, and it needs no array.
/// <para>
/// The value is cut into two parts where a repetition around the cut is as long as the period of the value. The right part is compared
/// from left to right and then the left part from right to left. If a character of the right part differs, no match can start before it
/// is behind the cut. If one of the left part differs, the value can move by its whole period.
/// </para>
/// </summary>
internal static class TwoWay
{
    /// <summary>
    /// The first position of a value that is not empty in a part of a text, or the last one, or -1. Without case, a pair of surrogates
    /// is one character, but only if the match has both halves. So a value that starts with the second half of a pair matches that half
    /// as it is, whatever is before it. This character is not part of the search and only checked for each match of the others.
    /// </summary>
    public static int Find(string text, int start, int count, string value, bool ignoresCase, bool isLast)
    {
        int skipped = ignoresCase && value.Length > 1 && IsLowSurrogate(value[0]) ? 1 : 0;
        int length = value.Length - skipped;
        int first = start + skipped;
        int last = start + count - length; // Of the positions where the others can start.
        if (last < first)
        {
            return -1;
        }

        // The last match is the first one from the end. Character i is at the base plus i times the step.
        int step = isLast ? -1 : 1;
        int valueBase = isLast ? value.Length - 1 : skipped;
        int cut = Cut(value, valueBase, step, length, ignoresCase, out int period);
        bool repeats = AreEqual(value, valueBase, valueBase + step * period, step, cut, ignoresCase);
        if (!repeats)
        {
            period = (cut > length - cut ? cut : length - cut) + 1; // Less than the period of the value, or the same.
        }

        int known = 0; // So many characters at the start are the same, because the value moved by its period.
        int moved = 0;
        while (moved <= last - first)
        {
            int textBase = isLast ? last + length - 1 - moved : first + moved;
            int right = cut > known ? cut : known;
            while (right < length && At(value, valueBase + step * right, ignoresCase) == At(text, textBase + step * right, ignoresCase))
            {
                right++;
            }

            if (right < length)
            {
                moved += right - cut + 1;
                known = 0;
                continue;
            }

            int left = cut;
            while (left > known && At(value, valueBase + step * (left - 1), ignoresCase) == At(text, textBase + step * (left - 1), ignoresCase))
            {
                left--;
            }

            if (left <= known)
            {
                int position = isLast ? last - moved : first + moved;
                if (skipped == 0 || text[position - 1] == value[0])
                {
                    return position - skipped;
                }
            }

            moved += period;
            known = repeats ? length - period : 0;
        }

        return -1;
    }

    /// <summary>
    /// Where to cut the value: before the later one of the largest suffixes for both orders of the characters. The period is that of this
    /// suffix, and that of the whole value if the part before the cut repeats with it.
    /// </summary>
    private static int Cut(string value, int valueBase, int step, int length, bool ignoresCase, out int period)
    {
        int up = LargestSuffix(value, valueBase, step, length, ignoresCase, false, out int periodUp);
        int down = LargestSuffix(value, valueBase, step, length, ignoresCase, true, out int periodDown);
        period = up > down ? periodUp : periodDown;
        return up > down ? up : down;
    }

    private static int LargestSuffix(string value, int valueBase, int step, int length, bool ignoresCase, bool isReversed, out int period)
    {
        int suffix = 0;
        int other = 1; // The suffix that is compared with it.
        int offset = 0;
        period = 1;
        while (other + offset < length)
        {
            int best = At(value, valueBase + step * (suffix + offset), ignoresCase);
            int next = At(value, valueBase + step * (other + offset), ignoresCase);
            if (best == next)
            {
                offset++;
                if (offset == period)
                {
                    other += period;
                    offset = 0;
                }
            }
            else if (next < best != isReversed)
            {
                other += offset + 1;
                offset = 0;
                period = other - suffix;
            }
            else
            {
                suffix = other;
                other = suffix + 1;
                offset = 0;
                period = 1;
            }
        }

        return suffix;
    }

    private static bool AreEqual(string value, int left, int right, int step, int count, bool ignoresCase)
    {
        int i = 0;
        while (i < count && At(value, left + step * i, ignoresCase) == At(value, right + step * i, ignoresCase))
        {
            i++;
        }

        return i == count;
    }

    private static int At(string text, int index, bool ignoresCase) => ignoresCase ? Casing.UpperAt(text, index) : text[index];

    private static bool IsLowSurrogate(char value) => value >= 0xDC00 && value <= 0xDFFF;
}
