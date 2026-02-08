using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace MiniSoundboard.Services;

public class AudioService : IDisposable
{
    // Persistent mixer pipeline (virtual mic output)
    private WasapiCapture? _micCapture;
    private BufferedWaveProvider? _micBuffer;
    private MixingSampleProvider? _mixer;
    private WasapiOut? _virtualMicOut;
    private bool _passthroughActive;

    // Current sound effect in mixer
    private AudioFileReader? _soundReader;
    private ISampleProvider? _soundSampleProvider;

    // Ephemeral virtual mic output (when passthrough is off)
    private WasapiOut? _ephemeralVirtualMicOut;
    private AudioFileReader? _ephemeralVirtualMicReader;

    // Monitor output (always ephemeral, sound only)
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
            LogService.LogError("Failed to enumerate render devices", ex);
        }
        return devices;
    }

    public List<DeviceInfo> GetCaptureDevices()
    {
        var devices = new List<DeviceInfo>();
        try
        {
            var enumerator = new MMDeviceEnumerator();
            foreach (var device in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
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
            LogService.LogError("Failed to enumerate capture devices", ex);
        }
        return devices;
    }

    public void StartPassthrough(string micDeviceId, string virtualMicDeviceId)
    {
        StopPassthrough();

        var enumerator = new MMDeviceEnumerator();

        var micDevice = FindDevice(enumerator, micDeviceId);
        if (micDevice == null)
        {
            LogService.LogError($"Mic input device not found: {micDeviceId}");
            throw new AudioDeviceException("Mic input device not found. Please reselect your device.");
        }

        var virtualMicDevice = FindDevice(enumerator, virtualMicDeviceId);
        if (virtualMicDevice == null)
        {
            LogService.LogError($"Virtual mic device not found: {virtualMicDeviceId}");
            throw new AudioDeviceException("Virtual mic device not found. Please reselect your device.");
        }

        try
        {
            // Create output first to get the target format
            _virtualMicOut = new WasapiOut(virtualMicDevice, AudioClientShareMode.Shared, true, 150);
            var outputFormat = _virtualMicOut.OutputWaveFormat;

            // Mixer runs at the output device's format (sample rate + channels)
            var mixerFormat = WaveFormat.CreateIeeeFloatWaveFormat(outputFormat.SampleRate, outputFormat.Channels);
            _mixer = new MixingSampleProvider(mixerFormat) { ReadFully = true };

            // Set up mic capture
            _micCapture = new WasapiCapture(micDevice) { ShareMode = AudioClientShareMode.Shared };
            _micCapture.DataAvailable += OnMicDataAvailable;

            // Buffer for mic data in capture format
            _micBuffer = new BufferedWaveProvider(_micCapture.WaveFormat)
            {
                DiscardOnBufferOverflow = true
            };

            // Convert mic buffer to sample provider and resample/channel-convert to match mixer
            ISampleProvider micSample = ConvertToMatchMixer(_micBuffer.ToSampleProvider(), mixerFormat);
            _mixer.AddMixerInput(micSample);

            // Start the pipeline
            _virtualMicOut.Init(_mixer);
            _virtualMicOut.Play();
            _micCapture.StartRecording();

            _passthroughActive = true;
            LogService.Log("Mic passthrough started");
        }
        catch (AudioDeviceException) { throw; }
        catch (Exception ex)
        {
            StopPassthrough();
            LogService.LogError("Failed to start mic passthrough", ex);
            throw new AudioPlaybackException($"Failed to start mic passthrough: {ex.Message}", ex);
        }
    }

    public void StopPassthrough()
    {
        _passthroughActive = false;

        // Remove sound from mixer if present
        RemoveSoundFromMixer();

        try
        {
            if (_micCapture != null)
            {
                _micCapture.StopRecording();
                _micCapture.DataAvailable -= OnMicDataAvailable;
                _micCapture.Dispose();
                _micCapture = null;
            }
        }
        catch (Exception ex)
        {
            LogService.LogError("Error disposing mic capture", ex);
            _micCapture = null;
        }

        _micBuffer = null;

        try
        {
            if (_virtualMicOut != null)
            {
                if (_virtualMicOut.PlaybackState == PlaybackState.Playing)
                    _virtualMicOut.Stop();
                _virtualMicOut.Dispose();
                _virtualMicOut = null;
            }
        }
        catch (Exception ex)
        {
            LogService.LogError("Error disposing virtual mic output", ex);
            _virtualMicOut = null;
        }

        _mixer = null;

        LogService.Log("Mic passthrough stopped");
    }

    private void OnMicDataAvailable(object? sender, WaveInEventArgs e)
    {
        _micBuffer?.AddSamples(e.Buffer, 0, e.BytesRecorded);
    }

    public void Play(string filePath, string? virtualMicDeviceId, string? monitorDeviceId, bool monitorEnabled, float volume)
    {
        // Stop any current sound (but preserve passthrough)
        StopSound();

        var enumerator = new MMDeviceEnumerator();

        // Virtual mic output
        if (virtualMicDeviceId != null)
        {
            try
            {
                if (_passthroughActive && _mixer != null)
                {
                    // Mixer is active — add sound as a mixer input
                    _soundReader = new AudioFileReader(filePath) { Volume = volume };
                    var mixerFormat = _mixer.WaveFormat;
                    ISampleProvider soundSample = ConvertToMatchMixer(_soundReader, mixerFormat);

                    // Wrap in notifying provider to detect when sound finishes
                    var notifying = new NotifyingSampleProvider(soundSample);
                    notifying.Finished += OnSoundFinishedInMixer;
                    _soundSampleProvider = notifying;

                    _mixer.AddMixerInput(_soundSampleProvider);
                    LogService.Log($"Playing '{System.IO.Path.GetFileName(filePath)}' into mixer");
                }
                else
                {
                    // No mixer — ephemeral output (original behavior)
                    var device = FindDevice(enumerator, virtualMicDeviceId);
                    if (device != null)
                    {
                        _ephemeralVirtualMicReader = new AudioFileReader(filePath) { Volume = volume };
                        _ephemeralVirtualMicOut = new WasapiOut(device, AudioClientShareMode.Shared, true, 150);
                        _ephemeralVirtualMicOut.PlaybackStopped += OnPlaybackStopped;
                        _ephemeralVirtualMicOut.Init(_ephemeralVirtualMicReader);
                        _ephemeralVirtualMicOut.Play();
                        LogService.Log($"Playing '{System.IO.Path.GetFileName(filePath)}' to virtual mic (ephemeral)");
                    }
                    else
                    {
                        LogService.LogError($"Virtual mic device not found: {virtualMicDeviceId}");
                        throw new AudioDeviceException("Virtual mic device not found. Please reselect your device.");
                    }
                }
            }
            catch (AudioDeviceException) { throw; }
            catch (Exception ex)
            {
                RemoveSoundFromMixer();
                DisposeOutput(ref _ephemeralVirtualMicOut, ref _ephemeralVirtualMicReader);
                LogService.LogError("Failed to play to virtual mic", ex);
                throw new AudioPlaybackException($"Failed to play audio: {ex.Message}", ex);
            }
        }

        // Monitor output (always ephemeral, sound only — never includes mic)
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

    /// <summary>
    /// Stops only the current sound effect. Preserves mic passthrough if active.
    /// </summary>
    public void StopSound()
    {
        RemoveSoundFromMixer();
        DisposeOutput(ref _ephemeralVirtualMicOut, ref _ephemeralVirtualMicReader);
        DisposeOutput(ref _monitorOut, ref _monitorReader);
    }

    /// <summary>
    /// Stops everything including passthrough. Used on app shutdown.
    /// </summary>
    public void Stop()
    {
        StopSound();
        StopPassthrough();
    }

    public void SetVolume(float volume)
    {
        if (_soundReader != null) _soundReader.Volume = volume;
        if (_ephemeralVirtualMicReader != null) _ephemeralVirtualMicReader.Volume = volume;
        if (_monitorReader != null) _monitorReader.Volume = volume;
    }

    public bool IsPlaying =>
        _ephemeralVirtualMicOut?.PlaybackState == PlaybackState.Playing ||
        _soundReader != null;

    public bool IsPassthroughActive => _passthroughActive;

    /// <summary>
    /// Returns current playback progress as 0.0–1.0, or 0 if nothing is playing.
    /// </summary>
    public double PlaybackProgress
    {
        get
        {
            var reader = _soundReader ?? _ephemeralVirtualMicReader;
            if (reader == null || reader.TotalTime.TotalSeconds < 0.01)
                return 0;
            return Math.Clamp(reader.CurrentTime.TotalSeconds / reader.TotalTime.TotalSeconds, 0, 1);
        }
    }

    public event EventHandler? PlaybackFinished;

    private void OnPlaybackStopped(object? sender, StoppedEventArgs e)
    {
        PlaybackFinished?.Invoke(this, EventArgs.Empty);
    }

    private void OnSoundFinishedInMixer(object? sender, EventArgs e)
    {
        // Sound finished naturally in the mixer — clean up on a background thread
        // to avoid deadlock (this callback comes from the audio thread)
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            RemoveSoundFromMixer();
            PlaybackFinished?.Invoke(this, EventArgs.Empty);
        });
    }

    private void RemoveSoundFromMixer()
    {
        if (_soundSampleProvider != null && _mixer != null)
        {
            try
            {
                _mixer.RemoveMixerInput(_soundSampleProvider);
            }
            catch (Exception ex)
            {
                LogService.LogError("Error removing sound from mixer", ex);
            }
        }
        _soundSampleProvider = null;

        try
        {
            if (_soundReader != null)
            {
                _soundReader.Dispose();
                _soundReader = null;
            }
        }
        catch (Exception ex)
        {
            LogService.LogError("Error disposing sound reader", ex);
            _soundReader = null;
        }
    }

    /// <summary>
    /// Converts a sample provider to match the mixer's sample rate and channel count.
    /// </summary>
    private static ISampleProvider ConvertToMatchMixer(ISampleProvider source, WaveFormat mixerFormat)
    {
        var result = source;

        // Resample if needed
        if (result.WaveFormat.SampleRate != mixerFormat.SampleRate)
        {
            result = new WdlResamplingSampleProvider(result, mixerFormat.SampleRate);
        }

        // Channel conversion if needed
        if (result.WaveFormat.Channels == 1 && mixerFormat.Channels == 2)
        {
            result = new MonoToStereoSampleProvider(result);
        }
        else if (result.WaveFormat.Channels == 2 && mixerFormat.Channels == 1)
        {
            result = new StereoToMonoSampleProvider(result);
        }

        return result;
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

    /// <summary>
    /// Wraps an ISampleProvider and raises Finished when it returns 0 samples (end of stream).
    /// </summary>
    private class NotifyingSampleProvider : ISampleProvider
    {
        private readonly ISampleProvider _source;
        private bool _finished;

        public WaveFormat WaveFormat => _source.WaveFormat;
        public event EventHandler? Finished;

        public NotifyingSampleProvider(ISampleProvider source)
        {
            _source = source;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            if (_finished) return 0;

            int read = _source.Read(buffer, offset, count);
            if (read == 0)
            {
                _finished = true;
                Finished?.Invoke(this, EventArgs.Empty);
            }
            return read;
        }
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
