using System.Collections.Generic;
using System.Text;

namespace JsonFormat;

// Writes a tree with two spaces for each level. Every member and item gets its own line, but an array of scalars that
// fits stays on one line.
internal sealed class Writer
{
    private const int IndentWidth = 2;
    private const int LineWidth = 80;

    private readonly StringBuilder _output = new();
    private int _lineStart;
    private int _depth;

    public string Text => _output.ToString();

    public void Write(in JsonValue value)
    {
        var items = value.Items;
        var members = value.Members;
        if (items != null)
        {
            WriteArray(in items);
        }
        else if (members != null)
        {
            WriteObject(in members);
        }
        else
        {
            _output.Append(value.Text);
        }
    }

    private void WriteArray(in List<JsonValue> items)
    {
        if (FitsOnLine(in items))
        {
            _output.Append('[');
            for (int i = 0; i < items.Count; i++)
            {
                _output.Append(i == 0 ? "" : ", ").Append(items[i].Text);
            }

            _output.Append(']');
            return;
        }

        Open('[');
        for (int i = 0; i < items.Count; i++)
        {
            StartItem(i);
            var item = items[i];
            Write(in item);
        }

        Close(']');
    }

    private void WriteObject(in List<JsonMember> members)
    {
        if (members.Count == 0)
        {
            _output.Append("{}");
            return;
        }

        Open('{');
        for (int i = 0; i < members.Count; i++)
        {
            StartItem(i);
            var member = members[i];
            _output.Append(member.Name).Append(": ");
            var value = member.Value;
            Write(in value);
        }

        Close('}');
    }

    // A comma behind the array does not count.
    private bool FitsOnLine(in List<JsonValue> items)
    {
        int width = _output.Length - _lineStart + "[]".Length;
        for (int i = 0; i < items.Count; i++)
        {
            string? text = items[i].Text;
            if (text == null)
            {
                return false;
            }

            width += text.Length + (i == 0 ? 0 : ", ".Length);
            if (width > LineWidth)
            {
                return false;
            }
        }

        return true;
    }

    private void Open(char bracket)
    {
        _output.Append(bracket);
        _depth++;
    }

    private void StartItem(int index)
    {
        if (index > 0)
        {
            _output.Append(',');
        }

        StartLine();
    }

    private void Close(char bracket)
    {
        _depth--;
        StartLine();
        _output.Append(bracket);
    }

    private void StartLine()
    {
        _output.AppendLine();
        _lineStart = _output.Length;
        _output.Append(' ', _depth * IndentWidth);
    }
}
