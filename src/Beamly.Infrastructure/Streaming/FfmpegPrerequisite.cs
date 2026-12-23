using Beamly.Domain.Ports;

namespace Beamly.Infrastructure.Streaming;

/// <summary>Checks the same places the streamer looks for ffmpeg.</summary>
public sealed class FfmpegPrerequisite(string? explicitPath = null) : IStreamerPrerequisite
{
    public bool IsInstalled => FfmpegLocator.Find(explicitPath) is not null;
}
