# C# formatter (`.cs`)

The C# formatter uses Roslyn to format individual files. It does not load MSBuild projects, solutions, assembly references, or analyzers from the target repository. Unresolved types do not prevent formatting.

## Configuration

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_csharp_sort_modifiers = true
pnfmt_csharp_sort_members = true
pnfmt_csharp_collapse_blank_lines = true
pnfmt_csharp_remove_regions = false
pnfmt_sort_entries = true

indent_style = space
indent_size = 4
tab_width = 4
end_of_line = crlf
insert_final_newline = true
trim_trailing_whitespace = true

csharp_new_line_before_open_brace = all
csharp_space_after_keywords_in_control_flow_statements = true
dotnet_sort_system_directives_first = true
dotnet_separate_import_directive_groups = false
```

Enable processing with `pnfmt_enabled = true` and select `pnfmt_formatter = csharp`. Use `pnfmt_enabled = false` to disable it while retaining its options. Layout defaults on; `pnfmt_format = false` disables layout while allowing independently enabled import sorting, member sorting, modifier ordering, blank-line cleanup, and region removal. Each optional behavior defaults off. The older `pnfmt_csharp_format` switch remains a layout fallback. `--write-default-config` explicitly enables sorting and blank-line cleanup and adds the member-order defaults below, preserving existing values. See [activation and compatibility rules](../configuration-contracts.md).

Run only this formatter with:

```powershell
pnfmt --formatter csharp --recursive .
pnfmt --formatter csharp --check --recursive .
```

The usual Git changed-file selection, `--all`, `--file-pattern`, `--dry-run`, and parallel processing options apply.

## Whitespace formatting

PNFmt passes the resolved EditorConfig settings to Roslyn 5.9's C# whitespace formatter. This supports the standard [C# indentation, spacing, newline, and wrapping options](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/csharp-formatting-options). Code-style preferences that require rewriting declarations or expressions are not applied, apart from the explicitly enabled sorting described below. Width-based line wrapping is available through `max_line_length`; comments are not reflowed.

Without explicit settings, formatting uses spaces, four-column indentation and tab width, the file's detected newline convention, and Roslyn's remaining formatting defaults. `insert_final_newline = true` adds a missing final newline to nonempty files; missing or false preserves the existing final-newline state. `trim_trailing_whitespace = true` removes trailing spaces and tabs from ordinary code whitespace. Explicit `end_of_line` values are `lf`, `crlf`, and `cr`.

Multiline string contents, comments, directives, and disabled preprocessor text are protected from the additional whitespace cleanup. Line-ending normalization therefore does not necessarily make every newline in a file identical. Roslyn may adjust comment indentation, but literal token text, retained directives, and inactive code must remain unchanged; PNFmt skips a file if this protection check fails. Region directives can be explicitly removed by the cleanup described below.

## Line wrapping

Set `max_line_length` to a positive integer to wrap long C# code lines. A suggested starting width is 120 columns:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
max_line_length = 120
```

Width-based wrapping is disabled when the setting is missing, `unset`, zero, negative, or invalid. `unset` also removes an inherited width. Explicit list styles can still chop lists without a width, as described below. The generated default configuration leaves wrapping disabled. `pnfmt_format = false` disables wrapping together with the other layout formatting; the legacy `pnfmt_csharp_format` layout fallback follows the same rule. Neither the width nor a list style enables file processing on its own.

PNFmt measures code after ordinary whitespace formatting, including indentation and tabs expanded to `tab_width` column stops. A line exactly at the width stays as it is. Long trailing comments do not trigger wrapping of otherwise short code.

The supported break points are:

- Argument lists in calls, object creation, and element access: after the opening delimiter and between arguments, with one argument per line by default.
- Parameter lists in declarations, constructors, records, delegates, lambdas, and indexers: one parameter per line by default.
- Chained calls: before member-access dots or the complete `?.` operator.
- Binary expressions: before operators by default. Set `dotnet_style_operator_placement_when_wrapping = end_of_line` to break after operators instead; `beginning_of_line` is the default.

New continuation lines use one additional indentation level, honoring `indent_style`, `indent_size`, and `tab_width`. Newlines follow `end_of_line` when configured, otherwise the file's detected convention. Outer constructs wrap first; nested calls and expressions are measured again with their new indentation. Existing breaks remain unless short-call joining is explicitly enabled below. Closing argument and parameter delimiters remain with the last item unless already on a separate line.

