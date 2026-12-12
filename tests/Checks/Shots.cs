using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>
    /// 「처음 보는 눈」용 화면 캡처(공통 규칙 4번, 2026-11-29). 확인이 아니라 사람이 볼 그림을 남긴다 —
    /// 메인 창(메모·찾기)·오른쪽 클릭 메뉴·메모 창을 언어마다. 확인기 전용 폴더의 가짜 설정으로 그린다.
    /// `Checks.exe shots <폴더>`
    /// </summary>
    internal static class Shots
    {
        public static void Run(string outDir)
        {
            outDir = outDir ?? Path.Combine(Path.GetTempPath(), "cs2host-shots");
            Directory.CreateDirectory(outDir);
            Fake.Install("de_debris");
            Fake.ClearWorkshopMaps();
            Fake.WorkshopMaps("3070596071=aim_botz", "555=de_big_wingman");
            Fake.WorkshopInfoCache("3070596071|Aim Botz|Classic", "555|Big Wingman Map|Wingman");

            foreach (string lang in new[] { "ko", "en" })
            {
                Strings.Init(lang);
                Fake.WriteSettings("{\"mode\":\"casual\",\"map\":\"de_dust2\",\"bots\":0,\"level\":\"1\",\"team\":\"any\"," +
                                   "\"installDir\":null,\"lang\":\"" + lang + "\"," +
                                   "\"mapNotes\":[\"de_dust2=" + (lang == "ko" ? "친구랑 5대5, B 연습" : "5v5 with friends, B site") + "\"," +
                                   "\"de_mirage=" + (lang == "ko" ? "아주 긴 메모가 들어가면 타일 위에서 어떻게 잘리는지 보려고 쓴 줄" : "a very long note to see how it gets cut on the tile") + "\"]," +
                                   "\"mapKinds\":[\"de_dust2=bomb2\"]}");
                using (var form = new MainForm(Settings.Load()))
                {
                    form.StartPosition = FormStartPosition.Manual;
                    form.Location = new Point(-4000, 0);
                    form.Show();
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-1-main.png"));

                    Field<TextBox>(form, "_search").Text = lang == "ko" ? "연습" : "friends"; Invoke(form, "ApplyFilter");
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-2-search.png"));

                    Field<TextBox>(form, "_search").Text = "zzz"; Invoke(form, "ApplyFilter");
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-3-nomatch.png"));
                    Field<TextBox>(form, "_search").Text = "";

                    Field<ComboBox>(form, "_kindFilter").SelectedIndex = 2;
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-4-kind.png"));
                    Field<ComboBox>(form, "_kindFilter").SelectedIndex = 5;   // 종류 안 단 맵 — 좁은 칸에 들어가나
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-4b-unset.png"));
                    Field<ComboBox>(form, "_kindFilter").SelectedIndex = 0;
                    Application.DoEvents();

                    // 창작마당 칸 — 정렬 칸이 종류 아래에 들어가나, 가장 긴 「오래된순」이 좁은 칸에 들어가나
                    Field<RadioButton>(form, "_kindWorkshop").PerformClick();
                    Field<ComboBox>(form, "_sort").SelectedIndex = 2;
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-4d-sort.png"));
                    Field<ComboBox>(form, "_sort").SelectedIndex = 0;
                    Field<RadioButton>(form, "_kindBuiltIn").PerformClick();
                    Application.DoEvents();

                    // 맵 목록이 바뀌었다는 첫 줄 — 상태 칸이 꽉 차 있어 넘치지 않나
                    Fake.WorkshopMaps("3070596071=aim_botz", "555=de_big_wingman", "4243=de_more");
                    Invoke(form, "RescanMaps", form, EventArgs.Empty);
                    Application.DoEvents();
                    Save(form, Path.Combine(outDir, lang + "-4c-changed.png"));
                    Fake.ClearWorkshopMaps();
                    Fake.WorkshopMaps("3070596071=aim_botz", "555=de_big_wingman");
                    Invoke(form, "RescanMaps", form, EventArgs.Empty);
                    Application.DoEvents();

                    MapTile dust = Field<FlowLayoutPanel>(form, "_tileArea").Controls.OfType<MapTile>().First(t => t.Map.Id == "de_dust2");
                    Invoke(form, "ShowKindMenu", dust, new Point(10, 10));
                    Application.DoEvents();
                    var menu = Field<ContextMenuStrip>(form, "_kindMenu");
                    Save(menu, Path.Combine(outDir, lang + "-5-menu.png"));
                    menu.Close();

                    // 메모 창은 모달이라 열린 뒤 타이머로 찍고 닫는다
                    var timer = new Timer { Interval = 300 };
                    timer.Tick += (s, e) =>
                    {
                        timer.Stop();
                        Form dialog = Application.OpenForms.Cast<Form>().LastOrDefault(f => f != form);
                        if (dialog == null) return;
                        Save(dialog, Path.Combine(outDir, lang + "-6-note.png"));
                        dialog.Close();
                    };
                    timer.Start();
                    Invoke(form, "EditNote", "de_dust2", dust.Map.TileName);
                    timer.Dispose();
                }
            }
            Fake.ClearWorkshopMaps();
            Fake.ForgetWorkshopInfo();
            Console.WriteLine("캡처: " + outDir);
        }

        /// <summary>
        /// 그림 보기 창을 실제 게임 파일로 그려 남긴다 — 가짜 pak01에는 볼 그림이 없다.
        /// `Checks.exe viewershots <폴더> <CS2 설치 폴더>`. 창은 화면 밖에 뜬다.
        /// </summary>
        public static void Viewer(string outDir, string gameRoot)
        {
            Directory.CreateDirectory(outDir);
            if (!Cs2Paths.UseManual(gameRoot)) { Report.Fail("설치 폴더가 아니다: " + gameRoot); return; }
            Strings.Init("ko");
            // 창작마당 대표 그림 주소는 쓰는 사람의 Steam 정보 캐시에 있다. 읽기만 하려고 확인기 폴더로 베낀다
            string real = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CS2PracticeHost", "workshop.json");
            if (File.Exists(real))
            {
                Directory.CreateDirectory(AppFolder.Dir);
                File.Copy(real, Path.Combine(AppFolder.Dir, "workshop.json"), true);
                WorkshopInfo.Forget();
            }
            var maps = new System.Collections.Generic.List<GameMap>
            {
                new GameMap("de_dust2", "더스트 2", "Dust II"),
                new GameMap("de_nuke", "누크", "Nuke"),
            };
            maps.AddRange(WorkshopMaps.Installed().Take(3));
            foreach (GameMap map in maps)
            {
                using (var viewer = new MapViewer(map, map.TileName))
                {
                    viewer.StartPosition = FormStartPosition.Manual;
                    viewer.Location = new Point(-4000, 0);
                    viewer.Show();
                    var chips = Field<System.Collections.IList>(viewer, "_chips");
                    WaitFor(() => chips.Count > 0);
                    var labels = chips.Cast<object>().Select(c => (string)c.GetType().GetProperty("Label").GetValue(c));
                    Report.Note(map.Id + ": " + string.Join(" | ", labels));
                    // 아래 줄 작은 그림이 다 찰 때까지 기다린다 — 캡처에 작은 그림이 보여야 모양을 본다
                    WaitFor(() => chips.Cast<object>().All(c => (bool)c.GetType().GetProperty("Settled").GetValue(c)));
                    for (int i = 0; i < chips.Count; i++)
                    {
                        Invoke(viewer, "ShowPicture", i);
                        object stage = Field<object>(viewer, "_stage");
                        WaitFor(() => (string)stage.GetType().GetField("Message").GetValue(stage) != Strings.PicturesLoading);
                        string safe = map.Id.Replace('/', '_');
                        Save(viewer, Path.Combine(outDir, safe + "-" + (i + 1) + ".png"));
                    }
                }
            }
            Console.WriteLine("캡처: " + outDir);
        }

        private static void WaitFor(Func<bool> done)
        {
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (!done() && watch.ElapsedMilliseconds < 20000)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(15);
            }
            Application.DoEvents();
        }

        private static void Save(Control c, string path)
        {
            using (var bmp = new Bitmap(c.Width, c.Height))
            {
                c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
                bmp.Save(path, ImageFormat.Png);
            }
        }

        private static T Field<T>(object o, string name)
        {
            return (T)o.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(o);
        }

        private static void Invoke(object o, string name, params object[] args)
        {
            o.GetType().GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(o, args);
        }
    }
}
