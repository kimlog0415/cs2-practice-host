using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Media;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>본 창 CS2 켜고 서버 열기, 친구에게 보내기(링크·주소 복사), 창이 뜬 뒤 인터넷에서 받는 것(창작마당 정보·맵 그림·공지·업데이트)과 도움말 열기.</summary>
    internal sealed partial class MainForm
    {
        // ---------- CS2 켜고 서버 열기 ----------

        private async void OnLaunchClick(object sender, EventArgs e)
        {
            if (Cs2Paths.SteamExe == null || !File.Exists(Cs2Paths.SteamExe))
            {
                Tell(Strings.SteamNotFound);
                return;
            }

            Cs2Status before = Cs2Watcher.Read();
            if (before.State != Cs2State.Off)
            {
                // 버튼에 "다시 켜고"라고 적혀 있으니 그대로 한다.
                // 서버가 열려 있을 때만 묻는다 — 친구들이 들어와 있으면 말없이 끊으면 안 된다.
                if (before.State == Cs2State.ServerOpen)
                {
                    DialogResult answer = MessageBox.Show(
                        Strings.RelaunchWarning,
                        Program.Title, MessageBoxButtons.YesNo, MessageBoxIcon.Warning);

                    if (answer != DialogResult.Yes) return;
                }

                _launch.Enabled = false;
                Cursor = Cursors.WaitCursor;
                await Task.Run(() => Cs2Process.CloseAll());
                Cursor = Cursors.Default;
                _launch.Enabled = true;
            }

            GameMode mode = SelectedMode;
            GameMap map = SelectedMap;
            if (map == null)
            {
                Tell(Strings.NoMaps);
                return;
            }

            CfgWriter.WriteBindCfg();
            using (Process.Start(Cs2Paths.SteamExe, LaunchArguments(mode, map, _settings.Cheats))) { }

            _launchedAt = DateTime.Now;
            _launching = true;
            _sawCs2 = false;
            _launch.Enabled = false;
            _status.Text = Strings.Launching(mode.Name, map.Name);
        }

        /// <summary>-condebug·바인드까지 인자로 붙여 사용자가 Steam 설정을 건드릴 일이 없게 한다.</summary>
        private static string LaunchArguments(GameMode mode, GameMap map, bool cheats)
        {
            return "-applaunch " + Cs2Paths.AppId + " -condebug" +
                   " +exec " + CfgWriter.BindCfg +
                   " +" + CfgWriter.CheatsLine(cheats) +
                   " +game_type " + mode.Type +
                   " +game_mode " + mode.Mode +
                   " " + map.LaunchArgument;
        }

        // ---------- 친구에게 보내기 ----------

        private void OnCopyLinkClick(object sender, EventArgs e)
        {
            ServerInfo server = FindServer();
            if (server == null) return;

            Tell(Strings.LinkCopied(CopyToClipboard(server.JoinLink), server.JoinLink));
        }

        private void OnCopyAddressClick(object sender, EventArgs e)
        {
            ServerInfo server = FindServer();
            if (server == null) return;

            Tell(Strings.AddressCopied(CopyToClipboard(server.ConnectCommand), server.ConnectCommand));
        }

        /// <summary>지금 살아 있는 서버만 돌려준다. 죽은 주소를 친구에게 보내면 안 된다.</summary>
        private ServerInfo FindServer()
        {
            Cs2Status status = Cs2Watcher.Read();
            switch (status.State)
            {
                case Cs2State.Off:
                    Tell(Strings.Cs2Off);
                    return null;

                case Cs2State.NoLog:
                    Tell(Strings.Cs2NotOurs);
                    return null;

                // F10은 맵을 바꾸는 키라 서버가 돌고 있어야 먹는다. 여기선 ▶ 말고 길이 없다.
                case Cs2State.NoServer:
                    Tell(Strings.NoServerOpen);
                    return null;

                default:
                    return status.Server;
            }
        }

        /// <summary>
        /// Windows는 클립보드를 한 번에 한 프로그램만 잡는다. 서버가 열리는 순간은 CS2가
        /// 전면이라 배경에 있는 우리가 쓰려 하면 거부당한다. 그래서 몇 번 다시 시도하고,
        /// 그래도 안 되면 실패를 알린다 — 조용히 삼키면 복사된 줄 알고 엉뚱한 걸 붙여넣는다.
        /// </summary>
        private static bool CopyToClipboard(string text)
        {
            try
            {
                Clipboard.SetDataObject(text, true, 20, 100);
                return true;
            }
            catch (Exception) { return false; }
        }

        private void Tell(string text)
        {
            MessageBox.Show(text, Program.Title, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        /// <summary>
        /// 사용법과 받는 버튼이 다 있는 우리 페이지. 설명이 바뀔 때마다 앱을 다시 내보내지 않아도 된다.
        /// 새 버전 알림도 여기로 보낸다 — 저장소 릴리스 페이지는 받을 것이 넷이고(소스 묶음 둘은
        /// GitHub이 자동으로 붙여 뺄 수 없다) 그중 맞는 건 하나라, 묻지도 않고 뜨는 알림이
        /// 보낼 곳이 아니다.
        /// </summary>
        private static string SiteUrl { get { return Links.Home(Strings.En); } }

        /// <summary>
        /// 받아 둔 창작마당 맵의 제목·태그·대표 그림을 Steam에 물어본다. 적어 둔 것이 있으면 안 나간다.
        /// 받아 오기 전에는 맵 이름만, Classic 자리에 있다가, 받아 오면 그 자리에서 바뀐다.
        /// </summary>
        private async void LookUpWorkshopIfAny()
        {
            string[] ids = WorkshopMaps.InstalledIds();
            if (ids.Length == 0) return;

            bool gained = await Task.Run(() => WorkshopInfo.FetchMissing(ids));
            if (IsDisposed) return;
            if (gained)
            {
                RefillKeepingView();
                SaveAll();
            }

            // 그림은 제목보다 늦게 와도 된다 — 받은 것만 그 타일에서 갈아 끼운다
            bool pictures = await Task.Run(() => Thumbs.FetchMissing(ids));
            if (!pictures || IsDisposed) return;
            foreach (MapTile tile in Tiles) tile.ReloadPicture();
        }

        /// <summary>
        /// 기본 맵 그림을 처음 한 번 게임 파일에서 꺼낸다. 게임 데이터 목차를 읽는 데 시간이 들어 뒤에서 하고,
        /// 다 되면 그 자리에서 갈아 끼운다. 이미 꺼내 둔 맵만 있으면 아무것도 안 연다.
        /// </summary>
        private async void LoadBuiltInPictures()
        {
            HashSet<string> have = BuiltInMaps.InstalledSet();
            string[] ids = BuiltInMaps.AllIds().Where(have.Contains).ToArray();

            bool gained = await Task.Run(() => Thumbs.FetchBuiltInMissing(ids));
            if (!gained || IsDisposed) return;
            foreach (MapTile tile in Tiles) tile.ReloadPicture();
        }

        /// <summary>
        /// 기본 맵 목록을 게임과 맞춘다 — 게임 폴더에서 찾은 맵의 이름을 번역 파일에서 읽고, 사이트 목록을 받는다.
        /// 달라진 게 있으면 고른 맵을 지킨 채 다시 채우고, 새로 생긴 맵의 그림을 꺼낸다.
        /// </summary>
        private async void SyncBuiltInMaps()
        {
            // 뒤에서는 읽기·받기만 하고, 맵 목록·이름 사전에 넣는 것은 화면 쪽에서 한다 — 화면이 그 목록을 읽는 중에
            // 뒤에서 바꾸면 반쯤 바뀐 목록을 읽을 수 있었다(2026-11-30 코드 점검)
            string[] unnamed = BuiltInMaps.UnnamedIds();
            MapName[] names = await Task.Run(() => BuiltInMaps.ReadNames(unnamed));
            if (IsDisposed) return;
            bool named = BuiltInMaps.AddNames(names);

            string json = await Task.Run(() => BuiltInMaps.Download());
            if (IsDisposed) return;
            bool listed = BuiltInMaps.ApplyFetched(json);
            if (!named && !listed) return;

            RefillKeepingView();
            LoadBuiltInPictures();
        }

        /// <summary>확인은 네트워크를 타므로 화면이 멈추지 않게 뒤에서 돌린다.</summary>
        private async void ShowUpdateIfAny()
        {
            string newer = await Task.Run(() => UpdateCheck.NewerVersion());
            if (newer == null || IsDisposed) return;

            _newerVersion = newer;
            _updateVersions.Text = Strings.UpdateVersions(MyVersion, newer);
            _update.Visible = true;
            _update.BringToFront();
        }

        /// <summary>
        /// 사이트의 안내문을 받아 온다. 달라졌고 상태 칸이 아직 「저장됐어요」 그대로면 다시 그린다 —
        /// 서버가 열렸다는 알림 같은 다른 글을 덮으면 안 된다.
        /// </summary>
        private async void FetchNotices()
        {
            bool changed = await Task.Run(() => Notices.Fetch());
            if (!changed || IsDisposed) return;
            if (_status.Text == _savedText) SaveAll();
        }

        /// <summary>머리 그림을 그릴 때마다 읽던 것을 한 번만 읽는다.</summary>
        private static readonly string MyVersion = Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        /// <summary>열었으면 true. 못 열면 주소를 복사하고 알린 뒤 false.</summary>
        /// <summary>브라우저로 연다. 못 열면 주소를 복사해 두고 알린다. 알림 글은 부르는 쪽이 고른다(기본은 「페이지」).</summary>
        private bool OpenInBrowser(string url, Func<string, string> cannotOpen = null)
        {
            try { using (Process.Start(url)) { } return true; }
            catch (Exception)
            {
                CopyToClipboard(url);
                Tell((cannotOpen ?? Strings.CannotOpenPage)(url));
                return false;
            }
        }

        private void OnHelpClick(object sender, EventArgs e)
        {
            OpenInBrowser(SiteUrl, Strings.CannotOpenGuide);
        }
    }
}
