using System.CommandLine;
using System.CommandLine.Parsing;
using System.Globalization;
using System.Text.Json.Serialization;
using Valleysoft.Dredge.Commands;
using Valleysoft.DockerRegistryClient;
using Valleysoft.DockerRegistryClient.Models;

namespace Valleysoft.Dredge;

internal sealed class ErrorJsonEnvelope
{
    [JsonPropertyName("error")]
    public ErrorJsonPayload Error { get; init; } = new();
}

internal sealed class ErrorJsonPayload
{
    public string? Code { get; init; }
    public string? Message { get; init; }
}

internal static class CommandHelper
{
    private static readonly AsyncLocal<bool> jsonErrorOutput = new();
    private static readonly object registryContextKey = new();

    internal static async Task<T> WithRegistryAsync<T>(string? registry, Func<Task<T>> execute)
    {
        try
        {
            return await execute();
        }
        catch (RegistryException e)
        {
            if (!e.Data.Contains(registryContextKey))
            {
                e.Data[registryContextKey] = registry;
            }
            throw;
        }
    }

    internal static async Task WithRegistryAsync(string? registry, Func<Task> execute)
    {
        await WithRegistryAsync(registry, async () =>
        {
            await execute();
            return true;
        });
    }

    public static int InvokeRootCommand(
        ParseResult parseResult,
        InvocationConfiguration? configuration = null,
        Action? beforeInvoke = null)
    {
        configuration ??= new InvocationConfiguration();
        configuration.EnableDefaultExceptionHandler = false;
        SetJsonErrorOutput(parseResult);

        try
        {
            beforeInvoke?.Invoke();
            return parseResult.Invoke(configuration);
        }
        catch (OperationCanceledException e) when (e.CancellationToken.IsCancellationRequested)
        {
            return 1;
        }
        catch (Exception e)
        {
            WriteError(e, registry: null, configuration.Error);
            return 1;
        }
    }

    public static async Task ExecuteCommandAsync(
        string? registry,
        CancellationToken cancellationToken,
        Func<CancellationToken, Task> execute,
        TextWriter? errorWriter = null,
        Action<int>? exit = null,
        TimeSpan? operationTimeout = null)
    {
        TimeSpan timeout = operationTimeout ?? GetOperationTimeout();
        using CancellationTokenSource? timeoutCancellationSource = timeout == Timeout.InfiniteTimeSpan || timeout <= TimeSpan.Zero
            ? null
            : CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        timeoutCancellationSource?.CancelAfter(timeout);

        CancellationToken operationCancellationToken = timeoutCancellationSource?.Token ?? cancellationToken;

        try
        {
            await execute(operationCancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException) when (
            timeoutCancellationSource is not null &&
            timeoutCancellationSource.IsCancellationRequested &&
            !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The operation timed out after {GetOperationTimeoutDescription(timeout)}.");
        }
        catch (Exception e)
        {
            WriteError(e, registry, errorWriter);
            (exit ?? Environment.Exit)(1);
        }
    }

    private static TimeSpan GetOperationTimeout()
    {
        TimeSpan? timeout = AppSettings.Load().Operations.GetTimeout();
        return timeout ?? Timeout.InfiniteTimeSpan;
    }

    private static string GetOperationTimeoutDescription(TimeSpan timeout)
    {
        if (timeout == Timeout.InfiniteTimeSpan || timeout <= TimeSpan.Zero)
        {
            return "the configured timeout";
        }

        return timeout switch
        {
            { TotalDays: >= 1 } => $"{timeout.TotalDays.ToString("0.###", CultureInfo.InvariantCulture)} day(s)",
            { TotalHours: >= 1 } => $"{timeout.TotalHours.ToString("0.###", CultureInfo.InvariantCulture)} hour(s)",
            { TotalMinutes: >= 1 } => $"{timeout.TotalMinutes.ToString("0.###", CultureInfo.InvariantCulture)} minute(s)",
            _ => $"{timeout.TotalSeconds.ToString("0.###", CultureInfo.InvariantCulture)} second(s)"
        };
    }

    public static void SetJsonErrorOutput(ParseResult parseResult)
    {
        jsonErrorOutput.Value = IsJsonOutput(parseResult);
    }

    private static bool IsJsonOutput(ParseResult parseResult)
    {
        foreach (SymbolResult child in parseResult.CommandResult.Children)
        {
            if (child is OptionResult optionResult &&
                optionResult.Option is ICliOutputFormatOption &&
                string.Equals(optionResult.GetValueOrDefault<string>(), "json", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static void WriteError(Exception e, string? registry, TextWriter? errorWriter)
    {
        ConsoleColor savedColor = Console.ForegroundColor;
        try
        {
            Console.ForegroundColor = ConsoleColor.Red;

            string message = e.Message;
            string? code = null;
            if (e is RegistryException dockerRegistryException)
            {
                if (e.Data.Contains(registryContextKey))
                {
                    registry = (string?)e.Data[registryContextKey];
                }
                Error? error = dockerRegistryException.Errors.FirstOrDefault();
                code = error?.Code;
                if (error?.Code == "UNAUTHORIZED")
                {
                    string loginCommand = "docker login";
                    if (registry is not null)
                    {
                        loginCommand += $" {registry}";
                    }

                    message = $"The repository does not exist or may require authentication. If authentication is required, ensure that your credentials are stored for the registry by running '{loginCommand}'.";
                }
                else
                {
                    message = error?.Message ?? message;
                }
            }

            TextWriter writer = errorWriter ?? Console.Error;
            if (jsonErrorOutput.Value)
            {
                string json = JsonHelper.Serialize(
                    new ErrorJsonEnvelope
                    {
                        Error = new ErrorJsonPayload
                        {
                            Code = code,
                            Message = message,
                        }
                    },
                    JsonHelper.CompactSettings);
                writer.WriteLine(json);
                return;
            }

            writer.WriteLine(message);
        }
        finally
        {
            Console.ForegroundColor = savedColor;
        }
    }
}
