using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Lab1_Sagayda_2_4.Models;

namespace Lab1_Sagayda_2_4.Services;

public sealed class LocalLogService(string directory)
{
    private const int MaximumMessageLength = 32768;
    private static readonly Regex HeaderPattern = new(
        @"^(?<time>\d{4}-\d{2}-\d{2} \d{2}:\d{2}:\d{2}\.\d{3} [+-]\d{2}:\d{2}) \[(?<level>VRB|DBG|INF|WRN|ERR|FTL)\] \[(?<source>[^\]]*)\] (?<message>.*)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public Task<IReadOnlyList<LogEntry>> ReadLatestAsync(string? level, int limit = 200,
        CancellationToken cancellationToken = default)
    {
        if (limit is < 1 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(limit));
        return Task.Run<IReadOnlyList<LogEntry>>(() => ReadLatest(level, limit, cancellationToken), cancellationToken);
    }

    private IReadOnlyList<LogEntry> ReadLatest(string? level, int limit, CancellationToken token)
    {
        if (!Directory.Exists(directory))
            return Array.Empty<LogEntry>();

        var entries = new Queue<LogEntry>();
        foreach (var file in Directory.EnumerateFiles(directory, "app-*.log").OrderBy(Path.GetFileName, StringComparer.Ordinal))
        {
            token.ThrowIfCancellationRequested();
            FileStream stream;
            try
            {
                stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            }
            catch (FileNotFoundException)
            {
                // Retention can remove an old file between enumeration and opening it.
                continue;
            }

            using (stream)
            using (var reader = new StreamReader(stream, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                LogEntry? current = null;
                var message = new StringBuilder();
                void Commit()
                {
                    if (current is null || (level is not null && current.Level != level)) return;
                    entries.Enqueue(current with { Message = message.ToString() });
                    if (entries.Count > limit) entries.Dequeue();
                }
                while (reader.ReadLine() is { } line)
                {
                    token.ThrowIfCancellationRequested();
                    var match = HeaderPattern.Match(line);
                    if (match.Success && DateTimeOffset.TryParseExact(match.Groups["time"].Value,
                        "yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    {
                        Commit();
                        current = new LogEntry(match.Groups["time"].Value, match.Groups["level"].Value,
                            match.Groups["source"].Value, string.Empty);
                        message.Clear();
                        var firstLine = match.Groups["message"].Value;
                        message.Append(firstLine.AsSpan(0, Math.Min(firstLine.Length, MaximumMessageLength)));
                    }
                    else if (current is not null && message.Length + Environment.NewLine.Length < MaximumMessageLength)
                    {
                        message.AppendLine();
                        message.Append(line.AsSpan(0, Math.Min(line.Length, MaximumMessageLength - message.Length)));
                    }
                }
                Commit();
            }
        }
        return entries.Reverse().ToArray();
    }
}
