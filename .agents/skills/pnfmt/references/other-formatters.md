# Other formatters

Use the section for the selected formatter. Shared activation, encoding, final-newline rules, and CLI behavior are in [SKILL.md](../SKILL.md).

## MSBuild project files (`csproj`)

Both SDK-style and non-SDK documents with a `Project` root are supported, including the legacy MSBuild XML namespace. An `Sdk` declaration is not required; target framework and extension do not determine the project style. `pnfmt_formatter = csproj` also selects this formatter for `.props`, `.targets`, and `.proj`.

- `pnfmt_sort_entries = true` sorts eligible project-level properties/items and canonicalizes eligible items while preserving evaluation-sensitive content.
- `pnfmt_csproj_empty_lines_between_groups` is a non-negative number of blank lines between top-level groups.
- `pnfmt_csproj_sort_item_types` replaces the built-in sortable type list. Names are separated with commas or semicolons; `*` allows any homogeneous item type. An omitted setting retains defaults; an explicit list replaces rather than extends them.
- `indent_style`, `indent_size`, `tab_width`, and `end_of_line` control XML layout. `pnfmt_format = false` still permits sorting and linting.

Top-level group spacing preserves tag-like text inside property values and comments. Imports, targets, tasks, and groups nested in targets or `Choose` retain order. Forward references, conditions, property functions, nested expansions, item/metadata references, and ambiguous `Include` expressions can block sorting. Surrounding whitespace in metadata references or duplicate `Include` identities does not remove those ordering constraints. Custom tasks can observe item order even without visible dependencies; enabled sorting can change that order. `--lint` reports project-structure diagnostics without writing; `CSPROJ005` for implicit default items applies only to .NET SDK projects. It considers later assignments and conditional overrides of default-item settings.

To enable layout without sorting for imported or non-SDK MSBuild files:

```ini
[*.{props,targets,proj}]
pnfmt_enabled = true
pnfmt_formatter = csproj
pnfmt_sort_entries = false
```

## Attribute wrapping, tag spacing, and quotes (`xml`, `xaml`, `csproj`)

These formatters share opt-in layout options using JetBrains XML names for wrapping/spacing and a PNFmt-specific name for quote style. They do not activate file processing and are absent from generated defaults. `pnfmt_format = false` disables the pass.

- `xml_wrap_tags_and_pi = true` plus a positive `max_line_length` wraps before complete attributes that exceed the width, keeping as many as fit on each line. `xml_max_line_length` overrides the general width. Missing or invalid widths/switches disable width wrapping. Attribute values, conditions, task arguments, and element text are never split.
- `xml_attribute_style`: `on_single_line` joins inter-attribute whitespace before optional width wrapping; `first_attribute_on_single_line` breaks before subsequent attributes; `on_different_lines` breaks before every attribute, even a single one; `do_not_touch` prevents element attribute arrangement changes and width wrapping but allows explicit spacing and quote options. Missing/invalid styles retain existing breaks while allowing width wrapping. Explicit styles work without a width or wrapping switch.
- `xml_attribute_indent`: `single_indent` (default), `double_indent`, or `align_by_first_attribute`. Alignment uses spaces at the first attribute's actual column; a first attribute on a new line begins one level deeper. Other continuations use configured indentation. Tab measurement accepts widths up to 256, falling back to resolved indentation width for invalid values. Newlines follow formatter layout settings.

Every `xml_` option in this section supports a `resharper_` prefix alias, including the spacing options below. Values are case-insensitive. Unprefixed names take precedence even when invalid; `unset` permits alias fallback. Language-specific width and its alias precede general `max_line_length`. Unqualified aliases such as `attribute_style` are not supported.

Tag spacing options independently accept `true` or `false`; missing/invalid values preserve their whitespace after alias resolution. No width or wrapping switch is required:

- `xml_spaces_around_eq_in_attribute`: one space on each side of `=` when true, no spaces when false. This may remove line breaks around `=`, outside the value.
- `xml_space_after_last_attribute`: one space before `>` in a non-self-closing start tag with attributes when true, none when false.
- `xml_space_before_self_closing`: one space before `/>` when true, none when false, including tags without attributes.

