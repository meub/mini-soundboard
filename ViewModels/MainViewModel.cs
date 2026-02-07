using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using MiniSoundboard.Models;
using MiniSoundboard.Services;

namespace MiniSoundboard.ViewModels;

public partial class MainViewModel : ObservableObject
{
    private readonly SettingsService _settingsService = new();
    private readonly AudioService _audioService = new();
    private AppSettings _settings;

    [ObservableProperty]
    private ObservableCollection<SoundEntry> _sounds = new();

    [ObservableProperty]
    private List<DeviceInfo> _renderDevices = new();

    [ObservableProperty]
    private DeviceInfo? _selectedVirtualMicDevice;

    [ObservableProperty]
    private DeviceInfo? _selectedMonitorDevice;

    [ObservableProperty]
    private bool _monitorEnabled;

    [ObservableProperty]
    private double _globalVolume;

    [ObservableProperty]
    private string _statusText = "Ready";

    public MainViewModel()
    {
        _settings = _settingsService.Load();
        _globalVolume = _settings.GlobalVolume;
        RefreshDevices();
        LoadSoundsFromSettings();
        LogService.Log("Application started");
    }

    private void RefreshDevices()
    {
        RenderDevices = _audioService.GetRenderDevices();
        SelectedVirtualMicDevice = RenderDevices.FirstOrDefault(d => d.Id == _settings.VirtualMicDeviceId)
                                   ?? RenderDevices.FirstOrDefault();
        SelectedMonitorDevice = RenderDevices.FirstOrDefault(d => d.Id == _settings.MonitorDeviceId)
                                ?? RenderDevices.FirstOrDefault();
        MonitorEnabled = _settings.MonitorEnabled;
    }

    private void LoadSoundsFromSettings()
    {
        Sounds.Clear();
        foreach (var sound in _settings.Sounds)
            Sounds.Add(sound);
    }

    partial void OnSelectedVirtualMicDeviceChanged(DeviceInfo? value)
    {
        _settings.VirtualMicDeviceId = value?.Id;
        SaveSettings();
    }

    partial void OnSelectedMonitorDeviceChanged(DeviceInfo? value)
    {
        _settings.MonitorDeviceId = value?.Id;
        SaveSettings();
    }

    partial void OnMonitorEnabledChanged(bool value)
    {
        _settings.MonitorEnabled = value;
        SaveSettings();
    }

    partial void OnGlobalVolumeChanged(double value)
    {
        _settings.GlobalVolume = value;
        _audioService.SetVolume((float)value);
        SaveSettings();
    }

    [RelayCommand]
    private void AddSounds()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "Audio files (*.mp3;*.wav)|*.mp3;*.wav",
            Multiselect = true,
            Title = "Select sound files"
        };

        if (dialog.ShowDialog() == true)
        {
            foreach (var file in dialog.FileNames)
                AddSoundFile(file);
        }
    }

    [RelayCommand]
    private void PlaySound(SoundEntry? sound)
    {
        if (sound == null) return;

        if (SelectedVirtualMicDevice == null)
        {
            StatusText = "No virtual mic device selected";
            return;
        }

        if (!File.Exists(sound.FilePath))
        {
            StatusText = $"File missing: {sound.DisplayName}";
            LogService.LogError($"Sound file not found: {sound.FilePath}");
            return;
        }

        try
        {
            _audioService.Play(
                sound.FilePath,
                SelectedVirtualMicDevice.Id,
                SelectedMonitorDevice?.Id,
                MonitorEnabled,
                (float)GlobalVolume);
            StatusText = $"Playing: {sound.DisplayName}";
        }
        catch (AudioDeviceException ex)
        {
            StatusText = ex.Message;
            MessageBox.Show(ex.Message, "Device Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        catch (AudioPlaybackException ex)
        {
            StatusText = $"Playback error: {sound.DisplayName}";
            MessageBox.Show(ex.Message, "Playback Error", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    [RelayCommand]
    private void RemoveSound(SoundEntry? sound)
    {
        if (sound == null) return;
        Sounds.Remove(sound);
        _settings.Sounds.Remove(sound);
        SaveSettings();
    }

    [RelayCommand]
    private void StopPlayback()
    {
        _audioService.Stop();
        StatusText = "Stopped";
    }

    [RelayCommand]
    private void OpenSettings()
    {
        var settingsVm = new SettingsViewModel(Sounds, _settings.StopOnNewPlay);
        var window = new Views.SettingsWindow
        {
            DataContext = settingsVm,
            Owner = Application.Current.MainWindow
        };

        if (window.ShowDialog() == true)
        {
            Sounds.Clear();
            _settings.Sounds.Clear();
            foreach (var sound in settingsVm.Sounds)
            {
                Sounds.Add(sound);
                _settings.Sounds.Add(sound);
            }
            _settings.StopOnNewPlay = settingsVm.StopOnNewPlay;
            SaveSettings();
        }
    }

    [RelayCommand]
    private void RefreshDeviceList()
    {
        RefreshDevices();
        StatusText = "Devices refreshed";
    }

    public void AddSoundFile(string filePath)
    {
        var entry = new SoundEntry
        {
            FilePath = filePath,
            DisplayName = Path.GetFileNameWithoutExtension(filePath)
        };
        Sounds.Add(entry);
        _settings.Sounds.Add(entry);
        SaveSettings();
    }

    public void HandleFileDrop(string[] files)
    {
        foreach (var file in files)
        {
            var ext = Path.GetExtension(file).ToLowerInvariant();
            if (ext is ".mp3" or ".wav")
                AddSoundFile(file);
        }
    }

    private void SaveSettings()
    {
        try
        {
            _settingsService.Save(_settings);
        }
        catch (Exception ex)
        {
            LogService.LogError("Failed to save settings", ex);
        }
    }

    public void Cleanup()
    {
        _audioService.Dispose();
        LogService.Log("Application shutting down");
    }
}
