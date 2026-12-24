using System;
using Ledger.Accounts;

namespace Ledger;

// Reads one command per line: "open <name>", "pay <from> <to> <cents>" or "show". A program of several files, see ADR-0032.
internal static class Program
{
    private static int Main()
    {
        var book = new Book();
        int refused = 0;
        for (string? line = Input.ReadLine(); line != null; line = Input.ReadLine())
        {
            var words = new Words(line);
            string command = words.Next();
            if (command == "open")
            {
                book.Open(words.Next());
            }
            else if (command == "show")
            {
                Console.Write(book.Describe());
            }
            else if (command == "pay")
            {
                string from = words.Next();
                string to = words.Next();
                var result = book.Pay(from, to, words.NextNumber());
                if (result != PayResult.Paid)
                {
                    refused++;
                    Console.WriteLine($"refused: {line} ({Messages.Of(result)})");
                }
            }
            else if (command != "")
            {
                Console.WriteLine($"unknown command: {command}");
            }
        }

        return refused;
    }
}
