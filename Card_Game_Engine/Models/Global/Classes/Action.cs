namespace Card_Game_Engine.Models.Global.Classes;

public class Action
{
    public int Id { get; set; }
    public List<Parameter> Parameters { get; set; } = new List<Parameter>();

    /// <summary>
    /// "For each row" (v0.45): the name of a table. When the game is loaded this part is written once for every
    /// row, with the row's values where it names a column ([Hand]). See Engine/Tables/TableOpening.
    /// </summary>
    public string? Each { get; set; }


    public override bool Equals(object? obj)
    {
        if (obj is Action other)
        {
            return Id == other.Id && Parameters.SequenceEqual(other.Parameters);
        }

        return false;
    }

    public override int GetHashCode()
    {
        int hash = Id;
        foreach (var parameter in Parameters)
        {
            hash = HashCode.Combine(hash, parameter);
        }

        return hash;
    }

    public override string ToString()
    {
        var parameters = string.Join(", ", Parameters.Select(p => p.ToString()));
        return $"Action Id: {Id}, Parameters: [{parameters}]";
    }
}