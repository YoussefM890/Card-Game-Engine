using System.Text;

namespace Card_Game_Engine.Engine.Bots;

/// <summary>
/// v0.58: a pretend game runs the same rules as a real one, thousands of times, and must not fill the server's log with
/// their notes ("only 2 cards available"). The server's console goes through this writer: what a thread writes while it
/// plays pretend games (<see cref="Hush"/>) is dropped, everything else passes.
/// </summary>
public sealed class QuietConsole : TextWriter
{
    private readonly TextWriter _real;

    [ThreadStatic] private static int _hushed;

    private QuietConsole(TextWriter real) => _real = real;

    /// <summary>Puts it in front of the console (once; the server's start does it, and the tests need not).</summary>
    public static void Install()
    {
        if (!_installed) Console.SetOut(TextWriter.Synchronized(new QuietConsole(Console.Out)));
        _installed = true;
    }

    private static bool _installed;

    /// <summary>Until it is disposed, this thread's lines are dropped. Never across an await.</summary>
    public static IDisposable Hush()
    {
        _hushed++;
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        public void Dispose() => _hushed--;
    }

    public override Encoding Encoding => _real.Encoding;
    public override void Write(char value) { if (_hushed == 0) _real.Write(value); }
    public override void Write(string? value) { if (_hushed == 0) _real.Write(value); }
    public override void WriteLine(string? value) { if (_hushed == 0) _real.WriteLine(value); }
    public override void Flush() => _real.Flush();
}
