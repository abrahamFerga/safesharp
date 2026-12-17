static class Program
{
    static async System.Threading.Tasks.Task F() { await System.Threading.Tasks.Task.Yield(); }
    static int Main() { return 0; }
}
