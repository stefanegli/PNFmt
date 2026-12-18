using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;

using Xunit;

namespace PNFmt.Tests.Formatter.CsProj
{
    public sealed class MsBuildEvaluationTests
    {
        [Theory]
        [InlineData("")]
        [InlineData("end_of_line = lf\n")]
        [InlineData("end_of_line = crlf\n")]
        [InlineData("end_of_line = cr\n")]
        public async Task Formatting_preserves_property_and_metadata_newlines(string settings)
        {
            const string Value = "first&#xD;second&#xD;&#xA;third&#xA;fourth";
            const string Expected = "first\rsecond\r\nthird\nfourth";
            using (var project = new EvaluationProject(
                "<PropertyGroup><Observed>" + Value + "</Observed></PropertyGroup>"
                + "<ItemGroup><None Include=\"file\"><Observed>" + Value + "</Observed></None></ItemGroup>", settings))
            {
                async Task AssertValues()
                {
                    using (var properties = JsonDocument.Parse(await project.EvaluateAsync("-getProperty:Observed,EnableDefaultItems")))
                    using (var items = JsonDocument.Parse(await project.EvaluateAsync("-getItem:None")))
                    {
                        Assert.Equal(Expected, properties.RootElement.GetProperty("Properties").GetProperty("Observed").GetString());
                        Assert.Equal(Expected, items.RootElement.GetProperty("Items").GetProperty("None")[0].GetProperty("Observed").GetString());
                    }
                }

                await AssertValues();
                project.Format();
                await AssertValues();
                project.AssertIdempotent();
            }
        }

        [Fact]
        public async Task Group_spacing_preserves_tag_like_lines_in_property_values()
        {
            const string Value = "example\n  <A/>\n  <B/>\nend";
            using var project = new EvaluationProject("<PropertyGroup><Observed><![CDATA[" + Value
                + "]]></Observed></PropertyGroup>", "end_of_line = lf\nindent_size = 2\n");
            async Task<string> ReadValue()
            {
                using var properties = JsonDocument.Parse(await project.EvaluateAsync("-getProperty:Observed,EnableDefaultItems"));
                return properties.RootElement.GetProperty("Properties").GetProperty("Observed").GetString();
            }

            Assert.Equal(Value, await ReadValue());
            project.Format();
            Assert.Equal(Value, await ReadValue());
            project.AssertIdempotent();
        }

        [Theory]
        [InlineData("")]
        [InlineData("xmlns=\"http://schemas.microsoft.com/developer/msbuild/2003\"")]
        public async Task Non_sdk_imports_conditions_and_target_execution_preserve_evaluated_values(string projectAttributes)
        {
            using (var project = new EvaluationProject(
                "<PropertyGroup><Zebra>before</Zebra><Observed>$(Zebra)</Observed></PropertyGroup>"
                + "<Import Project=\"Common.props\"/>"
                + "<PropertyGroup><Zebra>after</Zebra><Observed>$(Observed);$(Zebra)</Observed></PropertyGroup>"
                + "<ImportGroup><Import Project=\"Common.targets\"/></ImportGroup>"
                + "<Choose><When Condition=\"'$(Zebra)' == 'after'\"><PropertyGroup>"
                + "<Chosen>$(Observed)</Chosen></PropertyGroup></When></Choose>"
                + "<Target Name=\"Audit\" DependsOnTargets=\"Imported\">"
                + "<PropertyGroup><Zebra>runtime</Zebra><Alpha>$(Zebra)</Alpha></PropertyGroup>"
                + "<ItemGroup><None Include=\"z\"><Tag>first</Tag></None><None Include=\"a\"><Tag>second</Tag></None></ItemGroup>"
                + "<PropertyGroup><Trace>@(None->'%(Identity)=%(Tag)', ';')</Trace></PropertyGroup>"
                + "<CreateProperty Value=\"$(Alpha);$(Trace)\"><Output TaskParameter=\"Value\" PropertyName=\"Result\"/></CreateProperty>"
                + "<CreateProperty Value=\"$(Result);done\"><Output TaskParameter=\"Value\" PropertyName=\"Result\"/></CreateProperty>"
                + "</Target>", projectAttributes: projectAttributes))
            {
                project.WriteFile("Common.props", "<Project " + projectAttributes + ">"
                    + "<PropertyGroup><Zebra>imported</Zebra><Observed>$(Observed);$(Zebra)</Observed></PropertyGroup></Project>");
                project.WriteFile("Common.targets", "<Project " + projectAttributes + ">"
                    + "<Target Name=\"Imported\"><PropertyGroup><ImportedValue>$(Observed)</ImportedValue></PropertyGroup></Target></Project>");

                async Task<string[]> ReadValues()
                {
                    using (var document = JsonDocument.Parse(await project.EvaluateAsync(
                        "-t:Audit", "-getProperty:Observed,Chosen,ImportedValue,Result")))
                    {
                        var properties = document.RootElement.GetProperty("Properties");
                        return new[] { "Observed", "Chosen", "ImportedValue", "Result" }
                            .Select(name => properties.GetProperty(name).GetString()).ToArray();
                    }
                }

                var expected = new[] { "before;imported;after", "before;imported;after", "before;imported;after", "runtime;z=first;a=second;done" };
                Assert.Equal(expected, await ReadValues());
                project.Format();
                project.Format("Common.props");
                project.Format("Common.targets");
                Assert.Equal(expected, await ReadValues());
                project.AssertIdempotent();
                project.AssertIdempotent("Common.props");
                project.AssertIdempotent("Common.targets");
            }
        }

