using SafeSharp;

sealed class State
{
    public int Number;
}

struct Next : IAttempt<State>
{
    public bool CanChange(in State value)
    {
        value.Number++;
        return value.Number > 3;
    }

    public void Change(ref State value)
    {
        value.Number = 0;
    }
}

static class Program
{
    static int Main()
    {
        var state = new Locked<State>(new State());
        var next = new Next();
        state.WaitFor(ref next);
        return 0;
    }
}