The width is a target, not a strict limit. PNFmt only inserts breaks between existing tokens where the intervening text is ordinary horizontal whitespace. Strings, interpolated-string contents, comments, directives, inactive source, and `// pnfmt: off` regions are preserved. Lists or expressions intersecting an excluded region are left alone by the wrapping pass. Long identifiers, literals, and unsupported constructs can still exceed the width.

### Expression bodies

Set `pnfmt_csharp_wrap_expression_body = true` with a positive `max_line_length` to break after `=>` when an expression-bodied declaration exceeds the width. This also applies to expression-bodied accessors and local functions. Lambda and switch-arm arrows keep their existing layout rules. The body uses a continuation line, and its nested expressions can wrap at their own break points. A comment or directive between the arrow and the expression prevents the break.

Omitting or unsetting this option leaves expression-body wrapping off. The generated configuration omits it. The option requires active C# layout.

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
max_line_length = 100
pnfmt_csharp_wrap_expression_body = true
```

### Parameter and argument list styles

Configure declarations and calls independently with the [JetBrains list wrapping properties](https://www.jetbrains.com/help/rider/EditorConfig_CSHARP_LineBreaksPageSchema.html):

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
max_line_length = 120
csharp_wrap_parameters_style = chop_always
csharp_wrap_arguments_style = wrap_if_long
```

Both settings accept these case-insensitive values:

| Value | Behavior |
| --- | --- |
| `wrap_if_long` | Add breaks only when code exceeds `max_line_length`, keeping as many complete items as fit on each line. Requires a valid width. |
| `chop_if_long` | Put each item on its own line when code exceeds the width or the list already spans multiple lines. Existing multiline lists are chopped even without a width. |
| `chop_always` | Put each item on its own line regardless of width. Works without `max_line_length`. |

Chopping adds a break after the opening delimiter, including for a single item; empty lists stay empty. Existing line breaks are retained by all three styles. Chopping also respects comments and other protected boundaries, so two items separated by a comment can remain on the same line. List styles apply to the argument and parameter constructs listed above; they do not change how chains and binary expressions wrap.

The aliases `resharper_csharp_wrap_parameters_style` and `resharper_csharp_wrap_arguments_style` are also supported. When both spellings resolve to a value, the name without `resharper_` takes precedence, including when its value is invalid. `unset` removes that spelling through normal EditorConfig inheritance, allowing the other alias to apply if configured.

Missing, `unset`, or unrecognized styles retain PNFmt's original behavior: chop lists only when their code exceeds a configured width, and preserve shorter multiline layouts. No list style is added by `--write-default-config`.

### Joining short calls

Reuse the JetBrains line-break preservation setting to make short multiline and
single-line calls converge:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_format = true
max_line_length = 80
csharp_keep_existing_linebreaks = false
csharp_wrap_arguments_style = chop_if_long
```

PNFmt currently supports `csharp_keep_existing_linebreaks` **for argument lists**:
calls, object creation, and element access, including empty and single-argument
lists. `false` allows their boundaries to join only when the complete resulting
code line fits a positive `max_line_length`. The width includes indentation, tab
stops, and code following the closing delimiter; trailing comments do not count.
Roslyn's configured delimiter/comma spacing applies. Nested calls compact first.

Independent calls compact in batches. Calls sharing a line are checked separately against their combined resulting width; batching does not relax width or protected-content rules.

Calls that fit after layout separates their enclosing declarations join during the first formatting run. Formatting and an immediate check therefore agree even when those declarations started on one line.

`true`, omitted, invalid, or unset values preserve existing line breaks. The
case-insensitive boolean also accepts `resharper_csharp_keep_existing_linebreaks`;
the unprefixed C# name takes precedence even when invalid, and `unset` allows alias
fallback. Neither spelling is added to generated defaults. Enabled file processing
and layout are required; both current and legacy layout controls apply.

`csharp_wrap_arguments_style = chop_always` prevents joining. Otherwise, short calls
can join before `chop_if_long` evaluates the list; long calls still follow the chosen
argument style. No joining occurs without a positive width. Comments or directives
at list boundaries, excluded lists, interpolated-string contents, and multiline
argument expressions remain protected. This option does not flatten lambda bodies,
strings, declarations, or other expression layouts. This is scoped support for the
JetBrains setting, not a global removal of existing line breaks.

### Queries, switch expressions, and tuples

These styles opt into additional wrapping:

| Setting | Origin and scope |
| --- | --- |
| `csharp_wrap_linq_expressions` | JetBrains: LINQ query clauses and query continuations. |
| `csharp_wrap_switch_expression` | JetBrains: switch-expression arms. |
| `pnfmt_csharp_wrap_tuple_style` | PNFmt: tuple expressions, tuple types, and deconstruction variable lists. |

All three accept case-insensitive `wrap_if_long`, `chop_if_long`, and `chop_always`.
`wrap_if_long` fits whole clauses, arms, or tuple elements at a positive width.
`chop_if_long` separates them when long or already multiline; `chop_always` separates
them regardless of width. Both chopping styles work without a width for existing
multiline constructs, and `chop_always` also expands short ones. Short single-line
constructs stay compact under the width-dependent styles, including exact-width
matches. Empty switch expressions remain compact.

The two JetBrains styles support their `resharper_` aliases with the same precedence
and `unset` behavior as the argument styles. The PNFmt tuple setting has no vendor
alias. Missing, invalid, or unset styles leave ordinary Roslyn layout even when a
width is configured. File activation and layout are required. Generated defaults
omit all these settings.

The review examples use:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_format = true
max_line_length = 80
csharp_wrap_linq_expressions = chop_if_long
csharp_wrap_before_linq_expression = true
csharp_wrap_switch_expression = chop_if_long
pnfmt_csharp_wrap_tuple_style = chop_if_long
```

