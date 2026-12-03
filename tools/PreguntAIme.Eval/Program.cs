// PreguntAIme agent evaluation: asks the running website every question in tests/eval/questions.json
// through POST /api/chat (the real agent, real Gemini calls) and writes tests/eval/report.md for manual review.
// Not part of `dotnet test`: run it by hand against a running app (see README).
using System.Diagnostics;
using PreguntAIme.Eval;

EvalOptions options;
try
{
    options = EvalOptions.Parse(args);
}
catch (ArgumentException ex)
{
    Console.Error.WriteLine(ex.Message);
    Console.Error.WriteLine(EvalOptions.Usage);
    return 2;
}

var suite = QuestionSuite.Load(options.QuestionsPath);
var cases = suite.Questions.Where(q => options.Only.Count == 0 || options.Only.Contains(q.Id)).ToList();
var totalTurns = cases.Sum(c => c.Turns.Count);

using var http = new HttpClient { BaseAddress = options.BaseUrl, Timeout = TimeSpan.FromMinutes(2) };
var chat = new ChatApiClient(http);

if (!await chat.IsUpAsync())
{
    Console.Error.WriteLine($"The website is not responding at {options.BaseUrl}. Start it first: dotnet run --project src/PreguntAIme.Web");
    return 1;
}

Console.WriteLine($"Evaluating {cases.Count} cases ({totalTurns} messages) against {options.BaseUrl}, {options.Delay.TotalSeconds:0} s apart.");

var results = new List<TurnResult>();
var turnNumber = 0;
foreach (var evalCase in cases)
{
    // A fresh session per case, so answers do not leak into each other; turns of one case share it.
    var sessionId = $"eval-{evalCase.Id}-{Guid.NewGuid():N}";
    for (var turnIndex = 0; turnIndex < evalCase.Turns.Count; turnIndex++)
    {
        var turn = evalCase.Turns[turnIndex];
        if (turnNumber++ > 0)
        {
            await Task.Delay(options.Delay);
        }

        Console.Write($"[{turnNumber}/{totalTurns}] {evalCase.Id}{(evalCase.Turns.Count > 1 ? $" (turn {turnIndex + 1})" : "")} ... ");
        var watch = Stopwatch.StartNew();
        var answer = await chat.AskAsync(sessionId, turn.Question);
        var retried = false;

        if (answer.Failed)
        {
            // Most likely the Gemini free-tier quota (per minute): wait it out and try once more.
            Console.Write($"failed ({answer.Error}), retrying in {options.RetryDelay.TotalSeconds:0} s ... ");
            await Task.Delay(options.RetryDelay);
            answer = await chat.AskAsync(sessionId, turn.Question);
            retried = true;
        }

        watch.Stop();
        Console.WriteLine(answer.Failed ? $"FAILED: {answer.Error}" : $"{watch.Elapsed.TotalSeconds:0.0} s");
        results.Add(new TurnResult(evalCase, turnIndex, turn, answer, retried, watch.Elapsed));
    }
}

var markdown = Report.Build(results, options.BaseUrl, DateTimeOffset.Now);
Directory.CreateDirectory(Path.GetDirectoryName(options.OutPath)!);
await File.WriteAllTextAsync(options.OutPath, markdown);

var failed = results.Count(r => r.Answer.Failed);
Console.WriteLine($"Report written to {options.OutPath} ({results.Count} answers, {failed} failed).");
return failed > 0 ? 1 : 0;
