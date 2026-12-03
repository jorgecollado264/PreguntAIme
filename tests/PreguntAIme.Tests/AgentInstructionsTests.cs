using PreguntAIme.Core;

namespace PreguntAIme.Tests;

public class AgentInstructionsTests
{
    [Fact]
    public void TurnContext_has_iso_date_and_format_reminder()
    {
        var context = AgentInstructions.TurnContext(new DateOnly(2026, 12, 3));

        Assert.StartsWith("Today's date is 2026-12-03.", context);
        Assert.Contains($"{AgentInstructions.MaxWords} words", context);
        Assert.Contains("no markdown", context);
    }

    [Fact]
    public void Text_tells_agent_how_to_read_dates() =>
        Assert.Contains("today's date", AgentInstructions.Text);

    [Fact]
    public void Text_only_treats_current_roles_as_current() =>
        Assert.Contains("Only a role with \"current\": true", AgentInstructions.Text);

    [Fact]
    public void Text_spells_csharp_correctly() =>
        Assert.Contains("Write the language name as C#, never 'C sharp'.", AgentInstructions.Text);

    [Fact]
    public void Text_states_the_word_limit() =>
        Assert.Contains($"{AgentInstructions.MaxWords} words", AgentInstructions.Text);
}
