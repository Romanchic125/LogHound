using System;

namespace LogHound.Core;

public class LogEntry
{
    public string Ip { get; set; } = string.Empty;
    public DateTimeOffset Time { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public int Status { get; set; }
}
