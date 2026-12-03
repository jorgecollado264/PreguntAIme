using PreguntAIme.Core;

namespace PreguntAIme.Tests;

public class AgentInstructionsTests
{
    [Fact]
    public void CurrentDate_uses_iso_format() =>
        Assert.Equal("Today's date is 2026-12-03.", AgentInstructions.CurrentDate(new DateOnly(2026, 12, 3)));

    [Fact]
    public void Text_tells_agent_how_to_read_dates() =>
        Assert.Contains("today's date", AgentInstructions.Text);
}
