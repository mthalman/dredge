using System.CommandLine;
using Valleysoft.DockerRegistryClient;
using Valleysoft.DockerRegistryClient.Models;
using Valleysoft.Dredge.Commands;

namespace Valleysoft.Dredge.Tests;

public class CommandCancellationTests
{
    private static readonly TimeSpan TestTimeout = TimeSpan.FromSeconds(5);

    [Fact]
    public void RootInvocationWritesConciseErrorAndReturnsFailure()
    {
        FailureCommand command = new();
        using StringWriter error = new();

        int exitCode = CommandHelper.InvokeRootCommand(
            command.Parse([]),
            new InvocationConfiguration { Error = error });

        Assert.Equal(1, exitCode);
        Assert.Equal($"failure{Environment.NewLine}", error.ToString());
    }

    [Fact]
    public void RootInvocationWritesStructuredJsonErrorWhenOutputIsJson()
    {
        JsonOutputCommand command = new();
        using StringWriter error = new();

        int exitCode = CommandHelper.InvokeRootCommand(
            command.Parse(["--format", "json"]),
            new InvocationConfiguration { Error = error });

        Assert.Equal(1, exitCode);
        Assert.Equal($"{{\"error\":{{\"message\":\"failure\"}}}}{Environment.NewLine}", error.ToString());
    }

    [Fact]
    public void RootInvocationDoesNotTreatFileOutputAsJsonOutput()
    {
        FileOutputCommand command = new();
        using StringWriter error = new();

        int exitCode = CommandHelper.InvokeRootCommand(
            command.Parse(["--output-file", "json"]),
            new InvocationConfiguration { Error = error });

        Assert.Equal(1, exitCode);
        Assert.Equal($"failure{Environment.NewLine}", error.ToString());
    }

    [Fact]
    public async Task ExecuteCommandAsyncWritesRegistryErrorCodeWhenJsonOutputIsSelected()
    {
        using StringWriter error = new();
        int? exitCode = null;
        RegistryException exception = new("failure")
        {
            Errors = [new Error { Code = "DENIED", Message = "repository not allowed" }]
        };
        ParseResult parseResult = new JsonOutputCommand().Parse(["--format", "json"]);
        CommandHelper.SetJsonErrorOutput(parseResult);

        await CommandHelper.ExecuteCommandAsync(
            registry: null,
            CancellationToken.None,
            ct => throw exception,
            error,
            code => exitCode = code,
            operationTimeout: Timeout.InfiniteTimeSpan);

        Assert.Equal(1, exitCode);
        Assert.Equal("{\"error\":{\"code\":\"DENIED\",\"message\":\"repository not allowed\"}}" + Environment.NewLine, error.ToString());
    }

    [Fact]
    public void CancellationAtRootReturnsFailureWithoutWritingError()
    {
        CanceledCommand command = new();
        using StringWriter error = new();

        int exitCode = CommandHelper.InvokeRootCommand(
            command.Parse([]),
            new InvocationConfiguration { Error = error });

        Assert.Equal(1, exitCode);
        Assert.Empty(error.ToString());
    }

    [Fact]
    public void UnrelatedCancellationAtRootWritesConciseErrorAndReturnsFailure()
    {
        CancellationCommand command = new();
        using StringWriter error = new();

        int exitCode = CommandHelper.InvokeRootCommand(
            command.Parse([]),
            new InvocationConfiguration { Error = error });

        Assert.Equal(1, exitCode);
        Assert.Equal($"failure{Environment.NewLine}", error.ToString());
    }

    [Fact]
    public async Task CancellationPropagatesFromCommandHelper()
    {
        using CancellationTokenSource cancellationTokenSource = new();
        cancellationTokenSource.Cancel();
        bool executed = false;
        using StringWriter error = new();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CommandHelper.ExecuteCommandAsync(
                registry: null,
                cancellationTokenSource.Token,
                ct =>
                {
                    executed = true;
                    ct.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                },
                error));

        Assert.True(executed);
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task CancellationFromCommandIsFailureWhenInvocationTokenIsNotCanceled()
    {
        using StringWriter error = new();
        int? exitCode = null;

        await CommandHelper.ExecuteCommandAsync(
            registry: null,
            CancellationToken.None,
            ct => throw new OperationCanceledException("failure"),
            error,
            code => exitCode = code);

        Assert.Equal(1, exitCode);
        Assert.Equal($"failure{Environment.NewLine}", error.ToString());
    }

