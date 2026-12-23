using ElfinFlip.Application.Probing;
using ElfinFlip.Domain.Rtsp;
using ElfinFlip.Infrastructure.Rtsp;
using NetArchTest.Rules;

namespace ElfinFlip.ArchitectureTests;

public sealed class LayeringTests
{
    private const string Application = "ElfinFlip.Application";
    private const string Infrastructure = "ElfinFlip.Infrastructure";
    private const string Cli = "ElfinFlip.Cli";
    private const string Tray = "ElfinFlip.Tray";
    private const string TrayAssemblyName = "ElfinFlip"; // the tray exe's assembly name

    // Concrete platform/transport APIs that must stay in Infrastructure.
    private static readonly string[] PlatformNamespaces = ["Windows", "WinRT", "System.Net.Sockets", "System.Windows.Forms", "NAudio"];

    [Fact]
    public void Domain_has_no_outward_dependencies()
    {
        var result = Types.InAssembly(typeof(RtspMessage).Assembly)
            .ShouldNot().HaveDependencyOnAny([Application, Infrastructure, Cli, Tray, .. PlatformNamespaces])
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Application_depends_only_on_domain_abstractions()
    {
        var result = Types.InAssembly(typeof(ProbeSinkUseCase).Assembly)
            .ShouldNot().HaveDependencyOnAny([Infrastructure, Cli, Tray, .. PlatformNamespaces])
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Presentation_apps_do_not_depend_on_each_other()
    {
        var tray = Types.InAssembly(System.Reflection.Assembly.Load(TrayAssemblyName)).ShouldNot().HaveDependencyOn(Cli).GetResult();
        var cli = Types.InAssembly(typeof(ElfinFlip.Cli.SyncProgress).Assembly).ShouldNot().HaveDependencyOn(Tray).GetResult();

        Assert.True(tray.IsSuccessful, Describe(tray));
        Assert.True(cli.IsSuccessful, Describe(cli));
    }

    [Fact]
    public void Application_modules_do_not_reach_into_each_other()
    {
        var result = Types.InAssembly(typeof(ProbeSinkUseCase).Assembly)
            .That().ResideInNamespace($"{Application}.Negotiation")
            .ShouldNot().HaveDependencyOn($"{Application}.Probing")
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Infrastructure_implements_domain_ports_without_knowing_application_or_presentation()
    {
        var result = Types.InAssembly(typeof(TcpRtspListenerFactory).Assembly)
            .ShouldNot().HaveDependencyOnAny(Application, Cli, Tray)
            .GetResult();

        Assert.True(result.IsSuccessful, Describe(result));
    }

    [Fact]
    public void Public_infrastructure_classes_are_port_implementations()
    {
        // Anything the composition root can new up must implement a domain port; helpers stay internal.
        var offenders = typeof(TcpRtspListenerFactory).Assembly.GetExportedTypes()
            .Where(t => t.IsClass && !IsConfigurationRecord(t))
            .Where(t => !t.GetInterfaces().Any(i => i.Namespace == "ElfinFlip.Domain.Ports"))
            .Select(t => t.FullName)
            .ToList();

        Assert.True(offenders.Count == 0, "Not a port implementation: " + string.Join(", ", offenders));
    }

    private static bool IsConfigurationRecord(Type type) =>
        type.Name.EndsWith("Options", StringComparison.Ordinal) && type.GetMethod("<Clone>$") is not null;

    private static string Describe(TestResult result) =>
        "Violations: " + string.Join(", ", result.FailingTypeNames ?? []);
}