        [Fact]
        public async Task Repeated_assignments_preserve_values_observed_before_between_and_after_them()
        {
            var properties = "<Before>$(Zebra)</Before><Zebra>first</Zebra><Middle>$(Zebra)</Middle>"
                + "<Zebra>$(Zebra);second</Zebra><After>$(Zebra)</After>";
            var metadata = properties.Replace("$(", "%(");
            using (var project = new EvaluationProject("<PropertyGroup>" + properties + "</PropertyGroup>"
                + "<ItemGroup><None Include='file'>" + metadata + "</None></ItemGroup>"))
            {
                async Task<string[]> ReadValues()
                {
                    using (var document = JsonDocument.Parse(await project.EvaluateAsync(
                        "-getProperty:Before,Middle,After", "-getItem:None")))
                    {
                        var root = document.RootElement;
                        return new[] { root.GetProperty("Properties"), root.GetProperty("Items").GetProperty("None")[0] }
                            .SelectMany(element => new[] { "Before", "Middle", "After" }.Select(name => element.GetProperty(name).GetString()))
                            .ToArray();
                    }
                }

                var expected = new[] { "", "first", "first;second", "", "first", "first;second" };
                Assert.Equal(expected, await ReadValues());
                project.Format();
                Assert.Equal(expected, await ReadValues());
                project.AssertIdempotent();
            }
        }

        [Fact]
        public async Task Single_name_groups_preserve_property_and_metadata_self_references()
        {
            using var project = new EvaluationProject(
                "<PropertyGroup><Observed>first</Observed><!-- append --><Observed>$(Observed);second</Observed></PropertyGroup>"
                + "<ItemGroup><None Include='file'><Tag>first</Tag><!-- append --><Tag>%(Tag);second</Tag></None></ItemGroup>");

            async Task AssertValues()
            {
                using var result = JsonDocument.Parse(await project.EvaluateAsync("-getProperty:Observed", "-getItem:None"));
                var root = result.RootElement;
                Assert.Equal("first;second", root.GetProperty("Properties").GetProperty("Observed").GetString());
                Assert.Equal("first;second", root.GetProperty("Items").GetProperty("None")[0].GetProperty("Tag").GetString());
            }

            await AssertValues();
            project.Format();
            await AssertValues();
            project.AssertIdempotent();
        }

        [Theory]
        [InlineData("<None Include=\"a\"><Prior>@(None)</Prior></None>", "a=z")]
        [InlineData("<None Include=\"a\" Prior=\"@(None)\" />", "a=z")]
        [InlineData("<None Include=\"a\" Condition=\"'@(None)' != ''\" />", "a=")]
        public async Task Sorting_preserves_item_references_outside_include(string item, string expected)
        {
            using (var project = new EvaluationProject("<ItemGroup><None Include=\"z\" />" + item + "</ItemGroup>"))
            {
                async Task<string[]> ReadItems()
                {
                    using (var document = JsonDocument.Parse(await project.EvaluateAsync("-getItem:None")))
                    {
                        return document.RootElement.GetProperty("Items").GetProperty("None").EnumerateArray()
                            .Select(value => value.GetProperty("Identity").GetString() + "="
                                + (value.TryGetProperty("Prior", out var prior) ? prior.GetString() : string.Empty))
                            .ToArray();
                    }
                }

                var before = await ReadItems();
                Assert.Equal(new[] { "z=", expected }, before);

                project.Format();

                Assert.Equal(before, await ReadItems());
                project.AssertIdempotent();
            }
        }

