using DevEnv.CommandLib;
using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.MCP.Server.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.MCP.Server;

public class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.InputEncoding = System.Text.Encoding.UTF8;
        Console.OutputEncoding = System.Text.Encoding.UTF8;

        using var host = CreateHost(args);
        using var shutdownCts = new CancellationTokenSource();
        ConsoleCancelEventHandler cancelHandler = (_, e) =>
        {
            e.Cancel = true;
            shutdownCts.Cancel();
        };
        Console.CancelKeyPress += cancelHandler;

        Task parentMonitorTask = Task.CompletedTask;
        var logger = host.Services.GetRequiredService<ILogger<Program>>();
        try
        {
            using var scope = host.Services.CreateScope();
            var mcpServer = scope.ServiceProvider.GetRequiredService<McpServer>();

            logger.LogInformation("=== DevEnv MCP Server v1.2 Starting ===");
            logger.LogInformation("Process ID: {ProcessId}", Environment.ProcessId);
            logger.LogInformation("Current Directory: {CurrentDirectory}", Environment.CurrentDirectory);
            logger.LogInformation("Stdin IsInputRedirected: {IsInputRedirected}", Console.IsInputRedirected);
            logger.LogInformation("Stdout IsOutputRedirected: {IsOutputRedirected}", Console.IsOutputRedirected);

            parentMonitorTask = MonitorParentProcessAsync(logger, shutdownCts);

            logger.LogInformation("Waiting for MCP requests on stdin...");
            logger.LogInformation("========================================");

            int messageCount = 0;
            try
            {
                string? line;
                while ((line = await Console.In.ReadLineAsync(shutdownCts.Token)) != null)
                {
                    if (!string.IsNullOrWhiteSpace(line))
                    {
                        messageCount++;
                        logger.LogInformation("Received MCP message #{MessageCount}", messageCount);

                        try
                        {
                            await mcpServer.ProcessRequestAsync(line, shutdownCts.Token);
                            logger.LogInformation("Handled MCP message #{MessageCount}", messageCount);
                        }
                        catch (Exception ex)
                        {
                            logger.LogError(ex, "Error processing message #{MessageCount}: {Message}", messageCount, ex.Message);
                        }
                    }
                }

                logger.LogInformation("!!! stdin closed (EOF), exiting...");
            }
            catch (OperationCanceledException) when (shutdownCts.IsCancellationRequested)
            {
                logger.LogInformation("!!! Shutdown requested (Ctrl+C), exiting...");
            }

            logger.LogInformation("Server shutting down after {MessageCount} messages", messageCount);
            return 0;
        }
        catch (OperationCanceledException) when (shutdownCts.IsCancellationRequested)
        {
            logger.LogInformation("Server shutdown requested.");
            return 0;
        }
        catch (Exception ex)
        {
            logger.LogCritical(ex, "Fatal error in MCP Server");
            return 1;
        }
        finally
        {
            shutdownCts.Cancel();
            Console.CancelKeyPress -= cancelHandler;
            await parentMonitorTask.ConfigureAwait(false);
        }
    }

    private static IHost CreateHost(string[] args)
    {
        return Host.CreateDefaultBuilder(args)
            .ConfigureLogging(logging =>
            {
                logging.ClearProviders();
                // DEVENV_MCP_LOG_PATH overrides the default; the PID suffix keeps
                // concurrently running server instances from clobbering each other's log.
                var logPath = Environment.GetEnvironmentVariable("DEVENV_MCP_LOG_PATH");
                if (string.IsNullOrWhiteSpace(logPath))
                    logPath = Path.Combine(Path.GetTempPath(), $"DevEnvMcpServer_{Environment.ProcessId}.log");
                logging.AddProvider(new FileLoggerProvider(logPath));
                logging.SetMinimumLevel(LogLevel.Information);
            })
            .ConfigureServices(services =>
            {

                services.AddSingleton<ICommandFactory, DefaultCommandFactory>();

                // Register an IMcpToolHandler implementation here to expose a tool.

                services.AddScoped<McpServer>();
            })
            .Build();
    }

    private static async Task MonitorParentProcessAsync(ILogger logger, CancellationTokenSource shutdownCts)
    {
        var cancellationToken = shutdownCts.Token;
        try
        {
            var parentProcessId = ParentProcessResolver.GetParentProcessId(logger);
            if (parentProcessId <= 0)
            {
                logger.LogWarning("Could not determine parent process ID. Parent monitoring disabled.");
                return;
            }

            logger.LogInformation("Monitoring parent process ID: {ParentProcessId}", parentProcessId);
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    using var parentProcess = System.Diagnostics.Process.GetProcessById(parentProcessId);
                    if (parentProcess.HasExited)
                    {
                        logger.LogInformation("Parent process {ParentProcessId} has exited. Shutting down.", parentProcessId);
                        shutdownCts.Cancel();
                        return;
                    }
                }
                catch (ArgumentException)
                {
                    logger.LogInformation("Parent process {ParentProcessId} no longer exists. Shutting down.", parentProcessId);
                    shutdownCts.Cancel();
                    return;
                }
                catch (Exception ex)
                {
                    logger.LogWarning(ex, "Error checking parent process status");
                }

                await Task.Delay(TimeSpan.FromSeconds(10), cancellationToken).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Error in parent process monitor");
        }
    }
}
