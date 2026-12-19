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
    internal sealed partial class MainForm : Form, IMessageFilter
    {
        private readonly Settings _settings;

        private readonly Label _banner = new Label();
        private readonly Label _status = new Label();
        private string _savedText;   // 상태 칸에 마지막으로 올린 「저장됐어요」 — 다른 글로 바뀌었는지 보려고

        // 고른 모드·맵은 보이지 않는 콤보 둘이 들고 있다. 위쪽 탭과 맵 타일은 그 값을 그리고 바꾸는 쪽이다 —
        // 저장·F10 파일·언어 전환이 전부 이 둘의 「몇 번째를 골랐나」로 짜여 있어서, 화면만 갈고 흐름은 그대로 둔다
        private readonly ComboBox _mode = new ComboBox { Visible = false };
        private readonly ComboBox _map = new ComboBox { Visible = false };
        private readonly Panel _tabs = new Panel();
        private readonly Panel _tileHost = new Panel();
        private readonly FlowLayoutPanel _tileArea = new FlowLayoutPanel();
        private readonly Panel _thumb = new Panel();
        private readonly RadioButton _kindBuiltIn = new RadioButton();
        private readonly RadioButton _kindWorkshop = new RadioButton();

        // 맵 찾기 — 이름·메모 검색과 종류 거르기. 썸네일만으로는 찾기 힘들다(2026-11-28 디렉터). 저장하지 않는다
        private readonly Label _searchLabel = new Label();
        private readonly TextBox _search = new TextBox();
        private readonly Label _kindFilterLabel = new Label();
        private readonly ComboBox _kindFilter = new Theme.DarkCombo();
        /// <summary>거르기에만 쓰는 값 — 설정 파일엔 안 남는다.</summary>
        private const string KindUnset = "unset";
        private static readonly string[] KindFilterValues = { null, MapKind.Bomb1, MapKind.Bomb2, MapKind.Hostage, MapKind.Other, KindUnset };

        // 창작마당 칸 정렬 — 창작마당 칸에서만 보인다. 기본 맵은 사이트 목록 순서 그대로다
        private readonly Label _sortLabel = new Label();
        private readonly ComboBox _sort = new Theme.DarkCombo();
        private static readonly string[] SortValues = { "name", "newest", "oldest" };

        /// <summary>지금 타일 칸에 보이는 쪽. 기본 맵과 창작마당을 왼쪽 탭으로 갈라 하나씩 보여 준다.</summary>
        private bool _showWorkshop;

        private readonly ComboBox _bots = new Theme.DarkCombo();
        private readonly ComboBox _level = new Theme.DarkCombo();
        private readonly ComboBox _team = new Theme.DarkCombo();

        /// <summary>치트 끔/켬. 봇 칸과 같은 줄에 서지만 모드가 봇을 정해도 잠그지 않는다.</summary>
        private readonly ComboBox _cheats = new Theme.DarkCombo();
        private readonly Button _lang = new Button();
        private readonly Button _help = new Button();

        /// <summary>
        /// 「?」 오른쪽 톱니. 별·종류·메모 내보내기·가져오기는 맵 하나가 아니라 전부를 옮기는 일이라
        /// 타일 오른쪽 클릭에서 여기로 옮겼다(2026-11-30 디렉터).
        /// </summary>
        private readonly Button _settingsButton = new Button();
        private ContextMenuStrip _settingsMenu;
        private readonly Button _launch = new Button();
        private readonly Button _copyLink = new Button();
        private readonly Button _copyAddress = new Button();
        private readonly Panel _update = new Panel();
        private readonly Label _updateTitle = new Label();
        private readonly Label _updateVersions = new Label();
        private readonly Label _updateHow = new Label();
        private readonly Button _updateGet = new Button();
        private readonly LinkLabel _updateLater = new LinkLabel();
        private readonly ToolTip _tips = new ToolTip();
        private readonly Timer _watch = new Timer { Interval = 2000 };

        /// <summary>줄 이름은 언어를 바꿀 때 다시 써야 하므로 들고 있는다.</summary>
        private readonly List<Label> _rowLabels = new List<Label>();
        private ComboBox[] _rowBoxes;
        private ComboBox[] RowBoxes { get { return _rowBoxes ?? (_rowBoxes = new[] { _bots, _level, _team, _cheats }); } }   // 창 크기를 바꿀 때마다 불린다

        private GameMap[] _maps = new GameMap[0];
        private bool _loading = true;

        /// <summary>▶로 서버를 여는 중. 이 동안은 진행 상황 문구를 유지하고 버튼을 잠근다.</summary>
        private bool _launching;
        private DateTime _launchedAt;

        /// <summary>이번 ▶로 CS2가 실제로 떴는지. 떴다가 사라지면 사용자가 끈 것이다.</summary>
        private bool _sawCs2;

        /// <summary>이미 복사해 준 서버. 맵 안에서 F10으로 연 서버도 이걸로 알아챈다.</summary>
        private string _copiedAddress;

        /// <summary>언어를 바꿔도 알림 문구를 다시 쓸 수 있게 남겨 둔다.</summary>
        private string _newerVersion;

        public MainForm(Settings settings)
        {
            _settings = settings;
            BuiltInMaps.ApplySaved();   // 전에 사이트에서 받아 둔 기본 맵 목록 — 받는 것은 창이 뜬 뒤
            BuildLayout();
            FillControls();
            RestoreSelection();
            _loading = false;

            CfgWriter.WriteBindCfg();
            SaveAll();

            _watch.Tick += (s, e) => RefreshStatus();
            // 고른 타일로 내려 주는 것은 창이 뜬 뒤에야 먹는다. 그 전엔 칸이 맨 위에 서서 고른 맵이 안 보인다
            Shown += (s, e) =>
            {
                BeginInvoke((Action)SyncTileSelection);   // 타일 배치가 끝난 다음 차례에
                RefreshStatus(); _watch.Start(); ShowUpdateIfAny(); FetchNotices(); LookUpWorkshopIfAny(); LoadBuiltInPictures(); SyncBuiltInMaps();
            };
        }

        // ---------- 한국어 / 영어 ----------

        private void OnLangClick(object sender, EventArgs e)
        {
            Strings.En = !Strings.En;
            _settings.Lang = Strings.Code;
            _settings.Save();
            ApplyLanguage();
        }

        /// <summary>
        /// 보이는 이름이 전부 바뀌므로 목록을 다시 채운다. 고른 자리는 언어와 무관한 값으로
        /// 들고 있다가 되살린다 — 이름으로 찾으면 바뀐 이름과 안 맞아 기본값으로 떨어진다.
        /// </summary>
        private void ApplyLanguage()
        {
            string mode = SelectedMode.Key;
            GameMap map = SelectedMap;
            string mapId = map != null ? map.Id : null;
            int bots = _bots.SelectedIndex;
            int level = _level.SelectedIndex;
            int team = _team.SelectedIndex;
            int cheats = _cheats.SelectedIndex;
            bool viewing = _showWorkshop;   // FillMaps는 고른 맵 쪽 칸을 연다 — 창작마당에서 찾던 중이면 그 칸에 머문다(12-17 app-review)

            bool wasLoading = _loading;
            _loading = true;

            ApplyFonts();

            SetStaticText();
            FillChoices();

            _mode.SelectedIndex = Math.Max(0, GameData.IndexOfMode(mode));
            FillMaps(mapId);
            if (viewing != _showWorkshop) ShowKind(viewing);
            if (bots >= 0 && bots < _bots.Items.Count) _bots.SelectedIndex = bots;
            if (level >= 0) _level.SelectedIndex = level;
            if (team >= 0) _team.SelectedIndex = team;
            if (cheats >= 0) _cheats.SelectedIndex = cheats;

            _loading = wasLoading;
            SaveAll();
            RefreshStatus();
        }

        // ---------- 저장 ----------

        private void SaveAll()
        {
            // 하나라도 아직 안 정해졌으면 저장하지 않는다 (되살리는 도중에 불릴 수 있다)
            if (_loading) return;
            foreach (ComboBox box in new[] { _mode, _map, _bots, _level, _team, _cheats })
                if (box.SelectedIndex < 0) return;

            GameMode mode = SelectedMode;
            GameMap map = SelectedMap;
            bool cheats = _cheats.SelectedIndex == 1;

            SyncBotBoxes(mode);

            CfgWriter.WriteMatchCfgs(mode, map, cheats);
            // 잠긴 칸의 값을 쓰면 안 된다 — 탈환은 gamemode_casual_server.cfg도 읽어서
            // 그 값이 모드 규칙을 덮는다(봇이 1명만 나왔다). 0번(기본)이면 파일을 지운다
            CfgWriter.WriteBotCfgs(
                mode.BotsConfigurable ? _bots.SelectedIndex : 0,
                GameData.BotLevels[_level.SelectedIndex].Value,
                GameData.BotTeams[_team.SelectedIndex].Value);

            // 보이는 이름은 언어에 따라 바뀌므로, 남길 때는 언어와 무관한 값으로
            _settings.Mode = mode.Key;
            _settings.Map = map.Id;
            _settings.Bots = _bots.SelectedIndex;
            _settings.Level = GameData.BotLevels[_level.SelectedIndex].Value.ToString();
            _settings.Team = GameData.BotTeams[_team.SelectedIndex].Value;
            _settings.Cheats = cheats;
            _settings.Save();

            if (_launching) return;   // 서버 여는 중에는 진행 상황 문구를 유지한다

            string note = mode.BotsConfigurable ? OneSidedBotNote() : Strings.ModeBotsNote(mode.Key);
            if (map.IsWorkshop) note += Strings.WorkshopF10Note;
            if (mode.Key != ModeKey.Wingman && Cs2Watcher.ServerIsInWingman()) note += Strings.WingmanLeaveF10Note;
            if (cheats) note += Strings.CheatsNote;
            note += Notices.For(mode.Key, map.IsWorkshop);
            _status.Text = _savedText = Strings.Saved(mode.Name, map.Name, note, _savedHead);
        }

        /// <summary>탈환·러시는 모드 규칙이 봇을 정해서 설정이 먹지 않는다 — 봇 칸 셋을 잠근다.</summary>
        private void SyncBotBoxes(GameMode mode)
        {
            foreach (ComboBox box in new[] { _bots, _level, _team }) box.Enabled = mode.BotsConfigurable;
        }

        /// <summary>
        /// 봇을 한쪽 팀으로 몰면 게임이 팀 인원 차이를 2명으로 제한해 「사람 수 + 2」에서 멈춘다.
        /// 고를 수는 있는데 그만큼 안 나오는 상태라, 이유를 알려주지 않으면 고장으로 보인다.
        /// </summary>
        private string OneSidedBotNote()
        {
            bool oneSided = _team.SelectedIndex >= 0
                && GameData.BotTeams[_team.SelectedIndex].Value != "any";

            if (!oneSided || GameData.BotQuota(_bots.SelectedIndex) <= 0) return "";

            return Strings.OneSidedBotNote;
        }

        // ---------- 상태 표시줄 ----------

        /// <summary>상태를 읽어 표시줄을 맞추고, 새 서버가 보이면 링크를 복사한다.</summary>
        private void RefreshStatus()
        {
            Cs2Status status = Cs2Watcher.Read();

            _launch.Text = status.State == Cs2State.Off ? Strings.Launch : Strings.Relaunch;

            switch (status.State)
            {
                case Cs2State.Off:
                    SetBanner(Theme.BannerOffBack, Theme.BannerOffText, Strings.BannerOff);
                    break;
                case Cs2State.NoLog:
                    SetBanner(Theme.BannerNoLogBack, Theme.BannerNoLogText, Strings.BannerNoLog);
                    break;
                case Cs2State.NoServer:
                    SetBanner(Theme.LinkFill, Theme.BlueSoft, Strings.BannerNoServer);
                    break;
                case Cs2State.ServerOpen:
                    SetBanner(Theme.BannerOpenBack, Theme.BannerOpenText,
                        Strings.BannerServerOpen(status.Server.OpenedAt.ToString("HH:mm")));
                    NoticeNewServer(status.Server);
                    return;
            }

            if (!_launching) return;

            if (status.State != Cs2State.Off) { _sawCs2 = true; return; }

            // 떴던 CS2가 사라졌다 = 서버를 열기 전에 껐다. 바로 풀어 준다 —
            // 안 풀면 아래 기다림(LaunchGiveUpSeconds)이 지날 때까지 아무것도 못 한다
            if (_sawCs2) { EndLaunch(Strings.Cs2ClosedBeforeServer); return; }

            // 아직 뜨지도 않았다. Steam이 느릴 수 있으니 조금 기다렸다 푼다
            if ((DateTime.Now - _launchedAt).TotalSeconds > LaunchGiveUpSeconds) EndLaunch(Strings.ServerNotFound);
        }

        /// <summary>▶를 누르고 CS2가 아예 안 뜨면 이만큼 기다렸다 버튼을 풀어 준다. Steam이 느릴 수 있다.</summary>
        private const int LaunchGiveUpSeconds = 90;

        private void EndLaunch(string why)
        {
            _launching = false;
            _sawCs2 = false;
            _launch.Enabled = true;
            _status.Text = why;
        }

        /// <summary>처음 보는 서버면 링크를 복사해 알린다. ▶로 열었든 맵 안에서 F10으로 열었든 같다.</summary>
        private void NoticeNewServer(ServerInfo server)
        {
            _launching = false;
            _sawCs2 = false;
            _launch.Enabled = true;

            if (server.Address == _copiedAddress) return;
            _copiedAddress = server.Address;

            SystemSounds.Asterisk.Play();
            _status.Text = Strings.ServerOpened(CopyToClipboard(server.JoinLink), server.JoinLink);
        }

        private void SetBanner(Color back, Color fore, string text)
        {
            _banner.BackColor = back;
            _banner.ForeColor = fore;
            _banner.Text = text;
        }
    }
}