`csharp_wrap_before_linq_expression` (or
`resharper_csharp_wrap_before_linq_expression`) accepts case-insensitive `true` or
`false`. With a valid LINQ wrapping style, `true` puts the initial `from` of a
multiline query on a new line, including when it was already multiline. Omitted
or invalid values default to `false`; it does not enable query wrapping alone.
Alias precedence follows the other JetBrains settings. It is not generated.
Query clauses align with the initial `from` through Roslyn's indentation rules.
Wrapping separates continuation `into` clauses; a join's `into` remains part of
that join. It does not split the components within a clause.

The Microsoft `csharp_new_line_between_query_expression_clauses` preference is
still passed to Roslyn. Its default `true` can introduce additional clause breaks
in multiline queries. Use `false` together with `wrap_if_long` to allow several
clauses to fit together. Roslyn can retain a wholly single-line query, so use the
LINQ wrapping style when width-based or unconditional clause wrapping is wanted.

Switch opening braces follow `csharp_new_line_before_open_brace`; chopped closing
braces get their own line. `wrap_if_long` retains safe inline arm boundaries while
adding necessary breaks. Tuple opening parentheses stay in place; chopping breaks
after them and between elements, with the closing parenthesis kept beside the last
element unless already on a separate line. Tuple names, types, and deconstruction
syntax are preserved.

Nested constructs are measured after outer wrapping. Existing breaks are retained.
Only ordinary whitespace changes: comments, directives, inactive code, literals,
interpolated-string contents, and excluded regions remain protected. Switch guards,
patterns, query structure, and existing commas remain intact. Protected boundaries
and indivisible elements can still exceed the width. Indentation, tabs, and line
endings follow the ordinary layout settings.

### Initializers, collection expressions, and list patterns

These additional JetBrains properties opt into wrapping the corresponding constructs:

| Setting | Applies to |
| --- | --- |
| `csharp_wrap_array_initializer_style` | Explicit and implicit array initializers, including nested array initializers. |
| `csharp_wrap_object_and_collection_initializer_style` | Object and traditional collection initializers, including `with` initializers. Dictionary entry pairs such as `{ key, value }` remain together. |
| `csharp_wrap_list_pattern` | Collection expressions (`[first, second]`) and list patterns (`values is [first, .. rest]`). |

Each accepts `wrap_if_long`, `chop_if_long`, and `chop_always` with the meanings above,
and supports its `resharper_` alias with the same precedence and `unset` handling.
Unlike argument/parameter wrapping, missing or invalid styles leave these constructs
to ordinary Roslyn formatting even when a width is configured. Generated defaults
do not add these settings. File activation and layout must be enabled.

