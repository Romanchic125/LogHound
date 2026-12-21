using LogHound.Core;

namespace LogHound.Tests;

public class FailedRequestDetectorTests
{
    private const string FirstIp = "192.0.2.10";
    private const string SecondIp = "192.0.2.20";
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Window = TimeSpan.FromSeconds(10);

    private readonly FailedRequestDetector detector = new();
    private readonly HashSet<int> unauthorized = [401];

    [Fact]
    public void Detect_ReturnsFinding_AtThresholdAndWindowBoundary()
    {
        LogEntry[] entries = [Entry(0), Entry(5), Entry(10)];

        var finding = Assert.Single(detector.Detect(entries, unauthorized, 3, Window));

        Assert.Equal(FirstIp, finding.Ip);
        Assert.Equal(3, finding.Count);
        Assert.Equal(Start, finding.First);
        Assert.Equal(Start.AddSeconds(10), finding.Last);
    }

    [Fact]
    public void Detect_ReturnsNoFinding_OneRequestBelowThreshold()
    {
        LogEntry[] entries = [Entry(0), Entry(5)];

        Assert.Empty(detector.Detect(entries, unauthorized, 3, Window));
    }

    [Fact]
    public void Detect_ReturnsNoFinding_WhenRequestsSpanMoreThanWindow()
    {
        LogEntry[] entries = [Entry(0), Entry(5), Entry(11)];

        Assert.Empty(detector.Detect(entries, unauthorized, 3, Window));
    }

    [Fact]
    public void Detect_CountsRequestsSeparatelyForEachIp()
    {
        LogEntry[] entries =
        [
            Entry(0, ip: SecondIp), Entry(1), Entry(2, ip: SecondIp), Entry(3), Entry(4)
        ];

        var finding = Assert.Single(detector.Detect(entries, unauthorized, 3, Window));

        Assert.Equal(FirstIp, finding.Ip);
        Assert.Equal(3, finding.Count);
    }

    [Fact]
    public void Detect_SortsOutOfOrderRequestsBeforeCheckingWindow()
    {
        LogEntry[] entries = [Entry(20), Entry(10), Entry(14), Entry(0), Entry(18)];

        var finding = Assert.Single(detector.Detect(entries, unauthorized, 4, Window));

        Assert.Equal(4, finding.Count);
        Assert.Equal(Start.AddSeconds(10), finding.First);
        Assert.Equal(Start.AddSeconds(20), finding.Last);
    }

    [Fact]
    public void Detect_CountsOnlySelectedStatusCodes()
    {
        LogEntry[] entries = [Entry(0), Entry(1, status: 403), Entry(2, status: 200)];
        HashSet<int> unauthorizedOrForbidden = [401, 403];

        var bothCodes = Assert.Single(detector.Detect(entries, unauthorizedOrForbidden, 2, Window));
        var oneCode = Assert.Single(detector.Detect(entries, unauthorized, 1, Window));

        Assert.Equal(2, bothCodes.Count);
        Assert.Equal(Start.AddSeconds(1), bothCodes.Last);
        Assert.Equal(1, oneCode.Count);
        Assert.Equal(Start, oneCode.Last);
        Assert.Empty(detector.Detect(entries, unauthorized, 2, Window));
    }

    [Fact]
    public void Detect_ReturnsNoFinding_WhenStatusCodesAreEmpty()
    {
        HashSet<int> noCodes = [];

        Assert.Empty(detector.Detect([Entry(0)], noCodes, 1, Window));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Detect_Throws_WhenThresholdIsLessThanOne(int threshold)
    {
        HashSet<int> noCodes = [];

        Assert.Throws<ArgumentOutOfRangeException>("threshold",
            () => detector.Detect([Entry(0)], noCodes, threshold, Window));
    }

    [Fact]
    public void Detect_UsesLargestWindowAndKeepsEarliestOnATie()
    {
        LogEntry[] entries =
        [
            Entry(0), Entry(1), Entry(20), Entry(21), Entry(22), Entry(40), Entry(41), Entry(42)
        ];

        var finding = Assert.Single(detector.Detect(entries, unauthorized, 2, Window));

        Assert.Equal(3, finding.Count);
        Assert.Equal(Start.AddSeconds(20), finding.First);
        Assert.Equal(Start.AddSeconds(22), finding.Last);
    }

    private static LogEntry Entry(int seconds, int status = 401, string ip = FirstIp)
    {
        return new LogEntry { Ip = ip, Time = Start.AddSeconds(seconds), Status = status };
    }
}
