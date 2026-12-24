using System.Collections.Generic;

namespace JsonFormat;

// An array has items and an object has members. Everything else is a scalar, which the formatter writes as it was read.
internal sealed class JsonValue
{
    public readonly List<JsonValue>? Items;
    public readonly List<JsonMember>? Members;

    public JsonValue(string text)
    {
        Text = text;
    }

    public JsonValue(List<JsonValue> items)
    {
        Items = items;
    }

    public JsonValue(List<JsonMember> members)
    {
        Members = members;
    }

    // A string with its quotes and escape sequences, a number, true, false or null.
    public string? Text { get; }
}

internal sealed class JsonMember
{
    public readonly JsonValue Value;

    public JsonMember(string name, JsonValue value)
    {
        Name = name;
        Value = value;
    }

    // With its quotes and escape sequences.
    public string Name { get; }
}
