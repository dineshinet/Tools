using ConsoleREPLApp;

namespace DevEnv.CommandLib.Tests;

[TestClass]
public sealed class ReplProcessorTests : Infrastructure.TestBase
{
    [TestMethod]
    public async Task ClearCommandUsesInjectedConsoleOperation()
    {
        var clearCalled = false;
        var processor = new ReplProcessor(
            Logger,
            Array.Empty<Type>(),
            input: TextReader.Null,
            output: TextWriter.Null,
            clearConsole: () => clearCalled = true);

        var result = await processor.ProcessCommandAsync("cls");

        result.Should().Be(ExitCode.Success);
        clearCalled.Should().BeTrue();
    }

    [TestMethod]
    public async Task ClearCommandReportsInjectedConsoleFailure()
    {
        var processor = new ReplProcessor(
            Logger,
            Array.Empty<Type>(),
            input: TextReader.Null,
            output: TextWriter.Null,
            clearConsole: () => throw new InvalidOperationException("clear failed"));

        var result = await processor.ProcessCommandAsync("cls");

        result.Should().Be(ExitCode.Error);
    }
}
