namespace SafeSharp.Library;

/// <summary>
/// Stands for a type parameter with the constraint for values, where the compiler checks generic code on its own. It has a
/// type of its own, so that it is not confused with a type that the source names.
/// </summary>
internal enum AnyValue { }
