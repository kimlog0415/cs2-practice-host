using System;

namespace CS2PracticeHost
{
    /// <summary>
    /// BC7 블록 풀기 — 창작마당 미니맵 대부분이 이 형식이다. 모드 0~7, 분할 표, 끝점·색인 섞기.
    /// 표·블록 풀기가 Textures.cs의 절반이라 따로 뗐다(2026-12-02 정리, 동작 그대로).
    /// 확인기 `pictures`의 BC7 모드 0~7 기준값이 덮는다.
    /// </summary>
    internal static partial class Textures
    {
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
    }
}
