// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using PNFmt;

namespace PNFmt.Cli
{
    internal sealed class FormattingRunner
    {
        private readonly CSharpCheckCache cache;
        private readonly FormatterRegistry registry;

        public FormattingRunner(FormatterRegistry registry, CSharpCheckCache cache = null)
        {
            this.cache = cache;
            this.registry = registry ?? throw new ArgumentNullException(nameof(registry));
        }

        public FileFormattingOutcome FormatForOutput(string file, byte[] input)
        {
            return this.FormatFile(file, writeChanges: false, lint: false, input);
        }

        public FormattingRunResult Run(
            IReadOnlyList<string> files,
            bool writeChanges,
            bool lint,
            int maxDegreeOfParallelism)
        {
            if (files is null)
            {
                throw new ArgumentNullException(nameof(files));
            }

            if (maxDegreeOfParallelism <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(maxDegreeOfParallelism),
                    "The maximum degree of parallelism must be greater than zero.");
            }

            var outcomes = new FileFormattingOutcome[files.Count];
            var stopwatch = Stopwatch.StartNew();
            var editorConfigIndexes = Enumerable.Range(0, files.Count)
                .Where(index => IsEditorConfig(files[index]))
                .ToArray();
            var otherIndexes = Enumerable.Range(0, files.Count)
                .Where(index => !IsEditorConfig(files[index]))
                .ToArray();
            var parallelOptions = new ParallelOptions
            {
                MaxDegreeOfParallelism = maxDegreeOfParallelism,
            };
            foreach (var index in editorConfigIndexes.OrderBy(
                index => GetDirectoryDepth(files[index])))
            {
                outcomes[index] = this.FormatFile(files[index], writeChanges, lint);
            }

            this.FormatFiles(
                files,
                otherIndexes,
                outcomes,
                writeChanges,
                lint,
                parallelOptions);
            stopwatch.Stop();

            return new FormattingRunResult(outcomes, stopwatch.Elapsed);
        }

        private FileFormattingOutcome FormatFile(string file, bool writeChanges, bool lint, byte[] outputInput = null)
        {
            var log = new BufferedFormatterLog();
            try
            {
                var request = new FileFormatRequest(file, writeChanges, lint, log)
                {
                    InputBytes = outputInput,
                    CaptureOutput = outputInput is not null,
                }.ResolveConfiguration();
                if (!request.Configuration.TryGetFormatter(this.registry, out var formatter))
                {
                    throw new InvalidOperationException(
                        $"No formatter is registered for '{System.IO.Path.GetExtension(file)}'.");
                }

                var result = this.FormatResolved(request, formatter, log);
                if (result is null)
                {
                    throw new InvalidOperationException(
                        $"Formatter '{formatter.Name}' returned no result.");
                }

                if (result.Status != FileFormatStatus.Updated
                    && result.Status != FileFormatStatus.Unchanged
                    && result.Status != FileFormatStatus.Skipped)
                {
                    throw new InvalidOperationException(
                        $"Formatter '{formatter.Name}' returned an unknown status.");
                }

                return new FileFormattingOutcome(file, result, null, log.Messages, log.Exceptions);
            }
            catch (Exception exception)
            {
                return new FileFormattingOutcome(file, null, exception, log.Messages, log.Exceptions);
            }
        }

        private void FormatFiles(
            IReadOnlyList<string> files,
            IReadOnlyList<int> indexes,
            FileFormattingOutcome[] outcomes,
            bool writeChanges,
            bool lint,
            ParallelOptions parallelOptions)
        {
            Parallel.ForEach(
                indexes,
                parallelOptions,
                index => outcomes[index] = this.FormatFile(files[index], writeChanges, lint));
        }

        private FileFormatResult FormatResolved(FileFormatRequest request, IFileFormatter formatter, BufferedFormatterLog log)
        {
            if (formatter is null)
            {
                return new FileFormatResult(FileFormatStatus.Skipped);
            }

            if (this.cache is null || formatter is not CSharpFormatter || !request.Configuration.IsExplicitlyEnabled)
            {
                return formatter.Format(request);
            }

            // The key and the formatter must see the same snapshot, even if an
            // editor saves the file again while this check is in progress.
            request.InputBytes = File.ReadAllBytes(request.FilePath);
            var key = CSharpCheckCache.CreateKey(request);
            if (this.cache.Contains(key))
            {
                this.cache.Remember(key);
                log.WriteLine($"Using cached C# check for {request.FilePath}.");
                return new FileFormatResult(FileFormatStatus.Unchanged);
            }

            var result = formatter.Format(request);
            if (result.Status == FileFormatStatus.Unchanged && result.Diagnostics.Count == 0 && log.Messages.Count == 0)
            {
                this.cache.Remember(key);
            }

            return result;
        }

        private static int GetDirectoryDepth(string file)
        {
            var depth = 0;
            var directory = Path.GetDirectoryName(Path.GetFullPath(file));
            while (!string.IsNullOrEmpty(directory))
            {
                depth++;
                directory = Path.GetDirectoryName(directory);
            }

            return depth;
        }

        private static bool IsEditorConfig(string file)
        {
            return string.Equals(
                Path.GetFileName(file),
                ".editorconfig",
                StringComparison.OrdinalIgnoreCase);
        }

        private sealed class BufferedFormatterLog : IFormatterMessageLog
        {
            private readonly List<Exception> exceptions = new List<Exception>();
            private readonly List<FormatterLogMessage> messages = new List<FormatterLogMessage>();

            public IReadOnlyList<Exception> Exceptions => this.exceptions;

            public IReadOnlyList<FormatterLogMessage> Messages => this.messages;

            public void Write(FormatterLogMessage message)
            {
                if (message is not null)
                {
                    this.messages.Add(message);
                }
            }

            public void Write(Exception exception)
            {
                if (exception is not null)
                {
                    this.exceptions.Add(exception);
                }
            }

            public void WriteLine(string message)
            {
                if (message is not null)
                {
                    this.messages.Add(FormatterLogMessage.Detail(message));
                }
            }
        }
    }

    internal sealed class FormattingRunResult
    {
        public FormattingRunResult(
            IReadOnlyList<FileFormattingOutcome> outcomes,
            TimeSpan elapsed)
        {
            this.Outcomes = outcomes ?? throw new ArgumentNullException(nameof(outcomes));
            this.Elapsed = elapsed;
        }

        public TimeSpan Elapsed { get; }

        public IReadOnlyList<FileFormattingOutcome> Outcomes { get; }
    }

    internal sealed class FileFormattingOutcome
    {
        public FileFormattingOutcome(
            string file,
            FileFormatResult result,
            Exception error,
            IReadOnlyList<FormatterLogMessage> logMessages,
            IReadOnlyList<Exception> loggedExceptions)
        {
            this.File = file ?? throw new ArgumentNullException(nameof(file));
            this.Result = result;
            this.Error = error;
            this.LogMessages = logMessages ?? throw new ArgumentNullException(nameof(logMessages));
            this.LoggedExceptions = loggedExceptions
                ?? throw new ArgumentNullException(nameof(loggedExceptions));
        }

        public Exception Error { get; }

        public string File { get; }

        public IReadOnlyList<Exception> LoggedExceptions { get; }

        public IReadOnlyList<FormatterLogMessage> LogMessages { get; }

        public FileFormatResult Result { get; }
    }
}
