using FluentAssertions;
using Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Dialer;
using Xunit;
using static Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Dialer.ELineCall;

namespace Tesira_DSP_EPI.Tests;

public class SecondCallRuleTests
{
    private static Dictionary<int, ELineCall> Calls(params ELineCall[] calls) =>
        calls.Select((c, i) => (c, i)).ToDictionary(x => x.i + 1, x => x.c);

    [Fact]
    public void One_Appearance_Offers_Neither()
    {
        var rule = new SecondCallRule();
        rule.Conference(Calls(Up)).Should().Be(EConferenceStep.None);
        rule.Transfer(Calls(Up), false).Should().Be(ETransferStep.None);
    }

    [Theory]
    [InlineData(Free, Free, EConferenceStep.None)]
    [InlineData(Ringing, Free, EConferenceStep.None)]
    [InlineData(Up, Free, EConferenceStep.AddCall)]
    [InlineData(Free, Up, EConferenceStep.AddCall)]
    [InlineData(Held, Free, EConferenceStep.AddCall)]
    [InlineData(Held, Connecting, EConferenceStep.None)]
    [InlineData(Up, Ringing, EConferenceStep.None)]
    [InlineData(Held, Up, EConferenceStep.Join)]
    [InlineData(InConference, InConference, EConferenceStep.Split)]
    public void Conference_Follows_The_Calls(ELineCall one, ELineCall two, EConferenceStep expected) =>
        new SecondCallRule().Conference(Calls(one, two)).Should().Be(expected);

    [Theory]
    [InlineData(Free, Free, ETransferStep.None)]
    [InlineData(Connecting, Free, ETransferStep.None)]
    [InlineData(Up, Free, ETransferStep.Start)]
    [InlineData(Held, Free, ETransferStep.Start)]
    [InlineData(Up, Held, ETransferStep.None)]
    [InlineData(InConference, InConference, ETransferStep.None)]
    public void Transfer_Starts_From_The_Only_Call(ELineCall one, ELineCall two, ETransferStep expected) =>
        new SecondCallRule().Transfer(Calls(one, two), false).Should().Be(expected);

    [Fact]
    public void Transfer_Completes_Once_The_New_Party_Answers()
    {
        var rule = new SecondCallRule();
        rule.TransferStarted(1);
        rule.Transfer(Calls(Held, Free), false).Should().Be(ETransferStep.Cancel);
        rule.Transfer(Calls(Held, AwaitingNumber), false).Should().Be(ETransferStep.Cancel);
        rule.Transfer(Calls(Held, Connecting), false).Should().Be(ETransferStep.Cancel);
        rule.Transfer(Calls(Held, Connecting), true).Should().Be(ETransferStep.Complete);
        rule.Transfer(Calls(Held, Up), false).Should().Be(ETransferStep.Complete);
        rule.Conference(Calls(Held, Up)).Should().Be(EConferenceStep.None, "the transfer has to finish or be cancelled first");
    }

    [Fact]
    public void Transfer_Ends_When_The_First_Call_Is_Handed_Over()
    {
        var rule = new SecondCallRule();
        rule.TransferStarted(1);
        rule.Update(Calls(Held, Free));
        rule.TransferFrom.Should().Be(1, "the new call has not opened yet");
        rule.Update(Calls(Held, Up));
        rule.Update(Calls(Free, Free));
        rule.TransferFrom.Should().Be(0);
    }

    [Fact]
    public void Transfer_Ends_When_The_New_Party_Hangs_Up_And_The_First_Call_Can_Be_Resumed()
    {
        var rule = new SecondCallRule();
        rule.TransferStarted(1);
        rule.Update(Calls(Held, Up));
        rule.Update(Calls(Held, Free));
        rule.TransferFrom.Should().Be(0);
        rule.Hold(15).Should().Be(EHoldStep.Resume);
    }

