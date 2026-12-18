// Copyright (c) 2026 by Stefan Egli. All rights reserved.

using System;
using System.IO;
using System.Linq;
using System.Text;

namespace PNFmt
{
    internal sealed class EncodedTextFile
    {
        private readonly Encoding encoding;
        private readonly byte[] preamble;
        private readonly byte[] originalBytes;

        private EncodedTextFile(byte[] originalBytes, string text, Encoding encoding, byte[] preamble = null)
        {
            this.originalBytes = originalBytes;
            this.Text = text;
            this.encoding = encoding;
            this.preamble = preamble ?? Array.Empty<byte>();
        }

        public string Text { get; }

        public byte[] GetBytes(string text)
        {
            // Encode completely before opening the destination, so encoding failures
            // cannot truncate it. Keep precisely the original BOM convention.
            return this.preamble.Concat(this.encoding.GetBytes(text)).ToArray();
        }

        public bool HasSameBytes(byte[] bytes) => this.originalBytes.SequenceEqual(bytes);

        public static EncodedTextFile Read(string path, Encoding configuredEncoding = null, bool xml = false)
            => Decode(File.ReadAllBytes(path), configuredEncoding, xml);

        public static EncodedTextFile Read(FileFormatRequest request, Encoding configuredEncoding, bool xml)
            => Decode(request.InputBytes ?? File.ReadAllBytes(request.FilePath), configuredEncoding, xml);

        public void Write(string path, byte[] bytes)
        {
            FileReplacement.Write(path, this.originalBytes, output => output.Write(bytes, 0, bytes.Length));
        }

        private static EncodedTextFile Decode(byte[] bytes, Encoding configuredEncoding, bool xml)
        {
            // Check UTF-32 before UTF-16: their little-endian BOMs share a prefix.
            var encodings = new Encoding[]
            {
                new UTF32Encoding(false, true, true),
                new UTF32Encoding(true, true, true),
                new UTF8Encoding(true, true),
                new UnicodeEncoding(false, true, true),
                new UnicodeEncoding(true, true, true),
            };
            foreach (var encoding in encodings)
            {
                var preamble = encoding.GetPreamble();
                if (bytes.Take(preamble.Length).SequenceEqual(preamble))
                {
                    return new EncodedTextFile(
                        bytes, encoding.GetString(bytes, preamble.Length, bytes.Length - preamble.Length), encoding, preamble);
                }
            }

            if (xml)
            {
                // XML's opening byte signature identifies Unicode byte order even
                // without a BOM; ASCII cannot read a UTF-16/32 declaration.
                var signatureEncoding = DetectXmlUnicodeEncoding(bytes);
                if (signatureEncoding is not null)
                {
                    return new EncodedTextFile(bytes, signatureEncoding.GetString(bytes), signatureEncoding);
                }

                // The declaration describes the input, independently of the requested output.
                var declarationEncoding = FileEncoding.ReadXmlDeclaration(
                    Encoding.ASCII.GetString(bytes));
                if (declarationEncoding is not null)
                {
                    return new EncodedTextFile(bytes, declarationEncoding.GetString(bytes), declarationEncoding);
                }
            }

            // For non-XML text without a BOM, an explicit Latin-1 setting describes
            // the input too. XML without a declaration defaults to UTF-8 independently.
            // Guessing UTF-8 for Latin-1 text can corrupt it on a second run.
            if (!xml && configuredEncoding?.CodePage == 28591)
            {
                return new EncodedTextFile(bytes, configuredEncoding.GetString(bytes), configuredEncoding);
            }

            // Otherwise require valid UTF-8; never replace undecodable input bytes.
            var utf8 = new UTF8Encoding(false, true);
            return new EncodedTextFile(bytes, utf8.GetString(bytes), utf8);
        }

        private static Encoding DetectXmlUnicodeEncoding(byte[] bytes)
        {
            if (bytes.Length < 4)
            {
                return null;
            }

            // Compare the opening four bytes as a single signature, independent
            // of the machine's byte order. UTF-32 starts with '<'; UTF-16 with '<?'.
            var signature = ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16)
                | ((uint)bytes[2] << 8) | bytes[3];
            return signature switch
            {
                0x0000003C => new UTF32Encoding(true, false, true),
                0x3C000000 => new UTF32Encoding(false, false, true),
                0x003C003F => new UnicodeEncoding(true, false, true),
                0x3C003F00 => new UnicodeEncoding(false, false, true),
                _ => null,
            };
        }
    }
}
