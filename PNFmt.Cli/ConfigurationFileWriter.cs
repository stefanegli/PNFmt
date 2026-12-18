// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.IO;
using System.Text;

namespace PNFmt.Cli
{
    internal static class ConfigurationFileWriter
    {
        public static bool TryCreate(string path, string contents)
        {
            var staging = Path.Combine(Path.GetDirectoryName(path), ".pnfmt-" + Guid.NewGuid().ToString("N") + ".tmp");
            var ownsStaging = false;
            try
            {
                using (var stream = new FileStream(staging, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    ownsStaging = true;
                    using (var writer = new StreamWriter(stream, new UTF8Encoding(false, true), leaveOpen: true))
                    {
                        writer.Write(contents);
                    }

                    stream.Flush(flushToDisk: true);
                }

                // Only a collision at publication can mean another writer won.
                try
                {
                    File.Move(staging, path);
                    ownsStaging = false;
                    return true;
                }
                catch (IOException) when (File.Exists(path))
                {
                    return false;
                }
            }
            finally
            {
                if (ownsStaging)
                {
                    File.Delete(staging);
                }
            }
        }
    }
}
