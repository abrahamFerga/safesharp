using System.Globalization;
using SafeSharp.Backend.LLVM;

namespace SafeSharp.IntegrationTests;

/// <summary>
/// A small C program through which the tests start programs on Linux.
/// <para>
/// <c>launcher [--report path] [--default-sigpipe] [--broken-error] [--nonblocking-output] [--stack-limit bytes]
/// [--address-space-limit bytes] [--output path] [--input path] [--read-only-output path] [--write-only-input path]
/// [--close-output] [--close-input] [--nonblocking-input] program [arguments]</c> starts the program with SIGPIPE at its
/// default, with standard error a pipe without a reader, with a non-blocking standard output, with a lower soft limit of
/// the main thread's stack or of the address space, with a file as standard output or input, also opened in the wrong
/// direction, without a standard output or input, or with a non-blocking standard input. A shell cannot do the first:
/// POSIX does not let it reset a signal that was ignored when it started, and every child of .NET starts with SIGPIPE
/// ignored.
/// </para>
/// <para>
/// <c>--report</c>, which must come first, runs the program as a child and writes to the file <c>pid N</c> before the
/// program starts and, once it has ended, <c>exited N</c> or <c>signaled N</c>. .NET reports both <c>_exit(134)</c> and
/// SIGABRT as 134, and any signal N as 128 + N; the wait status tells them apart. If the launcher cannot apply an option
/// or start the program, the child writes <c>launcher: </c> and the reason before <c>exited 125</c> or <c>exited 126</c>,
/// so that its own failure is never taken for the program's status.
/// </para>
/// </summary>
internal static class ProgramLauncher
{
    private static readonly Lazy<(TempDirectory Directory, string Executable)> Compiled = new(Compile);

    /// <summary>The launcher, compiled once for the test process.</summary>
    public static string Executable => Compiled.Value.Executable;

    /// <summary>
    /// Runs the program through the launcher with <c>--report</c>. A program that exited has its status as the exit code;
    /// one that signal N ended has -N, which no exit status can be. A program that runs too long is killed with the
    /// launcher and keeps <see cref="ProcessResult.TimedOut"/>. Anything else the launcher reports fails the test.
    /// </summary>
    public static ProcessResult Run(
        string program,
        IEnumerable<string> arguments,
        TimeSpan timeout,
        string? workingDirectory = null,
        Action<IDictionary<string, string?>>? configureEnvironment = null,
        byte[]? input = null)
    {
        string report = Compiled.Value.Directory.PathOf($"report-{Guid.NewGuid():N}.txt");
        try
        {
            // The child calls execv, which neither searches PATH nor sees the test's current directory once the working
            // directory is set.
            string path = Path.GetFullPath(program);
            var result = ProcessRunner.Run(Executable, ["--report", report, path, .. arguments], timeout, workingDirectory, configureEnvironment, input: input);
            return Interpret(path, result, File.Exists(report) ? File.ReadAllLines(report) : []);
        }
        finally
        {
            File.Delete(report);
        }
    }

    private static ProcessResult Interpret(string program, ProcessResult result, string[] report)
    {
        if (result.TimedOut)
        {
            return result;
        }

        return report switch
        {
            [string started, string ending] when started.StartsWith("pid ", StringComparison.Ordinal)
                && Number(ending, "exited ") is int status && status == result.ExitCode => result,
            [string started, string ending] when started.StartsWith("pid ", StringComparison.Ordinal)
                && Number(ending, "signaled ") is int signal && 128 + signal == result.ExitCode => result with { ExitCode = HostTarget.Signaled(signal) },
            _ => throw new Xunit.Sdk.XunitException(
                $"the launcher did not report how {program} ended: '{string.Join('|', report)}', status {result.ExitCode}, standard error '{result.StandardError}'"),
        };
    }

    private static int? Number(string line, string prefix) =>
        line.StartsWith(prefix, StringComparison.Ordinal)
        && int.TryParse(line[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out int value) ? value : null;

    private static (TempDirectory, string) Compile()
    {
        Assert.False(HostTarget.IsWindows, "the launcher is a program for Linux");
        var directory = new TempDirectory();
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                directory.Dispose();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Only a temporary folder is left behind.
            }
        };

