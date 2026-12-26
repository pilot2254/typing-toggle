namespace TypingToggle.Tests;

public class ChannelListTests
{
    [Fact]
    public void ReadsIds()
    {
        Assert.Equal([123ul, 456ul], ChannelList.Parse(["# friends", "123", "", " 456 # general", "123"]));
    }

    [Fact]
    public void ReportsBadLineWithoutShowingIt()
    {
        var error = Assert.Throws<FormatException>(() => ChannelList.Parse(["123", "secret"]));

        Assert.Contains("Line 2", error.Message);
        Assert.DoesNotContain("secret", error.Message);
    }
}
