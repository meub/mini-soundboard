using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using System.Windows.Threading;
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
    private readonly DispatcherTimer _progressTimer;
    private AppSettings _settings;
    private SoundEntry? _currentlyPlayingSound;

    [ObservableProperty]
    private ObservableCollection<SoundEntry> _sounds = new();

    [ObservableProperty]
    private List<DeviceInfo> _renderDevices = new();

    [ObservableProperty]
    private List<DeviceInfo> _captureDevices = new();

    [ObservableProperty]
    private DeviceInfo? _selectedVirtualMicDevice;

    [ObservableProperty]
    private DeviceInfo? _selectedMonitorDevice;

    [ObservableProperty]
    private DeviceInfo? _selectedMicInputDevice;

    [ObservableProperty]
    private bool _monitorEnabled;

    [ObservableProperty]
    private bool _micPassthroughEnabled;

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

        _progressTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        _progressTimer.Tick += OnProgressTimerTick;

        _audioService.PlaybackFinished += OnPlaybackFinished;

        LogService.Log("Application started");
    }

    private void RefreshDevices()
    {
        RenderDevices = _audioService.GetRenderDevices();
        CaptureDevices = _audioService.GetCaptureDevices();

        SelectedVirtualMicDevice = RenderDevices.FirstOrDefault(d => d.Id == _settings.VirtualMicDeviceId)
                                   ?? RenderDevices.FirstOrDefault();
        SelectedMonitorDevice = RenderDevices.FirstOrDefault(d => d.Id == _settings.MonitorDeviceId)
                                ?? RenderDevices.FirstOrDefault();
        SelectedMicInputDevice = CaptureDevices.FirstOrDefault(d => d.Id == _settings.MicInputDeviceId);
        MonitorEnabled = _settings.MonitorEnabled;
        MicPassthroughEnabled = _settings.MicPassthroughEnabled;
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
        UpdatePassthroughPipeline();
    }

    partial void OnSelectedMonitorDeviceChanged(DeviceInfo? value)
    {
        _settings.MonitorDeviceId = value?.Id;
        SaveSettings();
    }

    partial void OnSelectedMicInputDeviceChanged(DeviceInfo? value)
    {
        _settings.MicInputDeviceId = value?.Id;
        SaveSettings();
        UpdatePassthroughPipeline();
    }

    partial void OnMonitorEnabledChanged(bool value)
    {
        _settings.MonitorEnabled = value;
        SaveSettings();
    }

    partial void OnMicPassthroughEnabledChanged(bool value)
    {
        _settings.MicPassthroughEnabled = value;
        SaveSettings();
        UpdatePassthroughPipeline();
    }

    partial void OnGlobalVolumeChanged(double value)
    {
        _settings.GlobalVolume = value;
        _audioService.SetVolume((float)value);
        SaveSettings();
    }

    private void UpdatePassthroughPipeline()
    {
        try
        {
            if (MicPassthroughEnabled && SelectedMicInputDevice != null && SelectedVirtualMicDevice != null)
            {
                _audioService.StartPassthrough(SelectedMicInputDevice.Id, SelectedVirtualMicDevice.Id);
                StatusText = "Mic passthrough active";
            }
            else
            {
                if (_audioService.IsPassthroughActive)
                {
                    _audioService.StopPassthrough();
                    StatusText = "Mic passthrough stopped";
                }
            }
        }
        catch (AudioDeviceException ex)
        {
            StatusText = ex.Message;
            MicPassthroughEnabled = false;
        }
        catch (AudioPlaybackException ex)
        {
            StatusText = $"Passthrough error: {ex.Message}";
            MicPassthroughEnabled = false;
        }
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
            ClearPlayingSound();
            _audioService.Play(
                sound.FilePath,
                SelectedVirtualMicDevice.Id,
                SelectedMonitorDevice?.Id,
                MonitorEnabled,
                (float)GlobalVolume);
            _currentlyPlayingSound = sound;
            _progressTimer.Start();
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
        _audioService.StopSound();
        ClearPlayingSound();
        StatusText = _audioService.IsPassthroughActive ? "Mic passthrough active" : "Stopped";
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

    private void OnProgressTimerTick(object? sender, EventArgs e)
    {
        if (_currentlyPlayingSound != null && _audioService.IsPlaying)
        {
            _currentlyPlayingSound.PlaybackProgress = _audioService.PlaybackProgress;
        }
        else
        {
            ClearPlayingSound();
        }
    }

    private void OnPlaybackFinished(object? sender, EventArgs e)
    {
        Application.Current?.Dispatcher.BeginInvoke(ClearPlayingSound);
    }

    private void ClearPlayingSound()
    {
        _progressTimer.Stop();
        if (_currentlyPlayingSound != null)
        {
            _currentlyPlayingSound.PlaybackProgress = 0;
            _currentlyPlayingSound = null;
        }
    }

    public void Cleanup()
    {
        _progressTimer.Stop();
        _audioService.Dispose();
        LogService.Log("Application shutting down");
    }
}
