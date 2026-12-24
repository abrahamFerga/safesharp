using System;
using System.IO;

namespace SafeSharp;

/// <summary>Reads the bytes of a file. Only <c>using</c> closes it, see ADR-0036.</summary>
public sealed class FileReader : IDisposable
{
    private readonly FileStream _file;

    private FileReader(FileStream file) => _file = file;

    public static FileReader? Open(string path, out IoError error) =>
        FileErrors.Open(path, FileMode.Open, FileAccess.Read, out error) is { } file ? new FileReader(file) : null;

    /// <summary>Returns how many bytes there were, at least one before the end. 0 at the end or after an error.</summary>
    public int Read(ref byte[] buffer, int start, int count, out IoError error)
    {
        var part = buffer.AsSpan(start, count);
        try
        {
            error = IoError.None;
            return part.IsEmpty ? 0 : _file.Read(part);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = FileErrors.From(exception);
            return 0;
        }
    }

    public void Dispose() => _file.Dispose();
}

/// <summary>Writes the bytes of a new file, or of one that loses what it had. Only <c>using</c> closes it, see ADR-0036.</summary>
public sealed class FileWriter : IDisposable
{
    private readonly FileStream _file;

    private FileWriter(FileStream file) => _file = file;

    public static FileWriter? Create(string path, out IoError error) =>
        FileErrors.Open(path, FileMode.Create, FileAccess.Write, out error) is { } file ? new FileWriter(file) : null;

    /// <summary>Returns whether the system took all bytes.</summary>
    public bool Write(in byte[] buffer, int start, int count, out IoError error)
    {
        var part = buffer.AsSpan(start, count);
        try
        {
            if (!part.IsEmpty)
            {
                _file.Write(part);
            }

            error = IoError.None;
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            error = FileErrors.From(exception);
            return false;
        }
    }

    public void Dispose() => _file.Dispose();
}

internal static class FileErrors
{
    /// <summary>Without a buffer, so that each call is one of the system. Other programs can use the file at the same time.</summary>
    public static FileStream? Open(string path, FileMode mode, FileAccess access, out IoError error)
    {
        try
        {
            error = IoError.None;
            return new FileStream(path, mode, access, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            error = From(exception);
            return null;
        }
    }

    /// <summary>An IOException without a type of its own has the code of the system in its HResult.</summary>
    public static IoError From(Exception exception) => exception switch
    {
        ArgumentException or FileNotFoundException or DirectoryNotFoundException => IoError.NotFound,
        UnauthorizedAccessException => IoError.AccessDenied,
        PathTooLongException => IoError.Other,
        _ when OperatingSystem.IsWindows() => (exception.HResult & 0xFFFF) switch
        {
            32 or 33 => IoError.AlreadyInUse,
            109 or 232 => IoError.Disconnected,
            _ => IoError.Other,
        },
        _ => exception.HResult switch
        {
            11 => IoError.AlreadyInUse,
            32 or 104 => IoError.Disconnected,
            _ => IoError.Other,
        },
    };
}