For one element per line, including short nonempty collections:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_format = true
csharp_wrap_array_initializer_style = chop_always
csharp_wrap_object_and_collection_initializer_style = chop_always
csharp_wrap_list_pattern = chop_always
```

Chopping places initializer/collection elements and their closing delimiter on
separate lines. Collection-expression opening brackets also start on a separate
line; list-pattern opening brackets stay with the pattern. Initializer opening
braces follow Roslyn's `csharp_new_line_before_open_brace` preference. Empty lists
stay compact. Existing line breaks remain; trailing commas, spread elements,
comments, strings, directives, and excluded regions are preserved. A protected
boundary may prevent a requested break. Whitespace changes never add commas or
convert one initializer syntax into another. Indentation, tabs, and line endings
follow the ordinary layout settings. `wrap_if_long` requires a positive width and
fits whole elements where possible; long indivisible elements can still exceed it.

### Property patterns

Use the [JetBrains property-pattern wrapping setting](https://www.jetbrains.com/help/rider/EditorConfig_CSHARP_LineBreaksPageSchema.html)
to expand long property patterns while keeping short ones compact:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_format = true
max_line_length = 80
csharp_wrap_property_pattern = chop_if_long
```

```csharp
class Example
{
    bool M(object input) => input is
    {
        FirstCustomerReferenceIdentifier: true,
        SecondCustomerReferenceIdentifier: true,
        ThirdCustomerReferenceIdentifier: true
    };
}
```

`csharp_wrap_property_pattern` accepts `wrap_if_long` (fit whole properties per line
at a positive width), `chop_if_long` (one property per line when long or already
multiline), and `chop_always` (one property per line regardless of width). Values
are case-insensitive. `chop_if_long` also completes existing multiline patterns
without a width. Both width-dependent styles keep short, including exactly fitting,
single-line patterns compact. Empty patterns stay compact in every mode.

`resharper_csharp_wrap_property_pattern` is an alias. The unprefixed C# name wins
when both are present, even when invalid; `unset` removes that spelling and allows
alias fallback. Missing, invalid, or unset styles leave ordinary Roslyn layout,
even with a configured width. The setting requires file activation and enabled
layout; `pnfmt_format = false` or its legacy layout fallback disables it.
`--write-default-config` does not add it.

Chopping separates properties and the closing brace; opening braces follow Roslyn's
`csharp_new_line_before_open_brace` preference. Nested property patterns are measured
after their enclosing pattern wraps, allowing short inner patterns to stay compact.
Indentation, tabs, and newlines use the ordinary settings. Existing line breaks are
retained. Extended property paths, positional components, logical patterns, variable
designations, trailing commas, literals, comments, directives, inactive source,
interpolated-string contents, and excluded regions are preserved. Only ordinary
whitespace is changed; protected boundaries and indivisible properties can still
exceed the target width.

This option wraps property clauses, including those combined with positional or
logical patterns; it does not add breaks between the positional or logical components.
List patterns use `csharp_wrap_list_pattern`. Other JetBrains property-pattern
arrangement controls are not implemented, and existing multiline patterns are not joined.

### Conditional (ternary) expressions

Use the JetBrains ternary settings to keep short expressions compact and put each
branch of a long or already multiline expression on its own line:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_format = true
max_line_length = 80
csharp_wrap_ternary_expr_style = chop_if_long
csharp_wrap_before_ternary_opsigns = true
```

```csharp
object M() => customerAccountIsEligibleForDiscount
    ? preferredCustomerDiscountAmount
    : standardCustomerDiscountAmount;
```

`csharp_wrap_ternary_expr_style` accepts `wrap_if_long` (add only the breaks needed
to fit a positive width), `chop_if_long` (break at both branches when long or already
multiline), and `chop_always` (break at both branches regardless of width). A short
expression exactly at the width remains compact. `chop_if_long` can complete an
existing multiline expression without a width; `chop_always` also works without one.
Missing, invalid, or unset styles leave ternary layout to ordinary Roslyn formatting.

`csharp_wrap_before_ternary_opsigns` accepts `true` (break before `?` and `:`, the
default for omitted or invalid values) or `false` (break after them). It does not
enable wrapping on its own and is independent of the binary-expression setting
`dotnet_style_operator_placement_when_wrapping`. Both ternary settings accept
case-insensitive values and their `resharper_` aliases, with the same precedence
and `unset` fallback as the list styles. Neither is added to generated defaults.
File activation and layout are required; `pnfmt_format = false` or the applicable
legacy layout fallback disables the feature.

Continuation lines use one extra indentation level. Nested expressions are
measured again after outer wrapping, so a short inner ternary can remain compact.
Existing breaks are preserved rather than moved to the other side of an operator.
Comments, directives, literals, interpolated-string contents, inactive code, and
formatting exclusions remain protected; protected boundaries can prevent a break.
The pass changes whitespace only, preserving tokens, parentheses, and evaluation
order. Long indivisible conditions or branch values can still exceed the width.

## Region removal

`pnfmt_csharp_remove_regions = true` removes matching `#region` and `#endregion` directive lines, including their labels and any text on those lines. Enclosed code, ordinary comments, and XML documentation remain. Nested regions and regions inside method bodies are supported. Region-like text in strings and comments is never treated as a directive.

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_csharp_remove_regions = true
```

Removal is disabled by default, including in generated default configuration. There is no equivalent built-in .NET code-style option, so this cleanup uses a PNFmt setting.

If either directive in a pair is inactive or intersects a `// pnfmt: off` exclusion, both directives stay. An exclusion containing only enclosed code does not prevent removal of the surrounding pair; the excluded text remains exact. Independent nested pairs can still be removed. All other preprocessor directives and inactive source text are preserved. Files with syntax errors, including unmatched active region directives, are skipped under the normal parse policy.