    [Fact]
    public async Task OperationTimeoutProducesTimeoutDiagnostic()
    {
        using StringWriter error = new();

        TimeoutException exception = await Assert.ThrowsAsync<TimeoutException>(() =>
            CommandHelper.ExecuteCommandAsync(
                registry: null,
                CancellationToken.None,
                ct => Task.Delay(Timeout.InfiniteTimeSpan, ct),
                error,
                operationTimeout: TimeSpan.FromMilliseconds(1)));

        Assert.Equal("The operation timed out after 0.001 second(s).", exception.Message);
        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task InfiniteOperationTimeoutPreservesCallerCancellationWithoutAddingADeadline()
    {
        using CancellationTokenSource cancellation = new();
        using StringWriter error = new();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            CommandHelper.ExecuteCommandAsync(
                registry: null,
                cancellation.Token,
                ct =>
                {
                    Assert.Equal(cancellation.Token, ct);
                    cancellation.Cancel();
                    ct.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                },
                error,
                operationTimeout: Timeout.InfiniteTimeSpan));

        Assert.Empty(error.ToString());
    }

    [Fact]
    public async Task InvocationTokenIsPassedToCommand()
    {
        using CancellationTokenSource cancellationTokenSource = new();
        TestCommand command = new();

        Task<int> invocation = command
            .Parse([])
            .InvokeAsync(new InvocationConfiguration(), cancellationTokenSource.Token);

        await command.Started.Task.WaitAsync(TestTimeout, TestContext.Current.CancellationToken);
        cancellationTokenSource.Cancel();

        int exitCode = await invocation.WaitAsync(TestTimeout, TestContext.Current.CancellationToken);

        Assert.NotEqual(0, exitCode);
        Assert.True(command.CancellationToken.IsCancellationRequested);
    }

    private sealed class TestCommand : CommandWithOptions<TestOptions>
    {
        public TestCommand()
            : base("test", "Test command")
        {
        }

        public CancellationToken CancellationToken { get; private set; }
        public TaskCompletionSource Started { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task ExecuteAsync(CancellationToken cancellationToken)
        {
            CancellationToken = cancellationToken;
            Started.SetResult();
            await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        }
    }

    private sealed class FailureCommand : CommandWithOptions<TestOptions>
    {
        public FailureCommand()
            : base("failure", "Failure command")
        {
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("failure");
    }

    private sealed class JsonOutputCommand : CommandWithOptions<JsonOutputOptions>
    {
        public JsonOutputCommand()
            : base("json-output", "Command that fails with JSON output")
        {
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("failure");
    }

    private sealed class FileOutputCommand : CommandWithOptions<FileOutputOptions>
    {
        public FileOutputCommand()
            : base("file-output", "Command that takes a file path for --output-file")
        {
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken) =>
            throw new InvalidOperationException("failure");
    }

    private sealed class CancellationCommand : CommandWithOptions<TestOptions>
    {
        public CancellationCommand()
            : base("cancel", "Cancellation command")
        {
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken) =>
            throw new OperationCanceledException("failure");
    }

    private sealed class CanceledCommand : CommandWithOptions<TestOptions>
    {
        public CanceledCommand()
            : base("canceled", "Canceled command")
        {
        }

        protected override Task ExecuteAsync(CancellationToken cancellationToken) =>
            throw new OperationCanceledException(new CancellationToken(canceled: true));
    }

    public sealed class TestOptions : OptionsBase
    {
        protected override void GetValues()
        {
        }
    }

    public sealed class JsonOutputOptions : OptionsBase
    {
        private readonly Option<string> outputOption;

        public string Output { get; set; } = string.Empty;

        public JsonOutputOptions()
        {
            outputOption = Add(new Valleysoft.Dredge.Commands.CliOutputFormatOption(
                "Output format",
                defaultValue: "text",
                "text",
                "json"));
        }

        protected override void GetValues()
        {
            Output = GetValue(outputOption) ?? string.Empty;
        }
    }

    public sealed class FileOutputOptions : OptionsBase
    {
        private readonly Option<string> outputOption;

        public string Output { get; set; } = string.Empty;

        public FileOutputOptions()
        {
            outputOption = Add(new Option<string>("--output-file")
            {
                Description = "File path for the payload",
                DefaultValueFactory = _ => "stdout"
            });
        }

        protected override void GetValues()
        {
            Output = GetValue(outputOption) ?? string.Empty;
        }
    }
}
