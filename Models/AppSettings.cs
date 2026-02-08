namespace MiniSoundboard.Models;

public class AppSettings
{
    public string? VirtualMicDeviceId { get; set; }
    public bool MonitorEnabled { get; set; }
    public string? MonitorDeviceId { get; set; }
    public string? MicInputDeviceId { get; set; }
    public bool MicPassthroughEnabled { get; set; }
    public double GlobalVolume { get; set; } = 0.85;
    public bool StopOnNewPlay { get; set; } = true;
    public List<SoundEntry> Sounds { get; set; } = new();
}