        string code = directory.Write("launcher.c", Source);
        return (directory, LinuxRuntimeTests.Gcc(directory, ["-Wall", "-Werror", "-o", directory.PathOf("launcher"), code]));
    }

    private const string Source = """
        #include <errno.h>
        #include <fcntl.h>
        #include <signal.h>
        #include <stdio.h>
        #include <stdlib.h>
        #include <string.h>
        #include <sys/resource.h>
        #include <sys/wait.h>
        #include <unistd.h>

        /* The report file in the child of --report. A successful execv closes it (O_CLOEXEC). */
        static int reported = -1;

        /* Ends the launcher before the program runs; with --report, writes why. An error of 0 means a wrong argument. */
        static int refuse(const char *what, int error, int status)
        {
            if (reported >= 0)
            {
                char line[512];
                int length = snprintf(line, sizeof line, "launcher: %s: %s\n", what, error != 0 ? strerror(error) : "not understood");
                if (length > 0 && write(reported, line, (size_t)length) < 0) return status;
            }

            return status;
        }

        /* Appends a line to the report; the child wrote the first one. */
        static int append(const char *path, const char *line, int length)
        {
            int file = open(path, O_WRONLY | O_APPEND);
            if (file < 0 || length <= 0 || write(file, line, (size_t)length) != length) return -1;
            return close(file);
        }

        /* The launcher's part of --report. Only the child holds the standard streams, so that they end with it. */
        static int report(const char *path, pid_t child)
        {
            close(0);
            close(1);
            close(2);
            int status;
            pid_t waited;
            do waited = waitpid(child, &status, 0); while (waited < 0 && errno == EINTR);
            if (waited != child) return 125;
            char line[32];
            int length = WIFEXITED(status) ? snprintf(line, sizeof line, "exited %d\n", WEXITSTATUS(status))
                : WIFSIGNALED(status) ? snprintf(line, sizeof line, "signaled %d\n", WTERMSIG(status))
                : snprintf(line, sizeof line, "wait status %d\n", status);
            if (append(path, line, length) != 0) return 125;
            return WIFEXITED(status) ? WEXITSTATUS(status) : 128 + WTERMSIG(status);
        }

        static int limit(int resource, const char *value)
        {
            struct rlimit limits;
            if (value == NULL || getrlimit(resource, &limits) != 0) return -1;
            limits.rlim_cur = strtoull(value, NULL, 10);
            return setrlimit(resource, &limits);
        }

        static int replace(int descriptor, const char *path, int mode)
        {
            if (path == NULL) return -1;
            int opened = open(path, mode);
            if (opened < 0 || dup2(opened, descriptor) != descriptor) return -1;
            return close(opened);
        }

        int main(int argc, char **argv)
        {
            int i = 1;
            if (argc > 2 && strcmp(argv[1], "--report") == 0)
            {
                int file = open(argv[2], O_WRONLY | O_CREAT | O_TRUNC | O_CLOEXEC, 0644);
                if (file < 0) return 125;
                pid_t child = fork();
                if (child < 0) return 125;
                if (child > 0)
                {
                    close(file); /* The child holds the file too; the parent must wait for it in any case. */
                    return report(argv[2], child);
                }
                char line[32];
                int length = snprintf(line, sizeof line, "pid %d\n", (int)getpid());
                if (length <= 0 || write(file, line, (size_t)length) != length) return 125;
                reported = file;
                i = 3;
            }

            for (; i < argc && strncmp(argv[i], "--", 2) == 0; i++)
            {
                const char *option = argv[i];
                errno = 0;
                if (strcmp(option, "--default-sigpipe") == 0)
                {
                    if (signal(SIGPIPE, SIG_DFL) == SIG_ERR) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--broken-error") == 0)
                {
                    int ends[2];
                    if (pipe(ends) != 0 || close(ends[0]) != 0 || dup2(ends[1], 2) != 2 || close(ends[1]) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--nonblocking-output") == 0)
                {
                    int flags = fcntl(1, F_GETFL);
                    if (flags < 0 || fcntl(1, F_SETFL, flags | O_NONBLOCK) < 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--stack-limit") == 0)
                {
                    if (limit(RLIMIT_STACK, argv[++i]) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--address-space-limit") == 0)
                {
                    if (limit(RLIMIT_AS, argv[++i]) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--output") == 0)
                {
                    if (replace(1, argv[++i], O_WRONLY) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--input") == 0)
                {
                    if (replace(0, argv[++i], O_RDONLY) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--read-only-output") == 0)
                {
                    if (replace(1, argv[++i], O_RDONLY) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--write-only-input") == 0)
                {
                    if (replace(0, argv[++i], O_WRONLY) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--close-output") == 0)
                {
                    if (close(1) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--close-input") == 0)
                {
                    if (close(0) != 0) return refuse(option, errno, 125);
                }
                else if (strcmp(option, "--nonblocking-input") == 0)
                {
                    int flags = fcntl(0, F_GETFL);
                    if (flags < 0 || fcntl(0, F_SETFL, flags | O_NONBLOCK) < 0) return refuse(option, errno, 125);
                }
                else return refuse(option, 0, 125);
            }

            if (i == argc) return refuse("no program", 0, 125);
            execv(argv[i], argv + i);
            return refuse(argv[i], errno, 126);
        }

        """;
}
