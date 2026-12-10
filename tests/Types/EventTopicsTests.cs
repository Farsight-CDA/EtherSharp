using EtherSharp.Types;

namespace EtherSharp.Tests.Types;

public sealed class EventTopicsTests
{
    private static readonly Bytes32 _a = Bytes32.Parse("0x000000000000000000000000000000000000000000000000000000000000000a");
    private static readonly Bytes32 _b = Bytes32.Parse("0x000000000000000000000000000000000000000000000000000000000000000b");
    private static readonly Bytes32 _x = Bytes32.Parse("0x00000000000000000000000000000000000000000000000000000000000000f1");
    private static readonly Bytes32 _y = Bytes32.Parse("0x00000000000000000000000000000000000000000000000000000000000000f2");

    [Fact]
    public void Matches_Should_Require_Any_Value_Of_Every_Configured_Slot()
    {
        var topics = new EventTopics(topic0: [_a, _b], topic2: [_y]);

        Assert.True(topics.Matches([_a, _x, _y]));
        Assert.True(topics.Matches([_b, _b, _y, _x]));
        Assert.False(topics.Matches([_x, _x, _y]));
        Assert.False(topics.Matches([_a, _x, _x]));
    }

    [Fact]
    public void Matches_Should_Reject_Logs_Without_Topic_At_Configured_Slot()
    {
        var topics = new EventTopics(topic0: [_a], topic1: [_x]);

        Assert.False(topics.Matches([_a]));
    }

    [Fact]
    public void Cover_Should_Union_Slots_Configured_By_All_Conditions()
    {
        var covered = EventTopics.Cover(
            new EventTopics(topic0: [_a], topic1: [_x]),
            new EventTopics(topic0: [_b], topic1: [_y]),
            new EventTopics(topic0: [_a], topic1: [_x])
        );

        Assert.Equal(new EventTopics(topic0: [_a, _b], topic1: [_x, _y]), covered);
    }

    [Fact]
    public void Cover_Should_Leave_Slot_Unconfigured_If_Any_Condition_Does()
    {
        var covered = EventTopics.Cover(
            new EventTopics(topic0: [_a], topic1: [_x]),
            new EventTopics(topic0: [_b])
        );

        Assert.Equal(new EventTopics(topic0: [_a, _b]), covered);
    }

    [Fact]
    public void Cover_Should_Throw_Without_Conditions()
        => Assert.Throws<ArgumentException>(() => EventTopics.Cover());
}
