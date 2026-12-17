using System.CommandLine;
using System.CommandLine.Parsing;

namespace Valleysoft.Dredge.Commands;

public abstract class OptionsBase
{
    private readonly List<Argument> arguments = [];
    private readonly List<Option> options = [];
    private readonly List<CliOutputDestinationOptions> outputDestinations = [];
    private ParseResult? parseResult;

    protected Argument<T> Add<T>(Argument<T> argument)
    {
        arguments.Add(argument);
        return argument;
    }

    protected Option<T> Add<T>(Option<T> option)
    {
        options.Add(option);
        return option;
    }

    private protected CliOutputDestinationOptions AddOutputOptions()
    {
        CliOutputDestinationOptions output = new();
        Add(output.OutputOption);
        Add(output.ForceOption);
        outputDestinations.Add(output);
        return output;
    }

    private void BindOutputDestinations()
    {
        foreach (CliOutputDestinationOptions output in outputDestinations)
        {
            output.OutputPath = GetValue(output.OutputOption);
            output.Force = GetValue(output.ForceOption);
        }
    }

    protected T GetValue<T>(Argument<T> arg)
    {
        ValidateParseResult();
        return parseResult!.GetValue(arg)!;
    }

    protected T? GetValue<T>(Option<T> option)
    {
        ValidateParseResult();
        return parseResult!.GetValue(option);
    }

    protected T? GetValue<T>(Option<T> option, Option<T> alternate)
    {
        ValidateParseResult();
        Option<T> selected = option;
        foreach (Token token in parseResult!.Tokens.Where(static token => token.Type == TokenType.Option))
        {
            if (token.Value == option.Name || option.Aliases.Contains(token.Value))
            {
                selected = option;
            }
            else if (token.Value == alternate.Name || alternate.Aliases.Contains(token.Value))
            {
                selected = alternate;
            }
        }
        return parseResult.GetValue(selected);
    }

    private void ValidateParseResult()
    {
        if (parseResult is null)
        {
            throw new Exception($"'{nameof(SetParseResult)}' method must be called before get argument value");
        }
    }

    public void SetParseResult(ParseResult parseResult)
    {
        this.parseResult = parseResult;
        GetValues();
        BindOutputDestinations();
    }

    protected abstract void GetValues();

    public virtual void SetCommandOptions(Command cmd)
    {
        foreach (Argument arg in arguments)
        {
            cmd.Arguments.Add(arg);
        }

        foreach (Option option in options)
        {
            cmd.Options.Add(option);
        }

        foreach (CliOutputDestinationOptions output in outputDestinations)
        {
            cmd.Validators.Add(result =>
            {
                string? path = result.GetValue(output.OutputOption);
                bool force = result.GetValue(output.ForceOption);
                if (path is not null && string.IsNullOrWhiteSpace(path))
                {
                    result.AddError("--output-file must be a non-empty path or '-'.");
                }
                if (force && (string.IsNullOrEmpty(path) || path == "-"))
                {
                    result.AddError("--force requires --output-file to name a file.");
                }
            });
        }
    }
}
