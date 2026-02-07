using NAudio.CoreAudioApi;
using NAudio.Wave;

namespace MiniSoundboard.Services;

public class AudioService : IDisposable
{
    private WasapiOut? _virtualMicOut;
    private AudioFileReader? _virtualMicReader;
    private WasapiOut? _monitorOut;
    private AudioFileReader? _monitorReader;

    public List<DeviceInfo> GetRenderDevices()
    {
        var devices = new List<DeviceInfo>();
        try
        {
            var enumerator = new MMDeviceEnumerator();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            {
                devices.Add(new DeviceInfo
                {
                    Id = device.ID,
                    Name = device.FriendlyName
                });
            }
        }
        catch (Exception ex)
        {
            LogService.LogError("Failed to enumerate audio devices", ex);
        }
        return devices;
    }

    public void Play(string filePath, string? virtualMicDeviceId, string? monitorDeviceId, bool monitorEnabled, float volume)
    {
        Stop();

        var enumerator = new MMDeviceEnumerator();

        // Virtual mic output (required)
        if (virtualMicDeviceId != null)
        {
            try
            {
                var device = FindDevice(enumerator, virtualMicDeviceId);
                if (device != null)
                {
                    _virtualMicReader = new AudioFileReader(filePath) { Volume = volume };
                    _virtualMicOut = new WasapiOut(device, AudioClientShareMode.Shared, true, 150);
                    _virtualMicOut.PlaybackStopped += OnPlaybackStopped;
                    _virtualMicOut.Init(_virtualMicReader);
                    _virtualMicOut.Play();
                    LogService.Log($"Playing '{System.IO.Path.GetFileName(filePath)}' to virtual mic");
                }
                else
                {
                    LogService.LogError($"Virtual mic device not found: {virtualMicDeviceId}");
                    throw new AudioDeviceException("Virtual mic device not found. Please reselect your device.");
                }
            }
            catch (AudioDeviceException) { throw; }
            catch (Exception ex)
            {
                DisposeOutput(ref _virtualMicOut, ref _virtualMicReader);
                LogService.LogError($"Failed to play to virtual mic", ex);
                throw new AudioPlaybackException($"Failed to play audio: {ex.Message}", ex);
            }
        }

        // Monitor output (optional)
        if (monitorEnabled && monitorDeviceId != null)
        {
            try
            {
                var device = FindDevice(enumerator, monitorDeviceId);
                if (device != null)
                {
                    _monitorReader = new AudioFileReader(filePath) { Volume = volume };
                    _monitorOut = new WasapiOut(device, AudioClientShareMode.Shared, true, 150);
                    _monitorOut.Init(_monitorReader);
                    _monitorOut.Play();
                }
                else
                {
                    LogService.LogError($"Monitor device not found: {monitorDeviceId}");
                }
            }
            catch (Exception ex)
            {
                DisposeOutput(ref _monitorOut, ref _monitorReader);
                LogService.LogError("Failed to play to monitor device", ex);
            }
        }
    }

    public void Stop()
    {
        DisposeOutput(ref _virtualMicOut, ref _virtualMicReader);
        DisposeOutput(ref _monitorOut, ref _monitorReader);
    }

    public void SetVolume(float volume)
    {
        if (_virtualMicReader != null) _virtualMicReader.Volume = volume;
        if (_monitorReader != null) _monitorReader.Volume = volume;
    }

    public bool IsPlaying =>
        _virtualMicOut?.PlaybackState == PlaybackState.Playing;

    public event EventHandler? PlaybackFinished;

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        PlaybackFinished?.Invoke(this, EventArgs.Empty);
    }

    private static MMDevice? FindDevice(MMDeviceEnumerator enumerator, string deviceId)
    {
        try
        {
            return enumerator.GetDevice(deviceId);
        }
        catch (Exception ex)
        {
            LogService.LogError($"Device lookup failed for '{deviceId}'", ex);
            return null;
        }
    }

    private static void DisposeOutput(ref WasapiOut? output, ref AudioFileReader? reader)
    {
        try
        {
            if (output != null)
            {
                if (output.PlaybackState == PlaybackState.Playing)
                    output.Stop();
                output.Dispose();
                output = null;
            }
        }
        catch (Exception ex)
        {
            LogService.LogError("Error disposing audio output", ex);
            output = null;
        }

        try
        {
            if (reader != null)
            {
                reader.Dispose();
                reader = null;
            }
        }
        catch (Exception ex)
        {
            LogService.LogError("Error disposing audio reader", ex);
            reader = null;
        }
    }

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }
}

public class DeviceInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;

    public override string ToString() => Name;
}

public class AudioDeviceException : Exception
{
    public AudioDeviceException(string message) : base(message) { }
}

public class AudioPlaybackException : Exception
{
    public AudioPlaybackException(string message, Exception inner) : base(message, inner) { }
}