Existing closing-delimiter line breaks and indentation are preserved regardless of delimiter spacing settings. Spacing changes happen before wrapping width is measured. End tags, declarations, and ordinary processing instructions are unaffected by these spacing options. They are disabled by default, absent from generated configuration, and require enabled processing and layout. `pnfmt_xml_quote_style` accepts `preserve` (the omitted/invalid/`unset` default), `single_quotes`, or `double_quotes`, case-insensitively. It has no aliases, requires enabled processing and layout, works independently of width/wrapping, and is absent from generated configuration. It applies only to element attributes, including namespace declarations. When delimiters change, conflicting literal quotes become `&apos;` or `&quot;`. Existing named/decimal/hexadecimal references stay exact, even if redundant; neither `&quot;` nor entity-looking text such as `&amp;quot;` is decoded or double-escaped. Literal whitespace and whitespace references such as `&#xA;`, `&#xD;`, and `&#x9;` remain distinct so XML normalization preserves the parsed value. Backslashes are ordinary characters, not XML escapes. XAML markup extensions retain the exact decoded strings passed to their parser. Quote escaping precedes width measurement and preserves all text, CDATA, comments, declarations, processing instructions, and `xml:space` boundaries. Invalid XML is not repaired and DTD restrictions remain unchanged.

The XML declaration can wrap with one continuation indent; ordinary processing-instruction data stays untouched. Tag style/alignment settings do not apply to the declaration. The pass preserves attribute order, names, existing references, and parsed values; quotes and literal value spelling also stay intact unless quote normalization is selected. It can format start-tag attributes throughout text/CDATA and XAML text-container subtrees while keeping all content whitespace, inline separators, and whitespace-only leaf values exact. `xml:space="preserve"` protects the complete subtree, including tag spelling, even with a nested `xml:space="default"`. Unknown XAML tags outside these explicit preservation boundaries can format attributes without changing child layout. Width is a target for tag attributes, not preserved following text; long indivisible values can exceed it.

MSBuild serialization and enabled sorting run first; quote style `preserve` keeps the serializer's quotes, which can differ from the input; `do_not_touch` does not preserve source layout already normalized by that serializer. Explicit charset declaration changes happen before wrapping so the first result is stable. Projects with DTDs skip wrapping while retaining existing project formatting behavior.

## Resources (`resx`)

Entry comments stay with their resources during sorting. With layout disabled, the whitespace around those comments moves with them and footer comments stay at the end.

| Setting | Behavior |
| --- | --- |
| `pnfmt_sort_entries` | Sort data and metadata entries. Leading entry comments travel with entries. |
| `pnfmt_resx_sort_comparer` | `InvariantCulture`, `InvariantCultureIgnoreCase`, `OrdinalIgnoreCase`, or `Ordinal`. |
| `pnfmt_resx_remove_xsd_schema` | Remove embedded schema when `true`. |
| `pnfmt_resx_remove_documentation_comment` | Remove standard generated documentation when `true`. |
| `pnfmt_resx_insert_xsd_schema` | Insert missing schema when `true`. |
| `pnfmt_resx_insert_documentation_comment` | Insert missing documentation when `true`. |

All transformations default off in explicit configurations and work independently of layout. Removal wins over insertion for the same content. Standard XML layout settings apply; defaults are two-space indentation, platform newlines, and no final newline. With layout enabled, `end_of_line = lf`, `crlf`, or `cr` controls XML layout, XML comments, and processing instructions. Git checkout line-ending conversion can change these layout bytes and cause `--check` to report differences.

Serialization preserves exact .NET resource-reader string values, including LF, CR, CRLF, and significant whitespace. It writes text newlines as `&#xA;` and `&#xD;`, so Git cannot alter values, metadata, or resource `<comment>` text. Newline-bearing CDATA becomes escaped text with character references; its value remains unchanged, but its CDATA spelling does not. This protection also applies to serialization caused by transformations with `pnfmt_format = false`; layout normalization is disabled. Encoding-only changes without layout or content changes keep the original text representation. Earlier PNFmt versions could normalize CR/CRLF resource text to LF. Formatting cannot recover characters already changed by a formatter or Git.

Without explicit supported charset, serialization follows the declared encoding or defaults to UTF-8 with a BOM. In the legacy activation path, files without layout/charset settings are rewritten only for resource transformations, and missing schema/documentation can be inserted when removal is off. Those legacy insertion defaults do not apply to explicit configurations.

Non-RESX XML or unnamed entries are skipped with `RESX001`, failing `--lint`; malformed XML is an execution error (`2`).

