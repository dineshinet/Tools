using DevEnv.CommandLib.MCP.Server;
using DevEnv.CommandLib.Tests.Infrastructure;
using Microsoft.Extensions.Logging;

namespace DevEnv.CommandLib.MCP.Server.Tests.Logging;

[TestClass]
public sealed class FileLoggerTests : TestBase
{
    [TestMethod]
    public void SerializesConcurrentWritesAcrossCategories()
    {
        var directory = CreateTemporaryDirectory();
        try
        {
            var logPath = Path.Combine(directory, "mcp.log");
            var firstLogger = new FileLogger(logPath, "first");
            var secondLogger = new FileLogger(logPath, "second");

            Parallel.For(0, 100, index =>
            {
                var logger = index % 2 == 0 ? firstLogger : secondLogger;
                logger.LogInformation("Message {Index:D3}", index);
            });

            var lines = File.ReadAllLines(logPath);
            lines.Should().HaveCount(100);
            Enumerable.Range(0, 100).Select(index => lines.Count(line => line.Contains($"Message {index:D3}")))
                .Should().OnlyContain(count => count == 1);
        }
        finally
        {
            SafeDeleteDirectory(directory);
        }
    }
}
