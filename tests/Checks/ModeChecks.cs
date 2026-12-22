using System;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CS2PracticeHost
{
    /// <summary>
    /// 모드마다 게임에 넘기는 번호와 맵·봇 설정 파일이 맞는지.
    /// 번호가 틀리면 앱은 멀쩡히 켜지는데 다른 모드가 열린다 — 제일 알아채기 어려운 종류라 표로 박아 둔다.
    /// </summary>
    internal static class ModeChecks
    {
        public static void Run()
        {
            Numbers();
            BotCfgNames();
            WingmanAndRushMaps();
            BotsLockedWhereModeDecides();
            SavedByKeyNotName();
            CfgFilesWritten();
            CheatsOption();
        }

        /// <summary>
        /// 「치트」 칸(2026-12-19 디렉터). CS2의 kill은 치트 명령이라 켜야 친구도 스스로 빠져나온다.
        /// 켤 때 인자·F10·F8이 같은 값을 따라야 한다 — F8이 치트를 0으로 꺼 버리면 켜 둔 방이 꺼진다.
        /// </summary>
        private static void CheatsOption()
        {
            Report.Head("치트 칸");

            Fake.Install();
            Strings.Init("ko");
            Fake.WriteSettings("{\"mode\":\"casual\",\"map\":\"de_dust2\",\"bots\":3," +
                               "\"level\":\"1\",\"team\":\"any\",\"installDir\":null,\"lang\":\"ko\"}");
            using (var form = new MainForm(Settings.Load()))
            {
                Report.Is("처음엔 끔", Peek.Combo(form, "_cheats"), "끔");
                Report.Is("줄 이름", Peek.RowLabel(form, 3), "치트");
                Report.Is("끔이면 F10도 치트 끔", File.ReadAllLines(CfgPath("cs2host_change"))[1], "sv_cheats 0");
                Report.Is("끔이면 F8 뒤 치트 끔", File.ReadAllLines(CfgPath("cs2host_cheats")).Last(), "sv_cheats 0");
                Report.Has("끔이면 켤 때 +sv_cheats 0", Launch(form, false), "+sv_cheats 0 ");

                Peek.Pick(form, "_cheats", "켬 (친구도 F8)");
                Report.Is("켬이면 F10도 치트 켬", File.ReadAllLines(CfgPath("cs2host_change"))[1], "sv_cheats 1");
                Report.Is("켬이면 F8 뒤에도 켬", File.ReadAllLines(CfgPath("cs2host_cheats")).Last(), "sv_cheats 1");
                Report.Has("켬이면 켤 때 +sv_cheats 1", Launch(form, true), "+sv_cheats 1 ");
                Report.Has("켬은 저장된다", Fake.ReadSettings(), "\"cheats\":true");
                var status = Peek.Field<System.Windows.Forms.Label>(form, "_status");
                Report.Has("켬이면 친구 안내", status.Text, "bind F8 kill");
                Report.Has("켬이면 콘솔 켜는 법도", status.Text, "개발자 콘솔 사용");
                // 안내가 길어졌다(12-22) — 안내 칸 안에 다 들어가는지. 칸 높이를 넘으면 아래가 잘린다
                var room = status.ClientSize.Width - status.Padding.Horizontal;
                var need = System.Windows.Forms.TextRenderer.MeasureText(status.Text, status.Font, new System.Drawing.Size(room, int.MaxValue),
                    System.Windows.Forms.TextFormatFlags.WordBreak).Height + status.Padding.Vertical;
                Report.Is("치트 안내가 칸 안에 들어간다 (" + need + " / " + status.ClientSize.Height + ")", need <= status.ClientSize.Height, true);
                Report.Is("F8은 칸 값으로 되돌린다", File.ReadAllLines(CfgPath("cs2host_bind")).Contains("bind F8 \"sv_cheats 1; kill; exec cs2host_cheats\""), true);

                Peek.Pick(form, "_mode", "탈환");
                Report.Is("탈환에서 봇 칸은 잠겨도", Peek.Enabled(form, "_bots"), false);
                Report.Is("치트 칸은 안 잠긴다", Peek.Enabled(form, "_cheats"), true);
                Report.Is("탈환으로 바꿔도 치트 켬", File.ReadAllLines(CfgPath("cs2host_change"))[1], "sv_cheats 1");
            }

            using (var form = new MainForm(Settings.Load()))
                Report.Is("다시 켜면 켬 그대로", Peek.Combo(form, "_cheats"), "켬 (친구도 F8)");

            // 영어 안내가 더 길다 — 영어로도 칸 안에 들어가는지
            Fake.WriteSettings("{\"mode\":\"casual\",\"map\":\"de_dust2\",\"bots\":3," +
                               "\"level\":\"1\",\"team\":\"any\",\"installDir\":null,\"lang\":\"en\"}");
            Strings.Init("en");
            using (var form = new MainForm(Settings.Load()))
            {
                Peek.Pick(form, "_cheats", "On (friends get F8 too)");
                var status = Peek.Field<System.Windows.Forms.Label>(form, "_status");
                Report.Has("영어 — 콘솔 켜는 법", status.Text, "Enable Developer Console");
                var room = status.ClientSize.Width - status.Padding.Horizontal;
                var need = System.Windows.Forms.TextRenderer.MeasureText(status.Text, status.Font, new System.Drawing.Size(room, int.MaxValue),
                    System.Windows.Forms.TextFormatFlags.WordBreak).Height + status.Padding.Vertical;
                Report.Is("영어 치트 안내가 칸 안에 들어간다 (" + need + " / " + status.ClientSize.Height + ")", need <= status.ClientSize.Height, true);
            }

            Strings.Init("en");
            using (var form = new MainForm(Settings.Load()))
                Report.Is("영어 칸", Peek.Combo(form, "_cheats"), "On (friends get F8 too)");
            Strings.Init("ko");
        }

        private static string Launch(MainForm form, bool cheats)
        {
            var m = typeof(MainForm).GetMethod("LaunchArguments", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
            return (string)m.Invoke(null, new object[] { GameData.Modes[0], GameData.Modes[0].Maps.First(x => x.Id == "de_dust2"), cheats });
        }

        /// <summary>
        /// F10이 안 먹는다는 보고가 있어 실제로 써지는 내용을 찍어 본다.
        /// 바인드는 cs2host_bind.cfg에, 맵 바꾸기는 cs2host_change.cfg에 들어가고
        /// 켤 때 +exec cs2host_bind 로 불린다.
        /// </summary>
        private static void CfgFilesWritten()
        {
            Report.Head("F10 관련 cfg가 어떻게 써지나");

            Fake.Install();
            Strings.Init("ko");
            Fake.WriteSettings("{\"mode\":\"casual\",\"map\":\"de_dust2\",\"bots\":3," +
                               "\"level\":\"1\",\"team\":\"any\",\"installDir\":null,\"lang\":\"ko\"}");
            using (new MainForm(Settings.Load())) { }

            Dump("cs2host_bind");
            Dump("cs2host_change");
            Dump("gamemode_casual_server");

            Report.Is("바인드 파일이 있나", File.Exists(CfgPath("cs2host_bind")), true);
            Report.Is("맵 바꾸기 파일이 있나", File.Exists(CfgPath("cs2host_change")), true);
            Report.Is("기본 맵은 changelevel로",
                      File.ReadAllLines(CfgPath("cs2host_change")).Last(), "changelevel de_dust2 customgamemode=0");
            Dump("cs2host_cheats");

            Report.Is("F8은 끼었을 때 kill", File.ReadAllLines(CfgPath("cs2host_bind")).Contains("bind F8 \"sv_cheats 1; kill; exec cs2host_cheats\""), true);

            // 창작마당 맵을 골랐을 때 무엇이 써지는지는 MapChecks가 본다
        }

        private static string CfgPath(string name)
        {
            return System.IO.Path.Combine(Cs2Paths.CfgDir, name + ".cfg");
        }

        private static void Dump(string name)
        {
            string path = CfgPath(name);
            if (!File.Exists(path)) { Report.Note(name + ".cfg — 없음"); return; }
            Report.Note(name + ".cfg:");
            foreach (string line in File.ReadAllLines(path)) Report.Note("    " + line);
        }

        private static void Numbers()
        {
            Report.Head("모드마다 게임에 넘기는 번호");

            Expect("casual", 0, 0);
            Expect("competitive", 0, 1);
            Expect("wingman", 0, 2);
            Expect("rush", 0, 6);
            Expect("deathmatch", 1, 2);
            Expect("armsrace", 1, 0);
            Expect("retake", 0, 5);
        }

        private static void Expect(string key, int type, int mode)
        {
            GameMode m = GameData.Modes.FirstOrDefault(x => x.Key == key);
            if (m == null) { Report.Fail("그런 모드가 없다: " + key); return; }
            Report.Is(m.Ko + " (game_type/game_mode)", m.Type + "/" + m.Mode, type + "/" + mode);
        }

        /// <summary>
        /// 봇 설정은 gamemode_&lt;이름&gt;_server.cfg 에 들어간다. 이름이 틀리면 게임이 안 읽어
        /// 봇 설정이 조용히 안 먹는다 — 윙맨은 모드 이름과 파일 이름이 다르다.
        /// </summary>
        private static void BotCfgNames()
        {
            Report.Head("봇 설정 파일 이름");

            Report.Is("윙맨", GameData.Modes.First(m => m.Key == "wingman").Cfg, "competitive2v2");
            Report.Is("경쟁", GameData.Modes.First(m => m.Key == "competitive").Cfg, "competitive");

            foreach (GameMode m in GameData.Modes.Where(x => x.Cfg != null))
                Report.Is(m.Ko + " 파일이 목록에 있나", GameData.ServerCfgs.Contains(m.Cfg), true);
        }

        private static void WingmanAndRushMaps()
        {
            Report.Head("윙맨·러시 맵");

            string[] wingman = GameData.Modes.First(m => m.Key == "wingman").Maps.Select(x => x.Id).ToArray();
            Report.Is("윙맨 맵 수", wingman.Length, 8);
            Report.Is("윙맨 전용 셋이 있나",
                      wingman.Contains("de_debris") && wingman.Contains("de_eldorado") && wingman.Contains("de_poseidon"),
                      true);

            // 2026-11-17 CS2 업데이트 — 코블이 들어오고 볼더·파흐베르크·쉘터가 공식 목록에서 빠졌다
            string[] gone = { "de_boulder", "de_fachwerk", "cs_shelter" };
            foreach (string key in new[] { "casual", "competitive", "wingman", "deathmatch", "retake" })
            {
                string[] ids = GameData.Modes.First(m => m.Key == key).Maps.Select(x => x.Id).ToArray();
                Report.Is(key + "에 코블이 있나", ids.Contains("de_cbble"), true);
                Report.Is(key + "에 빠진 맵이 남았나", ids.Any(gone.Contains), false);
            }

            GameMap[] rush = GameData.Modes.First(m => m.Key == "rush").Maps;
            Report.Is("러시 맵 수", rush.Length, 1);
            Report.Is("러시 맵", rush[0].Id, "rush_001");
        }

        /// <summary>모드가 봇을 직접 정하는 곳은 칸을 잠가야 한다. 고를 수 있는데 안 먹는 게 제일 나쁘다.</summary>
        private static void BotsLockedWhereModeDecides()
        {
            Report.Head("봇을 모드가 정하는 곳은 잠기나");

            Report.Is("탈환", GameData.Modes.First(m => m.Key == "retake").BotsConfigurable, false);
            Report.Is("러시", GameData.Modes.First(m => m.Key == "rush").BotsConfigurable, false);
            Report.Is("경쟁은 고를 수 있나", GameData.Modes.First(m => m.Key == "competitive").BotsConfigurable, true);
            Report.Is("윙맨은 고를 수 있나", GameData.Modes.First(m => m.Key == "wingman").BotsConfigurable, true);

            Strings.Init("ko");
            Report.Is("러시 안내", Strings.ModeBotsNote("rush").Trim(),
                      "※ 러시는 봇을 게임이 정해요 (3대3, 빈자리를 채워요)");
            Report.Is("탈환 안내", Strings.ModeBotsNote("retake").Trim(),
                      "※ 탈환은 봇을 게임이 정해요 (수비 테러리스트 봇)");

            LockedBotsLeaveNoCfg();
            ServerModeFromLog();
        }

        /// <summary>
        /// 「윙맨에서 F10 두 번」 안내는 앱 설정이 아니라 서버가 찍은 지금 모드로 판단한다.
        /// 데스매치도 game_mode가 2라서 type까지 같이 읽어야 한다.
        /// </summary>
        private static void ServerModeFromLog()
        {
            Report.Head("로그에서 서버의 지금 모드를 읽나");

            Fake.Install();
            DateTime at = DateTime.Now;
            string t1 = at.ToString("MM/dd HH:mm:ss", CultureInfo.InvariantCulture);
            string t2 = at.AddSeconds(5).ToString("MM/dd HH:mm:ss", CultureInfo.InvariantCulture);
            File.WriteAllText(Cs2Paths.ConsoleLog,
                t1 + " [Server]       c_game_type int( 0 = 0x0 )\r\n" +
                t1 + " [Server]       c_game_mode int( 2 = 0x2 )\r\n");

            int type, mode;
            Report.Is("읽혔나", ConsoleLog.CurrentGameMode(at.AddSeconds(-5), out type, out mode), true);
            Report.Is("윙맨", type + "/" + mode, "0/2");

            File.AppendAllText(Cs2Paths.ConsoleLog,
                t2 + " [Server]       c_game_type int( 1 = 0x1 )\r\n" +
                t2 + " [Server]       c_game_mode int( 2 = 0x2 )\r\n");
            ConsoleLog.CurrentGameMode(at.AddSeconds(-5), out type, out mode);
            Report.Is("마지막 값을 쓰나 (데스매치)", type + "/" + mode, "1/2");

            Report.Is("시작 전 기록은 안 쓰나",
                      ConsoleLog.CurrentGameMode(at.AddMinutes(1), out type, out mode), false);

            // 이어 읽기 — 새로 쓴 로그(CS2를 다시 켬)는 처음부터 다시 읽어야 한다. 앞에 읽은 것이 남으면 죽은 값이 나온다
            File.WriteAllText(Cs2Paths.ConsoleLog,
                t2 + " [Server]       c_game_type int( 0 = 0x0 )\r\n" +
                t2 + " [Server]       c_game_mode int( 1 = 0x1 )\r\n");
            ConsoleLog.CurrentGameMode(at.AddSeconds(-5), out type, out mode);
            Report.Is("새로 쓴 로그는 처음부터 (경쟁)", type + "/" + mode, "0/1");

            // 줄이 반쯤 쓰인 채 읽혀도 다음에 나머지가 붙으면 한 줄로 읽는다
            File.AppendAllText(Cs2Paths.ConsoleLog, t2 + " [Server]       c_game_type int( 1");
            ConsoleLog.CurrentGameMode(at.AddSeconds(-5), out type, out mode);
            Report.Is("반 줄은 아직 안 쓰나", type + "/" + mode, "0/1");
            File.AppendAllText(Cs2Paths.ConsoleLog, " = 0x1 )\r\n");
            ConsoleLog.CurrentGameMode(at.AddSeconds(-5), out type, out mode);
            Report.Is("나머지가 붙으면 쓰나", type + "/" + mode, "1/1");

            Report.Head("로그 시각 — 연도가 없어도 해가 바뀌는 날에 맞나");
            var newYear = new DateTime(2027, 1, 1, 0, 0, 30);
            Report.Is("1월 1일에 읽은 12/31 줄은 작년", ConsoleLog.ParseTime("12/31 23:59:50 x", newYear).Year, 2026);
            Report.Is("1월 1일 줄은 올해", ConsoleLog.ParseTime("01/01 00:00:10 x", newYear).Year, 2027);
            Report.Is("평소엔 올해", ConsoleLog.ParseTime("06/15 12:00:00 x", new DateTime(2026, 6, 15, 12, 0, 5)).Year, 2026);
        }

        /// <summary>
        /// 잠긴 칸의 값이 파일로 새면 안 된다. 탈환은 gamemode_casual_server.cfg도 읽어서,
        /// 직전에 캐주얼·윙맨에서 고른 봇 수가 모드 규칙을 덮었다(2026-10-24 실기, 봇 1명).
        /// </summary>
        private static void LockedBotsLeaveNoCfg()
        {
            Report.Head("봇을 모드가 정하는 곳을 고르면 봇 설정 파일이 남지 않나");

            Fake.Install();
            Strings.Init("ko");
            Fake.WriteSettings("{\"mode\":\"casual\",\"map\":\"de_dust2\",\"bots\":2," +
                               "\"level\":\"0\",\"team\":\"t\",\"installDir\":null,\"lang\":\"ko\"}");
            using (new MainForm(Settings.Load())) { }
            Report.Is("캐주얼에선 파일이 생기나", File.Exists(CfgPath("gamemode_casual_server")), true);

            foreach (string key in new[] { "retake", "rush" })
            {
                string map = key == "rush" ? "rush_001" : "de_dust2";
                Fake.WriteSettings("{\"mode\":\"" + key + "\",\"map\":\"" + map + "\",\"bots\":2," +
                                   "\"level\":\"0\",\"team\":\"t\",\"installDir\":null,\"lang\":\"ko\"}");
                using (new MainForm(Settings.Load())) { }
                Report.Is(key + " — 캐주얼 봇 파일이 지워졌나", File.Exists(CfgPath("gamemode_casual_server")), false);
            }
        }

        /// <summary>새 모드도 보이는 이름이 아니라 키로 되살아나야 한다.</summary>
        private static void SavedByKeyNotName()
        {
            Report.Head("새 모드가 설정에서 되살아나나");

            Fake.Install("de_debris", "de_eldorado", "de_poseidon", "rush_001");
            Strings.Init("ko");

            Fake.WriteSettings("{\"mode\":\"wingman\",\"map\":\"de_poseidon\",\"bots\":0," +
                               "\"level\":\"1\",\"team\":\"any\",\"installDir\":null,\"lang\":\"ko\"}");
            using (var form = new MainForm(Settings.Load()))
            {
                Report.Is("모드", Peek.Combo(form, "_mode"), "윙맨");
                Report.Is("맵", Peek.Combo(form, "_map"), "포세이돈");
            }

            Fake.WriteSettings("{\"mode\":\"rush\",\"map\":\"rush_001\",\"bots\":0," +
                               "\"level\":\"1\",\"team\":\"any\",\"installDir\":null,\"lang\":\"ko\"}");
            using (var form = new MainForm(Settings.Load()))
            {
                Report.Is("모드", Peek.Combo(form, "_mode"), "러시");
                Report.Is("맵", Peek.Combo(form, "_map"), "컴플렉스");
                Report.Is("봇 칸이 잠겼나", Peek.Enabled(form, "_bots"), false);
            }
        }
    }
}
