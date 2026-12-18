// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

using PNFmt;

namespace PNFmt.Cli
{
    public static class Program
    {
        private const string ToolName = "pnfmt";

        public static int Main(string[] args) => Run(args);

        internal static int Run(string[] args, Stream standardInput = null, Stream standardOutput = null)
        {
            CommandLineOptions options;
            try
            {
                options = CommandLineOptions.Parse(args);
            }
            catch (CommandLineException ex)
            {
                Console.Error.WriteLine(ex.Message);
                PrintUsage(Console.Error);
                return 2;
            }

            if (options.ShowHelp)
            {
                PrintUsage(Console.Out);
                return 0;
            }

            if (options.ShowVersion)
            {
                Console.WriteLine(GetVersionLabel());
                return 0;
            }

            if (options.WriteDefaultConfig)
            {
                return WriteDefaultConfig(
                    options.Paths[0],
                    options.MigrateLegacyConfig,
                    options.RemoveLegacyConfig);
            }

            var allFormatters = FormatterCatalog.CreateDefault();
            if (!TryCreateActiveRegistry(
                    allFormatters,
                    options.FormatterNames,
                    out var registry,
                    out var formatterError))
            {
                Console.Error.WriteLine(formatterError);
                PrintUsage(Console.Error);
                return 2;
            }

            if (options.WriteStdout)
            {
                return FormatToStandardOutput(options, registry, standardInput, standardOutput);
            }

            TargetFileResolution targets;
            CSharpCheckCache cache;
            try
            {
                cache = options.CachePath is null ? null : new CSharpCheckCache(options.CachePath);
                var filePatternMatcher = new FilePatternMatcher(options.FilePatterns);
                targets = new TargetFileResolver(
                    registry,
                    allFormatters,
                    filePatternMatcher,
                    cache?.DirectoryPath).Resolve(
                        options.Paths,
                        options.Recursive,
                        options.AllFiles);
            }
            catch (Exception ex) when (ex is GitRepositoryContextException
                || ex is PNFmtConfigurationException
                || ex is ArgumentException
                || ex is NotSupportedException
                || ex is CommandLineException)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }

            var run = new FormattingRunner(registry, cache).Run(
                targets.Files,
                !options.DryRun,
                options.Lint,
                options.MaxCpuCount ?? targets.MaxCpuCount);
            cache?.Save();
            return new FormattingReporter(Console.Out, Console.Error, Environment.CurrentDirectory, GetVersionLabel())
                .Report(targets, run, options);
        }

        private static int FormatToStandardOutput(CommandLineOptions options, FormatterRegistry registry,
            Stream standardInput, Stream standardOutput)
        {
            try
            {
                var fromStdin = options.Paths.Count == 0 || options.Paths[0] == "-";
                var file = Path.GetFullPath(fromStdin ? options.StdinFilePath ?? "stdin.cs" : options.Paths[0]);
                byte[] input;
                if (fromStdin)
                {
                    using var buffer = new MemoryStream();
                    (standardInput ?? Console.OpenStandardInput()).CopyTo(buffer);
                    input = buffer.ToArray();
                }
                else
                {
                    input = File.ReadAllBytes(file);
                }

                var outcome = new FormattingRunner(registry).FormatForOutput(file, input);
                return new FormattingReporter(Console.Error, Console.Error, Environment.CurrentDirectory, GetVersionLabel())
                    .ReportOutput(outcome, input, standardOutput ?? Console.OpenStandardOutput(), options.Verbose);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException
                || ex is ArgumentException || ex is NotSupportedException)
            {
                Console.Error.WriteLine(ex.Message);
                return 2;
            }
        }

        private static string GetRelativePathFromWorkingDirectory(string file, string workingDirectory)
        {
            var relative = Path.GetRelativePath(workingDirectory, Path.GetFullPath(file));
            return string.IsNullOrEmpty(relative) ? "." : relative;
        }

        private static string GetVersionLabel()
        {
            var version = typeof(Program).Assembly
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?
                .InformationalVersion
                .Split('+')[0]
                ?? "unknown";
            return $"{ToolName} {version}";
        }

