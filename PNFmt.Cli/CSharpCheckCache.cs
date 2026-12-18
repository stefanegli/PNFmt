// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Formatting;
using Microsoft.CodeAnalysis.Formatting;

using PNFmt;

namespace PNFmt.Cli
{
    internal sealed class CSharpCheckCache
    {
        private const int EntryLimit = 65536;
        private const int KeyLength = 64;

        private readonly string identity = string.Join("/", "pnfmt-csharp-check-v1",
            typeof(CSharpCheckCache).Module.ModuleVersionId, typeof(CSharpFormatter).Module.ModuleVersionId,
            typeof(CSharpSyntaxTree).Module.ModuleVersionId, typeof(Formatter).Module.ModuleVersionId,
            typeof(CSharpFormattingOptions).Module.ModuleVersionId, RuntimeInformation.FrameworkDescription,
            RuntimeInformation.OSDescription, RuntimeInformation.ProcessArchitecture,
            CultureInfo.CurrentCulture.Name, CultureInfo.CurrentUICulture.Name);

        private readonly string file;
        private readonly HashSet<string> previous;
        private readonly ConcurrentDictionary<string, byte> verified = new ConcurrentDictionary<string, byte>(StringComparer.Ordinal);
        private int verifiedCount;

        public CSharpCheckCache(string directory)
        {
            this.DirectoryPath = Path.Combine(Path.GetFullPath(directory), ".pnfmt-check-cache");
            this.file = Path.Combine(this.DirectoryPath, "csharp-v1.txt");
            this.previous = ReadEntries(this.file, this.identity);
        }

        public string DirectoryPath { get; }

        public bool Contains(string key) => this.previous.Contains(key);

        public static string CreateKey(FileFormatRequest request)
        {
            using var settings = new MemoryStream();
            using var writer = new BinaryWriter(settings, Encoding.UTF8, leaveOpen: true);
            // C# uses the filename for generated-code detection and header
            // substitutions; directory settings are already resolved below.
            writer.Write(Path.GetFileName(request.FilePath));
            writer.Write(request.Configuration.Properties.Count);
            foreach (var setting in request.Configuration.Properties.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            {
                writer.Write(setting.Key);
                writer.Write(setting.Value);
            }

            writer.Flush();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            hash.AppendData(settings.GetBuffer().AsSpan(0, (int)settings.Length));
            hash.AppendData(request.InputBytes);
            return Convert.ToHexString(hash.GetHashAndReset());
        }

        public void Remember(string key)
        {
            if (Interlocked.Increment(ref this.verifiedCount) <= EntryLimit)
            {
                this.verified.TryAdd(key, 0);
            }
        }

        public void Save()
        {
            if (this.verified.IsEmpty || this.previous.SetEquals(this.verified.Keys))
            {
                return;
            }

            var staging = Path.Combine(this.DirectoryPath, Path.GetRandomFileName());
            var ownsStaging = false;
            try
            {
                Directory.CreateDirectory(this.DirectoryPath);
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var writer = new StreamWriter(stream))
                {
                    ownsStaging = true;
                    writer.WriteLine(this.identity);
                    foreach (var key in this.verified.Keys)
                    {
                        writer.WriteLine(key);
                    }
                }

                File.Move(staging, this.file, overwrite: true);
                ownsStaging = false;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                // The file checks already completed. An unavailable cache is optional.
            }
            finally
            {
                if (ownsStaging)
                {
                    try
                    {
                        File.Delete(staging);
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        // A leftover staging file is ignored when loading the cache.
                    }
                }
            }
        }

        private static HashSet<string> ReadEntries(string path, string identity)
        {
            var entries = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                if (stream.Length > (EntryLimit + 1L) * (KeyLength + 2) + 1024)
                {
                    return entries;
                }

                using var reader = new StreamReader(stream);
                if (reader.ReadLine() != identity)
                {
                    return entries;
                }

                for (var count = 0; count < EntryLimit && reader.ReadLine() is { } key; count++)
                {
                    if (key.Length == KeyLength)
                    {
                        entries.Add(key);
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                entries.Clear();
            }

            return entries;
        }
    }
}