Region removal runs before import and member sorting. Removed directives no longer form sorting boundaries; remaining directives, comments, storage declarations, and exclusions still do. Only the directive lines are deleted, so existing surrounding blank lines remain subject to the separate blank-line cleanup. The original final-newline convention is retained unless doing so would alter an exclusion exposed at EOF by removal.

## Import sorting

Sorting applies separately to compilation-unit imports and imports inside block or file-scoped namespaces. Imports remain in their original scope. Global imports remain separate from ordinary imports; `extern alias` directives stay in place.

Within each sortable run:

- Ordinary imports precede `using static` imports, followed by aliases.
- Names use ordinal, case-sensitive comparison; aliases sort by alias name.
- `System` and its child namespaces come first within the ordinary/static categories by default. Set `dotnet_sort_system_directives_first = false` for purely alphabetical order within each category.
- `dotnet_separate_import_directive_groups = true` inserts a blank line between different root namespaces or import categories. Blank lines alone are not sorting barriers.
- Duplicate imports are retained.

Leading headers and standalone comment sections remain anchored at the start of their runs. Imports cannot cross those comments or preprocessor directives such as `#if`, `#region`, `#nullable`, and `#pragma`. A trailing `//` comment travels with its import. Imports containing internal comments or other non-whitespace trivia, or trailing block comments, stay in place and divide runs.

Import sorting does not reorder members, enum values, or statements. Unused imports are not removed, names are not simplified, and types are not replaced with `var`.

## Member sorting

PNFmt uses standard .NET option names wherever the behavior has an equivalent. The current [.NET code-style rules](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/language-rules) do not provide member-kind, member-accessibility, or alphabetical declaration ordering options, so these preferences use `pnfmt_csharp_*` settings. The standard [`csharp_preferred_modifier_order`](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0036) option orders keywords within a declaration, such as `public static`; it does not determine whether public methods precede private methods. PNFmt already uses that option for modifier ordering and the standard `dotnet_*` import-ordering options.