        private static void PrintUsage(TextWriter writer)
        {
            var formatterCatalog = FormatterCatalog.CreateDefault();
            var formatterNames = string.Join(
                ", ",
                formatterCatalog.Formatters.Select(formatter => formatter.Name));
            var fileExtensions = string.Join(
                ", ",
                formatterCatalog.Formatters.SelectMany(formatter => formatter.FileExtensions));

            writer.WriteLine($"Usage: {ToolName} [options] [<path> ...]");
            writer.WriteLine();
            writer.WriteLine("Options:");
            writer.WriteLine("  -a, --all         Process all files in scope instead of only Git changes.");
            writer.WriteLine("  -r, --recursive   Recurse into subdirectories when a path is a directory.");
            writer.WriteLine("  -v, --verbose     Show detailed per-file logging and errors.");
            writer.WriteLine("  -m[:N], -maxCpuCount[:N]");
            writer.WriteLine("                     Process up to N files concurrently; omit N to use all CPUs.");
            writer.WriteLine("      --file-pattern <glob>");
            writer.WriteLine("                     Include only files matching the glob; repeat to include more.");
            writer.WriteLine("      --formatter <name>[,<name>...]");
            writer.WriteLine("                     Run only the named formatters; repeat or use comma-separated names.");
            writer.WriteLine($"                     Available names: {formatterNames}.");
            writer.WriteLine("  -n, --dry-run     Show what would change without writing files.");
            writer.WriteLine("      --check       Exit with code 1 if any file would change (implies --dry-run).");
            writer.WriteLine("      --cache-path <directory>");
            writer.WriteLine("                     Reuse successful C# checks across --check runs. Requires explicit C# activation.");
            writer.WriteLine("      --lint        Report formatter diagnostics and formatting changes; exit 1 if found.");
            writer.WriteLine("      --write-stdout");
            writer.WriteLine("                     Format one file, or stdin with no path or '-', and write the result to stdout.");
            writer.WriteLine("      --stdin-filepath <path>");
            writer.WriteLine("                     Resolve the formatter and EditorConfig for stdin as if read from this path.");
            writer.WriteLine("      --write-default-config");
            writer.WriteLine("                     Write formatter .editorconfig and missing .pnfmt defaults.");
            writer.WriteLine("      --migrate-legacy-config <true|false>");
            writer.WriteLine("                     Import legacy formatter settings using current names.");
            writer.WriteLine("      --remove-legacy-config <true|false>");
            writer.WriteLine("                     Remove legacy settings after optional migration.");
            writer.WriteLine("  -h, --help        Show this help.");
            writer.WriteLine("  -V, --version     Show version info.");
            writer.WriteLine();
            writer.WriteLine("Notes:");
            writer.WriteLine("  If no path is provided, the current directory is used.");
            writer.WriteLine("  maxCpuCount defaults to the repository .pnfmt value, or 1.");
            writer.WriteLine($"  Registered formatters support {fileExtensions} files.");
            writer.WriteLine("  Set pnfmt_enabled = true and pnfmt_formatter = <name> in .editorconfig to enable processing.");
            writer.WriteLine("  pnfmt_enabled = false skips all processing, including lint; formatter None also skips it.");
            writer.WriteLine("  pnfmt_format controls layout (default true); sorting and cleanup require their own switches.");
            writer.WriteLine("  Missing enablement or selection retains compatibility behavior with warning PNFMT004.");
            writer.WriteLine("  A future version will require explicit enablement and formatter selection.");
            writer.WriteLine("  --formatter filters the selected formatters; it does not override EditorConfig activation.");
            writer.WriteLine("  Shared settings use pnfmt_; format-specific settings add the formatter name.");
            writer.WriteLine("  Legacy formatter settings remain fallbacks and produce warnings.");
        }