## INI and EditorConfig (`ini`)

Layout normalizes assignments to `key = value` and collapses repeated blank lines while preserving comments and unknown lines. `pnfmt_format = false` preserves assignment spacing but permits configured sorting, grouping, and merging.

- `pnfmt_sort_entries = true`: sort keys within blocks ordinally, ignoring case. Duplicate keys retain assignment order. Blank lines do not split a block; comments, headers, and unknown lines do.
- `pnfmt_ini_group_by_prefix = true`: group by text before the first underscore and add separators only for prefixes shared by at least two keys. Explicit configurations control sorting independently; without sorting, groups follow first occurrence. Legacy activation also sorts when grouping.
- `pnfmt_ini_merge_groups = true`: in `.editorconfig`, merge only adjacent sections whose headers match exactly, including case. In `.ini`, merge all same-named sections ignoring case. Contents retain occurrence order.
- `pnfmt_ini_sort_groups = true`: in `.ini`, sort named sections ordinally ignoring case, keeping the preamble first. `.editorconfig` section order is always retained to preserve glob precedence.

An `.editorconfig` containing `root = true` needs its own matching `[*.editorconfig]` section because it cannot inherit policy. Duplicate property order, including `unset`, is preserved during sorting/grouping. Generated configuration disables section sorting and merging for both file types. General INI consumers differ in repeated-section semantics.

## Response files (`rsp`)

`pnfmt_sort_entries = true` sorts nonempty physical lines ordinally ignoring case, with an ordinal tie-breaker. It does not tokenize/rearrange arguments within a line. Blank lines do not split sortable content; a line whose first non-whitespace character is `#` is a fixed barrier. `pnfmt_format = false` sorts without normalizing whitespace/final newlines.

Later compiler arguments may override earlier ones, so sorting can change which option takes effect. Comment barriers keep blocks separate.

Omitted sorting defaults off. Generated defaults also set `pnfmt_sort_entries = false` while enabling response-file layout; existing explicit sorting choices are retained.

## Solutions (`slnx`)

Layout uses two-space indentation independently of `pnfmt_sort_entries`, which orders recognized solution elements. Unknown extension elements are fixed barriers and their subtrees retain character data, whitespace-only values, and carriage-return character references. Containers with character data or inherited `xml:space="preserve"` retain their entire subtree, including order. `pnfmt_format = false` permits sorting without re-indenting.

## XML and XAML (`xml`, `xaml`)

These format structural whitespace without sorting elements, attributes, namespaces, resource dictionaries, or setters. `pnfmt_sort_entries` has no effect. Tags retain their original text unless attribute wrapping/arrangement, tag spacing, or quote style is explicitly enabled as described above. Parsed attribute values, existing references, comments, and CDATA remain intact; quote style is preserved by default. `indent_style`, `indent_size`, `tab_width`, and `end_of_line` control layout; defaults are spaces, four columns, and detected newlines. `indent_size = tab` uses `tab_width`; tab indentation emits one tab per level. No general trailing-whitespace cleanup or text wrapping is applied.

Text/CDATA-containing elements preserve text and content whitespace throughout their subtree, including mixed content and whitespace-only leaf values. Opt-in tag formatting can change start-tag whitespace without inserting separators between inline elements; otherwise the entire subtree remains exact. Inherited `xml:space="preserve"` protects the subtree even if a descendant requests `default`. Ordinary XML treats whitespace-only gaps around child markup as layout without consulting schemas, even when a schema-dependent format interprets those gaps as data.

XAML additionally protects text-oriented types such as `TextBlock`, `Run`, `Span`, and `FlowDocument`, and `.Inlines` property elements. Their start-tag attributes can still use opt-in wrapping, spacing, or quote style. Only recognized WPF/WinUI, Avalonia, and MAUI structural containers get child indentation. Unknown/custom/namespace-free elements retain their own whitespace; known descendants can still format outside protected subtrees. Bindings and markup extensions remain intact; runtime type/resource resolution is not validated.

Without explicit supported charset, UTF-8 and BOM-marked UTF-16/UTF-32 encodings and the declaration are preserved. Even with layout disabled, malformed XML, DTDs, and nesting beyond 256 levels are skipped with `XML001` or `XAML001`; external entities/schemas are never loaded. These diagnostics fail `--lint` but do not alone fail `--check`.