        [Theory]
        [InlineData("<None Include=\"file\" Zebra=\"hello\" Alpha=\"%(Zebra)\" />", "Alpha", "hello")]
        [InlineData("<None Include=\"file\" Alpha=\"%(Zebra)\" Zebra=\"hello\" />", "Alpha", "")]
        [InlineData("<None Include=\"file\"><Zebra>hello</Zebra><Alpha>%(Zebra)</Alpha></None>", "Alpha", "hello")]
        [InlineData("<None Include=\"file\"><Zebra>hello</Zebra><Alpha>%( Zebra )</Alpha></None>", "Alpha", "hello")]
        [InlineData("<None Include=\"file\"><Zebra>first</Zebra><Alpha Condition=\"'%(None.Zebra )' == 'first'\">yes</Alpha><Zebra>last</Zebra></None>", "Alpha", "yes")]
        [InlineData("<None Include=\"file\"><Alpha>%(Zebra)</Alpha><Zebra>hello</Zebra></None>", "Alpha", "")]
        [InlineData("<None Include=\"file\"><Zebra>first</Zebra><Alpha>%(Zebra)</Alpha><Zebra>second</Zebra></None>", "Alpha", "first")]
        [InlineData("<None Include=\"file\" LinkBase=\"assets\" Link=\"%(LinkBase)/%(Filename)%(Extension)\" />", "Link", "assets/file")]
        public async Task Sorting_preserves_metadata_evaluation(string item, string name, string expected)
        {
            using (var project = new EvaluationProject("<ItemGroup>" + item + "</ItemGroup>"))
            {
                async Task<string> ReadMetadata()
                {
                    using (var document = JsonDocument.Parse(await project.EvaluateAsync("-getItem:None")))
                    {
                        return document.RootElement.GetProperty("Items").GetProperty("None")[0].GetProperty(name).GetString();
                    }
                }

                Assert.Equal(expected, await ReadMetadata());
                project.Format();
                Assert.Equal(expected, await ReadMetadata());
                project.AssertIdempotent();
            }
        }

        [Theory]
        [InlineData("$(Zebra.ToUpper())", "HELLO")]
        [InlineData("$(Zebra.Length)", "5")]
        [InlineData("$([System.String]::Copy('$(Zebra)'))", "hello")]
        public async Task Sorting_preserves_property_function_evaluation(string expression, string expected)
        {
            using (var project = new EvaluationProject(
                "<PropertyGroup><Zebra>hello</Zebra><Observed>" + expression
                + "</Observed></PropertyGroup>"))
            {
                Assert.Equal(expected, await project.EvaluateAsync("-getProperty:Observed"));

                project.Format();

                Assert.Equal(expected, await project.EvaluateAsync("-getProperty:Observed"));
                project.AssertIdempotent();
            }
        }

        [Fact]
        public async Task Sorting_preserves_property_functions_in_conditions()
        {
            using (var project = new EvaluationProject(
                "<PropertyGroup><Zebra>hello</Zebra>"
                + "<Observed Condition=\"'$(Zebra.ToUpper())' == 'HELLO'\">matched</Observed>"
                + "</PropertyGroup>"))
            {
                Assert.Equal("matched", await project.EvaluateAsync("-getProperty:Observed"));

                project.Format();

                Assert.Equal("matched", await project.EvaluateAsync("-getProperty:Observed"));
                project.AssertIdempotent();
            }
        }

        [Theory]
        [InlineData(false, "hello")]
        [InlineData(true, "")]
        public async Task Sorting_preserves_references_in_structured_metadata(bool forward, string expected)
        {
            const string Alpha = "<Alpha><Node Value=\"%(Zebra)\" /></Alpha>";
            const string Zebra = "<Zebra>hello</Zebra>";
            using (var project = new EvaluationProject("<ItemGroup><None Include=\"file\">"
                + (forward ? Alpha + Zebra : Zebra + Alpha) + "</None></ItemGroup>"))
            {
                async Task<string> ReadValue()
                {
                    using (var document = JsonDocument.Parse(await project.EvaluateAsync("-getItem:None")))
                    {
                        var xml = document.RootElement.GetProperty("Items").GetProperty("None")[0].GetProperty("Alpha").GetString();
                        return (string)XElement.Parse(xml).Attribute("Value");
                    }
                }

                Assert.Equal(expected, await ReadValue());
                project.Format();
                Assert.Equal(expected, await ReadValue());
                project.AssertIdempotent();
            }
        }

