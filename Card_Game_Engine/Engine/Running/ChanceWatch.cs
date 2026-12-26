namespace Card_Game_Engine.Engine.Running;

/// <summary>Tells whether chance was asked. The numbers come from another source of chance when one is given.</summary>
public sealed class ChanceWatch(Random? source = null) : Random
{
    public bool Used { get; set; }

    public override int Next() => Note(source?.Next() ?? base.Next());
    public override int Next(int maxValue) => Note(source?.Next(maxValue) ?? base.Next(maxValue));
    public override int Next(int minValue, int maxValue) => Note(source?.Next(minValue, maxValue) ?? base.Next(minValue, maxValue));
    public override double NextDouble() => Note(source?.NextDouble() ?? base.NextDouble());

    private T Note<T>(T value)
    {
        Used = true;
        return value;
    }
}
