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
    internal static partial class Textures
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

        private static uint U32(byte[] b, int at) { return BitConverter.ToUInt32(b, at); }
        private static int U16(byte[] b, int at) { return BitConverter.ToUInt16(b, at); }
    }
}