    [Fact]
    public void Conference_Offers_Resume_Only_While_A_Second_Call_Is_Being_Added()
    {
        var rule = new SecondCallRule();
        rule.AddingStarted(Calls(Up, Free));
        rule.Update(Calls(Up, Free));
        rule.AddingCall.Should().BeTrue("the hold has not been reported yet");
        rule.Update(Calls(Held, Free));
        rule.Conference(Calls(Held, Free)).Should().Be(EConferenceStep.Resume);
        rule.Update(Calls(Up, Free));
        rule.AddingCall.Should().BeFalse("the call was taken back");
        rule.Conference(Calls(Held, Free)).Should().Be(EConferenceStep.AddCall, "Hold on its own is not adding a call");
    }

    [Fact]
    public void Adding_A_Call_From_One_Already_On_Hold_Ends_Once_Joined()
    {
        var rule = new SecondCallRule();
        rule.AddingStarted(Calls(Held, Free));
        rule.Update(Calls(Held, Up));
        rule.Conference(Calls(Held, Up)).Should().Be(EConferenceStep.Join);
        rule.Update(Calls(InConference, InConference));
        rule.AddingCall.Should().BeFalse();
    }

    [Theory]
    [InlineData(3, EHoldStep.None, false)]
    [InlineData(7, EHoldStep.None, false)]
    [InlineData(8, EHoldStep.None, false)]
    [InlineData(13, EHoldStep.Hold, true)]
    [InlineData(14, EHoldStep.Hold, true)]
    [InlineData(15, EHoldStep.Resume, false)]
    [InlineData(17, EHoldStep.Hold, true)]
    [InlineData(18, EHoldStep.Resume, false)]
    public void Hold_And_Flash_Follow_The_Call(int state, EHoldStep hold, bool flash)
    {
        var rule = new SecondCallRule();
        rule.Hold(state).Should().Be(hold);
        rule.CanFlash(state).Should().Be(flash);
        rule.TransferStarted(1);
        rule.Hold(state).Should().Be(EHoldStep.None);
        rule.CanFlash(state).Should().BeFalse();
    }

    [Fact]
    public void A_Number_Goes_To_The_Appearance_Waiting_For_One_And_Never_To_A_Call_In_Progress()
    {
        SecondCallRule.DialOn(Calls(Held, AwaitingNumber)).Should().Be(2);
        SecondCallRule.DialOn(Calls(Free, Free)).Should().Be(1);
        SecondCallRule.DialOn(Calls(Up, Free)).Should().Be(2);
        SecondCallRule.DialOn(Calls(Held, Up)).Should().Be(0);
    }

    [Fact]
    public void A_Number_Goes_To_The_Chosen_Call_When_It_Is_Free()
    {
        SecondCallRule.DialOn(Calls(Free, Free), 2).Should().Be(2);
        SecondCallRule.DialOn(Calls(Free, Up), 2).Should().Be(1, "the chosen call is in use");
        SecondCallRule.DialOn(Calls(AwaitingNumber, Free), 2).Should().Be(1, "a transfer is waiting for its number");
        SecondCallRule.DialOn(Calls(Free, Free), 7).Should().Be(1, "there is no such call");
    }

    [Theory]
    [InlineData(Held, Up, 2)]
    [InlineData(Up, Held, 1)]
    [InlineData(Held, Connecting, 2)]
    [InlineData(InConference, InConference, 1)]
    [InlineData(Held, Free, 0)]
    [InlineData(Free, Free, 0)]
    public void Digits_Go_To_The_Call_Being_Talked_On(ELineCall one, ELineCall two, int expected) =>
        SecondCallRule.DigitsOn(Calls(one, two)).Should().Be(expected);

    [Theory]
    [InlineData(3, Free)]
    [InlineData(8, Ringing)]
    [InlineData(13, Up)]
    [InlineData(15, Held)]
    [InlineData(17, InConference)]
    [InlineData(21, AwaitingNumber)]
    [InlineData(25, Connecting)]
    [InlineData(27, Up)]
    [InlineData(28, Free)]
    public void Reads_Tesira_Call_States(int state, ELineCall expected) =>
        SecondCallRule.FromState(state).Should().Be(expected);
}
