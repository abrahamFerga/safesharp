using System.Text;

namespace SafeSharp.Library;

/// <summary>Texts that come from outside: the arguments of the program, variables of its environment, and the rest of the input.</summary>
internal static class Streams
{
    public static string[] Arguments()
    {
        string[] all = Surroundings.EmptyTexts((int)Surroundings.ArgumentCount());
        for (int i = 0; i < all.Length; i++)
        {
            var text = new StringBuilder();
            AppendRest(ref text, isVariable: false, i, 0);
            all[i] = text.ToString(0, text.Length);
        }

        return all;
    }

    /// <summary>As Console.In.ReadToEnd of .NET.</summary>
    public static string ReadToEnd()
    {
        Input.LockInput();
        var text = new StringBuilder();
        int next = Input.Read();
        while (next >= 0)
        {
            text.Append((char)next);
            next = Input.Read();
        }

        Input.UnlockInput();
        return text.ToString(0, text.Length);
    }

    /// <summary>
    /// .NET decodes these bytes in another way than its input: a byte that could follow another one, but not this one, belongs to the same
    /// replacement character.
    /// </summary>
    public static void AppendRest(ref StringBuilder text, bool isVariable, int number, int position)
    {
        int next = position;
        long unit = Unit(isVariable, number, next);
        while (unit >= 0)
        {
            next++;
            if (unit < 0x80 || Paths.IsWindows())
            {
                text.Append((char)unit);
                unit = Unit(isVariable, number, next);
                continue;
            }

            int following = unit < 0xC2 || unit > 0xF4 ? 0 : unit < 0xE0 ? 1 : unit < 0xF0 ? 2 : 3;
            int least = unit == 0xE0 ? 0xA0 : unit == 0xF0 ? 0x90 : 0x80;
            int most = unit == 0xED ? 0x9F : unit == 0xF4 ? 0x8F : 0xBF;
            int scalar = (int)unit & (0x3F >> following);
            bool isValid = following > 0;
            unit = Unit(isVariable, number, next);
            while (isValid && following > 0)
            {
                if (unit < 0x80 || unit > 0xBF)
                {
                    isValid = false;
                    break;
                }

                isValid = unit >= least && unit <= most;
                scalar = (scalar << 6) | ((int)unit & 0x3F);
                least = 0x80;
                most = 0xBF;
                following--;
                next++;
                unit = Unit(isVariable, number, next);
            }

            if (!isValid)
            {
                text.Append('\uFFFD');
            }
            else if (scalar < 0x10000)
            {
                text.Append((char)scalar);
            }
            else
            {
                text.Append((char)(0xD800 + ((scalar - 0x10000) >> 10)));
                text.Append((char)(0xDC00 + ((scalar - 0x10000) & 0x3FF)));
            }
        }
    }

    private static long Unit(bool isVariable, int number, int position) =>
        isVariable ? Surroundings.VariableUnit(number, position) : Surroundings.ArgumentUnit(number, position);
}
