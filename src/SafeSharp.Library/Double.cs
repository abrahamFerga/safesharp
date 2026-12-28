namespace System;

/// <summary>The members of <c>double</c>, see ADR-0043.</summary>
public static class Double
{
    /// <summary>NaN is equal to itself and less than every other number.</summary>
    public static int CompareTo(double self, double value) =>
        self < value ? -1 : self > value ? 1 : self == value ? 0 : self == self ? 1 : value == value ? -1 : 0;

    public static bool Equals(double self, double obj) => self == obj || (self != self && obj != obj);
}
