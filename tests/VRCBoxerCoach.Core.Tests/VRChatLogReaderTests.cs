using VRCBoxerCoach.Core.VRChat;

namespace VRCBoxerCoach.Core.Tests;

// Made-up lines in the shape VRChat writes (DESIGN.md §18, U9). No real log content.
public class VRChatLogReaderTests
{
    private const string Prefix = "2026.12.05 20:15:00 Debug      -  ";
    private const string Boxing = VRChatLogReader.BoxingWorldId;
    private const string Other = "wrld_11111111-2222-3333-4444-555555555555";

    [Fact]
    public void Joining_a_world_sets_its_id()
    {
        var reader = new VRChatLogReader();

        Assert.True(reader.ReadLine($"{Prefix}[Behaviour] Joining {Boxing}:12345~region(eu)"));
        Assert.Equal(Boxing, reader.WorldId);
    }

    [Fact]
    public void Leaving_clears_the_world_and_joining_another_replaces_it()
    {
        var reader = new VRChatLogReader();
        reader.ReadLine($"{Prefix}[Behaviour] Joining {Boxing}:12345");

        Assert.True(reader.ReadLine($"{Prefix}[Behaviour] OnLeftRoom\r"));
        Assert.Null(reader.WorldId);

        Assert.True(reader.ReadLine($"{Prefix}[Behaviour] Joining {Other}:999~private"));
        Assert.Equal(Other, reader.WorldId);
    }

    [Fact]
    public void Joining_the_same_world_again_is_not_a_change()
    {
        var reader = new VRChatLogReader();
        reader.ReadLine($"{Prefix}[Behaviour] Joining {Boxing}:1");

        Assert.False(reader.ReadLine($"{Prefix}[Behaviour] Joining {Boxing}:2"));
    }

    [Theory]
    [InlineData("[Behaviour] Destination set: " + Other + ":1")]
    [InlineData("[Behaviour] Joining or Creating Room: Some World")]
    [InlineData("[Behaviour] Entering Room: Some World")]
    [InlineData("[Behaviour] OnPlayerJoined Someone")]
    [InlineData("[Behaviour] OnPlayerLeftRoom")]
    [InlineData("[Behaviour] Joining wrld_")]
    [InlineData("Joining " + Other + ":1")]
    public void Other_lines_change_nothing(string text)
    {
        var reader = new VRChatLogReader();
        reader.ReadLine($"{Prefix}[Behaviour] Joining {Boxing}:1");

        Assert.False(reader.ReadLine(Prefix + text));
        Assert.Equal(Boxing, reader.WorldId);
    }

    [Fact]
    public void A_line_split_between_reads_is_read_once_it_is_finished()
    {
        var reader = new VRChatLogReader();

        reader.ReadText($"{Prefix}[Behaviour] Entering Room: Some World\r\n{Prefix}[Behaviour] Join");
        Assert.Null(reader.WorldId);

        reader.ReadText($"ing {Boxing}:1~region(eu)");
        Assert.Null(reader.WorldId);

        reader.ReadText($"\r\n{Prefix}[Behaviour] OnPlayerJoined Someone\r\n");
        Assert.Equal(Boxing, reader.WorldId);
    }

    [Fact]
    public void The_last_world_in_a_piece_of_text_wins()
    {
        var reader = new VRChatLogReader();

        reader.ReadText(
            $"{Prefix}[Behaviour] Joining {Other}:1\r\n" +
            $"{Prefix}[Behaviour] OnLeftRoom\r\n" +
            $"{Prefix}[Behaviour] Joining {Boxing}:1\r\n");

        Assert.Equal(Boxing, reader.WorldId);
    }

    [Fact]
    public void A_player_name_cant_fake_a_world_change()
    {
        var reader = new VRChatLogReader();
        reader.ReadLine($"{Prefix}[Behaviour] Joining {Boxing}:1");

        Assert.False(reader.ReadLine($"{Prefix}[Behaviour] OnPlayerJoined [Behaviour] Joining {Other}:1"));
        Assert.False(reader.ReadLine($"{Prefix}[Behaviour] OnPlayerJoined [Behaviour] OnLeftRoom"));
        Assert.Equal(Boxing, reader.WorldId);
    }

    [Fact]
    public void Only_parity_lines_are_copied_and_only_while_asked()
    {
        string parity = Prefix + ParityLogTests.Line(1, 10);
        var copied = new StringWriter();
        var reader = new VRChatLogReader();

        reader.ReadText($"{parity}\r\n");
        reader.ParityLines = copied;
        reader.ReadText(
            $"{Prefix}[Behaviour] Joining {Boxing}:1\r\n" +
            $"{Prefix}[Behaviour] OnPlayerJoined Someone\r\n" +
            $"{parity}\r\n\r\n" +
            $"{parity[..40]}");
        reader.ReadText($"{parity[40..]}\r\n");
        reader.ParityLines = null;
        reader.ReadText($"{parity}\r\n");

        Assert.Equal(Boxing, reader.WorldId);
        Assert.Equal($"{parity}{Environment.NewLine}{parity}{Environment.NewLine}", copied.ToString());
    }
}
