using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>
    /// 1.4.0 화면 — 모드는 위쪽 탭, 맵은 타일. 탭·타일은 보이지 않는 콤보(_mode·_map)를 바꾸는 쪽이라,
    /// 누르면 콤보가 따라 바뀌고 저장·F10 파일까지 가는지를 본다. 창을 안 띄우니 눌러서 보이는 모양은 실기로 본다.
    /// </summary>
    internal static class TileChecks
    {
        public static void Run()
        {
            Fake.Install("de_debris");
            Fake.ClearWorkshopMaps();
            Fake.WorkshopMaps("3070596071=aim_botz", "555=de_big_wingman");
            Fake.WorkshopInfoCache("3070596071|Aim Botz|Classic", "555|Big Wingman Map|Wingman");

            TabsFollowModes();
            TilesMatchMaps();
            TileClickPicksMap();
            TabClickSwitchesMode();
            WorkshopHeaderHidesWhenEmpty();
            PictureShowsWhenSaved();
            StarPutsMapFirst();
            KindMarks();
            MapNotes();
            MarksMoveBetweenPcs();
            MapFilter();
            WorkshopSort();
            RescanOnlyWhenMapsChange();
            StatusTextFits();
            SettingsButtonHoldsMarks();
            TabsHaveTips();
            BrokenSettingsKept();
            WindowGrows();

            Fake.ClearWorkshopMaps();
            Fake.ForgetWorkshopInfo();
        }


        /// <summary>
        /// 함께 써 본 사람이 최대화가 안 돼 답답하다고 해서 창을 키울 수 있게 열었다(2026-10-25).
        /// 여는 것과 큰 화면에서 쓸만한 것은 다른 일이라, 늘어난 자리를 타일이 먹는지까지 본다 —
        /// 안 먹으면 가운데만 차고 양쪽이 비어 보인다. 창을 띄우지 않고 크기만 바꿔 칸 자리를 읽는다.
        /// </summary>
        private static void WindowGrows()
        {
            Report.Head("창을 키울 수 있나, 키우면 타일이 늘어나나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                Report.Is("최대화 버튼이 있나", form.MaximizeBox, true);
                Report.Is("크기를 바꿀 수 있나", form.FormBorderStyle.ToString(), "Sizable");
                Report.Is("최소 크기가 쓰던 크기인가", form.MinimumSize == form.Size, true);

                var host = Peek.Field<Panel>(form, "_tileHost");
                var area = Peek.Field<FlowLayoutPanel>(form, "_tileArea");
                var status = Peek.Field<Label>(form, "_status");
                var launch = Peek.Field<Button>(form, "_launch");
                var copyLink = Peek.Field<Button>(form, "_copyLink");

                int hostW = host.Width, hostH = host.Height, areaW = area.Width;
                int perRow = PerRow(area);
                int starBefore = StarSize(area.Controls.OfType<MapTile>().First());
                Report.Note("키우기 전 — 타일 칸 " + hostW + "×" + hostH + ", 한 줄에 " + perRow + "개");

                form.ClientSize = new Size(1600, 1000);
                Relayout(form);

                Report.Is("타일 칸이 넓어졌나", host.Width > hostW, true);
                Report.Is("타일 칸이 높아졌나", host.Height > hostH, true);
                Report.Is("안쪽 칸도 같이 넓어졌나", area.Width > areaW, true);
                Report.Is("한 줄에 더 들어가나 (" + perRow + " → " + PerRow(area) + ")",
                          PerRow(area) > perRow, true);

                // 넓힌 만큼 타일도 커진다. 다만 그림 원본이 264 폭이라 그보다는 안 키운다 —
                // 거기 닿으면 칸을 하나 더 만드는 쪽으로 간다(디렉터가 2번으로 골랐다)
                MapTile grown = area.Controls.OfType<MapTile>().First();
                Report.Note("키운 뒤 타일 " + grown.Width + "×" + grown.Height);
                Report.Is("타일이 커졌나", grown.Width > MapTile.TileWidth, true);
                Report.Is("원본 폭을 안 넘나", grown.Width <= MapTile.MaxTileWidth, true);
                Report.Is("비율이 유지되나",
                          Math.Abs(grown.Height - grown.Width * MapTile.TileHeight / MapTile.TileWidth) <= 1, true);
                Report.Is("한 줄이 꽉 차나 (남는 폭 " + Slack(host, area, grown) + "px)",
                          Slack(host, area, grown) < grown.Width, true);

                // 타일만 커지고 글자·별·딱지가 그대로면 큰 타일에서 글자만 작아 보인다(2026-10-26 백로그)
                Report.Is("글자·별이 같이 커지나 (배율 " + Scale(grown).ToString("0.00") + ")",
                          Scale(grown) > 1.3f, true);
                Report.Is("별 상자도 커졌나 (" + starBefore + " → " + StarSize(grown) + ")",
                          StarSize(grown) > starBefore, true);
                Report.Is("별이 타일 안에 있나",
                          StarBoxOf(grown).Right <= grown.Width && StarBoxOf(grown).Top >= 0, true);

                // ⚠️ 아주 넓히는 것은 창 크기로 못 본다 — 안 띄운 창에 화면보다 큰 크기를 주면
                // ClientSize는 그 값을 돌려주는데 실제 자리는 화면에 맞춰 잘려 앵커가 어긋난다.
                // 그래서 타일 칸을 직접 넓히고 셈만 다시 돌린다
                int wideCols = PerRow(area);
                int hostWide = host.Width;
                host.Width = 2600;
                Refit(form);
                MapTile capped = area.Controls.OfType<MapTile>().First();
                Report.Note("타일 칸 2600 — 타일 " + capped.Width + ", 한 줄 " + PerRow(area) + "개");
                Report.Is("상한에 닿으면 안 더 커지나", capped.Width <= MapTile.MaxTileWidth, true);
                Report.Is("대신 칸이 늘어나나 (" + wideCols + " → " + PerRow(area) + ")",
                          PerRow(area) > wideCols, true);

                host.Width = hostWide;   // 손으로 넓힌 것은 되돌린다 — 안 그러면 앵커 기준이 틀어진다
                Refit(form);

                form.ClientSize = new Size(1600, 1000);
                Relayout(form);

                Report.Is("상태 칸이 바닥에 붙어 있나",
                          form.ClientSize.Height - (status.Bottom) < 120, true);
                Report.Is("버튼 줄이 바닥에 붙어 있나", launch.Bottom < form.ClientSize.Height, true);
                Report.Is("▶ 버튼이 복사 버튼까지 늘어났나", launch.Right + 10 <= copyLink.Left, true);
                Report.Is("가운데가 비지 않나 (▶ 오른끝 " + launch.Right + " / 복사 왼끝 " + copyLink.Left + ")",
                          copyLink.Left - launch.Right <= 12, true);
                // ▶만 늘리니 최대화에서 금색 막대가 화면을 가로질렀다 — 980의 비율(440:280)대로 나눈다
                Report.Is("버튼 줄을 비율대로 나누나 (▶ " + launch.Width + " / 링크 " + copyLink.Width + ")",
                          Math.Abs(launch.Width * 280 - copyLink.Width * 440) <= 440 * 2, true);
                var copyAddress = Peek.Field<Button>(form, "_copyAddress");
                Report.Is("주소 복사가 오른끝에 붙나", form.ClientSize.Width - copyAddress.Right, 20);

                // 봇 콤보가 그대로면 상태 칸·버튼 줄만 끝까지 가서 줄이 안 맞는다
                var last = Peek.Field<ComboBox>(form, "_cheats");   // 줄 맨 끝 칸 — 12-19부터 치트
                var bots = Peek.Field<ComboBox>(form, "_bots");
                Report.Is("봇 콤보 줄이 타일 칸과 같은 왼끝인가", bots.Left, host.Left);
                Report.Is("봇 콤보 줄이 타일 칸 오른끝까지 가나 (" + last.Right + " / " + host.Right + ")",
                          Math.Abs(last.Right - host.Right) <= 3, true);

                // 둥근 모서리는 깎은 모양(Region)이 크기에 박힌다. 크기가 바뀌어도 그대로면 커진 타일·타일 칸·▶가
                // 만들 때 크기로 잘려 이름·별·글자가 사라졌다(2026-10-26 디렉터 화면, 1.4.3 시험판)
                Report.Is("타일 칸의 깎은 모양이 따라 커졌나", RegionWidth(host) >= host.Width - 1, true);
                Report.Is("타일의 깎은 모양이 따라 커졌나", RegionWidth(grown) >= grown.Width - 1, true);
                Report.Is("▶의 깎은 모양이 따라 커졌나", RegionWidth(launch) >= launch.Width - 1, true);
                Report.Is("상태 칸의 깎은 모양이 따라 커졌나", RegionWidth(status) >= status.Width - 1, true);

                // 덮는 판은 만들 때 한 번 센 가운데라 창이 커지면 왼쪽으로 쏠린다
                var title = Peek.Field<Label>(form, "_updateTitle");
                Report.Is("새 판 알림 글이 가운데인가",
                          Math.Abs((title.Left + title.Width / 2) - form.ClientSize.Width / 2) <= 1, true);

                // 작은 화면으로 되돌려도 쓰던 대로여야 한다
                form.ClientSize = new Size(980, 810);
                Relayout(form);
                Report.Is("되돌리면 한 줄 개수도 돌아오나", PerRow(area), perRow);
                MapTile back = area.Controls.OfType<MapTile>().First();
                Report.Is("되돌리면 타일도 쓰던 크기 가까이 (" + back.Width + ")",
                          back.Width >= MapTile.TileWidth && back.Width < MapTile.TileWidth + 12, true);
            }
        }





        /// <summary>안 띄운 창은 Resize가 미덥지 않아 배치를 직접 돌린다.</summary>
        private static void Relayout(MainForm form)
        {
            typeof(MainForm).GetMethod("LayoutOnResize", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(form, null);
        }

        /// <summary>타일 칸 폭을 손으로 바꾼 뒤 타일 크기 셈을 다시 돌린다.</summary>
        private static void Refit(MainForm form)
        {
            typeof(MainForm).GetMethod("FitTileSize", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(form, null);
        }

        /// <summary>타일이 기본 크기의 몇 배인가 — 글자·별도 이 배율로 커져야 한다.</summary>
        private static float Scale(MapTile tile)
        {
            return (float)typeof(MapTile)
                .GetProperty("Scale", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(tile, null);
        }

        private static Rectangle StarBoxOf(MapTile tile)
        {
            return (Rectangle)typeof(MapTile)
                .GetProperty("StarBox", BindingFlags.Instance | BindingFlags.NonPublic)
                .GetValue(tile, null);
        }

        private static int StarSize(MapTile tile) { return StarBoxOf(tile).Width; }

        /// <summary>깎은 모양의 폭. 깎지 않았으면 컨트롤 폭.</summary>
        private static int RegionWidth(Control c)
        {
            if (c.Region == null) return c.Width;
            using (Graphics g = c.CreateGraphics())
                return (int)Math.Round(c.Region.GetBounds(g).Width);
        }

        /// <summary>한 줄에서 남는 폭 — 작을수록 꽉 찬 것이다.</summary>
        private static int Slack(Panel host, FlowLayoutPanel area, MapTile tile)
        {
            int usable = host.ClientSize.Width - area.Padding.Horizontal;
            int per = tile.Width + 6;
            return usable - (usable / per) * per;
        }

        /// <summary>타일 한 줄에 몇 개 들어가나 — 맨 윗줄에 있는 타일 수를 센다.</summary>
        private static int PerRow(FlowLayoutPanel area)
        {
            MapTile[] tiles = area.Controls.OfType<MapTile>().ToArray();
            if (tiles.Length == 0) return 0;
            int top = tiles.Min(t => t.Top);
            return tiles.Count(t => t.Top == top);
        }

        private static MainForm Open(string mode, string map)
        {
            Strings.Init("ko");
            Fake.WriteSettings("{\"mode\":\"" + mode + "\",\"map\":\"" + map + "\",\"bots\":0," +
                               "\"level\":\"1\",\"team\":\"any\",\"installDir\":null,\"lang\":\"ko\"}");
            return new MainForm(Settings.Load());
        }

        private static RadioButton[] Tabs(Form form)
        {
            return Peek.Field<Panel>(form, "_tabs").Controls.OfType<RadioButton>().ToArray();
        }

        /// <summary>지금 타일 칸에 보이는 것 — 왼쪽 탭이 고른 한쪽(기본 맵 또는 창작마당)만이다.</summary>
        private static MapTile[] Tiles(Form form)
        {
            return Peek.Field<FlowLayoutPanel>(form, "_tileArea").Controls.OfType<MapTile>().ToArray();
        }

        private static void ShowWorkshop(Form form) { Click(Peek.Field<RadioButton>(form, "_kindWorkshop")); }
        private static void ShowBuiltIn(Form form) { Click(Peek.Field<RadioButton>(form, "_kindBuiltIn")); }

        private static void Click(Control control)
        {
            typeof(Control).GetMethod("OnClick", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(control, new object[] { EventArgs.Empty });
        }

        private static void TabsFollowModes()
        {
            Report.Head("모드 탭이 게임 순서대로 있나, 고른 탭이 켜져 있나");

            using (MainForm form = Open("wingman", "de_debris"))
            {
                RadioButton[] tabs = Tabs(form);
                Report.Is("탭 수", tabs.Length, GameData.Modes.Length);
                Report.Is("탭 이름", string.Join(" / ", tabs.Select(t => t.Text)),
                          string.Join(" / ", GameData.Modes.Select(m => m.Ko)));
                Report.Is("켜진 탭", string.Join(",", tabs.Where(t => t.Checked).Select(t => t.Text)), "윙맨");

                Peek.Click(form, "EN");
                Report.Is("영어 탭 이름", Tabs(form)[0].Text, "Casual");
                Report.Is("언어를 바꿔도 켜진 탭", string.Join(",", Tabs(form).Where(t => t.Checked).Select(t => t.Text)), "Wingman");
                Peek.Click(form, "한");
            }
        }

        private static void TilesMatchMaps()
        {
            Report.Head("타일이 맵 목록과 같은가");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                ComboBox map = Peek.Field<ComboBox>(form, "_map");
                MapTile[] tiles = Tiles(form);
                Report.Is("처음엔 기본 맵 칸 (고른 맵이 기본 맵)", tiles.All(t => !t.Map.IsWorkshop), true);
                Report.Is("고른 타일", string.Join(",", tiles.Where(t => t.Selected).Select(t => t.Map.Id)), "de_dust2");
                int builtIn = tiles.Length;

                ShowWorkshop(form);
                tiles = Tiles(form);
                Report.Is("창작마당 칸으로 바뀌나", tiles.All(t => t.Map.IsWorkshop), true);
                Report.Is("두 칸을 합치면 맵 수", builtIn + tiles.Length, map.Items.Count);
                Report.Is("창작마당 타일 이름은 「창작마당 · 」 없이", tiles.First().Map.TileName, "Aim Botz");
                Report.Is("윙맨 태그 맵은 캐주얼에 없나", tiles.Any(t => t.Map.WorkshopId == "555"), false);
                Report.Is("고른 맵은 그대로", Peek.Combo(form, "_map"), "더스트2");
                Report.Has("탭에 맵 수", Peek.Field<RadioButton>(form, "_kindWorkshop").Text, "1");
            }
        }

        private static void TileClickPicksMap()
        {
            Report.Head("타일을 누르면 그 맵을 고르고 F10 파일까지 가나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                ShowWorkshop(form);
                MapTile botz = Tiles(form).First(t => t.Map.WorkshopId == "3070596071");
                Press(botz, new Point(20, 60), MouseButtons.Left);
                Click(botz);

                Report.Is("고른 맵", Peek.Combo(form, "_map"), "창작마당 · Aim Botz");
                Report.Is("켜진 타일", string.Join(",", Tiles(form).Where(t => t.Selected).Select(t => t.Map.Id)),
                          "workshop/3070596071/aim_botz");
                Report.Is("설정에 남았나", Settings.Load().Map, "workshop/3070596071/aim_botz");

                string change = Path.Combine(Cs2Paths.CfgDir, "cs2host_change.cfg");
                Report.Is("F10 파일", File.ReadAllLines(change).Last(l => l.Length > 0),
                          "changelevel aim_botz customgamemode=3070596071 nomapvalidation=true");
            }
        }

        private static void TabClickSwitchesMode()
        {
            Report.Head("탭을 누르면 모드가 바뀌고 그 모드의 맵 타일로 바뀌나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                RadioButton wingman = Tabs(form).First(t => t.Text == "윙맨");
                Click(wingman);

                Report.Is("고른 모드", Peek.Combo(form, "_mode"), "윙맨");
                Report.Is("켜진 탭", string.Join(",", Tabs(form).Where(t => t.Checked).Select(t => t.Text)), "윙맨");
                ShowWorkshop(form);
                Report.Is("윙맨 태그 맵이 떴나", Tiles(form).Any(t => t.Map.WorkshopId == "555"), true);
                Report.Is("Classic 맵은 빠졌나", Tiles(form).Any(t => t.Map.WorkshopId == "3070596071"), false);

                Click(Tabs(form).First(t => t.Text == "탈환"));
                Report.Is("탈환이면 봇 칸이 잠기나", Peek.Enabled(form, "_bots"), false);
            }
        }

        private static void WorkshopHeaderHidesWhenEmpty()
        {
            Report.Head("창작마당 맵이 없는 모드는 창작마당 탭이 꺼지나");

            using (MainForm form = Open("retake", "de_dust2"))
            {
                Report.Is("탈환 — 창작마당 탭", Peek.Field<RadioButton>(form, "_kindWorkshop").Enabled, false);
                ShowWorkshop(form);
                Report.Is("눌러도 기본 맵 칸에 남나", Tiles(form).All(t => !t.Map.IsWorkshop), true);
            }
        }

        /// <summary>받아 둔 그림이 있으면 타일에 붙는다. 바깥 요청 없이 보려고 그림 파일을 미리 놓는다.</summary>
        private static object Call(Form form, string method, params object[] args)
        {
            return typeof(MainForm).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(form, args);
        }

        /// <summary>
        /// 별은 타일 고르기와 따로 눌린다. 별 자리를 누르면 그 맵이 칸 맨 앞으로 가고 고른 맵은 안 바뀐다.
        /// 별 자리가 아닌 곳을 누르면 평소처럼 고른다.
        /// </summary>
        private static void StarPutsMapFirst()
        {
            Report.Head("별을 누르면 그 맵이 맨 앞으로 — 고르기와 따로");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                MapTile nuke = Tiles(form).First(t => t.Map.Id == "de_nuke");
                Report.Is("처음엔 맨 앞이 아니다", Tiles(form)[0].Map.Id != "de_nuke", true);

                // 별 자리(오른쪽 위)를 누른 것처럼
                Press(nuke, new Point(nuke.Width - 15, 15), MouseButtons.Left);
                Click(nuke);

                Report.Is("맨 앞", Tiles(form)[0].Map.Id, "de_nuke");
                Report.Is("별이 찼나", Tiles(form)[0].Favorite, true);
                Report.Is("고른 맵은 그대로", Peek.Combo(form, "_map"), "더스트2");
                Report.Is("설정에 남았나", string.Join(",", Settings.Load().Favorites ?? new string[0]), "de_nuke");

                // 별이 아닌 곳은 고르기
                MapTile again = Tiles(form)[0];
                Press(again, new Point(20, 60), MouseButtons.Left);
                Click(again);
                Report.Is("가운데를 누르면 고른다", Peek.Combo(form, "_map"), "뉴크");

                Call(form, "ToggleFavorite", "de_nuke");
                Report.Is("한 번 더 누르면 풀린다", Settings.Load().Favorites.Length, 0);
            }

            RightClickOnlyOpensMenu();
        }

        private static void Press(MapTile tile, Point at, MouseButtons button)
        {
            typeof(MapTile).GetField("_pressedAt", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(tile, at);
            typeof(MapTile).GetField("_pressedButton", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(tile, button);
        }

        /// <summary>
        /// Control의 Click은 오른쪽 버튼에도 온다. 오른쪽 클릭이 별 칸에 닿으면 별이 토글되고 타일을 다시 그려,
        /// 이어서 뜨는 종류 메뉴가 지워진 타일에 뜨다 앱이 죽었다(ObjectDisposedException, 2026-10-24 B 실기).
        /// </summary>
        private static void RightClickOnlyOpensMenu()
        {
            Report.Head("오른쪽 클릭은 별도 고르기도 안 건드리나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                MapTile nuke = Tiles(form).First(t => t.Map.Id == "de_nuke");
                Press(nuke, new Point(nuke.Width - 15, 15), MouseButtons.Right);
                Click(nuke);
                Report.Is("별 칸 오른쪽 클릭 — 별 그대로", Settings.Load().Favorites == null || Settings.Load().Favorites.Length == 0, true);
                Report.Is("타일이 안 지워졌나", nuke.IsDisposed, false);

                Press(nuke, new Point(20, 60), MouseButtons.Right);
                Click(nuke);
                Report.Is("가운데 오른쪽 클릭 — 고른 맵 그대로", Peek.Combo(form, "_map"), "더스트2");
            }
        }

        /// <summary>
        /// 껐다 켜니 종류 표시가 다 사라졌다(2026-10-24). 깨진 설정은 기본값으로 시작하되,
        /// 다음 저장이 덮기 전에 따로 떼어 둬야 사람이 쌓은 것을 되살릴 수 있다.
        /// </summary>
        private static void BrokenSettingsKept()
        {
            Report.Head("깨진 설정 파일은 따로 남기고, 저장은 바꿔치기로");

            string path = Fake.SettingsPath();
            string dir = Path.GetDirectoryName(path);
            Directory.CreateDirectory(dir);
            foreach (string old in Directory.GetFiles(dir, "settings.broken-*.json")) File.Delete(old);

            File.WriteAllText(path, "{\"mode\":\"casual\",\"mapKinds\":[\"de_dust2=bomb2\"");   // 쓰다 끊긴 꼴
            Settings loaded = Settings.Load();
            Report.Is("기본값으로 시작하나", loaded.KindOf("de_dust2") == null, true);
            string[] kept = Directory.GetFiles(dir, "settings.broken-*.json");
            Report.Is("깨진 파일을 떼어 뒀나", kept.Length, 1);
            Report.Is("떼어 둔 파일에 표시가 남았나", kept.Length == 1 && File.ReadAllText(kept[0]).Contains("de_dust2=bomb2"), true);
            foreach (string old in kept) File.Delete(old);

            loaded.SetKind("de_dust2", "bomb1");
            loaded.Save();
            Report.Is("저장 뒤 다시 읽히나", Settings.Load().KindOf("de_dust2"), "bomb1");
            Report.Is("임시 파일이 안 남았나", File.Exists(path + ".tmp"), false);
        }

        /// <summary>오른쪽 클릭으로 단 종류는 진하게, 안 단 맵은 이름 앞부분으로 짐작해 흐리게.</summary>
        private static void KindMarks()
        {
            Report.Head("맵 종류 딱지 — 직접 단 것과 짐작한 것");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                MapTile dust = Tiles(form).First(t => t.Map.Id == "de_dust2");
                Report.Is("de_ → 폭탄 짐작", dust.Kind + "/" + dust.KindGuessed, "bomb/True");

                Call(form, "SetMapKind", "de_dust2", MapKind.Bomb2);
                dust = Tiles(form).First(t => t.Map.Id == "de_dust2");
                Report.Is("직접 단 것", dust.Kind + "/" + dust.KindGuessed, "bomb2/False");
                Report.Is("설정에 남았나", Settings.Load().KindOf("de_dust2"), "bomb2");

                Call(form, "SetMapKind", "de_dust2", null);
                Report.Is("지우면 짐작으로", Tiles(form).First(t => t.Map.Id == "de_dust2").Kind, "bomb");

                ShowWorkshop(form);
                MapTile botz = Tiles(form).First(t => t.Map.WorkshopId == "3070596071");
                Report.Is("앞부분 없는 창작마당 맵(aim_botz)은 딱지 없음", botz.Kind == null, true);
            }
        }

        /// <summary>오른쪽 클릭으로 단 메모가 타일에 실리고, 지우면 빠지나(2026-11-28 디렉터).</summary>
        private static void MapNotes()
        {
            Report.Head("맵 메모 — 달기·고치기·지우기");

            Report.Is("줄바꿈·앞뒤 공백 정리", Settings.CleanNote("  에임\r\n연습  "), "에임 연습");
            Report.Is("빈 메모는 없음으로", Settings.CleanNote("   ") == null, true);
            Report.Is("길면 자름", Settings.CleanNote(new string('가', 80)).Length, Settings.NoteMaxLength);

            using (MainForm form = Open("casual", "de_dust2"))
            {
                Call(form, "SetMapNote", "de_dust2", "친구랑 3대3");
                Report.Is("타일에 실렸나", Tiles(form).First(t => t.Map.Id == "de_dust2").Note, "친구랑 3대3");
                Report.Is("설정에 남았나", Settings.Load().NoteOf("de_dust2"), "친구랑 3대3");
                Report.Is("다른 맵은 그대로", Tiles(form).First(t => t.Map.Id != "de_dust2").Note == null, true);

                Call(form, "SetMapNote", "de_dust2", "a=b 들어가도");
                Report.Is("고치면 하나만 남나", Settings.Load().MapNotes.Count(r => r.StartsWith("de_dust2=")), 1);
                Report.Is("= 가 든 메모", Settings.Load().NoteOf("de_dust2"), "a=b 들어가도");

                Call(form, "SetMapNote", "de_dust2", null);
                Report.Is("지우면 빠지나", Tiles(form).First(t => t.Map.Id == "de_dust2").Note == null, true);
            }
        }

        /// <summary>별·종류·메모를 파일로 내보내 다른 PC에서 합친다(2026-11-28 디렉터). 그 PC 것은 안 지운다.</summary>
        private static void MarksMoveBetweenPcs()
        {
            Report.Head("별·표시·메모 내보내기·가져오기");

            string file = Path.Combine(Path.GetTempPath(), "cs2host-marks-check.json");
            var from = new Settings();
            from.ToggleFavorite("de_mirage");
            from.SetKind("workshop/555/de_big_wingman", MapKind.Bomb1);
            from.SetNote("de_mirage", "a=b 메모");
            from.SetNote("de_nuke", "가져온 쪽");
            from.Lang = "en";
            from.ExportMarks(file);
            Report.Is("언어 같은 그 PC 몫은 안 나가나", File.ReadAllText(file).Contains("\"lang\""), false);

            var to = new Settings();
            to.ToggleFavorite("de_dust2");
            to.SetNote("de_dust2", "이 PC 것");
            to.SetNote("de_nuke", "덮일 것");
            int maps = to.ImportMarks(file);
            Report.Is("가져온 맵 수", maps, 3);
            Report.Is("별 합쳐짐", to.IsFavorite("de_mirage") && to.IsFavorite("de_dust2"), true);
            Report.Is("종류", to.KindOf("workshop/555/de_big_wingman"), MapKind.Bomb1);
            Report.Is("= 가 든 메모", to.NoteOf("de_mirage"), "a=b 메모");
            Report.Is("같은 맵은 가져온 쪽으로", to.NoteOf("de_nuke"), "가져온 쪽");
            Report.Is("이 PC에만 있던 것은 그대로", to.NoteOf("de_dust2"), "이 PC 것");
            Report.Is("두 번 가져와도 별이 안 겹치나", (to.ImportMarks(file) == 3) && to.Favorites.Count(f => f == "de_mirage") == 1, true);

            File.WriteAllText(file, "{\"mode\":\"casual\",\"favorites\":[\"de_inferno\"]}");   // 설정 파일을 잘못 고름
            bool refused;
            try { to.ImportMarks(file); refused = false; } catch (Exception) { refused = true; }
            Report.Is("우리 파일이 아니면 거절", refused && !to.IsFavorite("de_inferno"), true);
            File.Delete(file);
        }

        /// <summary>찾기(이름·메모)와 종류 거르기(2026-11-28 디렉터). 창작마당 칸의 aim_botz·de_big_wingman으로 본다.</summary>
        /// <summary>
        /// 창작마당 칸 정렬 — 이름순·최신순·오래된순(2026-12-12 디렉터). 받은 때는 구독 폴더가 생긴 시각이다.
        /// 이름순으로는 Aim Botz가 앞인데 늦게 받은 Zulu를 최신순에서 앞으로 오게 시각을 뒤집어 둔다.
        /// </summary>
        private static void WorkshopSort()
        {
            Report.Head("창작마당 정렬 — 이름순·최신순·오래된순, 별은 늘 앞");

            Fake.WorkshopMaps("777=de_zulu");
            Fake.WorkshopInfoCache("3070596071|Aim Botz|Classic", "555|Big Wingman Map|Wingman", "777|Zulu|Classic");
            string root = Cs2Paths.WorkshopDir;
            Directory.SetCreationTimeUtc(Path.Combine(root, "3070596071"), new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc));
            Directory.SetCreationTimeUtc(Path.Combine(root, "777"), new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

            try
            {
                using (MainForm form = Open("casual", "de_dust2"))
                {
                    ComboBox sort = Peek.Field<ComboBox>(form, "_sort");
                    Report.Is("기본 맵 칸에선 정렬이 안 보이나", SetVisible(sort), false);

                    ShowWorkshop(form);
                    Func<string> shown = () => string.Join(",", Tiles(form).Select(t => t.Map.WorkshopMapName));
                    Report.Is("창작마당 칸에선 보이나", SetVisible(sort), true);
                    Report.Is("처음은 이름순", shown(), "aim_botz,de_zulu");

                    sort.SelectedIndex = 1;
                    Report.Is("최신순", shown(), "de_zulu,aim_botz");
                    Report.Is("칸은 창작마당 그대로", Tiles(form).All(t => t.Map.IsWorkshop), true);
                    Report.Is("고른 맵은 그대로", Peek.Combo(form, "_map"), "더스트2");
                    Report.Is("설정에 남았나", Settings.Load().WorkshopSort, "newest");

                    sort.SelectedIndex = 2;
                    Report.Is("오래된순", shown(), "aim_botz,de_zulu");

                    Call(form, "ToggleFavorite", "workshop/777/de_zulu");
                    Report.Is("오래된순에서도 별 찍은 맵이 앞", shown(), "de_zulu,aim_botz");
                    Call(form, "ToggleFavorite", "workshop/777/de_zulu");

                    sort.SelectedIndex = 0;
                    Report.Is("이름순으로 돌아오나", shown(), "aim_botz,de_zulu");

                    // 창작마당에서 찾던 중 언어를 바꿔도 그 칸에 머무나(고른 맵은 기본 맵 더스트2)
                    Peek.Field<TextBox>(form, "_search").Text = "zulu";
                    Call(form, "OnLangClick", form, EventArgs.Empty);
                    Report.Is("영어로 바꿔도 창작마당 칸", Tiles(form).Select(t => t.Map.WorkshopMapName).FirstOrDefault(), "de_zulu");
                    Report.Is("검색어는 그대로", Peek.Field<TextBox>(form, "_search").Text, "zulu");
                    Call(form, "OnLangClick", form, EventArgs.Empty);
                    Report.Is("한국어로 돌아와도 창작마당 칸", Tiles(form).All(t => t.Map.IsWorkshop) && Tiles(form).Any(), true);
                    Peek.Field<TextBox>(form, "_search").Text = "";
                }

                // 저장한 정렬로 다시 여나 — Open은 설정을 새로 쓰므로 정렬만 얹어 연다
                Settings saved = Settings.Load();
                saved.WorkshopSort = "newest";
                saved.Save();
                using (MainForm form = new MainForm(Settings.Load()))
                {
                    ShowWorkshop(form);
                    Report.Is("다시 열어도 최신순", string.Join(",", Tiles(form).Select(t => t.Map.WorkshopMapName)), "de_zulu,aim_botz");
                    Report.Is("칸에도 최신순이 골라져 있나", Peek.Field<ComboBox>(form, "_sort").SelectedIndex, 1);
                }
            }
            finally
            {
                try { Directory.Delete(Path.Combine(root, "777"), true); } catch (Exception) { }
                Fake.WorkshopInfoCache("3070596071|Aim Botz|Classic", "555|Big Wingman Map|Wingman");
            }
        }

        /// <summary>창을 안 띄운 확인에선 Visible이 늘 false라, 컨트롤 자신에게 켜 둔 값(STATE_VISIBLE)을 읽는다.</summary>
        private static bool SetVisible(Control control)
        {
            MethodInfo state = typeof(Control).GetMethod("GetState", BindingFlags.Instance | BindingFlags.NonPublic);
            return (bool)state.Invoke(control, new object[] { 0x2 });
        }

        private static void MapFilter()
        {
            Report.Head("맵 찾기 — 이름·메모 검색, 종류 거르기");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                ComboBox kindBox = Peek.Field<ComboBox>(form, "_kindFilter");
                kindBox.SelectedIndex = 2;   // 기본 맵 칸에서 폭탄 2곳 — de_로 짐작한 기본 맵이 들어오나
                Report.Is("기본 맵 de_dust2가 폭탄 2곳에", Tiles(form).Any(t => t.Map.Id == "de_dust2"), true);
                Report.Is("폭탄 2곳에 cs_ 맵은 없나", Tiles(form).Any(t => t.Map.Id.StartsWith("cs_")), false);
                kindBox.SelectedIndex = 0;

                ShowWorkshop(form);
                TextBox search = Peek.Field<TextBox>(form, "_search");
                ComboBox kind = Peek.Field<ComboBox>(form, "_kindFilter");
                Func<string> shown = () => string.Join(",", Tiles(form).Select(t => t.Map.WorkshopMapName).OrderBy(n => n));
                string all = shown();

                search.Text = "BOTZ";
                Report.Is("이름으로(대소문자 무시)", shown(), "aim_botz");

                Call(form, "SetMapNote", "workshop/3070596071/aim_botz", "에임 연습용");
                search.Text = "에임";
                Report.Is("메모로", shown(), "aim_botz");

                search.Text = "없는맵이름";
                Report.Is("맞는 게 없으면 안내", Tiles(form).Any() == false &&
                          Peek.Field<FlowLayoutPanel>(form, "_tileArea").Controls.OfType<Label>().Any(), true);

                search.Text = "";
                kind.SelectedIndex = 4;   // 기타 — 기타로 단 맵만(종류 안 단 맵은 따로 생겼다)
                Report.Is("기타에 종류 없는 맵(aim_botz)은 없나", shown().Split(',').Contains("aim_botz"), false);
                kind.SelectedIndex = 5;   // 종류 없음
                Report.Is("종류 없음에 aim_botz", shown().Split(',').Contains("aim_botz"), true);
                Call(form, "SetMapKind", "workshop/3070596071/aim_botz", MapKind.Other);
                Report.Is("종류를 달면 거기서 빠지나", shown().Split(',').Contains("aim_botz"), false);
                kind.SelectedIndex = 4;
                Report.Is("기타로 달면 기타에", shown().Split(',').Contains("aim_botz"), true);
                Call(form, "SetMapKind", "workshop/3070596071/aim_botz", null);
                kind.SelectedIndex = 3;   // 인질
                Report.Is("인질에 aim_botz는 없나", shown().Split(',').Contains("aim_botz"), false);
                kind.SelectedIndex = 0;
                Report.Is("전체로 돌리면 다 보이나", shown(), all);

                Call(form, "SetMapNote", "workshop/3070596071/aim_botz", null);
            }
        }

        /// <summary>
        /// 창을 다시 누를 때마다 타일이 깜빡였다 — 별 찍은 창작마당 맵이 앞으로 와 있어 순서가 달라 「바뀌었다」로 읽었다
        /// (2026-11-29 디렉터). 맵이 그대로면 타일을 다시 만들지 않고, 바뀌면 다시 그리며 상태 칸에 알린다.
        /// </summary>
        private static void RescanOnlyWhenMapsChange()
        {
            Report.Head("맵이 그대로면 다시 그리지 않나, 바뀌면 알리나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                Call(form, "ToggleFavorite", "workshop/555/de_big_wingman");   // 순서를 섞어 둔다
                Call(form, "ToggleFavorite", "de_nuke");
                MapTile first = Tiles(form)[0];
                Call(form, "RescanMaps", form, EventArgs.Empty);
                Report.Is("그대로면 같은 타일", ReferenceEquals(Tiles(form)[0], first), true);
                Report.Is("그대로면 알림 없음", Peek.Field<Label>(form, "_status").Text.Contains("맵 목록 새로 고침"), false);

                Fake.WorkshopMaps("3070596071=aim_botz", "555=de_big_wingman", "4243=de_more");
                Fake.WorkshopInfoCache("3070596071|Aim Botz|Classic", "555|Big Wingman Map|Wingman", "4243|More Map|Classic");
                Call(form, "RescanMaps", form, EventArgs.Empty);
                Report.Is("바뀌면 알림", Peek.Field<Label>(form, "_status").Text.StartsWith("맵 목록 새로 고침 — 새 맵 1개"), true);

                Call(form, "ToggleFavorite", "de_nuke");
                Call(form, "ToggleFavorite", "workshop/555/de_big_wingman");
            }
            Directory.Delete(Path.Combine(Cs2Paths.WorkshopDir, "4243"), true);
            Fake.WorkshopInfoCache("3070596071|Aim Botz|Classic", "555|Big Wingman Map|Wingman");
        }

        /// <summary>
        /// 가운데 안내 칸이 꽉 차 마지막 줄이 안 보였다(2026-11-30). 모드마다 기본 맵·창작마당 맵을 골라 보고,
        /// 붙는 안내까지 다 들어가는지 글 높이를 잰다. 두 언어 다.
        /// </summary>
        private static void StatusTextFits()
        {
            Report.Head("가운데 안내가 칸 안에 다 들어가나 (모드마다, 두 언어)");

            foreach (string lang in new[] { "ko", "en" })
            {
                using (MainForm form = Open("casual", "de_dust2"))
                {
                    if (lang == "en") Peek.Click(form, "EN");
                    Label status = Peek.Field<Label>(form, "_status");
                    ComboBox mode = Peek.Field<ComboBox>(form, "_mode");
                    ComboBox map = Peek.Field<ComboBox>(form, "_map");
                    int room = status.ClientSize.Height - status.Padding.Vertical;
                    int worst = 0;
                    string worstAt = "";
                    for (int m = 0; m < mode.Items.Count; m++)
                    {
                        mode.SelectedIndex = m;
                        for (int i = 0; i < map.Items.Count; i++)
                        {
                            map.SelectedIndex = i;
                            int need = TextRenderer.MeasureText(status.Text, status.Font,
                                new Size(status.ClientSize.Width - status.Padding.Horizontal, int.MaxValue),
                                TextFormatFlags.WordBreak).Height;
                            if (need > worst) { worst = need; worstAt = mode.Text + " / " + map.Text; }
                        }
                    }
                    Report.Note(lang + " 가장 긴 안내 " + worst + "px / 칸 " + room + "px — " + worstAt);
                    Report.Is(lang + " 다 들어가나", worst <= room, true);
                    mode.SelectedIndex = 0;
                }
            }
        }

        /// <summary>내보내기·가져오기는 맵 하나가 아니라 전부라 「?」 오른쪽 톱니로 옮겼다(2026-11-30 디렉터).</summary>
        private static void SettingsButtonHoldsMarks()
        {
            Report.Head("톱니 버튼에 내보내기·가져오기가 있나, 타일 메뉴에서는 빠졌나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                Button gear = Peek.Field<Button>(form, "_settingsButton");
                Button help = Peek.Field<Button>(form, "_help");
                Report.Is("「?」 바로 오른쪽", gear.Left > help.Right && gear.Left - help.Right <= 8, true);
                Report.Is("창 오른쪽 여백이 다른 버튼 줄과 같은가", form.ClientSize.Width - gear.Right, 20);

                Call(form, "ShowSettingsMenu");
                var menu = Peek.Field<ContextMenuStrip>(form, "_settingsMenu");
                string items = string.Join(" / ", menu.Items.OfType<ToolStripMenuItem>().Select(i => i.Text));
                menu.Close();
                Report.Is("톱니 메뉴", items, Strings.MarksExport + " / " + Strings.MarksImport);

                MapTile dust = Tiles(form).First(t => t.Map.Id == "de_dust2");
                Call(form, "ShowKindMenu", dust, new System.Drawing.Point(5, 5));
                var tileMenu = Peek.Field<ContextMenuStrip>(form, "_kindMenu");
                bool hasExport = tileMenu.Items.OfType<ToolStripMenuItem>().Any(i => i.Text == Strings.MarksExport);
                bool dustHasPage = tileMenu.Items.OfType<ToolStripMenuItem>().Any(i => i.Text == Strings.WorkshopPageOpen);
                tileMenu.Close();
                Report.Is("타일 메뉴에는 없다", hasExport, false);
                Report.Is("기본 맵엔 창작마당 페이지 열기가 없다", dustHasPage, false);

                ShowWorkshop(form);
                MapTile aim = Tiles(form).First(t => t.Map.WorkshopId == "3070596071");
                Call(form, "ShowKindMenu", aim, new System.Drawing.Point(5, 5));
                var aimMenu = Peek.Field<ContextMenuStrip>(form, "_kindMenu");
                string aimItems = string.Join(" / ", aimMenu.Items.OfType<ToolStripMenuItem>().Take(2).Select(i => i.Text));
                ToolStripMenuItem pageItem = aimMenu.Items.OfType<ToolStripMenuItem>().First(i => i.Text == Strings.WorkshopPageOpen);
                Report.Is("지우는 법 풍선 도움말", pageItem.ToolTipText, Strings.WorkshopPageTip);
                Report.Is("메뉴가 풍선 도움말을 띄우나", aimMenu.ShowItemToolTips, true);
                aimMenu.Close();
                Report.Is("창작마당 맵엔 그림 다음에 페이지 열기", aimItems, Strings.PicturesOpen + " / " + Strings.WorkshopPageOpen);
                Report.Is("Steam 앱 주소", MainForm.WorkshopPageInSteam("3070596071"), "steam://url/CommunityFilePage/3070596071");
                Report.Is("웹 주소", MainForm.WorkshopPageOnWeb("3070596071"), "https://steamcommunity.com/sharedfiles/filedetails/?id=3070596071");
            }
        }

        private static void TabsHaveTips()
        {
            Report.Head("모드 탭에 설명이 붙나");

            using (MainForm form = Open("casual", "de_dust2"))
            {
                var tips = Peek.Field<ToolTip>(form, "_tips");
                foreach (RadioButton tab in Tabs(form))
                    if (string.IsNullOrEmpty(tips.GetToolTip(tab))) Report.Fail("설명 없는 탭: " + tab.Text);
                Report.Is("러시", tips.GetToolTip(Tabs(form).First(t => t.Text == "러시")), "3대3 짧은 경기. 빈자리는 봇이 채운다");
            }
        }

        private static void PictureShowsWhenSaved()
        {
            Report.Head("받아 둔 그림이 타일에 붙나 (창작마당·기본 맵)");

            string dir = Path.Combine(AppFolder.Dir, "thumbs");
            // 이미 있으면 건드리지 않고, 없을 때만 놓았다가 치운다
            string[] files = { Path.Combine(dir, "3070596071.jpg"), Path.Combine(dir, "builtin", "de_dust2.png") };
            bool[] existed = files.Select(File.Exists).ToArray();
            for (int i = 0; i < files.Length; i++)
            {
                if (existed[i]) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(files[i]));
                using (var bmp = new Bitmap(16, 9)) bmp.Save(files[i]);
            }

            FieldInfo picture = typeof(MapTile).GetField("_picture", BindingFlags.Instance | BindingFlags.NonPublic);
            try
            {
                using (MainForm form = Open("casual", "de_dust2"))
                {
                    MapTile dust = Tiles(form).First(t => t.Map.Id == "de_dust2");
                    Report.Is("기본 맵 그림", picture.GetValue(dust) != null, true);

                    ShowWorkshop(form);
                    MapTile botz = Tiles(form).First(t => t.Map.WorkshopId == "3070596071");
                    Report.Is("창작마당 그림", picture.GetValue(botz) != null, true);
                }
            }
            finally
            {
                for (int i = 0; i < files.Length; i++)
                    if (!existed[i]) try { File.Delete(files[i]); } catch (Exception) { }
            }
        }
    }
}
