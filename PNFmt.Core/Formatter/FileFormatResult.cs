// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.Collections.Generic;

namespace PNFmt
{
    public sealed class FileFormatResult
    {
        public FileFormatResult(
            FileFormatStatus status,
            IReadOnlyList<FormatterDiagnostic> diagnostics = null)
            : this(status, diagnostics, null)
        {
        }

        internal FileFormatResult(FileFormatStatus status, IReadOnlyList<FormatterDiagnostic> diagnostics, byte[] outputBytes)
        {
            this.Status = status;
            this.Diagnostics = diagnostics ?? Array.Empty<FormatterDiagnostic>();
            this.OutputBytes = outputBytes;
        }

        public IReadOnlyList<FormatterDiagnostic> Diagnostics { get; }

        public FileFormatStatus Status { get; }

        internal byte[] OutputBytes { get; }
    }
}

