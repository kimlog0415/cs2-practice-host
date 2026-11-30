using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace CS2PracticeHost
{
    /// <summary>
    /// 게임 그림 파일(`.vtex_c`)을 Bitmap으로 푼다. 맵 그림 보기에 쓴다 — 메뉴용 큰 그림과 미니맵.
    /// - 메뉴용 그림은 안에 PNG가 통째로 들어 있어 그것만 잘라 읽는다
    /// - 미니맵은 GPU용 압축 그림이다. 기본 맵은 BGRA·DXT5, 창작마당 맵은 대부분 BC7이고 RGBA도 있다.
    ///   큰 판은 LZ4로 한 번 더 눌러 담겨 있다(2026-11-30, 이 PC의 pak01과 창작마당 85개를 열어 봄)
    /// 모르는 형식이면 null — 그림 보기에서 그 칸만 빠진다.
    /// </summary>
    internal static class Textures
    {
        // 텍스처 형식 번호(게임 파일에 적힌 값)
        private const int Dxt1 = 1, Dxt5 = 2, Rgba8888 = 4, JpegRgba = 15, PngRgba = 16, JpegDxt5 = 17, PngDxt5 = 18,
                          Bc7 = 20, Bgra8888 = 28;

        // 덧붙은 정보의 종류 — 압축된 판 크기 목록
        private const uint CompressedMipSize = 4;

        /// <summary>그림 크기가 이보다 크면 안 푼다. 미니맵은 2048이 가장 크다 — 엉뚱한 값에 수백 MB를 잡지 않게.</summary>
        private const int MaxSide = 4096;

        public static Bitmap Decode(byte[] vtex)
        {
            try { return DecodeOrThrow(vtex); }
            catch (Exception) { return null; }   // 깨졌거나 형식이 바뀐 파일 — 그 그림만 안 보인다
        }

        private static Bitmap DecodeOrThrow(byte[] v)
        {
            int dataStart = (int)U32(v, 0);
            uint blockOffset = U32(v, 8), blockCount = U32(v, 12);
            int info = -1;
            for (int i = 0; i < blockCount; i++)
            {
                int p = 8 + (int)blockOffset + i * 12;
                if (v[p] == 'D' && v[p + 1] == 'A' && v[p + 2] == 'T' && v[p + 3] == 'A') info = p + 4 + (int)U32(v, p + 4);
            }
            if (info < 0) return null;

            int width = U16(v, info + 20), height = U16(v, info + 22), depth = U16(v, info + 24);
            int format = v[info + 26], mips = Math.Max(1, (int)v[info + 27]);
            if (width == 0 || height == 0 || width > MaxSide || height > MaxSide || depth > 1) return null;

            if (format == PngRgba || format == PngDxt5 || format == JpegRgba || format == JpegDxt5)
                return FromEncoded(v, dataStart);

            int[] packed = PackedSizes(v, info + 32, mips);
            // 판은 작은 것부터 큰 것 순으로 담겨 있다. 가장 큰 판(0번)이 맨 뒤다
            int at = dataStart;
            for (int level = mips - 1; level >= 1; level--) at += packed != null ? packed[level] : LevelSize(format, width, height, level);
            int plain = LevelSize(format, width, height, 0);
            if (plain <= 0) return null;

            byte[] top;
            if (packed != null && packed[0] != plain) top = Lz4(v, at, packed[0], plain);
            else
            {
                top = new byte[plain];
                Buffer.BlockCopy(v, at, top, 0, plain);
            }
            return ToBitmap(format, width, height, top);
        }

        /// <summary>압축해 담은 판 크기 목록(판 번호 순). 없으면 null — 그대로 담긴 것이다.</summary>
        private static int[] PackedSizes(byte[] v, int extraField, int mips)
        {
            int at = extraField + (int)U32(v, extraField);
            uint count = U32(v, extraField + 4);
            for (int i = 0; i < count; i++, at += 12)
            {
                if (U32(v, at) != CompressedMipSize) continue;
                int body = at + 4 + (int)U32(v, at + 4);
                if (U32(v, body) == 0) return null;               // 압축 안 함 표시
                int list = body + 4 + (int)U32(v, body + 4);
                int n = (int)U32(v, body + 8);
                if (n != mips) return null;
                var sizes = new int[n];
                for (int k = 0; k < n; k++) sizes[k] = (int)U32(v, list + k * 4);
                return sizes;
            }
            return null;
        }

        private static int LevelSize(int format, int width, int height, int level)
        {
            int w = Math.Max(1, width >> level), h = Math.Max(1, height >> level);
            int blocks = ((w + 3) / 4) * ((h + 3) / 4);
            switch (format)
            {
                case Dxt1: return blocks * 8;
                case Dxt5:
                case Bc7: return blocks * 16;
                case Rgba8888:
                case Bgra8888: return w * h * 4;
                default: return -1;
            }
        }

        /// <summary>
        /// PNG·JPEG 바이트를 Bitmap으로. 스트림과 떨어진 사본을 돌려준다 — `Image.FromStream`이 낳은 그림은
        /// 스트림을 닫으면 못 쓴다. <paramref name="bytes"/>가 null이면 null, 깨졌으면 던진다.
        /// </summary>
        public static Bitmap FromEncoded(byte[] bytes, int offset = 0)
        {
            if (bytes == null) return null;
            using (var stream = new MemoryStream(bytes, offset, bytes.Length - offset))
            using (var read = Image.FromStream(stream))
                return new Bitmap(read);
        }

        /// <summary>풀린 화소(형식마다 다르다)를 BGRA로 맞춰 Bitmap에 넣는다.</summary>
        private static Bitmap ToBitmap(int format, int width, int height, byte[] data)
        {
            var bgra = new byte[width * height * 4];
            switch (format)
            {
                case Bgra8888: Buffer.BlockCopy(data, 0, bgra, 0, bgra.Length); break;
                case Rgba8888:
                    for (int i = 0; i < bgra.Length; i += 4)
                    {
                        bgra[i] = data[i + 2]; bgra[i + 1] = data[i + 1]; bgra[i + 2] = data[i]; bgra[i + 3] = data[i + 3];
                    }
                    break;
                case Dxt1: Blocks(data, 8, width, height, bgra, Bc1Block); break;
                case Dxt5: Blocks(data, 16, width, height, bgra, Bc3Block); break;
                case Bc7: Blocks(data, 16, width, height, bgra, Bc7Block); break;
                default: return null;
            }

            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            BitmapData locked = bitmap.LockBits(new Rectangle(0, 0, width, height), ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try
            {
                for (int y = 0; y < height; y++)
                    Marshal.Copy(bgra, y * width * 4, locked.Scan0 + y * locked.Stride, width * 4);
            }
            finally { bitmap.UnlockBits(locked); }
            return bitmap;
        }

        /// <summary>4×4 덩어리를 하나씩 풀어 제자리에 놓는다. 덩어리 풀기는 RGBA 64바이트를 채운다.</summary>
        private static void Blocks(byte[] data, int blockBytes, int width, int height, byte[] bgra,
                                   Action<byte[], int, byte[]> decode)
        {
            int across = (width + 3) / 4, down = (height + 3) / 4;
            var rgba = new byte[64];
            for (int by = 0; by < down; by++)
                for (int bx = 0; bx < across; bx++)
                {
                    decode(data, (by * across + bx) * blockBytes, rgba);
                    for (int py = 0; py < 4; py++)
                    {
                        int y = by * 4 + py;
                        if (y >= height) break;
                        for (int px = 0; px < 4; px++)
                        {
                            int x = bx * 4 + px;
                            if (x >= width) break;
                            int s = (py * 4 + px) * 4, d = (y * width + x) * 4;
                            bgra[d] = rgba[s + 2]; bgra[d + 1] = rgba[s + 1]; bgra[d + 2] = rgba[s]; bgra[d + 3] = rgba[s + 3];
                        }
                    }
                }
        }

        // ---- LZ4(덩어리 꼴) ----

        private static byte[] Lz4(byte[] src, int at, int length, int outLength)
        {
            var dst = new byte[outLength];
            int s = at, end = at + length, d = 0;
            while (s < end)
            {
                int token = src[s++];
                int literal = token >> 4;
                if (literal == 15) { int b; do { b = src[s++]; literal += b; } while (b == 255); }
                if (d + literal > outLength || s + literal > end) throw new InvalidDataException();
                Buffer.BlockCopy(src, s, dst, d, literal);
                s += literal;
                d += literal;
                if (s >= end) break;   // 마지막 덩어리는 글자만 있다

                int back = src[s] | src[s + 1] << 8;
                s += 2;
                int match = token & 15;
                if (match == 15) { int b; do { b = src[s++]; match += b; } while (b == 255); }
                match += 4;
                int from = d - back;
                if (back == 0 || from < 0 || d + match > outLength) throw new InvalidDataException();
                for (int i = 0; i < match; i++) dst[d++] = dst[from++];   // 겹쳐도 되게 한 바이트씩
            }
            if (d != outLength) throw new InvalidDataException();
            return dst;
        }

        // ---- BC1(DXT1)·BC3(DXT5) ----

        private static void Bc1Block(byte[] b, int at, byte[] rgba) { ColorBlock(b, at, rgba, true); }

        private static void Bc3Block(byte[] b, int at, byte[] rgba)
        {
            ColorBlock(b, at + 8, rgba, false);
            int a0 = b[at], a1 = b[at + 1];
            var alpha = new int[8];
            alpha[0] = a0; alpha[1] = a1;
            if (a0 > a1) for (int i = 1; i < 7; i++) alpha[i + 1] = ((7 - i) * a0 + i * a1) / 7;
            else
            {
                for (int i = 1; i < 5; i++) alpha[i + 1] = ((5 - i) * a0 + i * a1) / 5;
                alpha[6] = 0; alpha[7] = 255;
            }
            ulong bits = 0;
            for (int i = 0; i < 6; i++) bits |= (ulong)b[at + 2 + i] << (8 * i);
            for (int i = 0; i < 16; i++) rgba[i * 4 + 3] = (byte)alpha[(int)(bits >> (3 * i)) & 7];
        }

        /// <summary>색 덩어리 8바이트. DXT1만 두 끝 색 순서로 「셋 + 투명」 꼴이 된다.</summary>
        private static void ColorBlock(byte[] b, int at, byte[] rgba, bool canBeTransparent)
        {
            int c0 = b[at] | b[at + 1] << 8, c1 = b[at + 2] | b[at + 3] << 8;
            var r = new int[4]; var g = new int[4]; var bl = new int[4]; var a = new int[] { 255, 255, 255, 255 };
            Rgb565(c0, out r[0], out g[0], out bl[0]);
            Rgb565(c1, out r[1], out g[1], out bl[1]);
            if (c0 > c1 || !canBeTransparent)
            {
                r[2] = (2 * r[0] + r[1]) / 3; g[2] = (2 * g[0] + g[1]) / 3; bl[2] = (2 * bl[0] + bl[1]) / 3;
                r[3] = (r[0] + 2 * r[1]) / 3; g[3] = (g[0] + 2 * g[1]) / 3; bl[3] = (bl[0] + 2 * bl[1]) / 3;
            }
            else
            {
                r[2] = (r[0] + r[1]) / 2; g[2] = (g[0] + g[1]) / 2; bl[2] = (bl[0] + bl[1]) / 2;
                r[3] = g[3] = bl[3] = 0; a[3] = 0;
            }
            uint idx = U32(b, at + 4);
            for (int i = 0; i < 16; i++)
            {
                int k = (int)(idx >> (2 * i)) & 3;
                rgba[i * 4] = (byte)r[k]; rgba[i * 4 + 1] = (byte)g[k]; rgba[i * 4 + 2] = (byte)bl[k]; rgba[i * 4 + 3] = (byte)a[k];
            }
        }

        private static void Rgb565(int c, out int r, out int g, out int b)
        {
            r = (c >> 11) & 31; g = (c >> 5) & 63; b = c & 31;
            r = (r << 3) | (r >> 2); g = (g << 2) | (g >> 4); b = (b << 3) | (b >> 2);
        }

        // ---- BC7 ----

        // 모드별: 묶음 수, 분할 비트, 회전 비트, 색인 고르기 비트, 색 비트, 알파 비트, 끝점 p비트, 묶음 p비트, 색인 비트, 둘째 색인 비트
        private static readonly int[,] Bc7Modes =
        {
            { 3, 4, 0, 0, 4, 0, 1, 0, 3, 0 },
            { 2, 6, 0, 0, 6, 0, 0, 1, 3, 0 },
            { 3, 6, 0, 0, 5, 0, 0, 0, 2, 0 },
            { 2, 6, 0, 0, 7, 0, 1, 0, 2, 0 },
            { 1, 0, 2, 1, 5, 6, 0, 0, 2, 3 },
            { 1, 0, 2, 0, 7, 8, 0, 0, 2, 2 },
            { 1, 0, 0, 0, 7, 7, 1, 0, 4, 0 },
            { 2, 6, 0, 0, 5, 5, 1, 0, 2, 0 },
        };

        private static readonly int[] Weights2 = { 0, 21, 43, 64 };
        private static readonly int[] Weights3 = { 0, 9, 18, 27, 37, 46, 55, 64 };
        private static readonly int[] Weights4 = { 0, 4, 9, 13, 17, 21, 26, 30, 34, 38, 43, 47, 51, 55, 60, 64 };

        /// <summary>두 묶음 분할 64가지. 비트 i가 칸 i(4×4, 왼쪽 위부터 가로로)의 묶음 번호다.</summary>
        private static readonly ushort[] Partitions2 =
        {
            0xCCCC, 0x8888, 0xEEEE, 0xECC8, 0xC880, 0xFEEC, 0xFEC8, 0xEC80,
            0xC800, 0xFFEC, 0xFE80, 0xE800, 0xFFE8, 0xFF00, 0xFFF0, 0xF000,
            0xF710, 0x008E, 0x7100, 0x08CE, 0x008C, 0x7310, 0x3100, 0x8CCE,
            0x088C, 0x3110, 0x6666, 0x366C, 0x17E8, 0x0FF0, 0x718E, 0x399C,
            0xAAAA, 0xF0F0, 0x5A5A, 0x33CC, 0x3C3C, 0x55AA, 0x9696, 0xA55A,
            0x73CE, 0x13C8, 0x324C, 0x3BDC, 0x6996, 0xC33C, 0x9966, 0x0660,
            0x0272, 0x04E4, 0x4E40, 0x2720, 0xC936, 0x936C, 0x39C6, 0x639C,
            0x9336, 0x9CC6, 0x817E, 0xE718, 0xCCF0, 0x0FCC, 0x7744, 0xEE22,
        };

        /// <summary>세 묶음 분할 64가지. 칸 i의 묶음 번호가 비트 2i·2i+1에 있다.</summary>
        private static readonly uint[] Partitions3 =
        {
            0xAA685050, 0x6A5A5040, 0x5A5A4200, 0x5450A0A8, 0xA5A50000, 0xA0A05050, 0x5555A0A0, 0x5A5A5050,
            0xAA550000, 0xAA555500, 0xAAAA5500, 0x90909090, 0x94949494, 0xA4A4A4A4, 0xA9A59450, 0x2A0A4250,
            0xA5945040, 0x0A425054, 0xA5A5A500, 0x55A0A0A0, 0xA8A85454, 0x6A6A4040, 0xA4A45000, 0x1A1A0500,
            0x0050A4A4, 0xAAA59090, 0x14696914, 0x69691400, 0xA08585A0, 0xAA821414, 0x50A4A450, 0x6A5A0200,
            0xA9A58000, 0x5090A0A8, 0xA8A09050, 0x24242424, 0x00AA5500, 0x24924924, 0x24499224, 0x50A50A50,
            0x500AA550, 0xAAAA4444, 0x66660000, 0xA5A0A5A0, 0x50A050A0, 0x69286928, 0x44AAAA44, 0x66666600,
            0xAA444444, 0x54A854A8, 0x95809580, 0x96969600, 0xA85454A8, 0x80959580, 0xAA141414, 0x96960000,
            0xAAAA1414, 0xA05050A0, 0xA0A5A5A0, 0x96000000, 0x40804080, 0xA9A8A9A8, 0xAAAAAA44, 0x2A4A5254,
        };

        private static readonly int[] Anchor2 =
        {
            15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15,
            15, 2, 8, 2, 2, 8, 8, 15, 2, 8, 2, 2, 8, 8, 2, 2,
            15, 15, 6, 8, 2, 8, 15, 15, 2, 8, 2, 2, 2, 15, 15, 6,
            6, 2, 6, 8, 15, 15, 2, 2, 15, 15, 15, 15, 15, 2, 2, 15,
        };

        private static readonly int[] Anchor3Second =
        {
            3, 3, 15, 15, 8, 3, 15, 15, 8, 8, 6, 6, 6, 5, 3, 3,
            3, 3, 8, 15, 3, 3, 6, 10, 5, 8, 8, 6, 8, 5, 15, 15,
            8, 15, 3, 5, 6, 10, 8, 15, 15, 3, 15, 5, 15, 15, 15, 15,
            3, 15, 5, 5, 5, 8, 5, 10, 5, 10, 8, 13, 15, 12, 3, 3,
        };

        private static readonly int[] Anchor3Third =
        {
            15, 8, 8, 3, 15, 15, 3, 8, 15, 15, 15, 15, 15, 15, 15, 8,
            15, 8, 15, 3, 15, 8, 15, 8, 3, 15, 6, 10, 15, 15, 10, 8,
            15, 3, 15, 10, 10, 8, 9, 10, 6, 15, 8, 15, 3, 6, 6, 8,
            15, 3, 15, 15, 15, 15, 15, 15, 15, 15, 15, 15, 3, 15, 15, 8,
        };

        /// <summary>128비트 덩어리를 낮은 비트부터 읽는다.</summary>
        private struct Bits
        {
            private ulong _low, _high;
            private int _at;

            public Bits(byte[] b, int at)
            {
                _low = BitConverter.ToUInt64(b, at);
                _high = BitConverter.ToUInt64(b, at + 8);
                _at = 0;
            }

            public int Take(int count)
            {
                int value = 0;
                for (int i = 0; i < count; i++, _at++)
                {
                    ulong word = _at < 64 ? _low >> _at : _high >> (_at - 64);
                    value |= (int)(word & 1) << i;
                }
                return value;
            }
        }

        private static void Bc7Block(byte[] b, int at, byte[] rgba)
        {
            int mode = 0;
            while (mode < 8 && (b[at] & (1 << mode)) == 0) mode++;
            if (mode == 8) { Array.Clear(rgba, 0, 64); return; }   // 규격 밖 덩어리는 투명

            int subsets = Bc7Modes[mode, 0], partitionBits = Bc7Modes[mode, 1], rotationBits = Bc7Modes[mode, 2];
            int selectorBits = Bc7Modes[mode, 3], colorBits = Bc7Modes[mode, 4], alphaBits = Bc7Modes[mode, 5];
            int endpointP = Bc7Modes[mode, 6], sharedP = Bc7Modes[mode, 7];
            int indexBits = Bc7Modes[mode, 8], index2Bits = Bc7Modes[mode, 9];

            var bits = new Bits(b, at);
            bits.Take(mode + 1);
            int partition = bits.Take(partitionBits);
            int rotation = bits.Take(rotationBits);
            int selector = bits.Take(selectorBits);

            int ends = subsets * 2;
            var ep = new int[ends, 4];
            for (int c = 0; c < 3; c++)
                for (int e = 0; e < ends; e++) ep[e, c] = bits.Take(colorBits);
            for (int e = 0; e < ends; e++) ep[e, 3] = alphaBits > 0 ? bits.Take(alphaBits) : 255;

            int colorPrecision = colorBits, alphaPrecision = alphaBits;
            if (endpointP != 0 || sharedP != 0)
            {
                var p = new int[ends];
                if (endpointP != 0) for (int e = 0; e < ends; e++) p[e] = bits.Take(1);
                else for (int s = 0; s < subsets; s++) { int shared = bits.Take(1); p[s * 2] = p[s * 2 + 1] = shared; }
                for (int e = 0; e < ends; e++)
                {
                    for (int c = 0; c < 3; c++) ep[e, c] = ep[e, c] << 1 | p[e];
                    if (alphaBits > 0) ep[e, 3] = ep[e, 3] << 1 | p[e];
                }
                colorPrecision++;
                if (alphaBits > 0) alphaPrecision++;
            }
            for (int e = 0; e < ends; e++)
            {
                for (int c = 0; c < 3; c++) ep[e, c] = Expand(ep[e, c], colorPrecision);
                if (alphaBits > 0) ep[e, 3] = Expand(ep[e, 3], alphaPrecision);
            }

            var subsetOf = new int[16];
            var anchors = new[] { 0, 0, 0 };
            if (subsets == 2)
            {
                int row = Partitions2[partition];
                for (int i = 0; i < 16; i++) subsetOf[i] = (row >> i) & 1;
                anchors[1] = Anchor2[partition];
            }
            else if (subsets == 3)
            {
                uint row = Partitions3[partition];
                for (int i = 0; i < 16; i++) subsetOf[i] = (int)(row >> (2 * i)) & 3;
                anchors[1] = Anchor3Second[partition];
                anchors[2] = Anchor3Third[partition];
            }

            var index = new int[16];
            for (int i = 0; i < 16; i++)
            {
                bool anchor = i == anchors[subsetOf[i]];
                index[i] = bits.Take(anchor ? indexBits - 1 : indexBits);
            }
            var index2 = new int[16];
            if (index2Bits > 0)
                for (int i = 0; i < 16; i++) index2[i] = bits.Take(i == 0 ? index2Bits - 1 : index2Bits);

            for (int i = 0; i < 16; i++)
            {
                int s = subsetOf[i];
                int e0 = s * 2, e1 = s * 2 + 1;
                int colorIndex = index[i], alphaIndex = index[i];
                int colorIndexBits = indexBits, alphaIndexBits = indexBits;
                if (index2Bits > 0)
                {
                    // 모드 4·5 — 색과 알파가 색인을 따로 쓴다. 모드 4는 어느 쪽이 둘째 색인을 쓸지 고른다
                    if (selector == 0) { alphaIndex = index2[i]; alphaIndexBits = index2Bits; }
                    else { colorIndex = index2[i]; colorIndexBits = index2Bits; }
                }
                int cw = Weight(colorIndexBits, colorIndex), aw = Weight(alphaIndexBits, alphaIndex);
                int r = Mix(ep[e0, 0], ep[e1, 0], cw), g = Mix(ep[e0, 1], ep[e1, 1], cw), bl = Mix(ep[e0, 2], ep[e1, 2], cw);
                int a = Mix(ep[e0, 3], ep[e1, 3], aw);
                switch (rotation)
                {
                    case 1: { int t = a; a = r; r = t; break; }
                    case 2: { int t = a; a = g; g = t; break; }
                    case 3: { int t = a; a = bl; bl = t; break; }
                }
                rgba[i * 4] = (byte)r; rgba[i * 4 + 1] = (byte)g; rgba[i * 4 + 2] = (byte)bl; rgba[i * 4 + 3] = (byte)a;
            }
        }

        private static int Expand(int value, int precision)
        {
            value <<= 8 - precision;
            return value | value >> precision;
        }

        private static int Weight(int bits, int index)
        {
            return bits == 2 ? Weights2[index] : bits == 3 ? Weights3[index] : Weights4[index];
        }

        private static int Mix(int e0, int e1, int weight) { return ((64 - weight) * e0 + weight * e1 + 32) >> 6; }

        private static uint U32(byte[] b, int at) { return BitConverter.ToUInt32(b, at); }
        private static int U16(byte[] b, int at) { return BitConverter.ToUInt16(b, at); }
    }
}
