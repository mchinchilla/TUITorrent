using System.ComponentModel;
using System.Runtime.InteropServices;
using Serilog;
using Spectre.Console;
using Spectre.Console.Cli;
using TUITorrent.Infrastructure.Daemon;
using TUITorrent.Infrastructure.Torrent;

namespace TUITorrent.Presentation.Commands;

public class DaemonStartCommand : AsyncCommand<DaemonStartCommand.Settings>
{
    public class Settings : CommandSettings
    {
        [CommandOption("--exit-when-done")]
        [Description("Automatically shut down the daemon when all downloads complete")]
        public bool ExitWhenDone { get; set; }
    }

    public override async Task<int> ExecuteAsync(
        CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        var logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .WriteTo.File(
                Path.Combine(DaemonPaths.ConfigDir, "daemon.log"),
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 7)
            .CreateLogger();

        await using var manager = new MonoTorrentManager();
        await using var server = new DaemonServer(manager, logger);

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        // Ctrl+C (SIGINT) and SIGTERM (kill, systemctl stop, system shutdown) both
        // take the graceful path: persist state, stop torrents, remove socket/pid/lock.
        // Registrations are declared after cts so they are disposed before it.
        void OnShutdownSignal(PosixSignalContext ctx)
        {
            ctx.Cancel = true; // suppress the default "terminate now" behavior
            logger.Information("Received {Signal}, shutting down", ctx.Signal);
            AnsiConsole.MarkupLine("[yellow]Shutting down daemon...[/]");
            cts.Cancel();
        }

        using var sigint = PosixSignalRegistration.Create(PosixSignal.SIGINT, OnShutdownSignal);
        using var sigterm = PosixSignalRegistration.Create(PosixSignal.SIGTERM, OnShutdownSignal);

        try
        {
            AnsiConsole.MarkupLine(settings.ExitWhenDone
                ? "[cyan]Starting TUITorrent daemon (exit-when-done)...[/]"
                : "[cyan]Starting TUITorrent daemon...[/]");

            await server.RunAsync(cts.Token, exitWhenDone: settings.ExitWhenDone, onReady: () =>
            {
                AnsiConsole.MarkupLine($"[green]Daemon ready.[/] PID: [bold]{Environment.ProcessId}[/]");
                AnsiConsole.MarkupLine("[dim]Press Ctrl+C to stop.[/]");
            });

            AnsiConsole.MarkupLine("[green]Daemon stopped.[/]");
            return 0;
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already running"))
        {
            AnsiConsole.MarkupLine($"[red]{ex.Message}[/]");
            return 1;
        }
    }
}

public class DaemonStopCommand : AsyncCommand<DaemonStopCommand.Settings>
{
    private readonly DaemonClient _daemonClient;

    public DaemonStopCommand(DaemonClient daemonClient)
    {
        _daemonClient = daemonClient;
    }

    public class Settings : CommandSettings;

    public override async Task<int> ExecuteAsync(
        CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        try
        {
            await _daemonClient.ShutdownAsync(cancellationToken);
            AnsiConsole.MarkupLine("[green]Daemon stopped.[/]");
        }
        catch
        {
            AnsiConsole.MarkupLine("[yellow]Daemon is not running.[/]");
        }
        return 0;
    }
}

public class DaemonStatusCommand : AsyncCommand<DaemonStatusCommand.Settings>
{
    public class Settings : CommandSettings;

    public override async Task<int> ExecuteAsync(
        CommandContext context, Settings settings, CancellationToken cancellationToken)
    {
        if (!File.Exists(DaemonPaths.PidFile) || !File.Exists(DaemonPaths.SocketPath))
        {
            AnsiConsole.MarkupLine("[yellow]Daemon is not running.[/]");
            return 1;
        }

        var pid = await File.ReadAllTextAsync(DaemonPaths.PidFile, cancellationToken);
        AnsiConsole.MarkupLine($"[green]Daemon is running.[/] PID: [bold]{pid.Trim()}[/]");
        AnsiConsole.MarkupLine($"[dim]Socket: {DaemonPaths.SocketPath}[/]");
        return 0;
    }
}
