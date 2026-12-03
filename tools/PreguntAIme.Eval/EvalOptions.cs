namespace PreguntAIme.Eval;

/// <summary>Command-line options. Paths default to the repository (found by looking for PreguntAIme.sln).</summary>
public sealed record EvalOptions(
    Uri BaseUrl,
    TimeSpan Delay,
    TimeSpan RetryDelay,
    string QuestionsPath,
    string OutPath,
    IReadOnlySet<string> Only)
{
    public const string Usage = """
        Usage: dotnet run --project tools/PreguntAIme.Eval -- [options]
          --base-url <url>     Website to evaluate (default http://localhost:5094)
          --delay <seconds>    Pause between messages (default 10)
          --retry-delay <s>    Pause before retrying a failed answer once (default 60)
          --questions <path>   Questions file (default tests/eval/questions.json)
          --out <path>         Report file (default tests/eval/report.md)
          --only <id,id,...>   Run only these question ids
        """;

    public static EvalOptions Parse(string[] args)
    {
        var root = FindRepositoryRoot();
        var baseUrl = new Uri("http://localhost:5094");
        var delay = TimeSpan.FromSeconds(10);
        var retryDelay = TimeSpan.FromSeconds(60);
        var questions = Path.Combine(root, "tests", "eval", "questions.json");
        var output = Path.Combine(root, "tests", "eval", "report.md");
        var only = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < args.Length; i++)
        {
            var value = i + 1 < args.Length ? args[i + 1] : throw new ArgumentException($"Missing value for {args[i]}.");
            switch (args[i])
            {
                case "--base-url": baseUrl = new Uri(value.EndsWith('/') ? value : value + "/"); break;
                case "--delay": delay = TimeSpan.FromSeconds(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture)); break;
                case "--retry-delay": retryDelay = TimeSpan.FromSeconds(double.Parse(value, System.Globalization.CultureInfo.InvariantCulture)); break;
                case "--questions": questions = Path.GetFullPath(value); break;
                case "--out": output = Path.GetFullPath(value); break;
                case "--only": only.UnionWith(value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)); break;
                default: throw new ArgumentException($"Unknown option {args[i]}.");
            }

            i++;
        }

        return new EvalOptions(baseUrl, delay, retryDelay, questions, output, only);
    }

    private static string FindRepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "PreguntAIme.sln")))
            {
                return dir.FullName;
            }
        }

        return Directory.GetCurrentDirectory();
    }
}
