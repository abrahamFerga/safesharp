// The same namespace in three files. Only this one can say StringBuilder without its namespace.
using System.Text;

namespace Text;

internal static class Names
{
    public static string Join(string a, string b)
    {
        var text = new StringBuilder(a);
        text.Append(b);
        return text.ToString();
    }
}
