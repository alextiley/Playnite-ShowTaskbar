using System;
using System.Collections.Generic;
using System.IO;

namespace ShowTaskbar.Tests
{
    // Plain line parser for top-level "Key: value" lines; no YAML library.
    internal static class ManifestReader
    {
        public static IReadOnlyDictionary<string, string> ReadTopLevel(string path)
        {
            var result = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var line in File.ReadAllLines(path))
            {
                if (line.Trim().Length == 0)
                {
                    continue;
                }

                if (line.StartsWith("#", StringComparison.Ordinal) || char.IsWhiteSpace(line[0]))
                {
                    continue;
                }

                var colon = line.IndexOf(':');
                if (colon < 0)
                {
                    continue;
                }

                var key = line.Substring(0, colon).Trim();
                var value = Unquote(line.Substring(colon + 1).Trim());

                if (result.ContainsKey(key))
                {
                    throw new InvalidDataException($"Duplicate manifest key '{key}' in {path}.");
                }

                result.Add(key, value);
            }

            return result;
        }

        private static string Unquote(string value)
        {
            if (value.Length >= 2)
            {
                var first = value[0];
                var last = value[value.Length - 1];
                if ((first == '\'' || first == '"') && first == last)
                {
                    return value.Substring(1, value.Length - 2);
                }
            }

            return value;
        }
    }
}
