using System;
using FluentAssertions;
using Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Queue;
using Xunit;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Tests;

/// <summary>
/// Repeated watchdog failures wait longer before resubscribing, so a slow DSP is not handed every subscription again
/// on top of its backlog.
/// </summary>
public class ResubscribeBackoffTests
{
    [Fact]
    public void The_first_failure_resubscribes_at_once()
    {
        var backoff = new ResubscribeBackoff();

        backoff.Failed().Should().Be(TimeSpan.Zero);
        backoff.ConsecutiveFailures.Should().Be(1);
    }

    [Fact]
    public void Failures_in_a_row_wait_one_two_then_five_minutes()
    {
        var backoff = new ResubscribeBackoff();

        backoff.Failed().Should().Be(TimeSpan.Zero);
        backoff.Failed().Should().Be(TimeSpan.FromMinutes(1));
        backoff.Failed().Should().Be(TimeSpan.FromMinutes(2));
        backoff.Failed().Should().Be(TimeSpan.FromMinutes(5));
        backoff.Failed().Should().Be(TimeSpan.FromMinutes(5));
        backoff.ConsecutiveFailures.Should().Be(5);
    }

    [Fact]
    public void A_passing_check_starts_over()
    {
        var backoff = new ResubscribeBackoff();
        backoff.Failed();
        backoff.Failed();
        backoff.Failed();

        backoff.Passed();

        backoff.ConsecutiveFailures.Should().Be(0);
        backoff.Failed().Should().Be(TimeSpan.Zero);
    }
}
