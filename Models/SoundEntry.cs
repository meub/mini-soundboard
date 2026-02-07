namespace MiniSoundboard.Models;

public class SoundEntry
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FilePath { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
}
