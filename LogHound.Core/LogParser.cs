using System;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text.RegularExpressions;

namespace LogHound.Core;

public static partial class LogParser
{
    private const string DateFormat = "dd/MMM/yyyy:HH:mm:ss zzz";


    [GeneratedRegex(
        @"^(?<ip>\S+)\s+-\s+-\s+\[(?<time>[^\]]+)\]\s+""(?<method>[A-Z]+)\s+(?<path>\S+)\s+[^""]+""\s+(?<status>\d{3})\s+\S+$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant,
        matchTimeoutMilliseconds: 250)]
    private static partial Regex LogLineRegex();

    public static bool TryParse(string? line, [NotNullWhen(true)] out LogEntry? entry)
    {
        entry = null;

        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        try
        {
            var match = LogLineRegex().Match(line.Trim());
            if (!match.Success)
            {
                return false;
            }

            string rawTime = match.Groups["time"].Value;
            if (!DateTimeOffset.TryParseExact(
                    rawTime,
                    DateFormat,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out DateTimeOffset parsedTime))
            {
                return false;
            }

            string rawStatus = match.Groups["status"].Value;
            if (!int.TryParse(rawStatus, NumberStyles.None, CultureInfo.InvariantCulture, out int status))
            {
                return false;
            }

            entry = new LogEntry
            {
                Ip = match.Groups["ip"].Value,
                Time = parsedTime,
                Method = match.Groups["method"].Value,
                Path = match.Groups["path"].Value,
                Status = status
            };

            return true;
        }
        catch
        {
      
            entry = null;
            return false;
        }
    }
}
