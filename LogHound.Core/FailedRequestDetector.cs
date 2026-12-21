using System;
using System.Collections.Generic;
using System.Linq;

namespace LogHound.Core;

public class Finding
{
    public string Ip { get; set; } = string.Empty;
    public int Count { get; set; }
    public DateTimeOffset First { get; set; }
    public DateTimeOffset Last { get; set; }
}

public class FailedRequestDetector
{
    public IReadOnlyList<Finding> Detect(
        IEnumerable<LogEntry> entries,
        ISet<int> statusCodes,
        int threshold,
        TimeSpan window)
    {
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(statusCodes);

        if (threshold < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(threshold));
        }

        if (window < TimeSpan.Zero)
        {
            throw new ArgumentOutOfRangeException(nameof(window));
        }

        var findings = new List<Finding>();

        foreach (var ipEntries in entries
                     .Where(entry => statusCodes.Contains(entry.Status))
                     .GroupBy(entry => entry.Ip)
                     .Select(group => new
                     {
                         Ip = group.Key,
                         Entries = group.Select(entry => entry.Time).OrderBy(time => time).ToArray()
                     }))
        {
            Finding? largest = null;

            int left = 0;
            for (int right = 0; right < ipEntries.Entries.Length; right++)
            {
                while (ipEntries.Entries[right] - ipEntries.Entries[left] > window)
                {
                    left++;
                }

                int count = right - left + 1;
                if (count < threshold)
                {
                    continue;
                }

                var candidate = new Finding
                {
                    Ip = ipEntries.Ip,
                    Count = count,
                    First = ipEntries.Entries[left],
                    Last = ipEntries.Entries[right]
                };

                if (largest == null ||
                    candidate.Count > largest.Count ||
                    (candidate.Count == largest.Count && candidate.First < largest.First))
                {
                    largest = candidate;
                }
            }

            if (largest != null)
            {
                findings.Add(largest);
            }
        }

        return findings
            .OrderBy(finding => finding.Ip, StringComparer.Ordinal)
            .ThenBy(finding => finding.First)
            .ToArray();
    }
}
