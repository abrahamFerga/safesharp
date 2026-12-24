using SafeSharp.Backend.LLVM;

namespace SafeSharp.Cli;

internal enum Command
{
    Check,
    Contracts,
    EmitMir,
    EmitLlvm,
    Build,
}

internal sealed class UsageException(string message) : Exception(message);

internal sealed record CommandLine(Command Command, string Source, string? Output, OptimizationLevel Optimization, bool JsonDiagnostics)
{
    /// <summary>The output that is the standard output and not a file (ADR-0029, 2.9); <c>./-</c> names a file.</summary>
    private const string Dash = "-";

    public const string Help = """
        SafeSharp: experimental native compiler for a strict subset of C#

        Usage:
          safesharp check <file.cs> [options]
          safesharp contracts <file.cs> [-o <file.txt>] [options]
          safesharp emit-mir <file.cs> -o <file.mir> [options]
          safesharp emit-llvm <file.cs> -o <file.ll> [options]
          safesharp build <file.cs> -o <file.exe> [--opt 0|3] [options]
          safesharp --version
          safesharp --help

        Options:
          -o <path>                         Output file; replaced only on success. '-o -' makes emit-mir and
                                            emit-llvm write to standard output, without JSON diagnostics;
                                            contracts does so also without -o
          --opt 0|3                         Optimization level (default: 0)
          --diagnostics-format text|json    Text on standard error (default) or JSON on standard output

        Exit codes: 0 success, 1 source rejected, 2 invalid usage, 3 toolchain or internal failure
        """;

    public bool WritesStandardOutput => Output == Dash;

    public static CommandLine Parse(IReadOnlyList<string> args)
    {
        var command = args[0] switch
        {
            "check" => Command.Check,
            "contracts" => Command.Contracts,
            "emit-mir" => Command.EmitMir,
            "emit-llvm" => Command.EmitLlvm,
            "build" => Command.Build,
            _ => throw new UsageException($"unknown command '{args[0]}'"),
        };

        string? source = null;
        string? output = null;
        string? optimization = null;
        string? format = null;
        for (int i = 1; i < args.Count; i++)
        {
            switch (args[i])
            {
                case "-o":
                    SetOnce(ref output, args, ref i);
                    break;
                case "--opt":
                    SetOnce(ref optimization, args, ref i);
                    break;
                case "--diagnostics-format":
                    SetOnce(ref format, args, ref i);
                    break;
                case ['-', ..]:
                    throw new UsageException($"unknown option '{args[i]}'");
                default:
                    source = source is null ? args[i] : throw new UsageException("exactly one source file is supported");
                    break;
            }
        }

        if (source is null)
        {
            throw new UsageException("a source file is required");
        }

        if (source.Length == 0 || output is { Length: 0 })
        {
            throw new UsageException("file paths must not be empty");
        }

        if (command == Command.Contracts && output is null)
        {
            output = format == "json"
                ? throw new UsageException("'contracts' and '--diagnostics-format json' would both write to standard output; name a file with -o")
                : Dash;
        }

        if (command == Command.Check ? output is not null : output is null)
        {
            throw new UsageException(command == Command.Check ? "'check' does not write an output file" : "-o <path> is required");
        }

        if (output == Dash && command == Command.Build)
        {
            throw new UsageException("'build' cannot write to standard output; -o must name a file");
        }

        if (output == Dash && format == "json")
        {
            throw new UsageException("'-o -' and '--diagnostics-format json' would both write to standard output");
        }

        if (output is not (null or Dash) && string.Equals(Path.GetFullPath(output), Path.GetFullPath(source), StringComparison.OrdinalIgnoreCase))
        {
            throw new UsageException("the output file would overwrite the source file");
        }

        if (optimization is not null && command != Command.Build)
        {
            throw new UsageException("--opt is only valid for 'build'");
        }

        return new CommandLine(
            command,
            source,
            output,
            optimization switch
            {
                null or "0" => OptimizationLevel.O0,
                "3" => OptimizationLevel.O3,
                _ => throw new UsageException("--opt must be 0 or 3"),
            },
            format switch
            {
                null or "text" => false,
                "json" => true,
                _ => throw new UsageException("--diagnostics-format must be text or json"),
            });
    }

    private static void SetOnce(ref string? value, IReadOnlyList<string> args, ref int index)
    {
        string option = args[index];
        if (value is not null)
        {
            throw new UsageException($"{option} was specified more than once");
        }

        value = ++index < args.Count ? args[index] : throw new UsageException($"{option} requires a value");
    }
}
