using System;

sealed class Folder
{
    public string Name;
    public Entry? Entries;

    public Folder(string name) { Name = name; }
}

sealed class Entry
{
    public Folder? Folder;
    public File? File;
    public Entry? Next;
}

sealed class File
{
    public int[] Data;
    public Info Info = new Info();

    public File(int size) { Data = new int[size]; }
}

sealed class Info { public int Version = 1; public int[]? Notes; }

static class Program
{
    static void AddFile(ref Folder folder, int size)
    {
        var entry = new Entry { File = new File(size) };
        entry.Next = folder.Entries;
        folder.Entries = entry;
    }

    static void AddFolder(ref Folder folder, Folder child)
    {
        folder.Entries = new Entry { Folder = child, Next = folder.Entries };
    }

    static int Size(in Folder folder)
    {
        int size = 0;
        for (ref readonly Entry? entry = ref folder.Entries; entry != null; entry = ref entry.Next)
        {
            if (entry.File != null)
            {
                size += entry.File.Data.Length * entry.File.Info.Version;
            }

            if (entry.Folder != null)
            {
                size += Size(in entry.Folder);
            }
        }

        return size;
    }

    static int Main()
    {
        var root = new Folder("root");
        for (int i = 1; i < 4; i++)
        {
            var child = new Folder("child");
            AddFile(ref child, i);
            AddFile(ref child, i * 10);
            var inner = new Folder("inner");
            AddFile(ref inner, i * 100);
            AddFolder(ref child, inner);
            AddFolder(ref root, child);
        }

        if (root.Entries != null && root.Entries.Folder != null && root.Entries.Folder.Entries != null)
        {
            root.Entries.Folder.Entries.File = new File(1000);
            root.Entries.Folder.Entries.File.Info.Version = 2;
            root.Entries.Folder.Entries.File.Info.Notes = new int[5];
        }

        Console.WriteLine(Size(in root));
        root.Entries = null;
        return Size(in root);
    }
}
