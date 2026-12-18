// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;

using Xunit;

namespace PNFmt.Tests.Formatter.EditorConfig
{
    public sealed class EditorConfigSettingsTests
    {
        [Theory]
        [InlineData("true", true, true)]
        [InlineData("FALSE", false, true)]
        [InlineData("invalid", true, false)]
        [InlineData("unset", true, false)]
        [InlineData(null, true, false)]
        public void Csproj_final_newline_setting_activates_formatting_only_for_valid_values(
            string value,
            bool expectedInsertFinalNewline,
            bool expectedActive)
        {
            var configuration = "root = true\n\n[*.csproj]\n";
            if (value is not null)
            {
                configuration += "insert_final_newline = " + value + "\n";
            }

            using (var target = TemporaryTarget.Create("Project.csproj", configuration))
            {
                var settings = new CsProjEditorConfigSettings(target.Path);

                Assert.Equal(expectedInsertFinalNewline, settings.InsertFinalNewline);
                Assert.Equal(expectedActive, settings.IsActive);
            }
        }

        [Fact]
        public void Csproj_indent_size_controls_space_indentation_and_wins_over_tab_width()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.csproj]\n"
                + "indent_style = space\n"
                + "indent_size = 4\n"
                + "tab_width = 8\n";

            using (var target = TemporaryTarget.Create("Project.csproj", Configuration))
            {
                var settings = new CsProjEditorConfigSettings(target.Path);

                Assert.Equal(' ', settings.IndentStyle);
                Assert.Equal(4, settings.IndentSize);
                Assert.Equal("    ", settings.ResolveIndentChars());
            }
        }

        [Theory]
        [InlineData("4", "8", 4, true)]
        [InlineData("4", "invalid", 4, true)]
        [InlineData("tab", "8", 8, true)]
        [InlineData("invalid", "8", 8, true)]
        [InlineData("0", "8", 8, true)]
        [InlineData("-1", "8", 8, true)]
        [InlineData("unset", "8", 8, true)]
        [InlineData("tab", "invalid", 2, false)]
        [InlineData("invalid", "0", 2, false)]
        public void Csproj_indentation_preserves_numeric_precedence_and_tab_width_fallback(
            string indentSize, string tabWidth, int expectedSize, bool expectedActive)
        {
            var configuration = "root = true\n[*.csproj]\n"
                + $"indent_size = {indentSize}\ntab_width = {tabWidth}\n";
            using (var target = TemporaryTarget.Create("Project.csproj", configuration))
            {
                var settings = new CsProjEditorConfigSettings(target.Path);
                Assert.Equal(expectedSize, settings.IndentSize);
                Assert.Equal(expectedActive, settings.IsActive);
            }
        }

        [Fact]
        public void Csproj_pnfmt_settings_win_when_legacy_settings_are_also_present()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.csproj]\n"
                + "pnfmt_sort_entries = false\n"
                + "csproj_formatter_sort_entries = true\n"
                + "pnfmt_csproj_empty_lines_between_groups = 0\n"
                + "csproj_formatter_empty_lines_between_groups = 3\n"
                + "pnfmt_csproj_sort_item_types = Compile\n"
                + "csproj_formatter_sort_item_types = None\n";

            using (var target = TemporaryTarget.Create("Project.csproj", Configuration))
            {
                var log = new RecordingLog();
                var settings = new CsProjEditorConfigSettings(target.Path, log);

                Assert.False(settings.SortEntries);
                Assert.Equal(0, settings.EmptyLinesBetweenGroups);
                Assert.Equal(new[] { "Compile" }, settings.SortItemTypes);
                Assert.Equal(3, log.Messages.Count);
                Assert.All(log.Messages, message => Assert.Contains("deprecated and ignored", message));
            }
        }

        [Fact]
        public void Csproj_reads_pnfmt_settings_and_standard_layout_settings()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.csproj]\n"
                + "pnfmt_sort_entries = true\n"
                + "pnfmt_csproj_empty_lines_between_groups = 0\n"
                + "pnfmt_csproj_sort_item_types = Protobuf, PackageReference, protobuf\n"
                + "indent_style = tab\n"
                + "tab_width = 8\n"
                + "end_of_line = lf\n";

            using (var target = TemporaryTarget.Create("Project.csproj", Configuration))
            {
                var log = new RecordingLog();
                var settings = new CsProjEditorConfigSettings(target.Path, log);

                Assert.True(settings.IsActive);
                Assert.True(settings.SortEntries);
                Assert.Equal(0, settings.EmptyLinesBetweenGroups);
                Assert.Equal(new[] { "Protobuf", "PackageReference" }, settings.SortItemTypes);
                Assert.Equal('\t', settings.IndentStyle);
                Assert.Equal(8, settings.IndentSize);
                Assert.Equal("\n", settings.EndOfLine);
                Assert.Empty(log.Messages);
            }
        }

        [Fact]
        public void Csproj_uses_every_legacy_formatter_setting_as_a_fallback()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.csproj]\n"
                + "csproj_formatter_sort_entries = true\n"
                + "csproj_formatter_empty_lines_between_groups = 0\n"
                + "csproj_formatter_sort_item_types = Protobuf\n";

            using (var target = TemporaryTarget.Create("Project.csproj", Configuration))
            {
                var log = new RecordingLog();
                var settings = new CsProjEditorConfigSettings(target.Path, log);

                Assert.True(settings.SortEntries);
                Assert.Equal(0, settings.EmptyLinesBetweenGroups);
                Assert.Equal(new[] { "Protobuf" }, settings.SortItemTypes);
                Assert.Equal(3, log.Messages.Count);
                Assert.All(log.Messages, message => Assert.Contains("warning PNFMT001", message));
                Assert.Contains(log.Messages, message => message.Contains("pnfmt_sort_entries"));
                Assert.Contains(log.Messages, message => message.Contains("pnfmt_csproj_empty_lines_between_groups"));
                Assert.Contains(log.Messages, message => message.Contains("pnfmt_csproj_sort_item_types"));
            }
        }

        [Theory]
        [InlineData("indent_size = invalid")]
        [InlineData("indent_size = 0")]
        [InlineData("indent_size = -1")]
        [InlineData("tab_width = invalid")]
        [InlineData("tab_width = 0")]
        [InlineData("tab_width = -1")]
        public void Invalid_project_indentation_does_not_activate_formatting(string setting)
        {
            using (var target = TemporaryTarget.Create("Project.csproj", "root = true\n\n[*.csproj]\n" + setting + "\n"))
            {
                const string Original = "<Project Sdk=\"Microsoft.NET.Sdk\"></Project>";
                File.WriteAllText(target.Path, Original);

                var result = new CsProjFormatter().Format(new FileFormatRequest(target.Path, true, false, new RecordingLog()));

                Assert.Equal(FileFormatStatus.Skipped, result.Status);
                Assert.Equal(Original, File.ReadAllText(target.Path));
            }
        }

        [Fact]
        public void Loads_observe_added_changed_and_removed_child_configurations()
        {
            using (var directory = new TestDirectory())
            {
                directory.Write(".editorconfig", "root = true\n[*]\ncustom = outer\n");
                var target = directory.Write("child/Settings.ini", "");
                Assert.Equal("outer", EditorConfigSettings.Load(target)["custom"]);

                var childConfig = directory.Write("child/.editorconfig", "[*]\ncustom = inner\n");
                Assert.Equal("inner", EditorConfigSettings.Load(target)["custom"]);

                var timestamp = File.GetLastWriteTimeUtc(childConfig);
                File.WriteAllText(childConfig, "[*]\ncustom = newer\n");
                File.SetLastWriteTimeUtc(childConfig, timestamp.AddSeconds(2));
                Assert.Equal("newer", EditorConfigSettings.Load(target)["custom"]);

                File.Delete(childConfig);
                Assert.Equal("outer", EditorConfigSettings.Load(target)["custom"]);
            }
        }

        [Fact]
        public void Loads_recheck_root_and_match_each_target_when_config_length_changes_at_the_same_timestamp()
        {
            using var directory = new TestDirectory();
            directory.Write(".editorconfig", "root = true\n[*]\nparent = visible\n");
            var child = directory.Write("child/.editorconfig", "[*.ini]\ncustom = ini\n[*.cs]\ncustom = cs\n");
            var ini = directory.Write("child/nested/Settings.ini", "");
            var source = directory.Write("child/nested/Code.cs", "");
            Assert.Equal("visible", EditorConfigSettings.Load(ini)["parent"]);
            Assert.Equal("cs", EditorConfigSettings.Load(source)["custom"]);

            var timestamp = File.GetLastWriteTimeUtc(child);
            File.WriteAllText(child, "root = true\n[*.ini]\ncustom = ini\n[*.cs]\ncustom = cs\n");
            File.SetLastWriteTimeUtc(child, timestamp);
            var settings = EditorConfigSettings.Load(ini);
            Assert.False(settings.ContainsKey("parent"));
            Assert.Equal("ini", settings["custom"]);
            Assert.Equal("cs", EditorConfigSettings.Load(source)["custom"]);
        }

        [Fact]
        public void Resx_boolean_settings_are_case_insensitive()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.resx]\n"
                + "pnfmt_sort_entries = True\n"
                + "pnfmt_resx_remove_xsd_schema = TRUE\n"
                + "pnfmt_resx_remove_documentation_comment = tRuE\n";

            using (var target = TemporaryTarget.Create("Strings.resx", Configuration))
            {
                var settings = new ResxEditorConfigSettings(new RecordingLog(), target.Path);

                Assert.True(settings.SortEntries);
                Assert.True(settings.RemoveXsdSchema);
                Assert.True(settings.RemoveDocumentationComment);
            }
        }

        [Fact]
        public void Resx_pnfmt_settings_win_when_legacy_settings_are_also_present()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.resx]\n"
                + "pnfmt_sort_entries = true\n"
                + "resx_formatter_sort_entries = false\n"
                + "pnfmt_resx_remove_xsd_schema = false\n"
                + "resx_formatter_remove_xsd_schema = true\n"
                + "pnfmt_resx_remove_documentation_comment = false\n"
                + "resx_formatter_remove_documentation_comment = true\n"
                + "pnfmt_resx_sort_comparer = OrdinalIgnoreCase\n"
                + "resx_formatter_sort_comparer = InvariantCulture\n";

            using (var target = TemporaryTarget.Create("Strings.resx", Configuration))
            {
                var log = new RecordingLog();
                var settings = new ResxEditorConfigSettings(log, target.Path);

                Assert.True(settings.SortEntries);
                Assert.False(settings.RemoveXsdSchema);
                Assert.False(settings.RemoveDocumentationComment);
                Assert.Same(StringComparer.OrdinalIgnoreCase, settings.Comparer);
                Assert.Equal(4, log.Messages.Count);
                Assert.All(log.Messages, message => Assert.Contains("deprecated and ignored", message));
            }
        }

        [Fact]
        public void Resx_reads_every_pnfmt_setting()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.resx]\n"
                + "pnfmt_sort_entries = true\n"
                + "pnfmt_resx_remove_xsd_schema = true\n"
                + "pnfmt_resx_remove_documentation_comment = false\n"
                + "pnfmt_resx_sort_comparer = OrdinalIgnoreCase\n";

            using (var target = TemporaryTarget.Create("Strings.resx", Configuration))
            {
                var log = new RecordingLog();
                var settings = new ResxEditorConfigSettings(log, target.Path);

                Assert.True(settings.IsActive);
                Assert.True(settings.SortEntries);
                Assert.True(settings.RemoveXsdSchema);
                Assert.False(settings.RemoveDocumentationComment);
                Assert.Same(StringComparer.OrdinalIgnoreCase, settings.Comparer);
                Assert.Empty(log.Messages);
            }
        }

        [Fact]
        public void Resx_uses_every_legacy_setting_as_a_fallback()
        {
            const string Configuration =
                "root = true\n\n"
                + "[*.resx]\n"
                + "resx_formatter_sort_entries = true\n"
                + "resx_formatter_remove_xsd_schema = true\n"
                + "resx_formatter_remove_documentation_comment = true\n"
                + "resx_formatter_sort_comparer = InvariantCultureIgnoreCase\n";

            using (var target = TemporaryTarget.Create("Strings.resx", Configuration))
            {
                var log = new RecordingLog();
                var settings = new ResxEditorConfigSettings(log, target.Path);

                Assert.True(settings.SortEntries);
                Assert.True(settings.RemoveXsdSchema);
                Assert.True(settings.RemoveDocumentationComment);
                Assert.Same(StringComparer.InvariantCultureIgnoreCase, settings.Comparer);
                Assert.Equal(4, log.Messages.Count);
                Assert.All(log.Messages, message => Assert.Contains("warning PNFMT001", message));
            }
        }

        private sealed class RecordingLog : IFormatterLog
        {
            public List<string> Messages { get; } = new List<string>();

            public void Write(Exception exception)
            {
            }

            public void WriteLine(string message)
            {
                this.Messages.Add(message);
            }
        }

        private sealed class TemporaryTarget : IDisposable
        {
            private TemporaryTarget(string directoryPath, string path)
            {
                this.DirectoryPath = directoryPath;
                this.Path = path;
            }

            public string DirectoryPath { get; }

            public string Path { get; }

            public static TemporaryTarget Create(string fileName, string editorConfig)
            {
                var directoryPath = System.IO.Path.Combine(
                    System.IO.Path.GetTempPath(),
                    "PNFmtEditorConfigTests",
                    Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(directoryPath);
                File.WriteAllText(System.IO.Path.Combine(directoryPath, ".editorconfig"), editorConfig);
                var path = System.IO.Path.Combine(directoryPath, fileName);
                File.WriteAllText(path, string.Empty);
                return new TemporaryTarget(directoryPath, path);
            }

            public void Dispose()
            {
                Directory.Delete(this.DirectoryPath, true);
            }
        }
    }
}
