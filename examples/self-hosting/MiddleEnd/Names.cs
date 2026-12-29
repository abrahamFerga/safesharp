using System.Text;

namespace SafeSharp.MiddleEnd;

// The texts of MIR nodes in messages: what ToString gives in the compiler.
internal static class Names
{
    public static string Of(TypeKind kind) => kind switch
    {
        TypeKind.Void => "Void",
        TypeKind.Bool => "Bool",
        TypeKind.Char => "Char",
        TypeKind.SByte => "SByte",
        TypeKind.Byte => "Byte",
        TypeKind.Int16 => "Int16",
        TypeKind.UInt16 => "UInt16",
        TypeKind.Int32 => "Int32",
        TypeKind.UInt32 => "UInt32",
        TypeKind.Int64 => "Int64",
        TypeKind.UInt64 => "UInt64",
        TypeKind.Single => "Single",
        TypeKind.Double => "Double",
        TypeKind.String => "String",
        TypeKind.Struct => "Struct",
        TypeKind.Owner => "Owner",
        TypeKind.Array => "Array",
        TypeKind.Nullable => "Nullable",
        TypeKind.Shared => "Shared",
        TypeKind.SharedReference => "SharedReference",
        TypeKind.ExclusiveReference => "ExclusiveReference",
        TypeKind.Slice => "Slice",
        _ => "Hold",
    };

    public static string Of(LocalKind kind) => kind switch
    {
        LocalKind.Return => "Return",
        LocalKind.Parameter => "Parameter",
        LocalKind.User => "User",
        _ => "Temporary",
    };

    public static string Of(BinaryOperator kind) => kind switch
    {
        BinaryOperator.Add => "Add",
        BinaryOperator.Subtract => "Subtract",
        BinaryOperator.Multiply => "Multiply",
        BinaryOperator.Divide => "Divide",
        BinaryOperator.Remainder => "Remainder",
        BinaryOperator.And => "And",
        BinaryOperator.Or => "Or",
        BinaryOperator.Xor => "Xor",
        BinaryOperator.ShiftLeft => "ShiftLeft",
        BinaryOperator.ShiftRight => "ShiftRight",
        BinaryOperator.UnsignedShiftRight => "UnsignedShiftRight",
        BinaryOperator.Equal => "Equal",
        BinaryOperator.NotEqual => "NotEqual",
        BinaryOperator.LessThan => "LessThan",
        BinaryOperator.LessThanOrEqual => "LessThanOrEqual",
        BinaryOperator.GreaterThan => "GreaterThan",
        BinaryOperator.GreaterThanOrEqual => "GreaterThanOrEqual",
        BinaryOperator.AddChecked => "AddChecked",
        BinaryOperator.SubtractChecked => "SubtractChecked",
        _ => "MultiplyChecked",
    };

    public static string Of(UnaryOperator kind) => kind switch
    {
        UnaryOperator.Negate => "Negate",
        UnaryOperator.Not => "Not",
        UnaryOperator.Complement => "Complement",
        UnaryOperator.SquareRoot => "SquareRoot",
        _ => "NegateChecked",
    };

    public static string Of(SystemFunction function) => function switch
    {
        SystemFunction.Listen => "Listen",
        SystemFunction.LocalPort => "LocalPort",
        SystemFunction.Accept => "Accept",
        SystemFunction.LockInput => "LockInput",
        SystemFunction.UnlockInput => "UnlockInput",
        SystemFunction.ArgumentCount => "ArgumentCount",
        SystemFunction.ArgumentUnit => "ArgumentUnit",
        SystemFunction.VariableUnit => "VariableUnit",
        SystemFunction.AreUnitsEqual => "AreUnitsEqual",
        SystemFunction.Exit => "Exit",
        SystemFunction.TickCount => "TickCount",
        SystemFunction.Timestamp => "Timestamp",
        SystemFunction.TimestampFrequency => "TimestampFrequency",
        SystemFunction.ProcessorCount => "ProcessorCount",
        SystemFunction.Connect => "Connect",
        _ => "FinishWriting",
    };

    // A type that could not be found has the empty text, like null.
    public static string OfType(in Mir mir, int type)
    {
        if (type < 0)
        {
            return "";
        }

        var info = mir.Types[type];
        if (info.Kind is TypeKind.Struct or TypeKind.Owner or TypeKind.Shared)
        {
            return $"{Of(info.Kind)}({info.Class})";
        }

        return info.Element < 0 ? Of(info.Kind) : $"{(info.IsLent ? "Lent" : "")}{Of(info.Kind)}({OfType(in mir, info.Element)})";
    }

    public static string OfPlace(in Mir mir, Place place)
    {
        var text = new StringBuilder();

        // These two stand before everything that comes before them, so the last one is the first.
        for (int i = place.Count - 1; i >= 0; i--)
        {
            var kind = mir.Projections[place.First + i].Kind;
            text.Append(kind == ProjectionKind.Referent ? "*" : kind == ProjectionKind.As ? "(" : "");
        }

        text.Append('_').Append(place.Root);
        for (int i = 0; i < place.Count; i++)
        {
            var projection = mir.Projections[place.First + i];
            switch (projection.Kind)
            {
                case ProjectionKind.Referent:
                    break;
                case ProjectionKind.Field:
                    text.Append('.').Append(projection.Id);
                    break;
                case ProjectionKind.Index:
                    text.Append("[_").Append(projection.Id).Append(']');
                    break;
                case ProjectionKind.As:
                    text.Append(" as ").Append(projection.Id).Append(')');
                    break;
                case ProjectionKind.NonNull:
                    text.Append(projection.IsAsserted ? "!!" : "!").Append(projection.IsTrusted ? "trusted" : "");
                    break;
            }
        }

        return text.ToString();
    }
}
