using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MiniSoundboard.Models;

namespace MiniSoundboard.ViewModels;

public partial class SettingsViewModel : ObservableObject
{
    [ObservableProperty]
    private ObservableCollection<SoundEntry> _sounds;

    [ObservableProperty]
    private SoundEntry? _selectedSound;

    [ObservableProperty]
    private bool _stopOnNewPlay;

    public SettingsViewModel(ObservableCollection<SoundEntry> sounds, bool stopOnNewPlay)
    {
        _sounds = new ObservableCollection<SoundEntry>(sounds);
        _stopOnNewPlay = stopOnNewPlay;
    }

    [RelayCommand]
    private void MoveUp(SoundEntry? sound)
    {
        if (sound == null) return;
        var index = Sounds.IndexOf(sound);
        if (index > 0)
        {
            Sounds.Move(index, index - 1);
        }
    }

    [RelayCommand]
    private void MoveDown(SoundEntry? sound)
    {
        if (sound == null) return;
        var index = Sounds.IndexOf(sound);
        if (index < Sounds.Count - 1)
        {
            Sounds.Move(index, index + 1);
        }
    }

    [RelayCommand]
    private void RemoveSound(SoundEntry? sound)
    {
        if (sound == null) return;
        Sounds.Remove(sound);
    }
}
