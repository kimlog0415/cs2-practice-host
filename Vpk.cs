using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CS2PracticeHost
{
    /// <summary>vpk 목차의 한 칸 — 파일 하나가 어느 조각 어디에 있는지.</summary>
    internal struct VpkEntry
    {
        public string Ext, Dir, Name;
        public ushort Archive;
        public uint Offset, Length;
        public byte[] Preload;
        public long TreeEnd;
    }

    /// <summary>
    /// 게임 데이터 묶음(vpk)의 목차 읽기 한곳. 같은 목차 읽기가 세 벌(맵 그림·맵 이름 번역·창작마당 맵 이름) 있었고,
    /// 번역 파일은 한국어·영어를 따로 읽느라 수 MB 목차를 두 번 훑었다(2026-11-30 코드 점검).
    /// 목차는 확장자 → 경로 → 파일 이름 세 겹이고 각 겹이 빈 문자열로 끝난다. 판 1·2 둘 다 읽는다.
    /// </summary>
    internal static class Vpk
    {
        private const uint Signature = 0x55AA1234;

        /// <summary>파일이 목차 파일 안(목차 뒤)에 있다는 조각 번호.</summary>
        private const ushort InTree = 0x7FFF;

        /// <summary>
        /// 목차를 한 번 훑으며 <paramref name="want"/>(확장자, 경로, 이름)가 참인 칸을 모은다.
        /// vpk가 아니거나 모르는 판이면 빈 목록. 읽다 끊기면 IOException.
        /// </summary>
        public static List<VpkEntry> Find(string vpk, Func<string, string, string, bool> want)
        {
            var found = new List<VpkEntry>();
            using (var r = new BinaryReader(new BufferedStream(File.OpenRead(vpk), 1 << 16)))
            {
                if (r.ReadUInt32() != Signature) return found;
                uint version = r.ReadUInt32();
                uint treeSize = r.ReadUInt32();
                long treeEnd;
                if (version == 2) { r.ReadBytes(16); treeEnd = 28 + treeSize; }   // 판 2는 머리에 크기 넷이 더 있다
                else if (version == 1) treeEnd = 12 + treeSize;
                else return found;

                var buffer = new List<byte>(64);
                string ext;
                while ((ext = Text(r, buffer)).Length > 0)
                {
                    string dir;
                    while ((dir = Text(r, buffer)).Length > 0)
                    {
                        string name;
                        while ((name = Text(r, buffer)).Length > 0)
                        {
                            r.ReadUInt32();                                  // CRC
                            ushort preload = r.ReadUInt16();
                            var e = new VpkEntry
                            {
                                Ext = ext, Dir = dir, Name = name, TreeEnd = treeEnd,
                                Archive = r.ReadUInt16(), Offset = r.ReadUInt32(), Length = r.ReadUInt32(),
                            };
                            r.ReadUInt16();                                  // 끝 표시
                            e.Preload = r.ReadBytes(preload);
                            if (want(ext, dir, name)) found.Add(e);
                        }
                    }
                }
            }
            return found;
        }

        /// <summary>한 칸의 내용. 목차 파일 안에 있거나 `이름_<번호>.vpk` 조각에 있다.</summary>
        public static byte[] Read(string vpk, VpkEntry e)
        {
            string file = e.Archive == InTree ? vpk : vpk.Replace("_dir.vpk", "_" + e.Archive.ToString("000") + ".vpk");
            long at = e.Archive == InTree ? e.TreeEnd + e.Offset : e.Offset;
            var data = new byte[e.Preload.Length + e.Length];
            Buffer.BlockCopy(e.Preload, 0, data, 0, e.Preload.Length);
            using (var f = File.OpenRead(file))
            {
                f.Seek(at, SeekOrigin.Begin);
                int read = 0;
                while (read < e.Length)
                {
                    int n = f.Read(data, e.Preload.Length + read, (int)e.Length - read);
                    if (n <= 0) throw new EndOfStreamException();
                    read += n;
                }
            }
            return data;
        }

        /// <summary>
        /// 글 파일 여럿을 목차 한 번으로 꺼낸다(`resource/csgo_koreana.txt` 꼴 경로). 없는 것은 결과에 안 든다.
        /// </summary>
        public static Dictionary<string, string> ReadTexts(string vpk, params string[] paths)
        {
            var wanted = new Dictionary<string, string>(StringComparer.Ordinal);   // "ext|dir|name" → 경로
            foreach (string path in paths)
            {
                string dir = (Path.GetDirectoryName(path) ?? "").Replace('\\', '/');
                wanted[Path.GetExtension(path).TrimStart('.') + "|" + dir + "|" + Path.GetFileNameWithoutExtension(path)] = path;
            }

            var texts = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (VpkEntry e in Find(vpk, (x, d, n) => wanted.ContainsKey(x + "|" + d + "|" + n)))
                texts[wanted[e.Ext + "|" + e.Dir + "|" + e.Name]] = Decode(Read(vpk, e));
            return texts;
        }

        /// <summary>번역 파일은 UTF-8이거나 UTF-16(BOM 붙음)이다.</summary>
        private static string Decode(byte[] data)
        {
            if (data.Length >= 2 && data[0] == 0xFF && data[1] == 0xFE) return Encoding.Unicode.GetString(data, 2, data.Length - 2);
            return Encoding.UTF8.GetString(data);
        }

        private static string Text(BinaryReader r, List<byte> buffer)
        {
            buffer.Clear();
            byte b;
            while ((b = r.ReadByte()) != 0) buffer.Add(b);
            return buffer.Count == 0 ? "" : Encoding.UTF8.GetString(buffer.ToArray());
        }
    }
}
