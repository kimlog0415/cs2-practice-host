using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CS2PracticeHost
{
    /// <summary>그림 보기 창의 한 장. 이름과, 뒤에서 불러 오는 방법.</summary>
    internal sealed class MapPicture
    {
        public readonly string Label;
        public readonly bool IsRadar;
        private readonly Func<Image> _load;

        public MapPicture(string label, bool isRadar, Func<Image> load)
        {
            Label = label;
            IsRadar = isRadar;
            _load = load;
        }

        /// <summary>뒤에서 부른다. 못 읽으면 null.</summary>
        public Image Load()
        {
            try { return _load(); }
            catch (Exception) { return null; }
        }
    }

    /// <summary>
    /// 맵 하나의 그림 여러 장. 친구들은 방장 목록을 보고 「지난번 그 맵」을 고르는데 타일 그림 한 장으로는
    /// 무슨 맵인지 잘 몰랐다(2026-11-30 디렉터). 그래서 그림을 크게, 여러 장, 미니맵까지 본다.
    /// - 기본 맵: 게임이 맵 고르는 화면에 쓰는 큰 그림(720p, 맵마다 1~6장)과 미니맵(아래층이 있으면 그것도)
    /// - 창작마당 맵: 제작자가 올린 대표 그림을 크게, 그리고 맵 파일 안의 미니맵(이 PC 구독 85개 중 83개에 있었다)
    /// 다 이 PC의 게임 파일·구독 파일에서 읽기만 한다. 앱에 Valve 그림을 넣지 않는다(타일 그림과 같다).
    /// </summary>
    internal static class MapPictures
    {
        private const string ShotDir = "panorama/images/map_icons/screenshots/720p";
        private const string RadarDir = "panorama/images/overheadmaps";
        private const string OldRadarDir = "resource/overviews";

        /// <summary>창작마당 대표 그림을 받는 크기. 원본은 수 MB라 Steam 그림 서버에 줄여 달라고 한다.</summary>
        private const int PreviewWidth = 1280, PreviewHeight = 720;

        private static readonly object Gate = new object();

        /// <summary>
        /// 기본 맵 그림 목차 — `pak01_dir.vpk` 목차가 수 MB라 처음 열 때 한 번만 훑고 기억한다.
        /// 게임이 업데이트돼도 앱을 다시 켜면 다시 훑는다.
        /// </summary>
        private static List<VpkEntry> _builtIn;
        private static string _pak;

        /// <summary>이 맵의 그림 목록. 목차를 읽느라 느릴 수 있어 뒤에서 부른다. 없으면 빈 목록.</summary>
        public static List<MapPicture> Of(GameMap map)
        {
            try { return map.IsWorkshop ? OfWorkshop(map) : OfBuiltIn(map); }
            catch (Exception) { return new List<MapPicture>(); }   // 게임 업데이트 중이거나 형식이 바뀌었다
        }

        // ---- 기본 맵 ----

        private static List<MapPicture> OfBuiltIn(GameMap map)
        {
            var list = new List<MapPicture>();
            List<VpkEntry> index = BuiltInIndex();
            if (index == null) return list;
            string pak = _pak;

            // 큰 그림: `맵_png`, `맵_1_png`, `맵_2_png` … 같은 그림이 이름만 달리 두 번 든 것(`_0`)은 하나로
            var shot = new Regex("^" + Regex.Escape(map.Id) + @"(?:_(\d{1,2}))?_png$", RegexOptions.IgnoreCase);
            var seenSizes = new HashSet<uint>();
            int n = 0;
            foreach (VpkEntry e in index.Where(e => e.Dir == ShotDir && shot.IsMatch(e.Name))
                                        .OrderBy(e => ShotOrder(shot, e.Name)))
            {
                if (!seenSizes.Add(e.Length)) continue;
                VpkEntry entry = e;
                list.Add(new MapPicture(Strings.PictureShot(++n), false, () => Textures.Decode(Vpk.Read(pak, entry))));
            }

            AddRadars(list, index.Where(e => e.Dir == RadarDir), map.Id, pak, false);
            return list;
        }

        private static int ShotOrder(Regex shot, string name)
        {
            Group number = shot.Match(name).Groups[1];
            return number.Success ? int.Parse(number.Value) + 1 : 0;   // 번호 없는 것이 대표 그림이라 맨 앞
        }

        private static List<VpkEntry> BuiltInIndex()
        {
            lock (Gate)
            {
                if (_builtIn != null) return _builtIn;
                if (Cs2Paths.InstallDir == null) return null;
                string pak = Path.Combine(Cs2Paths.CsgoDir, "pak01_dir.vpk");
                if (!File.Exists(pak)) return null;
                _builtIn = Vpk.Find(pak, (ext, dir, name) => ext == "vtex_c" && (dir == ShotDir || dir == RadarDir));
                _pak = pak;
                return _builtIn;
            }
        }

        // ---- 창작마당 맵 ----

        private static List<MapPicture> OfWorkshop(GameMap map)
        {
            var list = new List<MapPicture>();

            WorkshopItem item = WorkshopInfo.Of(map.WorkshopId);
            if (item != null && Thumbs.IsSteamImage(item.PreviewUrl))
            {
                string url = Thumbs.Sized(item.PreviewUrl, PreviewWidth, PreviewHeight);
                list.Add(new MapPicture(Strings.PictureShot(1), false, () => FromBytes(Http.GetBytes(url, 15000))));
            }

            string vpk = WorkshopMaps.TreeFileOf(map.WorkshopId);
            if (vpk != null && File.Exists(vpk))
            {
                List<VpkEntry> radars = Vpk.Find(vpk, (ext, dir, name) => ext == "vtex_c" && (dir == RadarDir || dir == OldRadarDir) &&
                                                                         IsRadarName(name));
                bool onlyMap = !map.OneOfSeveral;
                AddRadars(list, radars, map.WorkshopMapName ?? "", vpk, onlyMap);
            }

            // 대표 그림을 못 받아도(인터넷 없음) 타일에 쓰던 작은 그림은 있다
            if (list.Count == 0 || list[0].IsRadar)
            {
                Image small = Thumbs.Of(map);
                if (small != null) list.Insert(0, new MapPicture(Strings.PictureShot(1), false, () => new Bitmap(small)));
            }
            return list;
        }

        private static bool IsRadarName(string name)
        {
            return name.IndexOf("_radar", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   name.IndexOf("spectate", StringComparison.OrdinalIgnoreCase) < 0;
        }

        /// <summary>
        /// 미니맵 — `맵이름_radar…`가 본 층, `맵이름_lower_radar…`가 아래층. 창작마당은 이름 뒤에 아무 꼬리가
        /// 붙기도 한다(`_tga_9bdb71df`). 구독에 맵이 하나뿐이면 이름이 안 맞아도(맵 이름을 바꾸고 미니맵은 옛 이름) 그걸 쓴다.
        /// </summary>
        private static void AddRadars(List<MapPicture> list, IEnumerable<VpkEntry> entries, string mapName, string vpk, bool anyIfAlone)
        {
            VpkEntry[] all = entries.Where(e => IsRadarName(e.Name)).ToArray();
            VpkEntry? main = Pick(all, mapName + "_radar");
            VpkEntry? lower = Pick(all, mapName + "_lower_radar");
            if (main == null && anyIfAlone)
                main = Pick(all.Where(e => e.Name.IndexOf("_lower", StringComparison.OrdinalIgnoreCase) < 0).ToArray(), "");

            if (main != null)
            {
                VpkEntry entry = main.Value;
                list.Add(new MapPicture(lower != null ? Strings.PictureRadarUpper : Strings.PictureRadar, true,
                                        () => Textures.Decode(Vpk.Read(vpk, entry))));
            }
            if (lower != null)
            {
                VpkEntry entry = lower.Value;
                list.Add(new MapPicture(Strings.PictureRadarLower, true, () => Textures.Decode(Vpk.Read(vpk, entry))));
            }
        }

        /// <summary>이름이 <paramref name="prefix"/>로 시작하는 것 중 하나. 같은 그림이 이름만 달리 둘 든 경우가 많아 짧은 이름을 고른다.</summary>
        private static VpkEntry? Pick(VpkEntry[] entries, string prefix)
        {
            VpkEntry[] hits = entries.Where(e => e.Name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                                     .OrderBy(e => e.Name.Length).ThenBy(e => e.Name, StringComparer.Ordinal).ToArray();
            if (hits.Length == 0) return null;
            return hits[0];
        }

        private static Image FromBytes(byte[] bytes)
        {
            if (bytes == null) return null;
            using (var stream = new MemoryStream(bytes))
            using (var read = Image.FromStream(stream))
                return new Bitmap(read);
        }
    }
}
