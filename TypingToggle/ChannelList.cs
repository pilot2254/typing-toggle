namespace TypingToggle;

public static class ChannelList
{
    public static ulong[] Parse(string[] lines)
    {
        var channels = new List<ulong>();
        for (var i = 0; i < lines.Length; i++)
        {
            var id = lines[i].Split('#')[0].Trim();
            if (id.Length == 0)
                continue;
            if (!ulong.TryParse(id, out var channelId))
                throw new FormatException($"Line {i + 1} is not a channel id.");
            channels.Add(channelId);
        }

        return channels.Distinct().ToArray();
    }
}
