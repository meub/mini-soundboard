using CommunityToolkit.Mvvm.ComponentModel;

namespace MiniSoundboard.Models;

public partial class SoundEntry : ObservableObject
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string FilePath { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;

    [ObservableProperty]
    private double _playbackProgress;
}
