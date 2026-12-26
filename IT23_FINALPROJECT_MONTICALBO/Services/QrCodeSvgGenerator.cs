using System;
using System.Collections.Generic;
using System.Text;

namespace IT23_FINALPROJECT_MONTICALBO.Services
{
    /// <summary>
    /// Self-contained ISO/IEC 18004 QR Code SVG generator (Byte mode, EC Level L, Versions 1-10)
    /// so Authenticator QR codes work reliably offline without external CDN dependencies.
    /// </summary>
    internal static class QrCodeSvgGenerator
    {
        private readonly record struct VersionSpec(
            int Version,
            int Size,
            int DataCodewords,
            int EccPerBlock,
            int Group1Blocks,
            int Group1Data,
            int Group2Blocks,
            int Group2Data,
            int[] AlignmentCenters,
            int RemainderBits);

        private static readonly VersionSpec[] Specs =
        {
            new(1,  21, 19,  7, 1, 19,  0, 0,  Array.Empty<int>(), 0),
            new(2,  25, 34,  10, 1, 34, 0, 0,  new[] { 6, 18 }, 7),
            new(3,  29, 55,  15, 1, 55, 0, 0,  new[] { 6, 22 }, 7),
            new(4,  33, 80,  20, 1, 80, 0, 0,  new[] { 6, 26 }, 7),
            new(5,  37, 108, 26, 1, 108, 0, 0, new[] { 6, 30 }, 7),
            new(6,  41, 136, 18, 2, 68, 0, 0,  new[] { 6, 34 }, 7),
            new(7,  45, 156, 20, 2, 78, 0, 0,  new[] { 6, 22, 38 }, 0),
            new(8,  49, 194, 24, 2, 97, 0, 0,  new[] { 6, 24, 42 }, 0),
            new(9,  53, 232, 30, 2, 116, 0, 0, new[] { 6, 26, 46 }, 0),
            new(10, 57, 274, 18, 2, 68, 2, 69, new[] { 6, 28, 50 }, 0)
        };

        private static readonly byte[] GfExp = new byte[512];
        private static readonly byte[] GfLog = new byte[256];

        static QrCodeSvgGenerator()
        {
            int x = 1;
            for (int i = 0; i < 255; i++)
            {
                GfExp[i] = (byte)x;
                GfLog[x] = (byte)i;
                x <<= 1;
                if ((x & 0x100) != 0) x ^= 0x11D;
            }
            for (int i = 255; i < 512; i++)
            {
                GfExp[i] = GfExp[i - 255];
            }
        }

        public static string GenerateSvg(string payload, int pixelSize = 210)
        {
            byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
            VersionSpec spec = SelectVersion(payloadBytes.Length);

            byte[] finalCodewords = BuildFinalCodewords(payloadBytes, spec);
            int n = spec.Size;
            bool[,] isFunction = new bool[n, n];
            bool[,] modules = new bool[n, n];

            DrawFunctionPatterns(spec, modules, isFunction);
            PlaceCodewords(finalCodewords, modules, isFunction);

            int bestMask = 0;
            int bestPenalty = int.MaxValue;
            bool[,]? bestModules = null;

            for (int mask = 0; mask < 8; mask++)
            {
                var candidate = (bool[,])modules.Clone();
                ApplyMask(candidate, isFunction, mask);
                DrawFormatInfo(candidate, mask);
                if (spec.Version >= 7)
                {
                    DrawVersionInfo(candidate, spec.Version);
                }

                int penalty = CalculatePenalty(candidate);
                if (penalty < bestPenalty)
                {
                    bestPenalty = penalty;
                    bestMask = mask;
                    bestModules = candidate;
                }
            }

            bestModules ??= modules;
            const int quiet = 4;
            int totalModules = n + (quiet * 2);

            var sb = new StringBuilder();
            sb.Append($"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {totalModules} {totalModules}\" width=\"{pixelSize}\" height=\"{pixelSize}\" shape-rendering=\"crispEdges\" role=\"img\" aria-label=\"Authenticator QR Code\">");
            sb.Append($"<rect width=\"{totalModules}\" height=\"{totalModules}\" fill=\"#FFFFFF\"/>");
            sb.Append("<path fill=\"#0F172A\" d=\"");

            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    if (bestModules[y, x])
                    {
                        sb.Append($"M{x + quiet},{y + quiet}h1v1h-1z");
                    }
                }
            }