        private static bool PromptYesNo(string question, bool defaultValue)
        {
            var choices = defaultValue ? "[Y/n]" : "[y/N]";
            while (true)
            {
                Console.Write($"{question} {choices} ");
                var answer = Console.ReadLine();
                if (string.IsNullOrWhiteSpace(answer))
                {
                    return defaultValue;
                }

                if (string.Equals(answer, "y", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(answer, "yes", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                if (string.Equals(answer, "n", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(answer, "no", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                Console.WriteLine("Please answer yes or no.");
            }
        }

        private static bool TryCreateActiveRegistry(
            FormatterRegistry allFormatters,
            IReadOnlyCollection<string> requestedNames,
            out FormatterRegistry activeFormatters,
            out string error)
        {
            if (requestedNames.Count == 0)
            {
                activeFormatters = allFormatters;
                error = null;
                return true;
            }

            var availableNames = new HashSet<string>(
                allFormatters.Formatters.Select(formatter => formatter.Name),
                StringComparer.OrdinalIgnoreCase);
            var unknownNames = requestedNames
                .Where(name => !availableNames.Contains(name))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            if (unknownNames.Length > 0)
            {
                error = $"Unknown formatter(s): {string.Join(", ", unknownNames.Select(name => $"'{name}'"))}. "
                    + $"Available formatters: {string.Join(", ", allFormatters.Formatters.Select(formatter => formatter.Name))}.";
                activeFormatters = null;
                return false;
            }

            var requestedNameSet = new HashSet<string>(
                requestedNames,
                StringComparer.OrdinalIgnoreCase);
            activeFormatters = new FormatterRegistry(
                allFormatters.Formatters
                    .Where(formatter => requestedNameSet.Contains(formatter.Name))
                    .ToArray());
            error = null;
            return true;
        }

        private static int WriteDefaultConfig(
            string targetPath,
            bool? migrateLegacyConfig,
            bool? removeLegacyConfig)
        {
            try
            {
                var writer = DefaultEditorConfigWriter.Open(targetPath);
                if (writer.LegacySettingCount > 0)
                {
                    var settingLabel = writer.LegacySettingCount == 1 ? "setting" : "settings";
                    migrateLegacyConfig ??= PromptYesNo(
                        $"Migrate {writer.LegacySettingCount} legacy formatter {settingLabel} "
                        + "to current PNFmt names?",
                        defaultValue: true);
                    removeLegacyConfig ??= PromptYesNo(
                        $"Remove the {writer.LegacySettingCount} legacy formatter {settingLabel}?",
                        defaultValue: false);
                }

                var editorConfigResult = writer.Write(
                    migrateLegacyConfig.GetValueOrDefault(),
                    removeLegacyConfig.GetValueOrDefault());
                var targetDirectory = Path.GetDirectoryName(editorConfigResult.Path);
                var repository = GitRepositoryContext.Discover(
                    targetDirectory,
                    includeChangedFiles: false);
                var configurationResult = PNFmtConfiguration.WriteDefault(
                    repository?.RootPath ?? targetDirectory);
                var editorConfigDisplayPath = GetRelativePathFromWorkingDirectory(
                    editorConfigResult.Path,
                    Environment.CurrentDirectory);
                var configurationDisplayPath = GetRelativePathFromWorkingDirectory(
                    configurationResult.Path,
                    Environment.CurrentDirectory);
                Console.WriteLine(editorConfigResult.Changed
                    ? $"Wrote default PNFmt configuration to {editorConfigDisplayPath}."
                    : $"Default PNFmt configuration is already current in {editorConfigDisplayPath}.");
                Console.WriteLine(configurationResult.Changed
                    ? $"Wrote default PNFmt tool settings to {configurationDisplayPath}."
                    : $"Existing PNFmt tool settings left unchanged in {configurationDisplayPath}.");
                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException
                || ex is InvalidDataException
                || ex is GitRepositoryContextException
                || ex is IOException
                || ex is UnauthorizedAccessException)
            {
                Console.Error.WriteLine(
                    $"Failed to write default PNFmt configuration: {ex.Message}");
                return 2;
            }
        }

    }
}
