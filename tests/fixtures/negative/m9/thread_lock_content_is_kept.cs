using SafeSharp;

sealed class State
{
    public int Number;
}

sealed class Steal : IChange<State>
{
    public State? Kept;

    public void Change(ref State value)
    {
        Kept = value;
    }
}

static class Program
{
    static int Main()
    {
        var state = new Locked<State>(new State());
        var steal = new Steal();
        state.Change(ref steal);
        return 0;
    }
}