        [Theory]
        [InlineData("$(Zebra)", "hello", false)]
        [InlineData("$(Zebra)", "", true)]
        [InlineData("$(Zebra.ToUpper())", "HELLO", false)]
        [InlineData("$([System.String]::Copy('$(Zebra)'))", "hello", false)]
        public async Task Sorting_preserves_references_in_structured_properties(string expression, string expected, bool forward)
        {
            var observed = "<Observed><Node Value=\"" + expression + "\" /></Observed>";
            const string Zebra = "<Zebra>hello</Zebra>";
            using (var project = new EvaluationProject("<PropertyGroup>"
                + (forward ? observed + Zebra : Zebra + observed) + "</PropertyGroup>"))
            {
                async Task<string> ReadValue() => (string)XElement.Parse(await project.EvaluateAsync("-getProperty:Observed")).Attribute("Value");

                Assert.Equal(expected, await ReadValue());
                project.Format();
                Assert.Equal(expected, await ReadValue());
                project.AssertIdempotent();
            }
        }

        [Theory]
        [InlineData("$(File)")]
        [InlineData("*.txt")]
        [InlineData("?.txt")]
        [InlineData("a.txt;z.txt")]
        [InlineData("%7A.txt")]
        [InlineData(" z.txt ")]
        public async Task Sorting_preserves_the_first_expanded_duplicate_item(string include)
        {
            using (var project = new EvaluationProject("<PropertyGroup><File>z.txt</File></PropertyGroup>"
                + "<ItemGroup><None Include=\"z.txt\" Tag=\"first\"/><None Include=\"" + include + "\" Tag=\"second\"/></ItemGroup>"
                + "<Target Name=\"Audit\"><RemoveDuplicates Inputs=\"@(None)\">"
                + "<Output TaskParameter=\"Filtered\" ItemName=\"Unique\"/></RemoveDuplicates></Target>"))
            {
                project.WriteFile("z.txt", "fixture");
                async Task<string> ReadTag()
                {
                    using (var document = JsonDocument.Parse(await project.EvaluateAsync("-t:Audit", "-getItem:Unique")))
                    {
                        return document.RootElement.GetProperty("Items").GetProperty("Unique").EnumerateArray()
                            .Single(item => item.GetProperty("Identity").GetString() == "z.txt").GetProperty("Tag").GetString();
                    }
                }

                Assert.Equal("first", await ReadTag());
                project.Format();
                Assert.Equal("first", await ReadTag());
                project.AssertIdempotent();
            }
        }

        private sealed class EvaluationProject : IDisposable
        {
            private readonly string directory = Path.Combine(Path.GetTempPath(), "PNFmtEvaluationTests", Guid.NewGuid().ToString("N"));
            private readonly string path;

            public EvaluationProject(string body, string settings = "", string projectAttributes = "Sdk=\"Microsoft.NET.Sdk\"")
            {
                Directory.CreateDirectory(this.directory);
                File.WriteAllText(Path.Combine(this.directory, ".editorconfig"),
                    "root = true\n[*.{csproj,props,targets}]\npnfmt_enabled = true\npnfmt_formatter = csproj\npnfmt_sort_entries = true\n" + settings);
                this.path = Path.Combine(this.directory, "Evaluation.csproj");
                File.WriteAllText(this.path, "<Project " + projectAttributes + ">"
                    + "<PropertyGroup><EnableDefaultItems>false</EnableDefaultItems></PropertyGroup>"
                    + body + "</Project>");
            }

            public void AssertIdempotent(string name = null)
            {
                var filePath = name is null ? this.path : Path.Combine(this.directory, name);
                var bytes = File.ReadAllBytes(filePath);
                var result = new CsProjFormatter().Format(new FileFormatRequest(filePath, true, false, NullFormatterLog.Instance));
                Assert.Equal(FileFormatStatus.Unchanged, result.Status);
                Assert.Equal(bytes, File.ReadAllBytes(filePath));
            }

            public void Dispose()
            {
                Directory.Delete(this.directory, recursive: true);
            }

            public async Task<string> EvaluateAsync(params string[] queries)
            {
                var start = new ProcessStartInfo("dotnet")
                {
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    WorkingDirectory = this.directory,
                };
                foreach (var argument in new[] { "msbuild", this.path, "-nologo" }.Concat(queries))
                {
                    start.ArgumentList.Add(argument);
                }

                using (var process = Process.Start(start))
                {
                    var result = await TestProcess.ReadAsync(process);
                    Assert.True(result.ExitCode == 0, result.StandardOutput + result.StandardError);
                    return result.StandardOutput.Trim();
                }
            }

            public void Format(string name = null)
            {
                var filePath = name is null ? this.path : Path.Combine(this.directory, name);
                var result = new CsProjFormatter().Format(new FileFormatRequest(filePath, true, false, NullFormatterLog.Instance));
                Assert.Equal(FileFormatStatus.Updated, result.Status);
            }

            public void WriteFile(string name, string contents) => File.WriteAllText(Path.Combine(this.directory, name), contents);
        }
    }
}
