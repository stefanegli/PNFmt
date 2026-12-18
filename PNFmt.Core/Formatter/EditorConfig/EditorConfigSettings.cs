// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;

using EditorConfig.Core;

namespace PNFmt
{
    internal static class EditorConfigSettings
    {
        private static readonly EditorConfigParser Parser = new EditorConfigParser();
        private static readonly ConcurrentDictionary<string, (DateTime Modified, long Length, EditorConfigFile File)> FileCache =
            new ConcurrentDictionary<string, (DateTime, long, EditorConfigFile)>(StringComparer.Ordinal);

        public static bool IsEnabled(
            IReadOnlyDictionary<string, string> settings,
            string settingName)
        {
            return settings.TryGetValue(settingName, out var value)
                && IsEnabled(value);
        }

        public static bool IsEnabled(string value)
        {
            return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }

        public static IReadOnlyDictionary<string, string> Load(string targetFile)
        {
            try
            {
                // Supplying the files reuses the parser's glob matchers without
                // reusing its directory chains across configuration changes.
                var properties = Parser.Parse(targetFile, LoadHierarchy(targetFile)).Properties;
                // The parser resolves hierarchy but retains the literal unset value.
                if (properties.Values.Contains("unset", StringComparer.OrdinalIgnoreCase))
                {
                    return properties.Where(pair => !string.Equals(pair.Value, "unset", StringComparison.OrdinalIgnoreCase))
                        .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
                }
                return properties;
            }
            catch (Exception ex)
            {
                throw new InvalidDataException(
                    $"Unable to read EditorConfig settings for '{targetFile}': {ex.Message}", ex);
            }
        }

        private static List<EditorConfigFile> LoadHierarchy(string targetFile)
        {
            var files = new List<EditorConfigFile>();
            var fullPath = Path.GetFullPath(targetFile);
            for (var directory = Path.GetDirectoryName(fullPath); directory != null; directory = Path.GetDirectoryName(directory))
            {
                // One metadata lookup supplies existence, timestamp and length.
                var path = Path.Combine(directory, Parser.ConfigFileName);
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    continue;
                }

                if (!FileCache.TryGetValue(path, out var entry)
                    || entry.Modified != info.LastWriteTimeUtc || entry.Length != info.Length)
                {
                    entry = (info.LastWriteTimeUtc, info.Length, EditorConfigFile.Parse(path));
                    FileCache[path] = entry;
                }

                files.Add(entry.File);
                if (entry.File.IsRoot)
                {
                    break;
                }
            }

            files.Reverse();
            return files;
        }
    }
}
