// Copyright (c) 2026 Danylo Fitel

namespace Hammer;

public sealed record LoadTestOptions
{
    public required Uri Url { get; init; }
    public required HttpMethod Method { get; init; }
    public required string Body { get; init; }
    public required TimeSpan Duration { get; init; }
    public required double TargetRps { get; init; }
    public required int ConsumerCount { get; init; }
    public required int MaxBacklog { get; init; }
    public required TimeSpan RequestTimeout { get; init; }
    public required string ContentType { get; init; }
    public string? BearerToken { get; init; }
    public required IReadOnlyDictionary<string, string> Headers { get; init; }

    public static string Usage => """
Usage:
  dotnet run --project src/Hammer.Console -- \
    --url https://localhost:7071/api/CurrentMatch \
    --method GET \
    --target-rps 150 \
    --duration 00:05:00 \
    --consumers 64 \
    --max-backlog 500 \
    --timeout 00:00:15

Options:
  --url             Required absolute http/https URL.
  --target-rps      Required target request arrival rate.
  --method          HTTP method. Default: GET.
  --duration        Test duration as hh:mm:ss or seconds. Default: 00:01:00.
  --consumers       Greedy consumer count. Default: 32.
  --max-backlog     Bounded queue capacity. Default: 256.
  --timeout         Per-request timeout as hh:mm:ss or seconds. Default: 00:00:30.
  --body            Request body.
  --content-type    Content type used when a body is sent. Default: application/json.
  --bearer-token    Bearer token value, without the Bearer prefix.
  --header          Additional header as Name: Value. Can be repeated.
""";

    public static LoadTestOptions Parse(string[] args)
    {
        string? urlText = null;
        var method = HttpMethod.Get;
        var body = string.Empty;
        var duration = TimeSpan.FromMinutes(1);
        var targetRps = 0d;
        var consumerCount = 32;
        var maxBacklog = 256;
        var requestTimeout = TimeSpan.FromSeconds(30);
        var contentType = "application/json";
        string? bearerToken = null;
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        for (var index = 0; index < args.Length; index++)
        {
            var argument = args[index];
            if (!argument.StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Unexpected argument '{argument}'.");
            }

            string name;
            string value;
            var separatorIndex = argument.IndexOf('=');

            if (separatorIndex >= 0)
            {
                name = argument[..separatorIndex];
                value = argument[(separatorIndex + 1)..];
            }
            else
            {
                name = argument;
                if (index + 1 >= args.Length)
                {
                    throw new ArgumentException($"Missing value for '{name}'.");
                }

                value = args[++index];
            }

            switch (name)
            {
                case "--url":
                    urlText = value;
                    break;
                case "--method":
                    method = new HttpMethod(value.ToUpperInvariant());
                    break;
                case "--body":
                    body = value;
                    break;
                case "--duration":
                    duration = ParseTimeSpan(value, "duration");
                    break;
                case "--target-rps":
                    if (!double.TryParse(value, out targetRps) || targetRps <= 0)
                    {
                        throw new ArgumentException("Target RPS must be a positive number.");
                    }

                    break;
                case "--consumers":
                    if (!int.TryParse(value, out consumerCount) || consumerCount <= 0)
                    {
                        throw new ArgumentException("Consumers must be greater than 0.");
                    }

                    break;
                case "--max-backlog":
                    if (!int.TryParse(value, out maxBacklog) || maxBacklog <= 0)
                    {
                        throw new ArgumentException("Max backlog must be greater than 0.");
                    }

                    break;
                case "--timeout":
                    requestTimeout = ParseTimeSpan(value, "timeout");
                    break;
                case "--content-type":
                    contentType = value;
                    break;
                case "--bearer-token":
                    bearerToken = value;
                    break;
                case "--header":
                    var header = ParseHeader(value);
                    headers[header.Key] = header.Value;
                    break;
                default:
                    throw new ArgumentException($"Unknown option '{name}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(urlText))
        {
            throw new ArgumentException("The --url option is required.");
        }

        if (!Uri.TryCreate(urlText, UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
        {
            throw new ArgumentException("The --url option must be a valid absolute http or https URL.");
        }

        if (targetRps <= 0)
        {
            throw new ArgumentException("The --target-rps option is required and must be greater than 0.");
        }

        if (duration <= TimeSpan.Zero)
        {
            throw new ArgumentException("Duration must be greater than 0.");
        }

        if (requestTimeout <= TimeSpan.Zero)
        {
            throw new ArgumentException("Timeout must be greater than 0.");
        }

        return new LoadTestOptions
        {
            Url = url,
            Method = method,
            Body = body,
            Duration = duration,
            TargetRps = targetRps,
            ConsumerCount = consumerCount,
            MaxBacklog = maxBacklog,
            RequestTimeout = requestTimeout,
            ContentType = contentType,
            BearerToken = bearerToken,
            Headers = headers
        };
    }

    private static TimeSpan ParseTimeSpan(string value, string optionName)
    {
        if (TimeSpan.TryParse(value, out var parsed) && parsed > TimeSpan.Zero)
        {
            return parsed;
        }

        if (double.TryParse(value, out var seconds) && seconds > 0)
        {
            return TimeSpan.FromSeconds(seconds);
        }

        throw new ArgumentException($"The {optionName} value '{value}' is invalid. Use hh:mm:ss or seconds.");
    }

    private static KeyValuePair<string, string> ParseHeader(string value)
    {
        var separatorIndex = value.IndexOf(':');
        if (separatorIndex <= 0 || separatorIndex == value.Length - 1)
        {
            throw new ArgumentException("Headers must use the format 'Name: Value'.");
        }

        var name = value[..separatorIndex].Trim();
        var headerValue = value[(separatorIndex + 1)..].Trim();
        if (name.Length == 0 || headerValue.Length == 0)
        {
            throw new ArgumentException("Headers must use the format 'Name: Value'.");
        }

        return new KeyValuePair<string, string>(name, headerValue);
    }
}
