using System.Text;

namespace SafeSharp.Backend.LLVM;

public enum OptimizationLevel
{
    O0,
    O3,
}

/// <summary>
/// Drives opt, llc and the linker of the toolchain's target. Every module is checked by the LLVM verifier before anything
/// else uses it.
/// </summary>
public sealed class NativeBackend(NativeToolchain toolchain)
{
    private static readonly TimeSpan ToolTimeout = TimeSpan.FromMinutes(2);

    /// <summary>Variables from which link.exe reads additional options and search paths.</summary>
    private static readonly string[] LinkerVariables = ["LINK", "_LINK_", "LIB", "LINK_REPRO"];

    /// <summary>
    /// Reserved, not committed. Unoptimized frames are larger than those of .NET, whose main thread has 1 to 8 MB, so
    /// the default of 1 MB would overflow in call chains that work under .NET. See ADR-0003.
    /// </summary>
    private const int StackReserve = 64 * 1024 * 1024;

    /// <summary>
    /// The options of ADR-0015. PIE is Ubuntu's default; it is stated so that the defaults of other systems do not matter.
    /// --as-needed drops libm unless the object calls fmod or fmodf. --fatal-warnings makes every warning of ld an error
    /// (ADR-0029, 2.17), as /WX does for link.exe; it comes first, because ld reads its options in order.
    /// </summary>
    internal static readonly string[] LinuxLinkerOptions =
        ["-Wl,--fatal-warnings", "-Wl,-z,relro", "-Wl,-z,now", "-Wl,-z,noexecstack", "-Wl,--build-id=none", "-Wl,--as-needed", "-lm"];

    /// <summary>
    /// The complete environment of every tool on Linux, also of the probes of discovery. Nothing else is inherited: not
    /// LIBRARY_PATH, COMPILER_PATH or GCC_EXEC_PREFIX, which choose libraries and programs of gcc, not LD_RUN_PATH, which
    /// adds an RPATH, and not LD_LIBRARY_PATH or LD_PRELOAD, which could replace the libc++ of opt and llc. TMPDIR keeps
    /// the temporary files of gcc in the private directory.
    /// </summary>
    internal static void LinuxEnvironment(IDictionary<string, string?> environment, string directory)
    {
        environment.Clear();
        environment["PATH"] = "/usr/bin:/bin";
        environment["LC_ALL"] = "C";
        environment["TMPDIR"] = directory;
    }

    /// <summary>Throws unless the LLVM verifier accepts the module.</summary>
    public void Verify(string llvmIr)
    {
        using var work = new WorkDirectory();
        VerifyFile(work, work.Write("program.ll", llvmIr));
    }

    /// <summary>Writes an executable to <paramref name="outputPath"/>, an absolute path that must not exist yet.</summary>
    public void Build(string llvmIr, OptimizationLevel level, string outputPath)
    {
        if (!Path.IsPathFullyQualified(outputPath))
        {
            throw new ArgumentException("The output path must be absolute.", nameof(outputPath));
        }

        using var work = new WorkDirectory();
        string module = work.Write("program.ll", llvmIr);
        VerifyFile(work, module);

        if (level != OptimizationLevel.O0)
        {
            string optimized = work.PathOf("program.opt.ll");
            RunTool(work, toolchain.Opt, $"-passes=default<{level}>", "-S", module, "-o", optimized);
            VerifyFile(work, optimized);
            module = optimized;
        }

        if (toolchain.Target == NativeTarget.LinuxX64)
        {
            string elfObject = work.PathOf("program.o");
            RunTool(work, toolchain.Llc, $"-{level}", "-filetype=obj", "-relocation-model=pic", module, "-o", elfObject);
            RunTool(work, toolchain.Link, ["-pie", "-o", outputPath, elfObject, .. LinuxLinkerOptions]);
        }
        else
        {
            string objectFile = work.PathOf("program.obj");
            RunTool(work, toolchain.Llc, $"-{level}", "-filetype=obj", module, "-o", objectFile);
            RunTool(
                work,
                toolchain.Link,
                [
                    "/NOLOGO", "/WX", "/MACHINE:X64", "/SUBSYSTEM:CONSOLE", "/INCREMENTAL:NO", "/Brepro", $"/STACK:{StackReserve}",
                    $"/OUT:{outputPath}",
                    .. toolchain.LibraryDirectories.Select(d => $"/LIBPATH:{d}"),
                    objectFile,
                    toolchain.RuntimeLibrary!,
                    "ws2_32.lib", // Sockets, see ADR-0037. Of the Windows SDK, in one of the directories above.
                ]);
        }

        if (!File.Exists(outputPath))
        {
            throw new ToolchainException("the linker reported success but produced no executable");
        }
    }

    private void VerifyFile(WorkDirectory work, string module) =>
        RunTool(work, toolchain.Opt, "-passes=verify", "-disable-output", module);

    /// <summary>
    /// Runs in the private work directory: link.exe searches the current directory for libraries before /LIBPATH, so the
    /// caller's directory could otherwise replace the C runtime.
    /// </summary>
    private void RunTool(WorkDirectory work, string tool, params string[] arguments)
    {
        var result = ProcessRunner.Run(tool, arguments, ToolTimeout, work.Root, environment =>
        {
            if (toolchain.Target == NativeTarget.LinuxX64)
            {
                LinuxEnvironment(environment, work.Root);
                return;
            }

            foreach (string variable in LinkerVariables)
            {
                environment.Remove(variable);
            }
        });
        if (!result.Succeeded)
        {
            string reason = result.TimedOut ? "timed out; smaller methods or '--opt 0' can help" : $"failed with exit code {result.ExitCode}";
            throw new ToolchainException($"{Path.GetFileName(tool)} {reason}: {result.AllOutput}");
        }
    }

    private sealed class WorkDirectory : IDisposable
    {
        private readonly DirectoryInfo _directory = Directory.CreateTempSubdirectory("safesharp-");

        public string Root => _directory.FullName;

        public string PathOf(string name) => Path.Combine(_directory.FullName, name);

        public string Write(string name, string content)
        {
            string path = PathOf(name);
            File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            return path;
        }

        public void Dispose() => _directory.Delete(recursive: true);
    }
}
