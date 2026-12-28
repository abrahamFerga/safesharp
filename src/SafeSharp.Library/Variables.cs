using System.Text;

namespace SafeSharp.Library;

/// <summary>The environment of the program, see ADR-0045.</summary>
internal static class Variables
{
    /// <summary>As Environment.GetEnvironmentVariable of .NET, except for names of Windows that start with '='.</summary>
    public static string? Find(string variable)
    {
        int length = 0;
        while (length < variable.Length && variable[length] != '\0') // The system would not see more of the name.
        {
            if (variable[length] == '=')
            {
                return null;
            }

            length++;
        }

        if (length == 0)
        {
            return null;
        }

        int entry = 0;
        while (Surroundings.VariableUnit(entry, 0) != -2)
        {
            int start = Paths.IsWindows() ? MatchUnits(entry, variable, length) : MatchBytes(entry, variable, length);
            if (start >= 0)
            {
                var value = new StringBuilder();
                Streams.AppendRest(ref value, isVariable: true, entry, start);
                return value.ToString(0, value.Length);
            }

            entry++;
            if (Paths.IsWindows())
            {
                int position = 0;
                while (Surroundings.VariableUnit(entry - 1, position) >= 0)
                {
                    position++;
                }

                entry += position;
            }
        }

        return null;
    }

    /// <summary>Where the value starts if the entry is for the variable, and otherwise -1.</summary>
    private static int MatchUnits(int entry, string name, int length)
    {
        for (int i = 0; i < length; i++)
        {
            long unit = Surroundings.VariableUnit(entry, i);
            if (unit < 0 || Surroundings.AreUnitsEqual((int)unit, name[i]) == 0)
            {
                return -1;
            }
        }

        return End(entry, length);
    }

    /// <inheritdoc cref="MatchUnits"/>
    private static int MatchBytes(int entry, string name, int length)
    {
        int position = 0;
        int i = 0;
        while (i < length)
        {
            // Half of a surrogate pair is the replacement character.
            int scalar = name[i];
            i++;
            if (scalar >= 0xD800 && scalar < 0xE000)
            {
                if (scalar < 0xDC00 && i < length && name[i] >= 0xDC00 && name[i] < 0xE000)
                {
                    scalar = 0x10000 + ((scalar - 0xD800) << 10) + (name[i] - 0xDC00);
                    i++;
                }
                else
                {
                    scalar = 0xFFFD;
                }
            }

            int following = scalar < 0x80 ? 0 : scalar < 0x800 ? 1 : scalar < 0x10000 ? 2 : 3;
            int first = following == 0 ? scalar : (0xFF00 >> (following + 1) & 0xFF) | (scalar >> (6 * following));
            if (Surroundings.VariableUnit(entry, position) != first)
            {
                return -1;
            }

            position++;
            while (following > 0)
            {
                following--;
                if (Surroundings.VariableUnit(entry, position) != (0x80 | (scalar >> (6 * following) & 0x3F)))
                {
                    return -1;
                }

                position++;
            }
        }

        return End(entry, position);
    }

    /// <summary>An entry without '=' is a variable with an empty value, as for .NET.</summary>
    private static int End(int entry, int position)
    {
        long unit = Surroundings.VariableUnit(entry, position);
        return unit < 0 ? position : unit == '=' ? position + 1 : -1;
    }
}
