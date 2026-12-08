using System.Numerics;
using VRCBoxerCoach.Core.Parity;

namespace VRCBoxerCoach.Core.Tests;

// Made-up lines in the shape the parity world writes (tools/parity-world/README.md). No real log content.
public class ParityLogTests
{
    private const string Prefix = "2026.12.08 13:31:25 Debug      -  ";

    [Fact]
    public void A_parity_line_is_read_in_metres_and_unit_quaternions()
    {
        Assert.True(ParityLog.TryParse(Prefix + Line(34869, 439550), out ParityLine? line));

        Assert.Equal(new DateTime(2026, 12, 8, 13, 31, 25), line!.LogTime);
        Assert.Equal(34869, line.Frame);
        Assert.Equal(439550, line.Milliseconds);
        Assert.Equal(ParityLog.PointCount, line.Poses.Length);
        Assert.Equal(new Vector3(-0.183f, 1.5f, -2.571f), line.Poses[(int)ParityPoint.HeadTracking].Position);
        Assert.Equal(new Quaternion(0, -0.1989f, 0, 0.98f), line.Poses[(int)ParityPoint.HeadTracking].Rotation);
        Assert.True(line.Poses[(int)ParityPoint.UpperChest].IsMissing);
        Assert.False(line.Poses[(int)ParityPoint.Hips].IsMissing);
    }

    [Theory]
    [InlineData("")]                                                     // no time
    [InlineData("2026.12.08 13:31:25 Debug      -  [BFPARITY] v1 1 2")] // the old format
    [InlineData("13:31:25 Debug      -  [BFPARITY] v2 1 2")]            // not VRChat's time
    public void Other_lines_are_not_parity_lines(string text)
    {
        Assert.False(ParityLog.IsParityLine(text));
        Assert.False(ParityLog.TryParse(text, out _));
    }

    [Fact]
    public void Only_exact_lines_count_so_no_other_log_text_is_copied()
    {
        string good = Line(1, 2);
        string[] bad =
        [
            Prefix + good + " 5",                                  // a number too many
            Prefix + good[..good.LastIndexOf(' ')],                // a number too few
            Prefix + good + " name",                               // text after the numbers
            Prefix + good.Replace(" 1500 ", " 15x0 "),             // not a number
            Prefix + good.Replace(" 1500 ", "  1500 "),            // two spaces
            Prefix + "[Behaviour] OnPlayerJoined Someone " + good, // a player's name before it
            Prefix + "Someone " + good,
            "2026.12.08 13:31:25 Someone " + good,
        ];

        Assert.True(ParityLog.IsParityLine(Prefix + good + "\r"));
        Assert.All(bad, line => Assert.False(ParityLog.IsParityLine(line), line));
    }

    [Fact]
    public void Reading_a_file_skips_other_lines()
    {
        string text = string.Join('\n', Prefix + Line(1, 10), "", "something else", Prefix + Line(2, 19), "");

        List<ParityLine> lines = ParityLog.Read(new StringReader(text));

        Assert.Equal([10L, 19L], lines.Select(l => l.Milliseconds));
    }

    /// <summary>"[BFPARITY] v2 …" with made-up poses; the head is at (-183, 1500, -2571) mm and the upper chest is missing.</summary>
    internal static string Line(long frame, long milliseconds)
    {
        var numbers = new List<long> { frame, milliseconds };
        for (int i = 0; i < ParityLog.PointCount; i++)
        {
            numbers.AddRange(i switch
            {
                (int)ParityPoint.HeadTracking => [-183, 1500, -2571, 0, -1989, 0, 9800],
                (int)ParityPoint.UpperChest => [0, 0, 0, 0, 0, 0, 10000],
                _ => [i, 1000 + i, -i, 0, 0, 0, 10000],
            });
        }
        return "[BFPARITY] v2 " + string.Join(' ', numbers);
    }
}