            sb.Append("\"/></svg>");
            return sb.ToString();
        }

        private static VersionSpec SelectVersion(int byteLength)
        {
            foreach (var spec in Specs)
            {
                int headerBits = spec.Version <= 9 ? 12 : 20; // 4 mode + 8/16 char count
                int requiredBits = headerBits + (byteLength * 8);
                if (requiredBits <= spec.DataCodewords * 8)
                {
                    return spec;
                }
            }
            throw new InvalidOperationException("QR payload exceeds Version 10 capacity.");
        }

        private static byte[] BuildFinalCodewords(byte[] data, VersionSpec spec)
        {
            var bits = new List<bool>(spec.DataCodewords * 8);
            void AppendBits(int value, int count)
            {
                for (int i = count - 1; i >= 0; i--)
                {
                    bits.Add(((value >> i) & 1) != 0);
                }
            }

            // Byte mode = 0100
            AppendBits(0b0100, 4);
            AppendBits(data.Length, spec.Version <= 9 ? 8 : 16);
            foreach (byte b in data)
            {
                AppendBits(b, 8);
            }

            int capacityBits = spec.DataCodewords * 8;
            int terminator = Math.Min(4, capacityBits - bits.Count);
            AppendBits(0, terminator);

            while (bits.Count % 8 != 0)
            {
                bits.Add(false);
            }

            bool toggle = true;
            while (bits.Count < capacityBits)
            {
                AppendBits(toggle ? 0xEC : 0x11, 8);
                toggle = !toggle;
            }

            byte[] dataCodewords = new byte[spec.DataCodewords];
            for (int i = 0; i < dataCodewords.Length; i++)
            {
                byte val = 0;
                for (int b = 0; b < 8; b++)
                {
                    if (bits[(i * 8) + b]) val |= (byte)(1 << (7 - b));
                }
                dataCodewords[i] = val;
            }

            // Split into RS blocks and compute ECC
            var dataBlocks = new List<byte[]>();
            var eccBlocks = new List<byte[]>();
            byte[] genPoly = ComputeReedSolomonDivisor(spec.EccPerBlock);

            int offset = 0;
            for (int i = 0; i < spec.Group1Blocks; i++)
            {
                byte[] block = new byte[spec.Group1Data];
                Array.Copy(dataCodewords, offset, block, 0, spec.Group1Data);
                offset += spec.Group1Data;
                dataBlocks.Add(block);
                eccBlocks.Add(ComputeReedSolomonRemainder(block, genPoly));
            }
            for (int i = 0; i < spec.Group2Blocks; i++)
            {
                byte[] block = new byte[spec.Group2Data];
                Array.Copy(dataCodewords, offset, block, 0, spec.Group2Data);
                offset += spec.Group2Data;
                dataBlocks.Add(block);
                eccBlocks.Add(ComputeReedSolomonRemainder(block, genPoly));
            }

            var result = new List<byte>();
            int maxDataLen = Math.Max(spec.Group1Data, spec.Group2Data);
            for (int i = 0; i < maxDataLen; i++)
            {
                foreach (var block in dataBlocks)
                {
                    if (i < block.Length) result.Add(block[i]);
                }
            }
            for (int i = 0; i < spec.EccPerBlock; i++)
            {
                foreach (var ecc in eccBlocks)
                {
                    result.Add(ecc[i]);
                }
            }

            return result.ToArray();
        }

        private static byte GfMultiply(byte x, byte y)
        {
            if (x == 0 || y == 0) return 0;
            return GfExp[GfLog[x] + GfLog[y]];
        }

        private static byte[] ComputeReedSolomonDivisor(int degree)
        {
            byte[] result = new byte[degree];
            result[degree - 1] = 1;
            byte root = 1;

            for (int i = 0; i < degree; i++)
            {
                for (int j = 0; j < degree; j++)
                {
                    result[j] = GfMultiply(result[j], root);
                    if (j + 1 < degree)
                    {
                        result[j] ^= result[j + 1];
                    }
                }
                root = GfMultiply(root, 0x02);
            }
            return result;
        }

        private static byte[] ComputeReedSolomonRemainder(byte[] data, byte[] divisor)
        {
            int degree = divisor.Length;
            byte[] result = new byte[degree];
            foreach (byte b in data)
            {
                byte factor = (byte)(b ^ result[0]);
                Array.Copy(result, 1, result, 0, degree - 1);
                result[degree - 1] = 0;
                for (int i = 0; i < degree; i++)
                {
                    result[i] ^= GfMultiply(divisor[i], factor);
                }
            }
            return result;
        }

        private static void DrawFunctionPatterns(VersionSpec spec, bool[,] modules, bool[,] isFunction)
        {
            int n = spec.Size;

            // Timing patterns
            for (int i = 0; i < n; i++)
            {
                bool dark = i % 2 == 0;
                SetFunc(modules, isFunction, 6, i, dark);
                SetFunc(modules, isFunction, i, 6, dark);
            }

            // 3 Finder patterns + separators
            DrawFinder(modules, isFunction, 0, 0);
            DrawFinder(modules, isFunction, n - 7, 0);
            DrawFinder(modules, isFunction, 0, n - 7);

            // Alignment patterns
            var centers = spec.AlignmentCenters;
            for (int i = 0; i < centers.Length; i++)
            {
                for (int j = 0; j < centers.Length; j++)
                {
                    if ((i == 0 && j == 0) ||
                        (i == 0 && j == centers.Length - 1) ||
                        (i == centers.Length - 1 && j == 0))
                    {
                        continue;
                    }
                    DrawAlignment(modules, isFunction, centers[i], centers[j]);
                }
            }

            // Reserve format info modules
            for (int i = 0; i < 9; i++)
            {
                if (i != 6)
                {
                    SetFunc(modules, isFunction, 8, i, false);
                    SetFunc(modules, isFunction, i, 8, false);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                SetFunc(modules, isFunction, 8, n - 1 - i, false);
                SetFunc(modules, isFunction, n - 1 - i, 8, false);
            }
            // Dark module
            SetFunc(modules, isFunction, n - 8, 8, true);

            // Reserve version info modules for version >= 7
            if (spec.Version >= 7)
            {
                for (int y = 0; y < 6; y++)
                {
                    for (int x = 0; x < 3; x++)
                    {
                        SetFunc(modules, isFunction, y, n - 11 + x, false);
                        SetFunc(modules, isFunction, n - 11 + x, y, false);
                    }
                }
            }
        }

        private static void DrawFinder(bool[,] modules, bool[,] isFunction, int topY, int leftX)
        {
            int n = modules.GetLength(0);
            for (int dy = -1; dy <= 7; dy++)
            {
                for (int dx = -1; dx <= 7; dx++)
                {
                    int y = topY + dy;
                    int x = leftX + dx;
                    if (y < 0 || y >= n || x < 0 || x >= n) continue;

                    int dist = Math.Max(Math.Abs(dy - 3), Math.Abs(dx - 3));
                    bool dark = dist != 2 && dist != 4;
                    SetFunc(modules, isFunction, y, x, dark);
                }
            }
        }

        private static void DrawAlignment(bool[,] modules, bool[,] isFunction, int centerY, int centerX)
        {
            for (int dy = -2; dy <= 2; dy++)
            {
                for (int dx = -2; dx <= 2; dx++)
                {
                    int dist = Math.Max(Math.Abs(dy), Math.Abs(dx));
                    SetFunc(modules, isFunction, centerY + dy, centerX + dx, dist != 1);
                }
            }
        }

        private static void SetFunc(bool[,] modules, bool[,] isFunction, int y, int x, bool dark)
        {
            modules[y, x] = dark;
            isFunction[y, x] = true;
        }

        private static void PlaceCodewords(byte[] codewords, bool[,] modules, bool[,] isFunction)
        {
            int n = modules.GetLength(0);
            int bitIndex = 0;
            int totalBits = codewords.Length * 8;

            for (int right = n - 1; right >= 1; right -= 2)
            {
                if (right == 6) right = 5;
                for (int vert = 0; vert < n; vert++)
                {
                    bool upward = ((right + 1) & 2) == 0;
                    int y = upward ? n - 1 - vert : vert;
                    for (int j = 0; j < 2; j++)
                    {
                        int x = right - j;
                        if (!isFunction[y, x])
                        {
                            bool bit = false;
                            if (bitIndex < totalBits)
                            {
                                bit = ((codewords[bitIndex >> 3] >> (7 - (bitIndex & 7))) & 1) != 0;
                                bitIndex++;
                            }
                            modules[y, x] = bit;
                        }
                    }
                }
            }
        }

        private static void ApplyMask(bool[,] modules, bool[,] isFunction, int mask)
        {
            int n = modules.GetLength(0);
            for (int y = 0; y < n; y++)
            {
                for (int x = 0; x < n; x++)
                {
                    if (isFunction[y, x]) continue;
                    bool invert = mask switch
                    {
                        0 => (y + x) % 2 == 0,
                        1 => y % 2 == 0,
                        2 => x % 3 == 0,
                        3 => (y + x) % 3 == 0,
                        4 => (y / 2 + x / 3) % 2 == 0,
                        5 => ((y * x) % 2) + ((y * x) % 3) == 0,
                        6 => (((y * x) % 2) + ((y * x) % 3)) % 2 == 0,
                        7 => (((y + x) % 2) + ((y * x) % 3)) % 2 == 0,
                        _ => false
                    };
                    if (invert) modules[y, x] = !modules[y, x];
                }
            }
        }

        private static void DrawFormatInfo(bool[,] modules, int mask)
        {
            int n = modules.GetLength(0);
            // EC Level L = 01
            int data = (0b01 << 3) | mask;
            int rem = data;
            for (int i = 0; i < 10; i++)
            {
                rem = (rem << 1) ^ (((rem >> 9) & 1) * 0x537);
            }
            int bits = ((data << 10) | rem) ^ 0x5412;

            for (int i = 0; i <= 5; i++) modules[8, i] = ((bits >> i) & 1) != 0;
            modules[8, 7] = ((bits >> 6) & 1) != 0;
            modules[8, 8] = ((bits >> 7) & 1) != 0;
            modules[7, 8] = ((bits >> 8) & 1) != 0;
            for (int i = 9; i < 15; i++) modules[14 - i, 8] = ((bits >> i) & 1) != 0;

            for (int i = 0; i < 8; i++) modules[8, n - 1 - i] = ((bits >> i) & 1) != 0;
            for (int i = 8; i < 15; i++) modules[n - 15 + i, 8] = ((bits >> i) & 1) != 0;
        }

        private static void DrawVersionInfo(bool[,] modules, int version)
        {
            int n = modules.GetLength(0);
            int rem = version;
            for (int i = 0; i < 12; i++)
            {
                rem = (rem << 1) ^ (((rem >> 11) & 1) * 0x1F25);
            }
            int bits = (version << 12) | rem;

            for (int i = 0; i < 18; i++)
            {
                bool bit = ((bits >> i) & 1) != 0;
                int a = n - 11 + (i % 3);
                int b = i / 3;
                modules[b, a] = bit;
                modules[a, b] = bit;
            }
        }

        private static int CalculatePenalty(bool[,] modules)
        {
            int n = modules.GetLength(0);
            int penalty = 0;

            // Rule 1: runs of 5+ same color
            for (int y = 0; y < n; y++)
            {
                int runX = 1, runY = 1;
                for (int x = 1; x < n; x++)
                {
                    if (modules[y, x] == modules[y, x - 1]) runX++;
                    else
                    {
                        if (runX >= 5) penalty += 3 + (runX - 5);
                        runX = 1;
                    }
                    if (modules[x, y] == modules[x - 1, y]) runY++;
                    else
                    {
                        if (runY >= 5) penalty += 3 + (runY - 5);
                        runY = 1;
                    }
                }
                if (runX >= 5) penalty += 3 + (runX - 5);
                if (runY >= 5) penalty += 3 + (runY - 5);
            }

            // Rule 2: 2x2 blocks
            for (int y = 0; y < n - 1; y++)
            {
                for (int x = 0; x < n - 1; x++)
                {
                    bool c = modules[y, x];
                    if (c == modules[y, x + 1] && c == modules[y + 1, x] && c == modules[y + 1, x + 1])
                    {
                        penalty += 3;
                    }
                }
            }

            return penalty;
        }
    }
}
