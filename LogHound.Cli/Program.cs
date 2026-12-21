using System;
using System.IO;
using System.Globalization;
using LogHound.Core;


if (args.Length == 0 || string.IsNullOrWhiteSpace(args[0]))
{
    Console.Error.WriteLine("Ошибка: не указан путь к файлу логов.");
    Console.Error.WriteLine("Использование: LogHound.Cli <путь_к_файлу>");
    return 1;
}

string filePath = args[0];

HashSet<int> codes = [401];
int threshold = 5;
int window = 60;
string? reportPath = null;

for (int i = 1; i < args.Length; i++)
{
    switch (args[i])
    {
        case "--codes":
            if (!TryReadOption(args, ref i, out string? codesValue))
            {
                Console.Error.WriteLine("Ошибка: не указано значение для параметра --codes.");
                return 1;
            }

            HashSet<int>? parsedCodes = ParseCodes(codesValue);
            if (parsedCodes == null)
            {
                Console.Error.WriteLine("Ошибка: значение параметра --codes должно содержать целые числа.");
                return 1;
            }
            codes = parsedCodes;
            break;

        case "--threshold":
            if (!TryReadOption(args, ref i, out string? thresholdValue) ||
                !int.TryParse(thresholdValue, NumberStyles.None, CultureInfo.InvariantCulture, out threshold))
            {
                Console.Error.WriteLine("Ошибка: значение параметра --threshold должно быть числом.");
                return 1;
            }
            if (threshold < 1)
            {
                Console.Error.WriteLine("Ошибка: значение параметра --threshold должно быть не меньше 1.");
                return 1;
            }
            break;

        case "--window":
            if (!TryReadOption(args, ref i, out string? windowValue) ||
                !int.TryParse(windowValue, NumberStyles.None, CultureInfo.InvariantCulture, out window))
            {
                Console.Error.WriteLine("Ошибка: значение параметра --window должно быть числом.");
                return 1;
            }
            if (window < 0)
            {
                Console.Error.WriteLine("Ошибка: значение параметра --window должно быть неотрицательным.");
                return 1;
            }
            break;

        case "--report":
            if (!TryReadOption(args, ref i, out reportPath) ||
                string.IsNullOrWhiteSpace(reportPath))
            {
                Console.Error.WriteLine("Ошибка: не указан путь для параметра --report.");
                return 1;
            }
            break;

        default:
            Console.Error.WriteLine($"Ошибка: неизвестный параметр '{args[i]}'.");
            return 1;
    }
}

if (!File.Exists(filePath))
{
    Console.Error.WriteLine($"Ошибка: файл не найден по пути '{filePath}'.");
    return 2;
}

long totalLines = 0;
long parsedLines = 0;
long failedLines = 0;
var entries = new List<LogEntry>();

try
{
    foreach (string line in File.ReadLines(filePath))
    {
        totalLines++;

        if (LogParser.TryParse(line, out LogEntry? entry))
        {
            parsedLines++;
            entries.Add(entry);
        }
        else
        {
            failedLines++;
        }
    }
}
catch (UnauthorizedAccessException)
{
    Console.Error.WriteLine($"Ошибка: нет прав доступа для чтения файла '{filePath}'.");
    return 3;
}
catch (IOException ex)
{
    Console.Error.WriteLine($"Ошибка ввода-вывода при чтении файла: {ex.Message}");
    return 4;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Непредвиденная ошибка при обработке файла: {ex.Message}");
    return 5;
}


Console.WriteLine($"Всего строк: {totalLines}");
Console.WriteLine($"Разобрано: {parsedLines}");
Console.WriteLine($"Не разобрано: {failedLines}");

var findings = new FailedRequestDetector().Detect(
    entries,
    codes,
    threshold,
    TimeSpan.FromSeconds(window));

foreach (Finding finding in findings)
{
    Console.WriteLine(
        $"IP: {finding.Ip}; count: {finding.Count}; first: {finding.First:O}; last: {finding.Last:O}");
}

if (reportPath != null)
{
    try
    {
        using var writer = new StreamWriter(reportPath, false);
        writer.WriteLine("ip,count,first,last");
        foreach (Finding finding in findings)
        {
            writer.WriteLine(string.Join(",",
                Csv(finding.Ip),
                finding.Count.ToString(CultureInfo.InvariantCulture),
                Csv(finding.First.ToString("O", CultureInfo.InvariantCulture)),
                Csv(finding.Last.ToString("O", CultureInfo.InvariantCulture))));
        }
    }
    catch (UnauthorizedAccessException)
    {
        Console.Error.WriteLine($"Ошибка: нет прав доступа для записи файла '{reportPath}'.");
        return 6;
    }
    catch (IOException ex)
    {
        Console.Error.WriteLine($"Ошибка ввода-вывода при записи файла: {ex.Message}");
        return 6;
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Ошибка при записи отчета: {ex.Message}");
        return 6;
    }
}

return 0;

static bool TryReadOption(string[] arguments, ref int index, out string? value)
{
    if (index + 1 >= arguments.Length)
    {
        value = null;
        return false;
    }

    value = arguments[++index];
    return !string.IsNullOrWhiteSpace(value);
}

static HashSet<int>? ParseCodes(string? value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return null;
    }

    var result = new HashSet<int>();
    foreach (string item in value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    {
        if (!int.TryParse(item, NumberStyles.None, CultureInfo.InvariantCulture, out int code))
        {
            return null;
        }
        result.Add(code);
    }

    return result.Count == 0 ? null : result;
}

static string Csv(string value)
{
    if (!value.Contains(',') && !value.Contains('"') && !value.Contains('\r') && !value.Contains('\n'))
    {
        return value;
    }

    return "\"" + value.Replace("\"", "\"\"") + "\"";
}
