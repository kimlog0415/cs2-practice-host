using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>
    /// 맵 그림 보기(2026-11-30). 게임 그림을 제대로 푸는지는 Pillow(파이썬 그림 라이브러리)가 푼 값과 맞춰 본다 —
    /// BC7 모드 여덟 가지와 DXT5 알파 두 꼴. 무엇을 보여 주는지는 가짜 pak01·가짜 구독 vpk로 본다.
    /// 실제 게임 파일 미니맵 열한 장(형식 넷)은 만들 때 Pillow와 화소 하나 안 틀리게 맞췄다(tests/README.md).
    /// </summary>
    internal static class PictureChecks
    {
        // Pillow 10.3이 DDS로 푼 값. 덩어리는 무작위 바이트에 모드 비트만 맞춘 것이다
        private const string Bc7Blocks = "852395f70e55e059fc4c17b9a9d6bca87ea3cdac2b4fe200a93419e6bea6d93cbcf5a1e7fd604312cfd69483929ff606283365c853332f10dbf7373358ca174230f3dfc6cfcd96b4d94f469021fd119fe0e1aa46728952d6f920480ae3bb5d0d40768d336ab52ee08226b8ab1ad66a3b8001b3fdf9ca10bac5667a9fa12543363776f155d3a232108449e2c1332e0dd3023c225d3e5c056ee145eb06b247d03dec6ea0a773c26eaf74fc7fa35d7b6714487d8f4eac6cccac6b8e6252e56d90013092554ac97e8c8150177ad35bea872720c632769b5933084f53bb874f21459cc0bad2f5c4d1143037acee35e67d0f31801081ff753205fd2f3a0aa1917c32ef";
        private const string Bc7Rgba = "9575ebffc673f7ffae74f1ff187bceffa4c22bff9ab916ff309128ff65b32dffd608b5ffa241b2ff6d7cb0ff39b5adff989aecff64f2f6ff75d5f3ff989aecffcca2aebcdf8672dfd9bde79cdfa2aebcc3348a2eab2494a3ab247fa3bb2f7554d23a5b389e405a7cac3e5b6ac93b5b4361f341cb61f341cb7ddc6abf7941b279bf0d6dff6178dfff9575ebffa6a1b5ff9bd632ffc6e06affdbf393ff8acb31ff39b5adffa241b2ff6d7cb0ff6d7cb0ff87b7efff87b7efff90046eff64f2f6ffd98672dfcc8672dfdfa2aebcd96b39ffc334752ec3347f2ebb2f7554c3347f2e9e405a7c87435a9987435a998e425a909ac595b261f341cb7ddc6abfa04d8690cc2479ffc21170ff988a3effadadefff9bd632ffbbd656ffd0e97fff78bf2fffa63320ff394aceff821e75ffa63320ff64f2f6ff7a438dff7a438dff90046effbfbde79cb26b39ffb28672dfdf6b39ffc3348a2ebb2f7554b3298a7dc3348a2e8e425a90d23a5b38ac3e5b6a7a445aac7ddc6abf61f341cb9ac595b2ef652cbec21170ffce297bffa6a1b5ff9b905bff8acb31ff429c2affdbf393ff9ab916ffff7b52ffa5084affa5084aff7b1008ff75d5f3ff989aecff90046eff87b7efffd96b39ffb8a2aebcb28672dfc5bde79cbb2f8a54bb2f7554c334942eb329947d8e425a90ac3e5b6a87435a99c23c5b4cb6aebea69ac595b27ddc6abfef652cbe10a510ffbd9c8cffae5705ffff5aceffb8eb8dff3fcb2dff581d55ff4d4b73ff823764ff82cde9ff82cde9ff0863ffffaf8552ffbf6535ffa3b49cffb0ea48ffd1aa7a841caa7a8457ada594d1a52163a1b36848a1b368c2b7b5a10cb7b5a148d96a6f24d96a6f24a6916a51b1896b4820eba2716565e09520eba27141aac182bd9c8cff28a421ffa0400effff5acefff3fbbbffb8eb8dff5b114dff5b114dff434db3ff82cde9ff39efbdff434db3ffaf8552ff8ec68eff9ea671ffa3b49cff57ada5941cada5943aada594b4aa7a84a1b36848b7b5a10cb7b5a186b7b5a10c9a9b695c9a9b695cce726e2dd96a6f24a53f86838624ffa68624ffa620eba271bd9c8cff41a233ffa74c09ffd97293ff9be375ff7adb5cff4a567aff56285cffe7a5b5ffbd2118ff0863ffffefad8cffbf6535ffbf6535ffaf8552ff9ea671ffb4ada59457a84c731ca84c7396a84c73a1b36848cbb7d748a1b3680ccbb7d748c7776d339a9b695ca1966a56c27b6d38d36f8185a53f8683d36f81856565e09510a510ff59a144ffa74c09ffd97293ff3fcb2dff5dd344ff5e0646ff4a567affeaa8a8ffeaa8a8ffefad8cffefad8cffaf8552ffbf6535ffbf6535ffbf6535ffefa521631ca84c73d1ada594d1ada594cbb7d70c8db132c28db13248cbb7d786959f6961ea5c7014e5607019d96a6f2479108a82d36f818579108a82d36f8185";
        private const string Dxt5Blocks = "c8286e78906ab4ddb7407ecffe6aed3b1edc8a649a08d33ec88f6655894f8ed6";
        private const string Dxt5Rgba = "705dd0559fa6e36c9fa6e3289fa6e38352ae314478e13cdc8cfb424478e13c44705dd03e705dd0c8705dd083ceeff78365c7360065c736908cfb420052ae3190ceeff7b19fa6e36c705dd0289fa6e3b178e13c1e65c736dc8cfb429078e13cdc9fa6e39a705dd09a9fa6e33e4214bd5578e13cb652ae31b652ae31ff65c736dc";

        public static void Run()
        {
            Report.Head("맵 그림 — 게임 그림 풀기");
            MatchesReference("BC7 모드 0~7(창작마당 미니맵 대부분)", 20, 32, 8, Bc7Blocks, Bc7Rgba);
            MatchesReference("DXT5(기본 맵 미니맵 일부)", 2, 8, 4, Dxt5Blocks, Dxt5Rgba);
            Lz4Unpacks();
            RgbaSwapsChannels();
            LargestLevelShown();
            PngInsideRead();
            BrokenGivesNull();

            Report.Head("맵 그림 — 무엇을 보여 주나");
            Strings.Init("ko");
            BuiltInPictures();
            WorkshopPictures();
            ViewerFlips();
        }

        // ---- 풀기 ----

        private static void MatchesReference(string what, int format, int w, int h, string blocks, string rgba)
        {
            using (Bitmap got = Textures.Decode(Vtex(w, h, format, 1, Hex(blocks), null)))
            {
                if (got == null) { Report.Fail(what + " — 못 풀었다"); return; }
                byte[] want = Hex(rgba);
                int wrong = 0;
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        Color c = got.GetPixel(x, y);
                        int i = (y * w + x) * 4;
                        if (c.R != want[i] || c.G != want[i + 1] || c.B != want[i + 2] || c.A != want[i + 3]) wrong++;
                    }
                Report.Is(what + " — Pillow와 다른 화소 수", wrong, 0);
            }
        }

        private static void Lz4Unpacks()
        {
            // 4×4 BGRA 한 색: 글자 4바이트 + 「4바이트 뒤에서 60바이트 베끼기」(겹쳐 베끼기)
            byte[] packed = { 0x4F, 10, 20, 30, 255, 0x04, 0x00, 41 };
            using (Bitmap got = Textures.Decode(Vtex(4, 4, 28, 1, packed, new[] { packed.Length })))
            {
                Report.Is("LZ4로 눌러 담은 BGRA — 풀렸나", got != null, true);
                if (got == null) return;
                Report.Is("LZ4 — 마지막 칸 색", Argb(got.GetPixel(3, 3)), "255,30,20,10");
            }
        }

        private static void RgbaSwapsChannels()
        {
            byte[] raw = Enumerable.Range(0, 4).SelectMany(i => new byte[] { 200, 100, 50, 255 }).ToArray();
            using (Bitmap got = Textures.Decode(Vtex(2, 2, 4, 1, raw, null)))
                Report.Is("RGBA 원본 — 빨강이 빨강으로", got == null ? "null" : Argb(got.GetPixel(1, 1)), "255,200,100,50");
        }

        private static void LargestLevelShown()
        {
            // 판 둘(2×2 빨강, 4×4 파랑). 작은 판이 앞에 담긴다 — 큰 판을 보여야 한다
            byte[] small = Enumerable.Range(0, 4).SelectMany(i => new byte[] { 0, 0, 255, 255 }).ToArray();
            byte[] large = Enumerable.Range(0, 16).SelectMany(i => new byte[] { 255, 0, 0, 255 }).ToArray();
            using (Bitmap got = Textures.Decode(Vtex(4, 4, 28, 2, small.Concat(large).ToArray(), null)))
            {
                Report.Is("판이 여럿이면 큰 판 — 크기", got == null ? "null" : got.Width + "x" + got.Height, "4x4");
                if (got != null) Report.Is("판이 여럿이면 큰 판 — 색", Argb(got.GetPixel(0, 0)), "255,0,0,255");
            }
        }

        private static void PngInsideRead()
        {
            byte[] png;
            using (var source = new Bitmap(3, 2))
            using (var stream = new MemoryStream())
            {
                source.Save(stream, ImageFormat.Png);
                png = stream.ToArray();
            }
            using (Bitmap got = Textures.Decode(Vtex(3, 2, 18, 1, png, null)))
                Report.Is("메뉴용 큰 그림(안에 PNG)", got == null ? "null" : got.Width + "x" + got.Height, "3x2");
        }

        private static void BrokenGivesNull()
        {
            byte[] bad = { 0x4F, 10, 20, 30, 255, 0x09, 0x00, 41 };   // 아직 없는 자리(9바이트 뒤)를 베끼라고 한다
            Report.Is("깨진 LZ4는 그 그림만 없다", Textures.Decode(Vtex(4, 4, 28, 1, bad, new[] { bad.Length })) == null, true);
            Report.Is("그림 파일이 아닌 것", Textures.Decode(new byte[] { 1, 2, 3 }) == null, true);
            Report.Is("모르는 형식(BC6H)", Textures.Decode(Vtex(4, 4, 19, 1, new byte[16], null)) == null, true);
        }

        // ---- 무엇을 보여 주나 ----

        private const string ShotDir = "panorama/images/map_icons/screenshots/720p";
        private const string RadarDir = "panorama/images/overheadmaps";

        private static void BuiltInPictures()
        {
            Fake.Install();
            var files = new List<KeyValuePair<string, byte[]>>
            {
                Pic(ShotDir + "/de_dust2_png", 0),
                Pic(ShotDir + "/de_dust2_0_png", 0),        // 대표 그림과 같은 것(이름만 다르다) — 하나로
                Pic(ShotDir + "/de_dust2_2_png", 2),
                Pic(ShotDir + "/de_dust2_1_png", 1),
                Pic(ShotDir + "/de_dust2_night_png", 3),    // 다른 맵이다
                Pic(RadarDir + "/de_dust2_radar_psd", 4),
                Pic(RadarDir + "/de_dust2_v1_radar_psd", 5),   // 옛 판 — 안 보인다
                Pic(RadarDir + "/de_nuke_radar_psd", 6),
                Pic(RadarDir + "/de_nuke_lower_radar_psd", 7),
            };
            File.WriteAllBytes(Path.Combine(Cs2Paths.CsgoDir, "pak01_dir.vpk"), VpkWith(files));

            List<MapPicture> dust2 = MapPictures.Of(new GameMap("de_dust2", "더스트 2", "Dust II"));
            Report.Is("기본 맵 — 큰 그림 순서대로, 같은 그림 하나로, 미니맵 끝에", Labels(dust2), "그림 1|그림 2|그림 3|미니맵");
            Report.Is("기본 맵 — 그림이 다 풀리나", dust2.Count(p => { Image i = p.Load(); bool ok = i != null; if (i != null) i.Dispose(); return ok; }), 4);
            Report.Is("아래층 있는 맵 — 미니맵 둘", Labels(MapPictures.Of(new GameMap("de_nuke", "누크", "Nuke"))), "미니맵 위층|미니맵 아래층");
            Report.Is("그림 없는 맵", Labels(MapPictures.Of(new GameMap("de_mirage", "미라지", "Mirage"))), "");
        }

        private static void WorkshopPictures()
        {
            Fake.ClearWorkshopMaps();
            Fake.WorkshopInfoCache("9001|Aim X|Classic", "9002|Surf Y|Classic", "9003|Two Maps|Classic");
            WorkshopVpk("9001", new[] { "aim_x" },
                        Pic(RadarDir + "/aim_x_radar_spectate_tga", 0),   // 관전용 — 안 보인다
                        Pic(RadarDir + "/aim_x_radar_tga_9bdb71df", 1));
            WorkshopVpk("9002", new[] { "surf_y" }, Pic(RadarDir + "/old_name_radar_tga", 2));   // 맵 이름을 바꾸고 미니맵은 옛 이름
            WorkshopVpk("9003", new[] { "a_one", "a_two" }, Pic("resource/overviews/a_two_radar_psd", 3));

            Report.Is("창작마당 — 꼬리 붙은 미니맵, 관전용 빼고", Labels(MapPictures.Of(GameMap.Workshop("9001", "aim_x", false))), "미니맵");
            Report.Is("창작마당 — 맵 하나뿐이면 이름이 달라도 그 미니맵", Labels(MapPictures.Of(GameMap.Workshop("9002", "surf_y", false))), "미니맵");
            Report.Is("창작마당 — 맵 둘이면 이름 맞는 쪽만", Labels(MapPictures.Of(GameMap.Workshop("9003", "a_one", true))), "");
            Report.Is("창작마당 — 옛 자리(resource/overviews)의 미니맵", Labels(MapPictures.Of(GameMap.Workshop("9003", "a_two", true))), "미니맵");
            Fake.ClearWorkshopMaps();
        }

        /// <summary>창을 띄우지 않고 그림 보기 창을 만들어 목록이 차고 넘겨지는지 본다.</summary>
        private static void ViewerFlips()
        {
            using (var viewer = new MapViewer(new GameMap("de_dust2", "더스트 2", "Dust II"), "더스트 2"))
            {
                viewer.CreateControl();
                typeof(Form).GetMethod("OnShown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(viewer, new object[] { EventArgs.Empty });
                var chips = (System.Collections.IList)typeof(MapViewer).GetField("_chips", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(viewer);
                FieldInfo current = typeof(MapViewer).GetField("_current", BindingFlags.Instance | BindingFlags.NonPublic);
                Wait(() => chips.Count > 0);
                Func<object, string, object> get = (o, name) => o.GetType().GetProperty(name).GetValue(o);
                Report.Is("그림 보기 창 — 아래 줄 작은 그림", string.Join("|", chips.Cast<object>().Select(c => (string)get(c, "Label"))), "그림 1|그림 2|그림 3|미니맵");
                Wait(() => chips.Cast<object>().All(c => (bool)get(c, "Settled")));
                Report.Is("그림 보기 창 — 작은 그림을 다 읽음", chips.Cast<object>().Count(c => (bool)get(c, "Settled")), 4);
                Report.Is("그림 보기 창 — 고른 칸은 첫 그림 하나", string.Join("|", chips.Cast<object>().Select(c => (bool)get(c, "Selected") ? "o" : "-")), "o|-|-|-");
                MethodInfo flip = typeof(MapViewer).GetMethod("Flip", BindingFlags.Instance | BindingFlags.NonPublic);
                flip.Invoke(viewer, new object[] { -1 });
                Report.Is("그림 보기 창 — 첫 그림에서 왼쪽은 마지막(미니맵)", current.GetValue(viewer), 3);
                flip.Invoke(viewer, new object[] { 1 });
                Report.Is("그림 보기 창 — 다시 오른쪽은 첫 그림", current.GetValue(viewer), 0);
                Wait(() => false, 300);   // 뒤에서 읽던 그림이 들어오게
            }
        }

        // ---- 도우미 ----

        private static void Wait(Func<bool> done, int ms = 5000)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && watch.ElapsedMilliseconds < ms)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(10);
            }
        }

        private static string Labels(List<MapPicture> list) { return string.Join("|", list.Select(p => p.Label)); }

        private static string Argb(Color c) { return c.A + "," + c.R + "," + c.G + "," + c.B; }

        private static byte[] Hex(string hex)
        {
            var bytes = new byte[hex.Length / 2];
            for (int i = 0; i < bytes.Length; i++) bytes[i] = Convert.ToByte(hex.Substring(i * 2, 2), 16);
            return bytes;
        }

        /// <summary>4×4 한 색 그림. 길이가 그림마다 다르게 뒤에 <paramref name="pad"/>바이트를 붙인다(같은 길이는 같은 그림으로 본다).</summary>
        private static KeyValuePair<string, byte[]> Pic(string path, int pad)
        {
            byte[] raw = Enumerable.Range(0, 16).SelectMany(i => new byte[] { 40, 80, 120, 255 }).ToArray();
            return new KeyValuePair<string, byte[]>(path, Vtex(4, 4, 28, 1, raw, null).Concat(new byte[pad]).ToArray());
        }

        /// <summary>
        /// 게임 그림 파일 꼴. 머리 16바이트 → 덩어리 목록(DATA 하나) → DATA(크기·형식·판 수, 덧붙은 정보) → 화소.
        /// <paramref name="packed"/>가 있으면 「판마다 압축한 크기」 정보를 붙인다.
        /// </summary>
        private static byte[] Vtex(int w, int h, int format, int mips, byte[] payload, int[] packed)
        {
            var data = new MemoryStream();
            var d = new BinaryWriter(data);
            d.Write((ushort)1); d.Write((ushort)0);
            d.Write(new byte[16]);
            d.Write((ushort)w); d.Write((ushort)h); d.Write((ushort)1);
            d.Write((byte)format); d.Write((byte)mips);
            d.Write(0u);
            d.Write(8u);                                   // 덧붙은 정보는 이 칸 8바이트 뒤
            d.Write(packed == null ? 0u : 1u);
            if (packed != null)
            {
                d.Write(4u); d.Write(8u); d.Write((uint)(12 + 4 * packed.Length));
                d.Write(1u); d.Write(8u); d.Write((uint)packed.Length);
                foreach (int size in packed) d.Write((uint)size);
            }
            d.Flush();

            const int DataAt = 28;
            var file = new MemoryStream();
            var f = new BinaryWriter(file);
            f.Write((uint)(DataAt + data.Length));         // 화소가 시작하는 자리
            f.Write((ushort)12); f.Write((ushort)1);
            f.Write(8u); f.Write(1u);                      // 덩어리 목록은 8바이트 뒤, 하나
            f.Write(new[] { (byte)'D', (byte)'A', (byte)'T', (byte)'A' });
            f.Write((uint)(DataAt - 20)); f.Write((uint)data.Length);
            f.Write(data.ToArray());
            f.Write(payload);
            f.Flush();
            return file.ToArray();
        }

        private static void WorkshopVpk(string id, string[] maps, params KeyValuePair<string, byte[]>[] files)
        {
            string dir = Path.Combine(Cs2Paths.WorkshopDir, id);
            Directory.CreateDirectory(dir);
            var all = maps.Select(m => new KeyValuePair<string, byte[]>("maps/" + m + ".vpk", new byte[0])).Concat(files).ToList();
            File.WriteAllBytes(Path.Combine(dir, id + ".vpk"), VpkWith(all));
        }

        /// <summary>내용을 목차 바로 뒤에 담는 vpk(v2). 경로는 `폴더/이름` — 확장자가 없으면 vtex_c.</summary>
        private static byte[] VpkWith(List<KeyValuePair<string, byte[]>> files)
        {
            var tree = new MemoryStream();
            var w = new BinaryWriter(tree);
            Action<string> text = s => { w.Write(System.Text.Encoding.UTF8.GetBytes(s)); w.Write((byte)0); };
            var blob = new MemoryStream();

            var byExt = files.GroupBy(kv => Path.GetExtension(kv.Key) == ".vpk" ? "vpk" : "vtex_c");
            foreach (var ext in byExt)
            {
                text(ext.Key);
                foreach (var folder in ext.GroupBy(kv => kv.Key.Substring(0, kv.Key.LastIndexOf('/'))))
                {
                    text(folder.Key);
                    foreach (var kv in folder)
                    {
                        string name = kv.Key.Substring(kv.Key.LastIndexOf('/') + 1);
                        if (ext.Key == "vpk") name = name.Substring(0, name.Length - 4);
                        text(name);
                        w.Write(0u); w.Write((ushort)0); w.Write((ushort)0x7FFF);
                        w.Write((uint)blob.Position); w.Write((uint)kv.Value.Length);
                        w.Write((ushort)0xFFFF);
                        blob.Write(kv.Value, 0, kv.Value.Length);
                    }
                    text("");
                }
                text("");
            }
            text("");
            w.Flush();

            var file = new MemoryStream();
            var h = new BinaryWriter(file);
            h.Write(0x55AA1234u); h.Write(2u); h.Write((uint)tree.Length); h.Write(new byte[16]);
            h.Write(tree.ToArray());
            h.Write(blob.ToArray());
            h.Flush();
            return file.ToArray();
        }
    }
}