`pnfmt_csharp_sort_members = true` sorts consecutive movable declarations inside classes, structs, interfaces, and records, including nested types. The default keys are **member kind, accessibility, then name**. Names use ordinal, case-sensitive comparison. Equal keys retain their original order, so overloads with the same accessibility stay in their existing order. Static and instance members are not separated.

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
pnfmt_csharp_sort_members = true
pnfmt_csharp_member_order = constant,constructor,destructor,property,indexer,event,method,operator,conversion_operator,type
pnfmt_csharp_member_accessibility_order = public,internal,protected_internal,protected,private_protected,private
pnfmt_csharp_sort_members_by_name = true
```

The default order puts constants first, followed by constructors, finalizers, properties, indexers, events with explicit accessors, methods, operators, conversion operators, and nested types (including delegates and enums). For each kind, public members come first and private members last. Omitted access modifiers use the C# default: private inside classes, structs, and records; public inside interfaces. Finalizers use protected accessibility. A property's accessor visibility does not change the property's rank.

Rearrange either comma-separated list to select a different order. Both lists accept case-insensitive names and surrounding spaces. Omitted kinds or accessibilities stay in place and divide sortable runs. An empty list, duplicate name, or unsupported name disables member sorting for the file; missing or `unset` values use the defaults. Set `pnfmt_csharp_member_accessibility_order = none` to ignore accessibility, or `pnfmt_csharp_sort_members_by_name = false` to retain source order within each kind/accessibility group. These options do not activate member sorting on their own.

For example, to sort only methods, put private methods first, and retain source order within each accessibility:

```ini
pnfmt_csharp_member_order = method
pnfmt_csharp_member_accessibility_order = private,private_protected,protected,protected_internal,internal,public
pnfmt_csharp_sort_members_by_name = false
```

The following declarations and boundaries stay in place regardless of the configured order:

- Non-constant fields, fixed buffers, and field-like events, even without initializers. Variables within a declaration are never split or reordered.
- Auto-properties, properties with initializers, and C# 14 properties using `field`. Their backing fields can affect initialization and layout. Computed properties and abstract/interface properties can move.
- Nested partial type declarations, since moving a part can change initialization order across parts. Members within each part remain eligible for sorting.
- All properties declared in records, because synthesized `ToString()` output also depends on property order.
- Members containing preprocessor directives or inactive text, and members intersecting `// pnfmt: off` regions. Members cannot cross these boundaries.
- Methods marked with `ModuleInitializer` or `ModuleInitializerAttribute`, and nested types containing them, so their execution order is retained. Attribute names reached through a differently named alias cannot be recognized without resolving symbols.
- Members with leading ordinary comments, which may label a section. XML documentation, attributes, body comments, and trailing comments travel with movable declarations. Blank-line spacing stays with the declaration slots.
- Unsupported member syntax, including extension blocks. Attributed interfaces retain their member order because they may define a COM vtable.

