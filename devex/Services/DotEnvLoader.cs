namespace devex.Services;

/// <summary>
/// Lightweight .env / .env.local loader for local development.
/// Never overwrites environment variables already provided by the host (e.g. Vercel).
/// </summary>
public static class DotEnvLoader
{
    public static void LoadIfPresent(string contentRootPath)
    {
        var candidates = new[]
        {
            Path.Combine(contentRootPath, "..", ".env"),
            Path.Combine(contentRootPath, "..", ".env.local"),
            Path.Combine(contentRootPath, ".env"),
            Path.Combine(contentRootPath, ".env.local")
        };

        foreach (var path in candidates)
        {
            if (!File.Exists(path))
                continue;

            foreach (var rawLine in File.ReadAllLines(path))
            {
                var line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                    continue;

                var eqIndex = line.IndexOf('=');
                if (eqIndex <= 0)
                    continue;

                var key = line[..eqIndex].Trim();
                var value = line[(eqIndex + 1)..].Trim();

                if ((value.StartsWith('"') && value.EndsWith('"') && value.Length >= 2) ||
                    (value.StartsWith('\'') && value.EndsWith('\'') && value.Length >= 2))
                {
                    value = value[1..^1];
                }

                if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(key)))
                {
                    Environment.SetEnvironmentVariable(key, value);
                }
            }
        }
    }
}
