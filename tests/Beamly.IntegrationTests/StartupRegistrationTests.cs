using Beamly.Infrastructure.Startup;

namespace Beamly.IntegrationTests;

/// <summary>Uses a throwaway value name so the real "Beamly" entry is never touched.</summary>
public sealed class StartupRegistrationTests : IDisposable
{
    private readonly RegistryStartupRegistration _startup = new($"Beamly.Test.{Guid.NewGuid():N}");

    public void Dispose() => _startup.Disable();

    [Fact]
    public void Is_off_until_enabled()
    {
        Assert.False(_startup.IsEnabled);
        Assert.Null(_startup.RegisteredCommand);
    }

    [Fact]
    public void Enabling_registers_the_quoted_executable_path()
    {
        _startup.Enable(@"C:\Users\someone\AppData\Local\Beamly\Beamly.exe");

        Assert.True(_startup.IsEnabled);
        Assert.Equal("\"C:\\Users\\someone\\AppData\\Local\\Beamly\\Beamly.exe\"", _startup.RegisteredCommand);
    }

    [Fact]
    public void Disabling_removes_the_entry_and_is_safe_to_repeat()
    {
        _startup.Enable(@"C:\Beamly.exe");

        _startup.Disable();
        _startup.Disable();

        Assert.False(_startup.IsEnabled);
    }
}