Field and property initializers run in [declaration order](https://learn.microsoft.com/en-us/dotnet/csharp/language-reference/language-specification/classes#1556-variable-initializers). Keeping storage declarations in their original slots preserves that order and the relative order of backing fields; there is no configuration to bypass these protections. As a result, a field or auto-property between two methods prevents those methods from swapping across it.

Top-level types, enum values, statements, local functions, and accessors retain their order. Explicit interface implementations sort by qualified interface/member name; operators sort by their token and conversion operators by `implicit`/`explicit`. This is a file-local syntax transformation: it cannot account for source generators, reflection consumers, or attributes defined elsewhere that depend on source or metadata order. Disable member sorting for such files or use exclusion regions for affected code.

## Modifier ordering

`pnfmt_csharp_sort_modifiers = true` orders modifiers on member declarations and local functions without adding or removing any modifier. For example, `static public` becomes `public static`. The standard `csharp_preferred_modifier_order` setting selects the order and accepts an optional severity suffix such as `:suggestion`; the PNFmt switch controls activation regardless of that suffix.

The default order is:

```ini
csharp_preferred_modifier_order = public,private,protected,internal,file,static,extern,new,virtual,abstract,sealed,override,readonly,unsafe,required,volatile,async
```

`partial` always stays last so it remains next to the declaration keyword. Comments or directives between modifiers prevent their reordering. Leading headers and attributes stay in place. A list with any unknown or unranked modifier, including `ref`, is left alone. A configured order containing duplicate or unsupported names disables this cleanup. Parameters and accessors are not reordered. Excluded regions are respected.

## Blank-line cleanup

`pnfmt_csharp_collapse_blank_lines = true` reduces two or more empty lines between adjacent member or type declarations to one empty line. It does not insert a blank line where none existed. Only gaps consisting entirely of whitespace are changed; gaps containing comments or directives are preserved. Blank lines inside method bodies, top-level statements, strings, comments, inactive code, and excluded regions are not collapsed.

For control throughout ordinary code, including method bodies and top-level statements, PNFmt also supports these Microsoft preferences:

```ini
[*.cs]
dotnet_style_allow_multiple_blank_lines_experimental = false
dotnet_style_allow_statement_immediately_after_block_experimental = false
csharp_style_allow_blank_lines_between_consecutive_braces_experimental = false
```

- [`dotnet_style_allow_multiple_blank_lines_experimental`](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide2000): `false` reduces runs of multiple blank lines to one, including whitespace-only lines and gaps around comments and directives.
- [`dotnet_style_allow_statement_immediately_after_block_experimental`](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide2003): `false` requires a blank line after a completed block or switch before a subsequent statement on another line. It preserves `else`, `catch`, `finally`, and `do`/`while` continuations. Comments or directives before the next statement form a boundary; a trailing comment on the closing brace stays attached.
- [`csharp_style_allow_blank_lines_between_consecutive_braces_experimental`](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide2002): `false` removes blank lines between adjacent closing braces when the gap contains only whitespace.

All three default to allowing the existing spacing. Missing, `true`, `unset`, or invalid values make no additional changes. Values are case-insensitive and accept an optional severity suffix such as `false:warning`; the preference controls formatting regardless of severity. These Microsoft names are experimental and may change upstream. PNFmt does not add them to the generated default configuration.

These preferences require layout formatting and are disabled by `pnfmt_format = false`. They can be combined with the independent declaration-only cleanup. Strings, comment contents, retained directives, inactive code, and excluded regions remain protected.

## File headers

Use Microsoft's [`file_header_template`](https://learn.microsoft.com/en-us/dotnet/fundamentals/code-analysis/style-rules/ide0073) to add or update a file header:

```ini
[*.cs]
pnfmt_enabled = true
pnfmt_formatter = csharp
file_header_template = Copyright (c) Example.\n{fileName}\nAll rights reserved.
```

Write the template without comment delimiters. Literal `\n` sequences separate lines; `{fileName}` expands to the current file's basename, including its extension. Other backslashes and placeholders remain literal. PNFmt writes `//` comments, uses `//` for empty template lines, and separates a new or updated header from the remaining content with one blank line. Header newlines follow `end_of_line` or the detected file convention.

The initial group of ordinary `//` comments, or the first ordinary `/* ... */` comment, is treated as the existing header and replaced if its text differs. A blank line ends a line-comment header. Matching headers retain their comment style, ignoring surrounding whitespace on each line for comparison; block-comment decoration with leading `*` is also ignored. XML documentation and later comment groups stay in place. Leading directives are preserved, including when the existing header follows them.

Missing, empty, or `unset` templates leave headers alone. The setting is opt-in, is omitted from the generated default configuration, and does not enable file processing by itself. `pnfmt_format = false` disables header processing with layout. Generated files and files with syntax errors are skipped before header processing; exclusion regions and formatter markers remain protected. Preview and check modes report required header changes without writing the file.

## Exclusion regions

Standalone, case-sensitive `// pnfmt: off` and `// pnfmt: on` comments protect the complete marked lines and everything between them. Their contents retain their exact text, including whitespace and line endings, even when other settings request cleanup. Imports cannot move across or within a protected region.

```csharp
// pnfmt: off
int[] columns = [  1,  20, 300 ];
// pnfmt: on
```

Markers can be indented and can have trailing whitespace. Nested pairs are supported. An unmatched `off` protects through EOF, including a missing final newline; an unmatched `on` has no effect. Marker-like text in strings, block comments, trailing comments, or inactive preprocessor branches is not interpreted as a marker. The whole file must still parse successfully before formatting proceeds.

## Parse policy and diagnostics

Files are parsed as regular C# 14 source, with no project-defined preprocessor symbols. File-local `#define` directives still apply. Inactive `#if` branches are preserved verbatim, including branches that would be active in another build configuration. PNFmt does not attempt to format every conditional-compilation configuration.

| Diagnostic | Behavior |
| --- | --- |
| `PNFMT002` | Syntax errors: skip the whole file and report the first parser error and line number. |
| `PNFMT003` | Formatting would change protected text or produce invalid syntax: skip the whole file. |

These diagnostics are printed in all modes. `--lint` returns exit code 1 when they occur. A skipped file alone does not fail ordinary formatting or `--check`; the latter fails when formatting changes are needed. Preview modes never write the source file.

## Encoding and generated files

C# formatting honors the shared [EditorConfig charset settings](../../README.md#file-encoding). Without a supported charset, it preserves UTF-8 with or without a BOM, and BOM-marked UTF-16/UTF-32 in either byte order. BOM-less input must be valid UTF-8 unless Latin-1 is explicitly configured. Undecodable input or unrepresentable output is reported as an error and is never rewritten with replacement characters.

Files ending in `.g.cs`, `.g.i.cs`, `.generated.cs`, or `.designer.cs`, or with a leading comment containing `<auto-generated` or `<autogenerated`, are skipped automatically. Name and header matching is case-insensitive. Explicit `generated_code = true` forces skipping; `generated_code = false` overrides automatic detection. Generated files are skipped before syntax validation.

You can also disable formatting with a more specific EditorConfig section:

```ini
[*.{g,designer}.cs]
pnfmt_enabled = false
```

[Back to the overview](../../README.md)
