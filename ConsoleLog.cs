using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace CS2PracticeHost
{
    internal sealed class ServerInfo
    {
        /// <summary>[A:1:1509803029:51595] 형태의 서버 주소.</summary>
        public string Address;
        public DateTime OpenedAt;

        /// <summary>콘솔에 직접 치는 형태.</summary>
        public string ConnectCommand { get { return "connect " + Address; } }

        /// <summary>
        /// 친구에게 보내는 링크. 누르면 중계 페이지가 열리고 거기서 게임으로 넘어간다.
        /// steam:// 주소를 바로 보내지 않는 이유는 메신저가 그걸 링크로 만들어 주지 않고,
        /// 주소 안의 공백에서 뒤를 잘라 버리기 때문이다. https는 어디서든 링크가 된다.
        /// </summary>
        public string JoinLink
        {
            get { return Links.Join + Address.Trim('[', ']'); }
        }
    }

    /// <summary>
    /// -condebug 가 남기는 console.log 에서 서버 상태를 읽는다.
    /// 2초마다 화면 쪽에서 불리는데 파일을 통째로 다시 읽고 있었다 — 로그는 CS2를 껐다 켜도 이어 쌓여 커진다
    /// (2026-11-30 코드 점검). 지난번에 읽은 자리부터 새로 붙은 줄만 읽고, 필요한 마지막 줄 셋만 들고 있는다.
    /// 파일이 줄었거나 앞부분이 바뀌었으면(CS2가 새로 켜지며 새로 씀) 처음부터 다시 읽는다.
    /// </summary>
    internal static class ConsoleLog
    {
        private static readonly Regex ServerIdLine = new Regex(@"ServerSteamID=(\[A:[^\]]+\])");
        private static readonly Regex ShutdownLine = new Regex(
            @"Server shutting down: NETWORK_DISCONNECT_(DISCONNECT_BY_USER|REQUEST_HOSTSTATE_IDLE)");
        private static readonly Regex GameTypeLine = new Regex(@"c_game_type int\( (\d+) ");
        private static readonly Regex GameModeLine = new Regex(@"c_game_mode int\( (\d+) ");

        /// <summary>앞부분이 같은지 볼 길이. CS2가 새로 쓰면 첫 줄 시각이 달라진다.</summary>
        private const int HeadLength = 64;

        private static readonly object Gate = new object();
        private static string _path;
        private static long _read;          // 여기까지 읽었다(바이트)
        private static byte[] _head;
        private static string _partial = "";   // 아직 줄바꿈이 안 온 끝 조각
        private static string _lastServerLine, _lastTypeLine, _lastModeLine;

        /// <summary>
        /// 서버가 지금 도는 모드. 맵을 불러올 때마다 서버가 찍는 값이라, F10이 실제로 먹었는지는
        /// 앱 설정이 아니라 이걸로 안다. <paramref name="since"/> 이후 기록이 없으면 false.
        /// 줄 시각은 앞에서 뒤로 늘기만 하니 마지막 줄만 보면 된다.
        /// </summary>
        public static bool CurrentGameMode(DateTime since, out int type, out int mode)
        {
            type = mode = -1;
            string typeLine, modeLine;
            lock (Gate) { CatchUp(); typeLine = _lastTypeLine; modeLine = _lastModeLine; }

            if (typeLine != null && ParseTime(typeLine) >= since) type = int.Parse(GameTypeLine.Match(typeLine).Groups[1].Value);
            if (modeLine != null && ParseTime(modeLine) >= since) mode = int.Parse(GameModeLine.Match(modeLine).Groups[1].Value);
            return type >= 0 && mode >= 0;
        }

        /// <summary>
        /// 지금 열려 있는 서버. 이미 닫혔거나 <paramref name="since"/> 이전 기록이면 null.
        /// 로그는 CS2를 껐다 켜도 남아 있어서, 시각을 안 보면 죽은 주소를 집어 든다.
        /// </summary>
        public static ServerInfo CurrentServer(DateTime since)
        {
            string last;
            lock (Gate) { CatchUp(); last = _lastServerLine; }

            Match opened = last == null ? Match.Empty : ServerIdLine.Match(last);
            if (!opened.Success) return null;

            DateTime at = ParseTime(last);
            if (at < since) return null;

            return new ServerInfo { Address = opened.Groups[1].Value, OpenedAt = at };
        }

        /// <summary>
        /// 로그 줄은 "MM/dd HH:mm:ss ..." 로 시작한다. 연도가 없어 올해로 읽는데, 그러면 1월 1일에 작년 12/31 줄이
        /// 앞으로 올 날로 읽혀 닫힌 서버가 열린 것처럼 보였다(2026-11-30 코드 점검). 하루 넘게 앞이면 작년 줄이다.
        /// </summary>
        internal static DateTime ParseTime(string line, DateTime? now = null)
        {
            if (line.Length < 14) return DateTime.MinValue;

            DateTime today = now ?? DateTime.Now;
            string stamp = today.Year + "/" + line.Substring(0, 14);
            DateTime parsed;
            if (!DateTime.TryParseExact(stamp, "yyyy/MM/dd HH:mm:ss",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out parsed))
                return DateTime.MinValue;

            return parsed > today.AddDays(1) ? parsed.AddYears(-1) : parsed;
        }

        /// <summary>새로 붙은 줄만 읽어 마지막 줄들을 갈아 둔다. Gate 안에서만 부른다.</summary>
        private static void CatchUp()
        {
            string path = Cs2Paths.ConsoleLog;
            if (path == null || !File.Exists(path)) { Reset(path); return; }

            try
            {
                // CS2가 쓰는 중인 파일이라 공유 모드로 연다
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    byte[] head = new byte[Math.Min(HeadLength, stream.Length)];
                    int got = stream.Read(head, 0, head.Length);
                    bool same = path == _path && _head != null && stream.Length >= _read &&
                                got >= _head.Length && head.Take(_head.Length).SequenceEqual(_head);
                    if (!same) { Reset(path); _head = head.Take(got).ToArray(); }
                    else if (_head.Length < HeadLength && got > _head.Length) _head = head.Take(got).ToArray();

                    stream.Seek(_read, SeekOrigin.Begin);
                    using (var reader = new StreamReader(stream, Encoding.UTF8, false, 1 << 16, true))
                    {
                        string fresh = _partial + reader.ReadToEnd();
                        _read = stream.Length;
                        int end = fresh.LastIndexOf('\n');
                        _partial = end < 0 ? fresh : fresh.Substring(end + 1);
                        if (end >= 0) Take(fresh.Substring(0, end));
                    }
                }
            }
            catch (IOException) { }
        }

        private static void Take(string block)
        {
            foreach (string raw in block.Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (ServerIdLine.IsMatch(line) || ShutdownLine.IsMatch(line)) _lastServerLine = line;
                if (GameTypeLine.IsMatch(line)) _lastTypeLine = line;
                if (GameModeLine.IsMatch(line)) _lastModeLine = line;
            }
        }

        private static void Reset(string path)
        {
            _path = path;
            _read = 0;
            _head = null;
            _partial = "";
            _lastServerLine = _lastTypeLine = _lastModeLine = null;
        }
    }
}
