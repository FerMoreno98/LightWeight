using System.Text.Json;
using FluentValidation;
using LightWeight.shared.Exceptions;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace LightWeight.Mcp;

/// <summary>
/// Lets the expected errors reach the AI with their message, so it can fix the call or explain it to the user.
/// The SDK hides the message of any other exception, which is right for bugs: no internal details get out
/// </summary>
internal static class McpErrorFilter
{
    public static McpRequestHandler<CallToolRequestParams, CallToolResult> ExplainExpectedErrors(
        McpRequestHandler<CallToolRequestParams, CallToolResult> next)
        => async (context, cancellationToken) =>
        {
            try
            {
                return await next(context, cancellationToken);
            }
            catch (ValidationException ex)
            {
                IEnumerable<string> errors = ex.Errors.Select(e => $"{e.PropertyName}: {e.ErrorMessage}").Distinct();
                throw new McpException($"The request is not valid. {string.Join(" | ", errors)}");
            }
            catch (BusinessException ex)
            {
                throw new McpException(ex.Message);
            }
            // The SDK throws it when a required argument is missing. Any other ArgumentException is a bug: its message stays hidden
            catch (ArgumentException ex) when (ex.ParamName == "arguments")
            {
                throw new McpException($"The arguments do not match the schema of the tool. {ex.Message}");
            }
            catch (JsonException ex)
            {
                // Arguments that do not fit the schema. The original message is left out: it names internal types
                throw new McpException($"The arguments do not match the schema of the tool: missing field or wrong format at '{ex.Path ?? "$"}'.");
            }
        };
}
