namespace Card_Game_Engine.Models.Global.Classes;

public class Trigger
{
    /// <summary>Which trigger it is; <see cref="NothingChosen.Id"/> when the file says null (nothing chosen yet, v0.49).</summary>
    [System.Text.Json.Serialization.JsonConverter(typeof(StepIdConverter))]
    public int Id { get; set; }
    public List<Parameter> Parameters { get; set; } = new List<Parameter>();

    public override string ToString()
    {
        var parameters = string.Join(", ", Parameters.Select(p => p.ToString()));
        return $"Trigger Id: {Id}, Parameters: [{parameters}]";
    }
}