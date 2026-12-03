namespace PanoramicAdmin.Models;

public class MasterBot
{
    public int Id { get; set; }
    public required string BotKey { get; set; }
    public required string TriggerWords { get; set; }
    public required string FilterValue { get; set; }
    public bool Active { get; set; } = true;
}
