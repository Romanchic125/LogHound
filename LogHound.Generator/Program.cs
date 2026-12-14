const int burstLength = 8;
const int minimumLines = 2 * burstLength + 1;

if (args.Length is < 2 or > 3 || string.IsNullOrWhiteSpace(args[0]) ||
    !int.TryParse(args[1], out int lineCount) || lineCount < minimumLines)
{
    Console.Error.WriteLine("Использование: LogHound.Generator <путь> <число_строк> [seed]");
    Console.Error.WriteLine($"Для серии из 8 ответов 401 и большинства ответов 200 нужно хотя бы {minimumLines} строк.");
    return 1;
}

Random random = Random.Shared;
if (args.Length == 3)
{
    if (!int.TryParse(args[2], out int seed))
    {
        Console.Error.WriteLine("Ошибка: seed должен быть целым числом.");
        return 1;
    }

    random = new Random(seed);
}

string[] ipAddresses = Enumerable.Range(1, 24).Select(number => $"192.0.2.{number}").ToArray();
(string Method, string Path)[] requests =
[
    ("GET", "/index.html"),
    ("GET", "/about"),
    ("GET", "/products"),
    ("HEAD", "/health"),
    ("POST", "/login"),
    ("POST", "/api/orders")
];
DateTimeOffset start = new(2026, 12, 1, 10, 0, 0, TimeSpan.FromHours(3));
int burstStart = random.Next(lineCount - burstLength + 1);
string burstIp = ipAddresses[random.Next(ipAddresses.Length)];
int firstRegularRequest = burstStart == 0 ? burstLength : 0;
int remainingErrors = lineCount - lineCount / 2 - 1 - burstLength;

try
{
    using var writer = new StreamWriter(args[0]);
    for (int index = 0; index < lineCount; index++)
    {
        DateTimeOffset time = start.AddSeconds(index);
        if (index >= burstStart && index - burstStart < burstLength)
        {
            writer.WriteLine(FormattableString.Invariant(
                $"{burstIp} - - [{time:dd/MMM/yyyy:HH:mm:ss zzz}] \"POST /login HTTP/1.1\" 401 512"));
            continue;
        }

        string ip = ipAddresses[random.Next(ipAddresses.Length)];
        var (method, path) = index == firstRegularRequest ? requests[0] : requests[random.Next(requests.Length)];
        int status = 200;
        if (remainingErrors > 0 && random.Next(10) == 0)
        {
            status = random.Next(2) == 0 ? 403 : 404;
            remainingErrors--;
        }

        int size = random.Next(128, 4096);
        writer.WriteLine(FormattableString.Invariant(
            $"{ip} - - [{time:dd/MMM/yyyy:HH:mm:ss zzz}] \"{method} {path} HTTP/1.1\" {status} {size}"));
    }
}
catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
{
    Console.Error.WriteLine($"Не удалось записать лог: {error.Message}");
    return 2;
}

return 0;
