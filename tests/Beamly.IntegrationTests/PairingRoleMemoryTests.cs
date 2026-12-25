using Beamly.Domain.Ports;
using Beamly.Infrastructure.WifiDirect;

namespace Beamly.IntegrationTests;

/// <summary>
/// Windows keeps who runs the Wi-Fi Direct group in the pairing, so Beamly remembers which role each pairing was
/// made with and pairs again when the user's choice differs.
/// </summary>
public sealed class PairingRoleMemoryTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), $"beamly-pairings-{Guid.NewGuid():N}");

    private string FilePath => Path.Combine(_folder, "pairings.json");

    public void Dispose()
    {
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public void Remembers_the_role_a_projector_was_paired_with()
    {
        new PairingRoleMemory(FilePath).Remember("wfd#1", LinkOwner.Projector);

        Assert.Equal(LinkOwner.Projector, new PairingRoleMemory(FilePath).Recall("wfd#1"));
        Assert.Null(new PairingRoleMemory(FilePath).Recall("wfd#2"));
    }

    [Fact]
    public void Knows_nothing_when_the_file_is_damaged()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(FilePath, "{ not json");

        Assert.Null(new PairingRoleMemory(FilePath).Recall("wfd#1"));
    }

    [Theory]
    [InlineData(false, null, LinkOwner.Projector, false)] // not paired: a fresh pairing uses the wanted role anyway
    [InlineData(true, LinkOwner.Projector, LinkOwner.Projector, false)]
    [InlineData(true, LinkOwner.ThisPc, LinkOwner.Projector, true)]
    [InlineData(true, LinkOwner.Projector, LinkOwner.ThisPc, true)]
    [InlineData(true, null, LinkOwner.Projector, true)] // paired before Beamly remembered roles (made with this PC in charge)
    [InlineData(true, null, LinkOwner.ThisPc, false)]
    public void Pairs_again_only_when_the_remembered_role_differs(bool isPaired, LinkOwner? remembered, LinkOwner wanted, bool expected) =>
        Assert.Equal(expected, PairingRoleMemory.MustPairAgain(isPaired, remembered, wanted));
}
