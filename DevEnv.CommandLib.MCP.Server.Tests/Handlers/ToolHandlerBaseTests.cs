using DevEnv.CommandLib.Core;
using DevEnv.CommandLib.MCP.Server.Handlers;
using DevEnv.CommandLib.MCP.Server.Models;
using Microsoft.Extensions.Logging.Abstractions;

namespace DevEnv.CommandLib.MCP.Server.Tests.Handlers;

[TestClass]
public sealed class ToolHandlerBaseTests
{
    [TestMethod]
    public async Task ExecuteAsyncPassesArgumentsAndCancellationTokenToCore()
    {
        Dictionary<string, object> arguments = new() { ["name"] = "sample" };
        using var cancellationSource = new CancellationTokenSource();
        Dictionary<string, object>? receivedArguments = null;
        CancellationToken receivedToken = default;
        var expectedResult = new ToolResult([new ToolContent("text", "done")]);
        var handler = CreateHandler((actualArguments, token) =>
        {
            receivedArguments = actualArguments;
            receivedToken = token;
            return Task.FromResult(expectedResult);
        });

        var result = await handler.ExecuteAsync(arguments, cancellationSource.Token);

        result.Should().BeSameAs(expectedResult);
        receivedArguments.Should().BeSameAs(arguments);
        receivedToken.Should().Be(cancellationSource.Token);
    }

    [TestMethod]
    public async Task ExecuteAsyncConvertsCoreExceptionToErrorResult()
    {
        var handler = CreateHandler((_, _) => throw new InvalidOperationException("operation failed"));

        var result = await handler.ExecuteAsync(new Dictionary<string, object>());

        result.IsError.Should().BeTrue();
        result.Content.Should().ContainSingle().Which.Text.Should().Be("Failed to run test action: operation failed");
    }

    [TestMethod]
    public async Task ExecuteAsyncPropagatesCancellationWhenTokenIsCancelled()
    {
        using var cancellationSource = new CancellationTokenSource();
        cancellationSource.Cancel();
        var handler = CreateHandler((_, token) => Task.FromCanceled<ToolResult>(token));

        var act = () => handler.ExecuteAsync(new Dictionary<string, object>(), cancellationSource.Token);

        await act.Should().ThrowAsync<OperationCanceledException>();
    }

    [TestMethod]
    public async Task ExecuteAsyncConvertsNullArgumentsToErrorResult()
    {
        var handler = CreateHandler((_, _) => Task.FromResult(new ToolResult()));

        var result = await handler.ExecuteAsync(null!);

        result.IsError.Should().BeTrue();
        result.Content.Should().ContainSingle().Which.Text.Should().StartWith("Failed to run test action:");
    }

    [TestMethod]
    public void ConstructorRejectsNullCommandFactory()
    {
        var act = () => new TestToolHandler(null!, (_, _) => Task.FromResult(new ToolResult()));

        act.Should().Throw<ArgumentNullException>().WithParameterName("commandFactory");
    }

    private static TestToolHandler CreateHandler(
        Func<Dictionary<string, object>, CancellationToken, Task<ToolResult>> executeCore) =>
        new(Mock.Of<ICommandFactory>(), executeCore);

    private sealed class TestToolHandler : ToolHandlerBase
    {
        private readonly Func<Dictionary<string, object>, CancellationToken, Task<ToolResult>> _executeCore;

        public TestToolHandler(
            ICommandFactory commandFactory,
            Func<Dictionary<string, object>, CancellationToken, Task<ToolResult>> executeCore)
            : base(NullLogger<ToolHandlerBaseTests>.Instance, commandFactory)
        {
            _executeCore = executeCore;
        }

        protected override string FailureDescription => "run test action";

        public override ToolInfo GetToolInfo() => new(
            "test_tool",
            "Test tool.",
            new ToolInputSchema("object", new Dictionary<string, ToolProperty>(), Array.Empty<string>()));

        protected override Task<ToolResult> ExecuteCoreAsync(
            Dictionary<string, object> arguments,
            CancellationToken cancellationToken) =>
            _executeCore(arguments, cancellationToken);
    }
}
