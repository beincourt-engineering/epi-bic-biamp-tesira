using System;
using FluentAssertions;
using Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Queue;
using Xunit;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Tests;

/// <summary>
/// After a command times out, its late reply is discarded instead of being taken as the next command's reply.
/// </summary>
public class LateReplyGuardTests
{
    private static readonly DateTime T0 = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly TimeSpan Hold = TimeSpan.FromSeconds(5);

    [Fact]
    public void Without_a_timeout_every_reply_is_delivered()
    {
        var guard = new LateReplyGuard(Hold);

        guard.IsHolding(T0).Should().BeFalse();
        guard.TakeLateReply(T0).Should().BeFalse();
        guard.TakeLateReply(T0.AddSeconds(1)).Should().BeFalse();
        guard.Discarded.Should().Be(0);
    }

    [Fact]
    public void A_reply_during_the_hold_is_the_late_one_and_is_discarded()
    {
        var guard = new LateReplyGuard(Hold);
        guard.CommandTimedOut(T0);

        guard.IsHolding(T0.AddSeconds(2)).Should().BeTrue();
        guard.TakeLateReply(T0.AddSeconds(2)).Should().BeTrue();
        guard.Discarded.Should().Be(1);
    }

    [Fact]
    public void Only_one_late_reply_is_owed_so_the_next_reply_is_delivered()
    {
        var guard = new LateReplyGuard(Hold);
        guard.CommandTimedOut(T0);

        guard.TakeLateReply(T0.AddSeconds(1)).Should().BeTrue();

        // The next command's own reply
        guard.IsHolding(T0.AddSeconds(2)).Should().BeFalse();
        guard.TakeLateReply(T0.AddSeconds(2)).Should().BeFalse();
    }

    [Fact]
    public void A_reply_after_the_hold_ran_out_is_delivered()
    {
        var guard = new LateReplyGuard(Hold);
        guard.CommandTimedOut(T0);

        guard.IsHolding(T0.AddSeconds(5)).Should().BeFalse();
        guard.TakeLateReply(T0.AddSeconds(6)).Should().BeFalse();
        guard.Discarded.Should().Be(0);
    }

    [Fact]
    public void Ending_the_hold_delivers_the_next_reply()
    {
        var guard = new LateReplyGuard(Hold);
        guard.CommandTimedOut(T0);

        guard.EndHold();

        guard.IsHolding(T0.AddSeconds(1)).Should().BeFalse();
        guard.TakeLateReply(T0.AddSeconds(1)).Should().BeFalse();
    }

    [Fact]
    public void Each_timeout_owes_its_own_late_reply()
    {
        var guard = new LateReplyGuard(Hold);

        guard.CommandTimedOut(T0);
        guard.TakeLateReply(T0.AddSeconds(1)).Should().BeTrue();

        guard.CommandTimedOut(T0.AddSeconds(20));
        guard.TakeLateReply(T0.AddSeconds(22)).Should().BeTrue();

        guard.Discarded.Should().Be(2);
    }
}
