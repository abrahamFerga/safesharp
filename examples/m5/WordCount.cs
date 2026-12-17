using System;

namespace WordCount;

// Counts the words of the input and writes the most frequent ones.
internal static class Program
{
    private const int Shown = 10;

    private static void Main()
    {
        var words = new WordTable();
        var word = new List<char>();
        int character;
        do
        {
            character = Console.Read();
            if (IsLetter(character))
            {
                word.Add(ToLower((char)character));
            }
            else if (word.Count > 0)
            {
                words.Count(in word);
                word.Clear();
            }
        }
        while (character >= 0);

        Console.WriteLine($"{words.Total} words, {words.Distinct} distinct");
        for (int rank = 1; rank <= Shown && rank <= words.Distinct; rank++)
        {
            int best = words.TakeMostFrequent();
            Console.Write($"{rank}. ");
            words.WriteWord(best);
            Console.WriteLine($" {words.CountOf(best)}");
        }
    }

    private static bool IsLetter(int character) =>
        (character >= 'a' && character <= 'z') || (character >= 'A' && character <= 'Z') || character == '\'';

    private static char ToLower(char character) =>
        character >= 'A' && character <= 'Z' ? (char)(character + ('a' - 'A')) : character;
}

internal sealed class List<T>
    where T : unmanaged
{
    private T[] items = new T[4];

    public int Count { get; private set; }

    public T this[int index]
    {
        get => items[index];
        set => items[index] = value;
    }

    public void Clear() => Count = 0;

    public void Add(T item)
    {
        if (Count == items.Length)
        {
            var larger = new T[Count * 2];
            for (int i = 0; i < Count; i++)
            {
                larger[i] = items[i];
            }

            items = larger;
        }

        items[Count++] = item;
    }
}

internal struct Entry
{
    public uint Hash;
    public int Start;
    public int Length;
    public int Count;
    public bool IsTaken;

    // Position of the next entry in the same bucket plus one, so that zero marks the end.
    public int Next;
}

// A hash table with chaining. Links between entries are positions in an array, because every object has one owner.
internal sealed class WordTable
{
    private readonly List<char> text = new List<char>();
    private readonly List<Entry> entries = new List<Entry>();
    private int[] buckets = new int[8];

    public int Total { get; private set; }

    public int Distinct => entries.Count;

    public void Count(in List<char> word)
    {
        Total++;
        uint hash = HashOf(in word);
        for (int next = buckets[BucketOf(hash)]; next != 0; next = entries[next - 1].Next)
        {
            var entry = entries[next - 1];
            if (entry.Hash == hash && IsEqual(in entry, in word))
            {
                entry.Count++;
                entries[next - 1] = entry;
                return;
            }
        }

        if (entries.Count == buckets.Length)
        {
            Grow();
        }

        var added = new Entry { Hash = hash, Start = text.Count, Length = word.Count, Count = 1 };
        for (int i = 0; i < word.Count; i++)
        {
            text.Add(word[i]);
        }

        added.Next = buckets[BucketOf(hash)];
        entries.Add(added);
        buckets[BucketOf(hash)] = entries.Count;
    }

    public int CountOf(int index) => entries[index].Count;

    public void WriteWord(int index)
    {
        var entry = entries[index];
        for (int i = 0; i < entry.Length; i++)
        {
            Console.Write(text[entry.Start + i]);
        }
    }

    // Among equally frequent words, the one that appeared first.
    public int TakeMostFrequent()
    {
        int best = -1;
        for (int i = 0; i < entries.Count; i++)
        {
            if (!entries[i].IsTaken && (best < 0 || entries[i].Count > entries[best].Count))
            {
                best = i;
            }
        }

        var taken = entries[best];
        taken.IsTaken = true;
        entries[best] = taken;
        return best;
    }

    private void Grow()
    {
        buckets = new int[buckets.Length * 2];
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            int bucket = BucketOf(entry.Hash);
            entry.Next = buckets[bucket];
            entries[i] = entry;
            buckets[bucket] = i + 1;
        }
    }

    private int BucketOf(uint hash) => (int)(hash % (uint)buckets.Length);

    private bool IsEqual(in Entry entry, in List<char> word)
    {
        if (entry.Length != word.Count)
        {
            return false;
        }

        for (int i = 0; i < word.Count; i++)
        {
            if (text[entry.Start + i] != word[i])
            {
                return false;
            }
        }

        return true;
    }

    // FNV-1a over the UTF-16 code units.
    private static uint HashOf(in List<char> word)
    {
        uint hash = 2166136261;
        for (int i = 0; i < word.Count; i++)
        {
            hash = (hash ^ word[i]) * 16777619;
        }

        return hash;
    }
}
