using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace CS2PracticeHost
{
    /// <summary>Steam·CS2 설치 위치를 찾는다. 못 찾으면 사용자가 직접 고른다.</summary>
    internal static class Cs2Paths
    {
        /// <summary>Steam이 CS2에 붙인 번호. 실행 인자와 창작마당 폴더 이름에 쓰인다.</summary>
        public const string AppId = "730";

        private const string InstallFolderName = "Counter-Strike Global Offensive";

        public static string SteamExe { get; private set; }
        public static string InstallDir { get; private set; }

        public static string CsgoDir { get { return Path.Combine(InstallDir, @"game\csgo"); } }
        public static string CfgDir { get { return Path.Combine(CsgoDir, "cfg"); } }
        public static string MapsDir { get { return Path.Combine(CsgoDir, "maps"); } }
        public static string ConsoleLog { get { return Path.Combine(CsgoDir, "console.log"); } }

        /// <summary>게임 파일 묶음의 목차. 맵 이름·타일 그림·그림 보기가 다 여기서 꺼낸다.</summary>
        public static string Pak01 { get { return Path.Combine(CsgoDir, "pak01_dir.vpk"); } }

        /// <summary>
        /// 창작마당 맵이 받아지는 곳. 설치 폴더가 &lt;라이브러리&gt;\steamapps\common\... 이라
        /// 두 칸 위가 steamapps다. 같은 라이브러리에 받아지므로 이 경로로 찾는다.
        /// </summary>
        public static string WorkshopDir
        {
            get
            {
                if (InstallDir == null) return null;
                DirectoryInfo common = Directory.GetParent(InstallDir);
                DirectoryInfo steamapps = common == null ? null : common.Parent;
                return steamapps == null ? null : Path.Combine(steamapps.FullName, @"workshop\content\" + AppId);
            }
        }

        public static bool Found { get { return InstallDir != null && SteamExe != null; } }

        /// <summary>레지스트리 → 라이브러리 폴더 순으로 찾고, 저장해 둔 수동 경로도 받아들인다.</summary>
        public static void Detect(string savedInstallDir)
        {
            SteamExe = ReadSteamValue("SteamExe");
            string steamRoot = ReadSteamValue("SteamPath");

            if (SteamExe == null && steamRoot != null)
            {
                string guess = Path.Combine(steamRoot, "steam.exe");
                if (File.Exists(guess)) SteamExe = guess;
            }

            if (IsInstallDir(savedInstallDir)) { InstallDir = savedInstallDir; return; }

            foreach (string library in LibraryFolders(steamRoot))
            {
                string candidate = Path.Combine(library, @"steamapps\common", InstallFolderName);
                if (IsInstallDir(candidate)) { InstallDir = candidate; return; }
            }
        }

        /// <summary>사용자가 고른 폴더를 설치 폴더로 받아들인다. csgo 안쪽을 골라도 위로 거슬러 찾는다.</summary>
        public static bool UseManual(string picked)
        {
            if (string.IsNullOrEmpty(picked)) return false;

            for (var dir = new DirectoryInfo(picked); dir != null; dir = dir.Parent)
            {
                if (IsInstallDir(dir.FullName)) { InstallDir = dir.FullName; return true; }
            }
            return false;
        }

        private static bool IsInstallDir(string path)
        {
            return !string.IsNullOrEmpty(path)
                && Directory.Exists(Path.Combine(path, @"game\csgo\maps"));
        }

        private static string ReadSteamValue(string name)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam"))
            {
                if (key == null) return null;
                string value = key.GetValue(name) as string;
                if (string.IsNullOrEmpty(value)) return null;
                return value.Replace('/', '\\');   // SteamPath는 슬래시 방향이 섞여 온다
            }
        }

        /// <summary>Steam 루트 + libraryfolders.vdf 가 가리키는 다른 드라이브의 라이브러리들.</summary>
        private static IEnumerable<string> LibraryFolders(string steamRoot)
        {
            if (string.IsNullOrEmpty(steamRoot)) yield break;
            yield return steamRoot;

            string vdf = Path.Combine(steamRoot, @"steamapps\libraryfolders.vdf");
            if (!File.Exists(vdf)) yield break;

            string text;
            try { text = File.ReadAllText(vdf); }
            catch (IOException) { yield break; }

            foreach (Match m in Regex.Matches(text, "\"path\"\\s*\"([^\"]*)\""))
            {
                yield return m.Groups[1].Value.Replace(@"\\", @"\");
            }
        }
    }

    /// <summary>
    /// 게임 파일(`pak01`)·창작마당 맵 파일 안에서 그림이 든 자리. 타일 그림과 그림 보기가 같이 쓴다 —
    /// 게임이 자리를 옮기면 여기 한 곳만 고친다.
    /// </summary>
    internal static class GameAssets
    {
        /// <summary>게임 그림 파일의 확장자.</summary>
        public const string TextureExt = "vtex_c";

        /// <summary>맵 고르는 화면의 그림. 360p는 타일에, 720p는 그림 보기에 쓴다.</summary>
        public const string Screenshots360 = "panorama/images/map_icons/screenshots/360p";
        public const string Screenshots720 = "panorama/images/map_icons/screenshots/720p";

        /// <summary>메뉴용 그림 이름 꼬리(`de_dust2_png`).</summary>
        public const string PngSuffix = "_png";

        /// <summary>미니맵. 창작마당 맵은 옛 자리(`resource/overviews`)에 두기도 한다.</summary>
        public const string Radars = "panorama/images/overheadmaps";
        public const string OldRadars = "resource/overviews";
    }
}
