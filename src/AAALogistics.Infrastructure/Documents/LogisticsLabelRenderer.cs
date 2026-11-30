using System.IO.Compression;
using System.Text;
using AAALogistics.Application.Logistics;
using AAALogistics.Domain.Identification;
using ZXing;
using ZXing.Common;
using ZXing.Rendering;

namespace AAALogistics.Infrastructure.Documents;

public sealed class LogisticsLabelRenderer : ILogisticsLabelRenderer
{
    public byte[] Render(string format, string value, int? width = null, int? height = null, int? dpi = null)
    {
        if (string.IsNullOrWhiteSpace(format) || string.IsNullOrWhiteSpace(value))
        {
            throw new ArgumentException("El formato y el valor de la etiqueta son obligatorios.");
        }

        var kind = format.Trim().ToLowerInvariant();
        var payload = Payload(kind, value.Trim());
        var matrix = kind is "qr" or "datamatrix";
        var (pxW, pxH) = ResolvePixels(matrix, width, height, dpi);
        var writer = new BarcodeWriterPixelData
        {
            Format = kind switch
            {
                "ean8" => BarcodeFormat.EAN_8,
                "ean13" => BarcodeFormat.EAN_13,
                "upca" => BarcodeFormat.UPC_A,
                "itf14" => BarcodeFormat.ITF,
                "code128" => BarcodeFormat.CODE_128,
                "qr" => BarcodeFormat.QR_CODE,
                "datamatrix" => BarcodeFormat.DATA_MATRIX,
                _ => throw new ArgumentException("Formato no soportado. Use ean8, ean13, upca, itf14, code128, qr o datamatrix."),
            },
            Options = new EncodingOptions
            {
                Width = pxW,
                Height = pxH,
                Margin = 8,
                PureBarcode = false,
            },
        };
        var pixels = writer.Write(payload);
        return Png.FromBgra(pixels.Pixels, pixels.Width, pixels.Height);
    }

    private static (int Width, int Height) ResolvePixels(bool matrix, int? width, int? height, int? dpi)
    {
        var defaultW = matrix ? 280 : 440;
        var defaultH = matrix ? 280 : 150;
        var w = width is > 0 and <= 4000 ? width.Value : defaultW;
        var h = height is > 0 and <= 4000 ? height.Value : defaultH;
        if (dpi is > 72 and <= 1200 && (width is null || height is null))
        {
            var scale = dpi.Value / 96.0;
            if (width is null)
                w = Math.Clamp((int)Math.Round(defaultW * scale), 40, 4000);
            if (height is null)
                h = Math.Clamp((int)Math.Round(defaultH * scale), 40, 4000);
        }

        return (w, h);
    }

    private static string Payload(string kind, string value)
    {
        if (kind is "qr" or "code128" or "datamatrix")
        {
            return value;
        }

        var parsed = Gs1Identity.Parse(value);
        return kind switch
        {
            "ean8" when parsed.Gtin?.Length == 8 => parsed.Gtin,
            "ean13" when parsed.Gtin?.Length == 13 => parsed.Gtin,
            "upca" when parsed.Gtin?.Length == 12 => parsed.Gtin,
            "itf14" when parsed.Gtin14 is not null => parsed.Gtin14,
            _ => throw new ArgumentException("El valor no tiene el dígito de control del formato pedido."),
        };
    }

    private static class Png
    {
        public static byte[] FromBgra(byte[] bgra, int width, int height)
        {
            using var raw = new MemoryStream();
            for (var y = 0; y < height; y++)
            {
                raw.WriteByte(0);
                for (var x = 0; x < width; x++)
                {
                    var i = ((y * width) + x) * 4;
                    raw.WriteByte(bgra[i + 2]);
                    raw.WriteByte(bgra[i + 1]);
                    raw.WriteByte(bgra[i]);
                }
            }

            using var compressed = new MemoryStream();
            using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
            {
                raw.Position = 0;
                raw.CopyTo(zlib);
            }

            var data = compressed.ToArray();
            using var png = new MemoryStream();
            png.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
            WriteChunk(png, "IHDR", Header(width, height));
            WriteChunk(png, "IDAT", data);
            WriteChunk(png, "IEND", []);
            return png.ToArray();
        }

        private static byte[] Header(int width, int height)
        {
            var header = new byte[13];
            WriteInt(header, 0, width);
            WriteInt(header, 4, height);
            header[8] = 8;
            header[9] = 2;
            return header;
        }

        private static void WriteChunk(Stream stream, string type, byte[] chunk)
        {
            var length = new byte[4];
            WriteInt(length, 0, chunk.Length);
            stream.Write(length);
            var typeBytes = Encoding.ASCII.GetBytes(type);
            stream.Write(typeBytes);
            stream.Write(chunk);
            var crcSource = new byte[typeBytes.Length + chunk.Length];
            typeBytes.CopyTo(crcSource, 0);
            chunk.CopyTo(crcSource, typeBytes.Length);
            var crc = new byte[4];
            WriteInt(crc, 0, (int)Crc32(crcSource));
            stream.Write(crc);
        }

        private static void WriteInt(byte[] buffer, int offset, int value)
        {
            buffer[offset] = (byte)(value >> 24);
            buffer[offset + 1] = (byte)(value >> 16);
            buffer[offset + 2] = (byte)(value >> 8);
            buffer[offset + 3] = (byte)value;
        }

        private static uint Crc32(byte[] data)
        {
            var crc = 0xFFFFFFFFu;
            foreach (var b in data)
            {
                crc ^= b;
                for (var i = 0; i < 8; i++)
                {
                    var mask = (crc & 1) == 1 ? 0xEDB88320u : 0;
                    crc = (crc >> 1) ^ mask;
                }
            }

            return ~crc;
        }
    }
}
