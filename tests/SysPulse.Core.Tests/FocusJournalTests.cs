using SysPulse.Core.Focus;
using Xunit;

namespace SysPulse.Core.Tests;

public class FocusJournalTests
{
    [Fact]
    public void ParseJournal_SkipsCorruptLines_ParsesValidLines()
    {
        string jsonl = """
            {"ts":"2026-08-19T10:00:00Z","pid":1234,"image":"test.exe","createTime":638000000000000000,"field":"priority","oldValue":"Normal","newValue":"Idle"}
            THIS IS CORRUPT NOT A JSON LINE {{{{
            {"ts":"2026-08-19T10:01:00Z","pid":5678,"image":"test2.exe","createTime":638000000000000001,"field":"ecoQos","oldValue":"Disabled","newValue":"Enabled"}
            """;

        var entries = FocusJournal.ParseJournal(jsonl);

        Assert.Equal(2, entries.Count);
        Assert.Equal((uint)1234, entries[0].ProcessId);
        Assert.Equal("test.exe", entries[0].ImageName);
        Assert.Equal((uint)5678, entries[1].ProcessId);
    }

    [Fact]
    public void CanReplayEntry_MatchingCreationTime_ReturnsTrue()
    {
        var entry = new FocusJournalEntry
        {
            ProcessId = 1234,
            ProcessCreateTimeUtcTicks = 638000000000000000,
            Field = "priority"
        };

        bool canReplay = FocusJournal.CanReplayEntry(entry, 638000000000000000);
        Assert.True(canReplay);
    }

    [Fact]
    public void CanReplayEntry_PidReuseMismatch_ReturnsFalse()
    {
        var entry = new FocusJournalEntry
        {
            ProcessId = 1234,
            ProcessCreateTimeUtcTicks = 638000000000000000,
            Field = "priority"
        };

        // Current process with PID 1234 was created at a different time (PID reuse scenario)
        bool canReplay = FocusJournal.CanReplayEntry(entry, 638000000055555555);
        Assert.False(canReplay);
    }
}
