namespace System;

/// <summary>The members of <c>float</c>, see ADR-0043.</summary>
public static class Single
{
    /// <summary>NaN is equal to itself and less than every other number.</summary>
    public static int CompareTo(float self, float value) =>
        self < value ? -1 : self > value ? 1 : self == value ? 0 : self == self ? 1 : value == value ? -1 : 0;

    public static bool Equals(float self, float obj) => self == obj || (self != self && obj != obj);
}
