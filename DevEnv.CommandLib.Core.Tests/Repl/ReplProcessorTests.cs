//using ConsoleREPLApp;
//using DevEnv.CommandLib;
//using Microsoft.Extensions.Logging;

//namespace DevEnv.CommandLib.Tests.Repl
//{
//    /// <summary>
//    /// Tests for the REPL loop itself: command discovery validation, built-in commands,
//    /// help requests, CLI (early-exit) mode, and cancellation propagation.
//    /// </summary>
//    [TestClass]
//    public class ReplProcessorTests
//    {
//        private Mock<ILogger> _loggerMock = null!;

//        [TestInitialize]
//        public void Setup()
//        {
//            _loggerMock = new Mock<ILogger>();
//            _loggerMock.Setup(l => l.IsEnabled(It.IsAny<LogLevel>())).Returns(true);
//            EchoCommand.Reset();
//        }

//        private ReplProcessor CreateProcessor(TextReader? input = null, TextWriter? output = null, params Type[] commandTypes)
//        {
//            var types = commandTypes.Length > 0 ? commandTypes : [typeof(EchoCommand)];
//            return new ReplProcessor(_loggerMock.Object, types, commandFactory: null,
//                input: input ?? TextReader.Null, output: output ?? TextWriter.Null);
//        }

//        #region Discovery / constructor validation

//        [TestMethod]
//        public async Task Constructor_SkipsCommandsWithoutLoggerConstructor()
//        {
//            var processor = new ReplProcessor(_loggerMock.Object,
//                [typeof(EchoCommand), typeof(NoLoggerCtorCommand)],
//                commandFactory: null, input: TextReader.Null, output: TextWriter.Null);

//            // The invalid command must not be resolvable while the valid one still is.
//            (await processor.ProcessCommandAsync("NoLoggerCtor")).Should().Be(ExitCode.Error);
//            (await processor.ProcessCommandAsync("Echo | hi")).Should().Be(ExitCode.Success);
//        }

//        #endregion

//        #region Built-in commands

//        [TestMethod]
//        public async Task ProcessCommand_Exit_ReturnsExit()
//        {
//            var processor = CreateProcessor();

//            (await processor.ProcessCommandAsync("Exit")).Should().Be(ExitCode.Exit);
//            (await processor.ProcessCommandAsync("exit")).Should().Be(ExitCode.Exit);
//        }

//        [TestMethod]
//        public async Task ProcessCommand_Help_ReturnsSuccess()
//        {
//            var processor = CreateProcessor();

//            (await processor.ProcessCommandAsync("Help")).Should().Be(ExitCode.Success);
//        }

//        [TestMethod]
//        public async Task ProcessCommand_UnknownCommand_ReturnsError()
//        {
//            var processor = CreateProcessor();

//            (await processor.ProcessCommandAsync("DefinitelyNotACommand")).Should().Be(ExitCode.Error);
//        }

//        #endregion

//        #region Custom command execution

//        [TestMethod]
//        public async Task ProcessCommand_CustomCommand_Executes()
//        {
//            var processor = CreateProcessor();

//            var result = await processor.ProcessCommandAsync("Echo | hello world");

//            result.Should().Be(ExitCode.Success);
//            EchoCommand.LastParameter.Should().Be("hello world");
//        }

//        [TestMethod]
//        public async Task ProcessCommand_CaseInsensitiveName_Executes()
//        {
//            var processor = CreateProcessor();

//            (await processor.ProcessCommandAsync("eCHo | x")).Should().Be(ExitCode.Success);
//        }

//        [TestMethod]
//        [DataRow("Echo/?")]
//        [DataRow("Echo-?")]
//        public async Task ProcessCommand_HelpSuffix_ShowsHelpWithoutExecuting(string input)
//        {
//            var processor = CreateProcessor();

//            var result = await processor.ProcessCommandAsync(input);

//            result.Should().Be(ExitCode.Success);
//            EchoCommand.LastParameter.Should().BeNull("a help request must not execute the command");
//        }

//        [TestMethod]
//        public async Task ProcessCommand_PreCancelledToken_Throws()
//        {
//            var processor = CreateProcessor();
//            using var cts = new CancellationTokenSource();
//            cts.Cancel();

//            var action = () => processor.ProcessCommandAsync("Echo | hi", cts.Token);

//            await action.Should().ThrowAsync<OperationCanceledException>();
//        }

//        #endregion

//        #region RunAsync (CLI early-exit and REPL loop)

//        [TestMethod]
//        public async Task RunAsync_CliMode_SuccessfulCommand_ReturnsZero()
//        {
//            var processor = CreateProcessor();

//            var exitCode = await processor.RunAsync(["Echo", "hello"]);

//            exitCode.Should().Be(0);
//            EchoCommand.LastParameter.Should().Be("hello");
//        }

//        [TestMethod]
//        public async Task RunAsync_CliMode_UnknownCommand_ReturnsOne()
//        {
//            var processor = CreateProcessor();

//            var exitCode = await processor.RunAsync(["NoSuchCommand"]);

//            exitCode.Should().Be(1);
//        }

//        [TestMethod]
//        public async Task RunAsync_ReplMode_ReadsInputUntilExit()
//        {
//            using var input = new StringReader("Echo | from repl\nExit\n");
//            using var output = new StringWriter();
//            var processor = CreateProcessor(input, output);

//            var exitCode = await processor.RunAsync([]);

//            exitCode.Should().Be(0);
//            EchoCommand.LastParameter.Should().Be("from repl");
//            output.ToString().Should().Contain(">", "the REPL must write a prompt to the injected output");
//        }

//        [TestMethod]
//        public async Task RunAsync_ReplMode_EndOfInput_ExitsCleanly()
//        {
//            // An exhausted reader returns null lines; the loop must not spin forever.
//            using var input = new StringReader(string.Empty);
//            var processor = CreateProcessor(input, new StringWriter());

//            var exitCode = await processor.RunAsync([]);

//            exitCode.Should().Be(0);
//        }

//        #endregion

//        #region Test commands

//        /// <summary>Minimal command satisfying the REPL factory contract (ILogger constructor).</summary>
//        private sealed class EchoCommand : CommandBase<string>
//        {
//            public static string? LastParameter { get; private set; }

//            public static void Reset() => LastParameter = null;

//            public EchoCommand(ILogger? logger = null)
//                : base("Echoes the parameter", true, logger) { }

//            protected override string InitializeAndGetParameter(CommandStringContext? commandContext)
//                => commandContext?.CommandParameters.FirstOrDefault() ?? string.Empty;

//            protected override void CoreExecute(string parameter) => LastParameter = parameter;
//        }

//        /// <summary>Violates the factory contract — must be skipped at discovery time.</summary>
//        private sealed class NoLoggerCtorCommand : CommandBase<string>
//        {
//            public NoLoggerCtorCommand()
//                : base("Cannot be created by the factory", true, null) { }

//            protected override string InitializeAndGetParameter(CommandStringContext? commandContext)
//                => string.Empty;

//            protected override void CoreExecute(string parameter) { }
//        }

//        #endregion
//    }
//}
