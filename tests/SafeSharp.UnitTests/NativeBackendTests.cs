using SafeSharp.Backend.LLVM;

namespace SafeSharp.UnitTests;

public class NativeBackendTests
{
    /// <summary>
    /// ADR-0029, 2.17. ld reads its options in order, so only the first place also covers warnings about the options after
    /// it. CliTests links with a warning, on Linux only; this runs on both hosts.
    /// </summary>
    [Fact]
    public void Warnings_of_the_linux_linker_are_errors() =>
        Assert.Equal("-Wl,--fatal-warnings", NativeBackend.LinuxLinkerOptions[0]);
}
