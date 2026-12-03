using System.Text;

namespace PreguntAIme.Eval;

public sealed record TurnResult(EvalCase Case, int TurnIndex, Turn Turn, ChatAnswer Answer, bool Retried, TimeSpan Elapsed);

/// <summary>Builds tests/eval/report.md: one table row per message, with an empty "OK?" column to review by hand.</summary>
public static class Report
{
    public static string Build(IReadOnlyList<TurnResult> results, Uri baseUrl, DateTimeOffset when)
    {
        var failed = results.Count(r => r.Answer.Failed);
        var retried = results.Count(r => r.Retried);

        var md = new StringBuilder();
        md.AppendLine("# PreguntAIme agent evaluation");
        md.AppendLine();
        md.AppendLine($"- Run: {when:yyyy-MM-dd HH:mm zzz} against {baseUrl}");
        md.AppendLine($"- Answers: {results.Count} ({failed} failed, {retried} retried after an error)");
        md.AppendLine("- Review: fill the **OK?** column with ✅ / ❌ and a short note.");
        md.AppendLine();
        md.AppendLine("| id | category | question | answer | expect | OK? |");
        md.AppendLine("|---|---|---|---|---|---|");

        foreach (var r in results)
        {
            var id = r.Case.Turns.Count > 1 ? $"{r.Case.Id} ({r.TurnIndex + 1}/{r.Case.Turns.Count})" : r.Case.Id;
            var answer = r.Answer.Failed
                ? $"**FAILED:** {r.Answer.Error}{(r.Answer.Text.Length > 0 ? $"<br>Partial: {r.Answer.Text}" : "")}"
                : r.Answer.Text + (r.Retried ? "<br>_(retried after an error)_" : "");

            md.AppendLine($"| {Cell(id)} | {Cell(r.Case.Category)} | {Cell(r.Turn.Question)} | {Cell(answer)} | {Cell(r.Turn.Expect)} |  |");
        }

        return md.ToString();
    }

    // Keeps a value inside one Markdown table cell.
    private static string Cell(string value) =>
        value.Trim()
            .Replace("|", "\\|")
            .Replace("\r\n", "\n")
            .Replace("\n", "<br>");
}
