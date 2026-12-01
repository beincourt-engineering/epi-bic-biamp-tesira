using FluentAssertions;
using Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Queue;
using Xunit;

namespace Pepperdash.Essentials.Plugins.DSP.Biamp.Tesira.Tests;

/// <summary>
/// A reply meant for another command is not applied to a control whose value is one number or one true/false.
/// </summary>
public class ReplyShapeTests
{
    [Theory]
    [InlineData("level", "+OK -12.000000")]
    [InlineData("level", "+OK 0")]
    [InlineData("minLevel", "+OK -100.000000")]
    [InlineData("maxLevel", "+OK 12")]
    [InlineData("levelOutMin", "+OK -80.5")]
    [InlineData("levelOutMax", "+OK 6.0")]
    [InlineData("level", "+OK \"value\":-12.000000")]
    public void A_number_fits_a_level(string attribute, string reply)
    {
        ReplyShape.Fits(attribute, reply).Should().BeTrue();
    }

    [Theory]
    [InlineData("mute", "+OK true")]
    [InlineData("mute", "+OK false")]
    [InlineData("muteOut", "+OK true")]
    [InlineData("state", "+OK false")]
    [InlineData("autoAnswer", "+OK true")]
    [InlineData("dndEnable", "+OK false")]
    [InlineData("state", "+OK \"value\":true")]
    public void True_or_false_fits_a_switch(string attribute, string reply)
    {
        ReplyShape.Fits(attribute, reply).Should().BeTrue();
    }

    [Theory]
    // Another command's list reply (device info, network status, fault list)
    [InlineData("level", "+OK [2 \"DSP-1\" \"0.0.0.0\" [[\"control\" [\"00:00:00:00:00:00\" 4 1]]]]")]
    [InlineData("minLevel", "+OK [[1990506 153535 \"018:18:33:34\" 1796121762 1796150562]]")]
    [InlineData("maxLevel", "+OK {\"faults\":[]}")]
    // A switch's reply reaching a level, and a level's reply reaching a switch
    [InlineData("level", "+OK true")]
    [InlineData("mute", "+OK -12.000000")]
    [InlineData("state", "+OK [true false]")]
    [InlineData("dndEnable", "+OK \"text\"")]
    public void A_reply_of_the_wrong_kind_does_not_fit(string attribute, string reply)
    {
        ReplyShape.Fits(attribute, reply).Should().BeFalse();
    }

    [Theory]
    [InlineData("level", "+OK")]
    [InlineData("mute", "+OK ")]
    [InlineData("level", "-ERR address not found")]
    [InlineData("mute", "-CANNOT_DELIVER")]
    public void Acknowledgements_and_errors_pass_unchanged(string attribute, string reply)
    {
        ReplyShape.Fits(attribute, reply).Should().BeTrue();
    }

    [Theory]
    [InlineData("networkStatus", "+OK [2 \"DSP-1\"]")]
    [InlineData("sourceSelection", "+OK 3")]
    [InlineData("deviceInfo", "+OK {\"deviceInfo\":{}}")]
    [InlineData(null, "+OK [1 2]")]
    [InlineData("", "+OK [1 2]")]
    public void Other_attributes_are_not_checked(string? attribute, string reply)
    {
        ReplyShape.Fits(attribute!, reply).Should().BeTrue();
    }
}
