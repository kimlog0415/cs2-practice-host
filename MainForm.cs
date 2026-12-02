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
    internal sealed class MainForm : Form, IMessageFilter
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

        /// <summary>지금 타일 칸에 보이는 쪽. 기본 맵과 창작마당을 왼쪽 탭으로 갈라 하나씩 보여 준다.</summary>
        private bool _showWorkshop;

        private readonly ComboBox _bots = new Theme.DarkCombo();
        private readonly ComboBox _level = new Theme.DarkCombo();
        private readonly ComboBox _team = new Theme.DarkCombo();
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
        private ComboBox[] RowBoxes { get { return _rowBoxes ?? (_rowBoxes = new[] { _bots, _level, _team }); } }   // 창 크기를 바꿀 때마다 불린다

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

        // ---------- 화면 ----------

        /// <summary>
        /// 창 배치(980 폭 기준). 서로 맞물린 자리는 앞 칸에서 셈한다 — 안내 칸을 키우면 버튼 줄이 따라 내려가고
        /// 창 높이도 따라 는다(11-30 안내 칸 120→160 때 창 높이 770→810을 손으로 맞췄다). 창을 키우면 앵커와
        /// LayoutOnResize가 여기서부터 늘린다.
        /// </summary>
        private static class Frame
        {
            public const int WindowWidth = 980, Edge = 20, Inner = WindowWidth - 2 * Edge;   // 940

            // 머리 줄 — 오른쪽 끝에서 톱니·?·언어·상태 띠 순으로
            public const int HeadTop = 12, HeadButton = 32, HeadGap = 4, LangWidth = 36, BannerWidth = 344, BannerGap = 8;
            public const int SettingsLeft = WindowWidth - Edge - HeadButton;   // 928
            public const int HelpLeft = SettingsLeft - HeadGap - HeadButton;   // 892
            public const int LangLeft = HelpLeft - HeadGap - LangWidth;        // 852
            public const int BannerLeft = LangLeft - BannerGap - BannerWidth;  // 500

            // 머리 아래 선 · 모드 탭 · 탭 아래 선
            public const int HeadLine = 56, TabsTop = HeadLine + 1, TabsHeight = 42;
            public const int TabsLine = TabsTop + TabsHeight + 1;              // 100

            // 가운데 — 왼쪽 탭(내장·창작마당, 찾기·종류)과 타일 칸
            public const int BodyTop = TabsLine + 12;                          // 112
            public const int SideWidth = 96, TileLeft = Edge + SideWidth + 12; // 128
            public const int TileWidth = WindowWidth - Edge - TileLeft;        // 832
            public const int TileHeight = 380;

            // 아래 — 콤보 줄(봇·난이도·팀) · 안내 칸 · 버튼 줄
            public const int RowGap = 12;
            public const int ComboWidth = (TileWidth - 2 * RowGap) / 3;        // 269
            public const int RowLabelTop = BodyTop + TileHeight + 12;          // 504
            public const int RowBoxTop = RowLabelTop + 18;                     // 522
            public const int StatusTop = RowBoxTop + 34;                       // 556
            public const int StatusHeight = 160;
            public const int ButtonTop = StatusTop + StatusHeight + 14;        // 730
            public const int ButtonHeight = 56, ButtonGap = 10;
            public const int LaunchWidth = 440, CopyLinkWidth = 280;           // 주소 버튼은 남은 폭(200)
            public const int WindowHeight = ButtonTop + ButtonHeight + 24;     // 810
        }

        private void BuildLayout()
        {
            // 포터블 exe라 설치 목록에도 안 뜬다. 쓰는 판이 몇인지 볼 곳이 창 제목뿐이다
            Text = Program.Title + " " + MyVersion;
            Font = Theme.UiFont(10);
            ClientSize = new Size(Frame.WindowWidth, Frame.WindowHeight);
            // 함께 써 본 사람이 최대화가 안 돼 답답하다고 했다. 창을 키울 수 있게 열고,
            // 커진 자리는 맵 타일이 먹는다(타일 칸이 FlowLayoutPanel이라 저절로 늘어난다).
            // 작은 화면에서도 쓰던 대로 되게 지금 크기를 최소로 박는다 — 더 줄면 칸이 겹친다.
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;

            // exe에 박아 둔 자기 아이콘 (Valve 자산을 쓰지 않는다)
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); }
            catch (Exception) { }

            // 바탕·머리 글씨는 OnPaintBackground가 그린다. 깜빡이지 않게 두 번 그리기를 켠다
            BackColor = Theme.Bottom;
            ForeColor = Theme.Text;
            DoubleBuffered = true;

            BuildHeaderRight();

            Controls.Add(_mode);
            Controls.Add(_map);

            _tabs.Location = new Point(Frame.Edge, Frame.TabsTop);
            _tabs.Size = new Size(Frame.Inner, Frame.TabsHeight);
            _tabs.BackColor = Color.Transparent;
            Controls.Add(_tabs);

            BuildTileArea();

            int x = Frame.TileLeft;
            AddRow(_bots, ref x);
            AddRow(_level, ref x);
            AddRow(_team, ref x);

            BuildStatusAndButtons();

            BuildUpdateOverlay();

            SetStaticText();
            SetAnchors();
            MinimumSize = Size;
            Resize += (s, e) => LayoutOnResize();
            LayoutOnResize();
        }

        /// <summary>머리 오른쪽 — 상태 띠·언어·?·톱니. 오른쪽 끝에서부터 Frame이 자리를 셈한다.</summary>
        private void BuildHeaderRight()
        {
            // 상태 띠 — 머리 오른쪽의 둥근 알약. 색은 상태마다 SetBanner가 정한다
            _banner.Location = new Point(Frame.BannerLeft, Frame.HeadTop);
            _banner.Size = new Size(Frame.BannerWidth, Frame.HeadButton);
            _banner.TextAlign = ContentAlignment.MiddleLeft;
            _banner.Padding = new Padding(12, 0, 0, 0);
            _banner.Font = Theme.UiFont(9.5f, FontStyle.Bold);
            Controls.Add(_banner);
            Theme.Round(_banner, 16);

            _lang.Location = new Point(Frame.LangLeft, Frame.HeadTop);
            _lang.Size = new Size(Frame.LangWidth, Frame.HeadButton);
            _lang.Font = Theme.UiFont(9, FontStyle.Bold);
            _lang.TabStop = false;
            _lang.Click += OnLangClick;
            Theme.FlatPlain(_lang);
            Controls.Add(_lang);

            _help.Text = "?";
            _help.Location = new Point(Frame.HelpLeft, Frame.HeadTop);
            _help.Size = new Size(Frame.HeadButton, Frame.HeadButton);
            _help.Font = Theme.UiFont(11, FontStyle.Bold);
            _help.TabStop = false;
            _help.Click += OnHelpClick;
            Theme.FlatPlain(_help);
            Controls.Add(_help);

            _settingsButton.Location = new Point(Frame.SettingsLeft, Frame.HeadTop);
            _settingsButton.Size = new Size(Frame.HeadButton, Frame.HeadButton);
            _settingsButton.TabStop = false;
            _settingsButton.Click += (s, e) => ShowSettingsMenu();
            _settingsButton.Paint += (s, e) => DrawGear(e.Graphics, _settingsButton.ClientRectangle);
            Theme.FlatPlain(_settingsButton);
            Controls.Add(_settingsButton);
        }

        /// <summary>아래 — 안내 칸과 버튼 줄(▶ 시작·링크 복사·주소 복사).</summary>
        private void BuildStatusAndButtons()
        {
            _status.Location = new Point(Frame.Edge, Frame.StatusTop);
            // 안내가 일곱 줄이라 120에서는 마지막 줄 「방장이 메뉴로 나가면 서버가 닫혀요」가 잘려 있었다(2026-11-30 디렉터 「칸 키워서」).
            // 모드·창작마당 안내가 붙으면 더 길어진다 — 확인기가 모드마다 들어가는지 잰다
            _status.Size = new Size(Frame.Inner, Frame.StatusHeight);
            _status.BackColor = Theme.Note;
            _status.ForeColor = Theme.Text;
            _status.Padding = new Padding(12, 8, 12, 8);
            _status.Font = Theme.UiFont(9.5f);
            Controls.Add(_status);
            Theme.Round(_status, 8);

            _launch.Location = new Point(Frame.Edge, Frame.ButtonTop);
            _launch.Size = new Size(Frame.LaunchWidth, Frame.ButtonHeight);
            _launch.Font = Theme.UiFont(12, FontStyle.Bold);
            _launch.Click += OnLaunchClick;
            Theme.FlatGold(_launch);
            _launch.FlatAppearance.BorderSize = 0;
            Controls.Add(_launch);
            Theme.Round(_launch, 8);

            _copyLink.Location = new Point(_launch.Right + Frame.ButtonGap, Frame.ButtonTop);
            _copyLink.Size = new Size(Frame.CopyLinkWidth, Frame.ButtonHeight);
            _copyLink.Font = Theme.UiFont(10, FontStyle.Bold);
            _copyLink.Click += OnCopyLinkClick;
            Theme.Flat(_copyLink, Theme.LinkFill, Theme.Blue, Theme.Text);
            Controls.Add(_copyLink);
            Theme.Round(_copyLink, 8);

            _copyAddress.Location = new Point(_copyLink.Right + Frame.ButtonGap, Frame.ButtonTop);
            _copyAddress.Size = new Size(Frame.WindowWidth - Frame.Edge - _copyAddress.Left, Frame.ButtonHeight);
            _copyAddress.Click += OnCopyAddressClick;
            Theme.FlatPlain(_copyAddress, Theme.SubText);
            Controls.Add(_copyAddress);
            Theme.Round(_copyAddress, 8);
        }

        /// <summary>
        /// 창을 키울 수 있게 되면서 칸들이 따라와야 한다. 고정 좌표는 그대로 두고 어느 변에 붙을지만 정한다 —
        /// 위쪽 줄은 오른쪽에, 타일 칸은 네 변 모두(그래서 늘어난 자리를 타일이 먹는다), 아래 줄은 바닥에.
        /// </summary>
        private void SetAnchors()
        {
            foreach (Control c in new Control[] { _banner, _lang, _help, _settingsButton })
                c.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            _tabs.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            _tileHost.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
            _tileArea.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;

            foreach (Label text in _rowLabels)
                text.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            foreach (ComboBox box in new[] { _mode, _map, _bots, _level, _team })
                box.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            _status.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            // 버튼 줄은 앵커로 두면 ▶ 폭이 한 박자 늦는다(복사 버튼이 움직인 뒤에야 셈이 맞는다).
            // 셋 다 바닥에만 붙이고 가로 자리는 LayoutOnResize가 창 크기에서 직접 정한다
            _launch.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _copyLink.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            _copyAddress.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;

            _update.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        }

        /// <summary>
        /// 앵커로 안 되는 셋. 버튼 줄은 980에서의 비율(▶ 440 : 링크 280 : 주소 200) 그대로 나눠 늘린다 —
        /// ▶만 늘리니 최대화에서 1400px짜리 금색 막대가 됐다(2026-10-26 A가 화면으로 봄).
        /// 봇 콤보 셋은 타일 칸 폭에 맞춰 나눠 늘린다 — 안 늘리면 아래 상태 칸·버튼 줄만 끝까지 가서 줄이 안 맞는다.
        /// 덮는 판의 글은 창 가운데에 다시 놓는다(만들 때 한 번 센 가운데라 창이 커지면 왼쪽으로 쏠린다).
        /// </summary>
        private void LayoutOnResize()
        {
            const int Gap = Frame.ButtonGap, BaseRow = Frame.Inner - 2 * Gap;   // 980에서 920
            int row = ClientSize.Width - 2 * Frame.Edge - 2 * Gap;
            _launch.Width = row * Frame.LaunchWidth / BaseRow;
            _copyLink.Width = row * Frame.CopyLinkWidth / BaseRow;
            _copyLink.Left = _launch.Right + Gap;
            _copyAddress.Left = _copyLink.Right + Gap;
            _copyAddress.Width = ClientSize.Width - Frame.Edge - _copyAddress.Left;

            int comboWidth = (_tileHost.Width - (RowBoxes.Length - 1) * Frame.RowGap) / RowBoxes.Length;
            for (int i = 0; i < RowBoxes.Length; i++)
            {
                int left = _tileHost.Left + i * (comboWidth + Frame.RowGap);
                RowBoxes[i].SetBounds(left, RowBoxes[i].Top, comboWidth, RowBoxes[i].Height);
                if (i < _rowLabels.Count) _rowLabels[i].Left = left;
            }

            FitTileSize();

            int mid = ClientSize.Width / 2;
            foreach (Control c in new Control[] { _updateTitle, _updateVersions, _updateHow, _updateGet, _updateLater })
                c.Left = mid - c.Width / 2;

            Invalidate();   // 머리 줄 둘은 ClientSize.Width로 그려서 다시 그려야 한다
        }

        /// <summary>
        /// 창을 넓히면 타일을 늘려 한 줄을 꽉 채운다. 늘리는 데는 상한이 있다 — 그림 원본이
        /// `MaxTileWidth`라 그보다 키우면 흐려진다. 거기 닿으면 더 안 키우고 칸을 하나 더 만든다.
        /// 가장 작은 창에서는 `BaseColumns`를 지켜 지금 보던 모양 그대로 둔다.
        /// </summary>
        private void FitTileSize()
        {
            const int Gap = 6;   // 타일 좌우 여백(Margin 3+3)
            int usable = _tileHost.ClientSize.Width - _tileArea.Padding.Horizontal;
            if (usable <= 0) return;

            int columns = Math.Max(MapTile.BaseColumns,
                (usable + MapTile.MaxTileWidth + Gap - 1) / (MapTile.MaxTileWidth + Gap));
            int width = Math.Max(MapTile.TileWidth,
                Math.Min(MapTile.MaxTileWidth, usable / columns - Gap));
            var size = new Size(width, width * MapTile.TileHeight / MapTile.TileWidth);
            if (size == _tileSize) return;

            _tileSize = size;
            // 타일마다 크기를 바꿀 때마다 칸이 줄을 다시 세지 않게 묶는다 — 최대화에서 타일 수만큼 다시 셌다
            _tileArea.SuspendLayout();
            foreach (MapTile tile in Tiles) tile.Size = size;
            _tileArea.ResumeLayout(true);
        }

        private Size _tileSize;

        /// <summary>
        /// 최대화·되돌리기는 창이 한 번에 크게 바뀐다. 칸마다 제자리를 찾는 동안 그리면 깨진 모습이 잠깐 보였다가
        /// 맞춰졌다(2026-11-29 디렉터). 그동안은 그리지 않고, 다 맞춘 뒤 창 전체를 한 번에 그린다.
        /// 끌어서 크기를 바꾸는 것은 따라 그려야 해서 건드리지 않는다.
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            const int WM_SYSCOMMAND = 0x0112, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120;
            int command = m.Msg == WM_SYSCOMMAND ? (int)((long)m.WParam & 0xFFF0) : 0;
            if ((command != SC_MAXIMIZE && command != SC_RESTORE) || !IsHandleCreated || WindowState == FormWindowState.Minimized)
            {
                base.WndProc(ref m);
                return;
            }

            Native.SetRedraw(this, false);
            try { base.WndProc(ref m); }
            finally
            {
                Native.SetRedraw(this, true);
                Native.RedrawAll(this);
            }
        }

        /// <summary>
        /// 새 판 알림. 띠 아래 한 줄로 두니 놓치고 지나가서 창을 덮는 판으로 바꿨다(2026-10-17 디렉터 지시).
        /// 닫을 수는 있게 둔다 — 버전 확인은 GitHub에 묻는 일이라 실패할 수 있고,
        /// 못 닫게 하면 그때 멀쩡한 도구가 안 열린다. 닫아도 다음에 열면 또 뜬다.
        /// </summary>
        private void BuildUpdateOverlay()
        {
            _update.Location = new Point(0, 0);
            _update.Size = ClientSize;
            _update.BackColor = Theme.Bottom;
            _update.ForeColor = Theme.Text;
            _update.Visible = false;

            SetUpdateFonts();

            int mid = ClientSize.Width / 2;
            _updateTitle.Location = new Point(mid - 192, 180);
            _updateTitle.Size = new Size(384, 40);
            _updateTitle.TextAlign = ContentAlignment.MiddleCenter;
            _update.Controls.Add(_updateTitle);

            _updateVersions.Location = new Point(mid - 192, 228);
            _updateVersions.Size = new Size(384, 30);
            _updateVersions.TextAlign = ContentAlignment.MiddleCenter;
            _update.Controls.Add(_updateVersions);

            _updateHow.Location = new Point(mid - 192, 282);
            _updateHow.Size = new Size(384, 56);
            _updateHow.TextAlign = ContentAlignment.MiddleCenter;
            _update.Controls.Add(_updateHow);

            _updateVersions.ForeColor = Theme.Gold;
            _updateHow.ForeColor = Theme.SubText;

            _updateGet.Location = new Point(mid - 120, 360);
            _updateGet.Size = new Size(240, 48);
            // 받으러 가면 앱을 닫는다 — 앱이 켜져 있으면 받은 exe로 덮어쓸 수 없었다(2026-11-25 디렉터 지적).
            // 브라우저를 못 열었으면 주소를 복사했다는 안내를 봐야 하니 닫지 않는다. 게임(cs2)은 건드리지 않는다
            _updateGet.Click += (s, e) => { if (OpenInBrowser(SiteUrl)) Close(); };
            Theme.FlatGold(_updateGet);
            _update.Controls.Add(_updateGet);
            Theme.Round(_updateGet, 8);

            _updateLater.Location = new Point(mid - 120, 420);
            _updateLater.Size = new Size(240, 22);
            _updateLater.TextAlign = ContentAlignment.MiddleCenter;
            _updateLater.LinkColor = Theme.BlueSoft;
            _updateLater.ActiveLinkColor = Theme.Blue;
            _updateLater.LinkClicked += (s, e) => _update.Visible = false;
            _update.Controls.Add(_updateLater);

            Controls.Add(_update);
        }

        /// <summary>
        /// 글꼴이 언어를 따라 바뀌니(맑은 고딕 / Segoe UI) 언어를 바꿀 때 전부 다시 단다. 전에는 몇 칸만 다시 달고
        /// 크기도 처음과 달라(띠 9.5→10, ▶ 12→11), 언어를 한 번 바꾸면 상태 칸·링크 버튼·줄 이름은 옛 글꼴로 남았다
        /// (2026-11-29 코드 점검). 크기는 여기 한곳에서 정한다.
        /// </summary>
        private void ApplyFonts()
        {
            Font = Theme.UiFont(10);
            _banner.Font = Theme.UiFont(9.5f, FontStyle.Bold);
            _lang.Font = Theme.UiFont(9, FontStyle.Bold);
            _help.Font = Theme.UiFont(11, FontStyle.Bold);
            _status.Font = Theme.UiFont(9.5f);
            _launch.Font = Theme.UiFont(12, FontStyle.Bold);
            _copyLink.Font = Theme.UiFont(10, FontStyle.Bold);
            foreach (Label caption in _rowLabels.Concat(new[] { _searchLabel, _kindFilterLabel }))
                caption.Font = Theme.UiFont(8.5f);
            SetUpdateFonts();
        }

        private void SetUpdateFonts()
        {
            _updateTitle.Font = Theme.UiFont(15, FontStyle.Bold);
            _updateVersions.Font = Theme.UiFont(12, FontStyle.Bold);
            _updateGet.Font = Theme.UiFont(11, FontStyle.Bold);
        }

        /// <summary>
        /// 왼쪽 탭(기본 맵 / 창작마당)과 그 옆 타일 칸. 한 번에 한 쪽만 보여 준다 — 둘을 위아래로 쌓으니
        /// 창작마당이 많을 때 기본 맵이 밀려 올라가 안 보였다(2026-10-24 디렉터 지시로 탭을 나눔).
        /// </summary>
        private void BuildTileArea()
        {
            BuildSideTabs();

            // 윈도우 기본 스크롤바는 어두운 화면에서 흰 막대로 튀었다(디렉터 지적). 타일 칸을 그 막대 폭만큼
            // 넓혀 바깥 틀에 가려지게 하고, 대신 얇은 막대(_thumb)를 직접 그린다
            _tileHost.Location = new Point(Frame.TileLeft, Frame.BodyTop);
            _tileHost.Size = new Size(Frame.TileWidth, Frame.TileHeight);
            _tileHost.BackColor = Theme.Well;
            Controls.Add(_tileHost);
            Theme.Round(_tileHost, 8);

            _tileArea.Location = new Point(0, 0);
            _tileArea.Size = new Size(_tileHost.Width + SystemInformation.VerticalScrollBarWidth, _tileHost.Height);
            _tileArea.FlowDirection = FlowDirection.LeftToRight;
            _tileArea.WrapContents = true;
            _tileArea.AutoScroll = true;
            _tileArea.BackColor = Theme.Well;
            _tileArea.Padding = new Padding(6);
            _tileArea.Scroll += (s, e) => UpdateThumb();
            _tileArea.Layout += (s, e) => UpdateThumb();
            _tileHost.Controls.Add(_tileArea);

            _thumb.Width = 6;
            _thumb.BackColor = Theme.Edge;
            _thumb.Cursor = Cursors.Hand;
            _thumb.Visible = false;
            Theme.Round(_thumb, 3);
            _thumb.MouseDown += (s, e) => { _dragFrom = e.Y; };
            _thumb.MouseMove += OnThumbDrag;
            _thumb.MouseUp += (s, e) => { _dragFrom = -1; };
            _thumb.MouseEnter += (s, e) => _thumb.BackColor = Theme.Blue;
            _thumb.MouseLeave += (s, e) => _thumb.BackColor = Theme.Edge;
            _tileHost.Controls.Add(_thumb);
            _thumb.BringToFront();

            // 타일은 포커스를 못 받아서 휠이 타일 칸에 안 온다. 커서가 칸 위에 있으면 휠을 여기서 받는다
            Application.AddMessageFilter(this);
            Disposed += (s, e) => Application.RemoveMessageFilter(this);
        }

        /// <summary>
        /// 타일 칸 왼쪽 — 내장·창작마당 탭, 그 아래 빈자리에 찾기·종류.
        /// 타일 칸 위에 두면 타일 한 줄이 줄어든다.
        /// </summary>
        private void BuildSideTabs()
        {
            int y = Frame.BodyTop;
            foreach (RadioButton kind in new[] { _kindBuiltIn, _kindWorkshop })
            {
                kind.Appearance = Appearance.Button;
                kind.AutoCheck = false;
                kind.TextAlign = ContentAlignment.MiddleCenter;
                kind.Location = new Point(Frame.Edge, y);
                kind.Size = new Size(Frame.SideWidth, 64);
                kind.TabStop = false;
                Theme.FlatPlain(kind, Theme.SubText);
                Controls.Add(kind);
                Theme.Round(kind, 8);
                y += 72;
            }
            _kindBuiltIn.Click += (s, e) => ShowKind(false);
            _kindWorkshop.Click += (s, e) => ShowKind(true);

            // 왼쪽 탭 아래 빈자리에 찾기·종류를 둔다. 타일 칸 위에 두면 타일 한 줄이 줄어든다
            foreach (Label caption in new[] { _searchLabel, _kindFilterLabel })
            {
                caption.AutoSize = true;
                caption.ForeColor = Theme.SubText;
                caption.BackColor = Color.Transparent;
                caption.Font = Theme.UiFont(8.5f);
                Controls.Add(caption);
            }
            _searchLabel.Location = new Point(Frame.Edge, y + 4);
            _search.Location = new Point(Frame.Edge, y + 22);
            _search.Size = new Size(Frame.SideWidth, 26);
            _search.BackColor = Theme.Panel;
            _search.ForeColor = Theme.Text;
            _search.BorderStyle = BorderStyle.FixedSingle;
            _search.TextChanged += (s, e) => OnSearchTyped();
            _searchDelay.Tick += (s, e) => { _searchDelay.Stop(); ApplyFilter(); };
            Disposed += (s, e) => _searchDelay.Dispose();
            _search.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { _search.Clear(); e.SuppressKeyPress = true; } };
            Controls.Add(_search);

            _kindFilterLabel.Location = new Point(Frame.Edge, y + 60);
            _kindFilter.DropDownStyle = ComboBoxStyle.DropDownList;
            _kindFilter.FlatStyle = FlatStyle.Flat;
            _kindFilter.BackColor = Theme.Panel;
            _kindFilter.ForeColor = Theme.Text;
            _kindFilter.Location = new Point(Frame.Edge, y + 78);
            _kindFilter.Width = Frame.SideWidth;
            _kindFilter.DropDownWidth = 120;
            _kindFilter.ItemHeight = 24;
            _kindFilter.DrawMode = DrawMode.OwnerDrawFixed;
            _kindFilter.DrawItem += DrawComboItem;
            _kindFilter.SelectedIndexChanged += (s, e) => ApplyFilter();
            Controls.Add(_kindFilter);
        }

        private const int WM_MOUSEWHEEL = 0x020A;

        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != WM_MOUSEWHEEL || !Visible) return false;
            if (!_tileHost.RectangleToScreen(_tileHost.ClientRectangle).Contains(Cursor.Position)) return false;

            int delta = (short)((long)m.WParam >> 16);
            // 휠 한 칸(120)에 타일 반 줄. 나누기를 나중에 한다 — 먼저 나누면 터치패드의 작은 움직임(120 미만)이 0이 돼 안 움직였다
            int row = (_tileSize.IsEmpty ? MapTile.TileHeight : _tileSize.Height) + 6;
            ScrollTilesBy(-delta * row / 240);
            return true;
        }

        private int TileContentHeight { get { return _tileArea.DisplayRectangle.Height; } }

        private void ScrollTilesBy(int dy)
        {
            int max = Math.Max(0, TileContentHeight - _tileHost.Height);
            int next = Math.Min(max, Math.Max(0, -_tileArea.AutoScrollPosition.Y + dy));
            _tileArea.AutoScrollPosition = new Point(0, next);
            UpdateThumb();
        }

        /// <summary>얇은 막대의 크기와 자리를 지금 스크롤에 맞춘다. 다 보이면 감춘다.</summary>
        private void UpdateThumb()
        {
            int content = TileContentHeight, view = _tileHost.Height;
            if (content <= view + 1) { _thumb.Visible = false; return; }

            int height = Math.Max(36, view * view / content);
            int top = (-_tileArea.AutoScrollPosition.Y) * (view - height - 8) / (content - view) + 4;
            _thumb.SetBounds(_tileHost.Width - 10, top, 6, height);   // 모서리는 크기가 바뀌면 Theme.Round가 다시 깎는다
            _thumb.Visible = true;
        }

        private int _dragFrom = -1;

        private void OnThumbDrag(object sender, MouseEventArgs e)
        {
            if (_dragFrom < 0 || e.Button != MouseButtons.Left) return;
            int content = TileContentHeight, view = _tileHost.Height;
            int track = view - _thumb.Height - 8;
            if (track <= 0) return;
            ScrollTilesBy((e.Y - _dragFrom) * (content - view) / track);
        }

        private void ShowKind(bool workshop)
        {
            if (workshop && !_maps.Any(m => m.IsWorkshop)) return;   // 이 모드에 맞는 창작마당 맵이 없다
            if (workshop == _showWorkshop) { RescanMaps(this, EventArgs.Empty); return; }
            _showWorkshop = workshop;
            RenderTiles();
            SyncTileSelection();
        }

        /// <summary>봇 칸 셋은 타일 칸 아래 한 줄에 같은 폭으로. 이름은 칸 위에 작게.</summary>
        private void AddRow(ComboBox box, ref int x)
        {
            var text = new Label
            {
                Location = new Point(x, Frame.RowLabelTop), AutoSize = true,
                ForeColor = Theme.SubText, BackColor = Color.Transparent, Font = Theme.UiFont(8.5f),
            };
            Controls.Add(text);
            _rowLabels.Add(text);

            box.DropDownStyle = ComboBoxStyle.DropDownList;
            box.FlatStyle = FlatStyle.Flat;
            box.BackColor = Theme.Panel;
            box.ForeColor = Theme.Text;
            box.Location = new Point(x, Frame.RowBoxTop);
            box.Width = Frame.ComboWidth;
            box.MaxDropDownItems = 16;
            box.ItemHeight = 24;
            // 윈도우 테마가 닫힌 콤보를 흰색으로 덮어서 직접 그린다 — 어두운 칸에 흰 상자만 떠 보였다
            box.DrawMode = DrawMode.OwnerDrawFixed;
            box.DrawItem += DrawComboItem;
            Controls.Add(box);
            x += Frame.ComboWidth + Frame.RowGap;
        }

        private static void DrawComboItem(object sender, DrawItemEventArgs e)
        {
            var box = (ComboBox)sender;
            bool hot = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            Color back = !box.Enabled ? Theme.Bottom : hot ? Theme.BlueFill : Theme.Panel;
            using (var brush = new SolidBrush(back)) e.Graphics.FillRectangle(brush, e.Bounds);
            if (e.Index < 0) return;
            TextRenderer.DrawText(e.Graphics, box.Items[e.Index].ToString(), box.Font,
                new Rectangle(e.Bounds.X + 6, e.Bounds.Y, e.Bounds.Width - 6, e.Bounds.Height),
                box.Enabled ? Theme.Text : Theme.Dim, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }

        /// <summary>바탕 그라데이션과 머리(로고·이름·판) — 컨트롤로 두면 확인기의 칸 순서가 흐트러져 직접 그린다.</summary>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            using (var back = new LinearGradientBrush(ClientRectangle, Theme.Top, Theme.Bottom, LinearGradientMode.Vertical))
                g.FillRectangle(back, ClientRectangle);

            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var line = new Pen(Theme.Line))
            {
                g.DrawLine(line, 0, Frame.HeadLine, ClientSize.Width, Frame.HeadLine);
                g.DrawLine(line, 0, Frame.TabsLine, ClientSize.Width, Frame.TabsLine);
            }

            // 아이콘과 같은 조준경 — 금 테두리, 파랑 가운데
            using (var gold = new Pen(Theme.Gold, 2))
            using (var blue = new SolidBrush(Theme.Blue))
            {
                g.DrawEllipse(gold, 23, 18, 20, 20);
                g.FillEllipse(blue, 30, 25, 6, 6);
                g.DrawLine(gold, 33, 14, 33, 20); g.DrawLine(gold, 33, 36, 33, 42);
                g.DrawLine(gold, 19, 28, 25, 28); g.DrawLine(gold, 41, 28, 47, 28);
            }

            int titleEnd;
            Font title = Theme.UiFont(13, FontStyle.Bold);
            {
                TextRenderer.DrawText(g, "CS2 PRACTICE HOST", title, new Point(54, 16), Theme.Text);
                // 글꼴이 언어를 따라 바뀌어(맑은 고딕 / Segoe UI) 제목 폭이 달라진다. 판 번호는 제목 끝에 붙인다
                titleEnd = 54 + TextRenderer.MeasureText(g, "CS2 PRACTICE HOST", title).Width;
            }
            Font small = Theme.UiFont(8);
            {
                var chip = new Rectangle(titleEnd + 4, 19, 44, 18);
                using (GraphicsPath path = Theme.Rounded(chip, 4))
                using (var edge = new Pen(Theme.Edge))
                    g.DrawPath(edge, path);
                TextRenderer.DrawText(g, MyVersion, small, chip, Theme.SubText,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        /// <summary>고른 값과 무관하게 늘 같은 자리에 있는 문구.</summary>
        private void SetStaticText()
        {
            string[] rows = { Strings.RowBots, Strings.RowLevel, Strings.RowTeam };
            for (int i = 0; i < _rowLabels.Count && i < rows.Length; i++)
                _rowLabels[i].Text = rows[i];

            SyncKindTabs();

            _searchLabel.Text = Strings.FilterSearch;
            _kindFilterLabel.Text = Strings.FilterKind;
            _tips.SetToolTip(_search, Strings.FilterSearchTip);
            SetCue(_search, Strings.FilterSearchCue);
            _tips.SetToolTip(_kindFilter, Strings.FilterKindTip);
            int keep = Math.Max(0, _kindFilter.SelectedIndex);
            _filling = true;
            _kindFilter.Items.Clear();
            _kindFilter.Items.AddRange(new object[] { Strings.FilterAll, Strings.FilterBomb1, Strings.FilterBomb2, Strings.MarkHostage, Strings.FilterOther, Strings.FilterUnset });
            _kindFilter.SelectedIndex = keep;
            _filling = false;

            _lang.Text = Strings.LangToggle;
            _launch.Text = Strings.Launch;
            _copyLink.Text = Strings.CopyLink;
            _copyAddress.Text = Strings.CopyAddress;

            _tips.SetToolTip(_lang, Strings.LangToggleTip);
            _tips.SetToolTip(_help, Strings.HelpTip);
            _tips.SetToolTip(_settingsButton, Strings.SettingsTip);

            _updateTitle.Text = Strings.UpdateTitle;
            _updateHow.Text = Strings.UpdateHow;
            _updateGet.Text = Strings.UpdateGet;
            _updateLater.Text = Strings.UpdateLater;
            if (_newerVersion != null)
                _updateVersions.Text = Strings.UpdateVersions(MyVersion, _newerVersion);
        }

        private void FillControls()
        {
            FillChoices();

            _mode.SelectedIndexChanged += OnModeChanged;
            _mode.SelectedIndexChanged += (s, e) => SyncTabs();
            _map.SelectedIndexChanged += (s, e) => SyncTileSelection();
            foreach (ComboBox box in new[] { _map, _bots, _level, _team })
                box.SelectedIndexChanged += (s, e) => SaveAll();

            // Steam에서 새로 구독하거나 게임을 업데이트하고 돌아오면 창이 다시 앞으로 온다 — 그때 맵을 다시 본다
            Activated += RescanMaps;
        }

        /// <summary>
        /// 앱을 켜 둔 채 Steam에서 새로 구독한 창작마당 맵·게임 업데이트로 생기거나 빠진 기본 맵이 바로 보이게 다시 본다.
        /// 창이 앞으로 올 때와 지금 탭을 한 번 더 누를 때 부른다.
        /// 무엇이 있는지만 맞춰 본다 — 순서로 맞춰 보니 별 찍은 창작마당 맵이 앞으로 와 있어 늘 「달라졌다」가 나와,
        /// 창을 다시 누를 때마다 타일이 깜빡였다(2026-11-29 디렉터). 달라졌으면 다시 그리고 상태 칸에 한 줄 알린다.
        /// </summary>
        private void RescanMaps(object sender, EventArgs e)
        {
            if (_mode.SelectedIndex < 0 || _launching) return;

            var now = new HashSet<string>(InstalledMaps().Select(m => m.Id));
            var shown = new HashSet<string>(_maps.Select(m => m.Id));
            if (now.SetEquals(shown)) return;

            int added = now.Count(id => !shown.Contains(id));
            int removed = shown.Count(id => !now.Contains(id));
            RefillKeepingView();

            _savedHead = Strings.MapsChanged(added, removed);
            SaveAll();
            _savedHead = null;

            LookUpWorkshopIfAny();   // 새로 받은 맵의 제목·태그 — 모르는 번호만 묻는다
        }

        /// <summary>상태 칸 첫 줄의 「저장됐어요!」 자리에 한 번만 쓸 글. SaveAll이 읽는다.</summary>
        private string _savedHead;

        /// <summary>이 PC에 깔린 기본 맵 + 받아 둔 창작마당 맵 중 지금 모드에 맞는 것. 별 찍은 맵이 앞.</summary>
        private GameMap[] InstalledMaps()
        {
            // 받아 둔 창작마당 맵은 제작자가 단 태그로 걸러 그 모드에 맞는 것만 붙인다
            // 별 찍은 맵이 각 칸 맨 앞에, 나머지는 원래 순서(디렉터 선택). OrderBy는 같은 값끼리 순서를 지킨다
            HashSet<string> have = BuiltInMaps.InstalledSet();
            return BuiltInMaps.For(SelectedMode)
                .Where(m => have.Contains(m.Id))
                .Concat(WorkshopMaps.For(SelectedMode))
                .OrderBy(m => _settings.IsFavorite(m.Id) ? 0 : 1)
                .ToArray();
        }

        /// <summary>맵을 뺀 나머지 목록. 언어를 바꾸면 보이는 이름이 달라지므로 다시 채운다.</summary>
        private void FillChoices()
        {
            _mode.Items.Clear();
            foreach (GameMode m in GameData.Modes) _mode.Items.Add(m.Name);
            BuildTabs();

            _bots.Items.Clear();
            foreach (string c in GameData.BotCounts) _bots.Items.Add(c);

            _level.Items.Clear();
            foreach (Choice<int> l in GameData.BotLevels) _level.Items.Add(l.Name);

            _team.Items.Clear();
            foreach (Choice<string> t in GameData.BotTeams) _team.Items.Add(t.Name);
        }

        private void RestoreSelection()
        {
            _mode.SelectedIndex = Math.Max(0, GameData.IndexOfMode(_settings.Mode));
            FillMaps(_settings.Map ?? GameData.DefaultMap);

            _bots.SelectedIndex = _settings.Bots >= 0 && _settings.Bots < _bots.Items.Count
                ? _settings.Bots : 0;

            // 난이도만 기본값이 첫 칸이 아니다. Math.Max로 받으면 제대로 찾은 0(쉬움)까지
            // 1(보통)로 끌어올려, 쉬움을 골라 둔 사람이 다시 켤 때마다 보통으로 돌아간다
            int level = GameData.IndexOfLevel(_settings.Level);
            _level.SelectedIndex = level >= 0 ? level : 1;

            _team.SelectedIndex = Math.Max(0, GameData.IndexOfTeam(_settings.Team));
        }

        private GameMode SelectedMode { get { return GameData.Modes[_mode.SelectedIndex]; } }

        private GameMap SelectedMap
        {
            get { return _map.SelectedIndex >= 0 ? _maps[_map.SelectedIndex] : null; }
        }

        /// <summary>설치된 맵만 보여준다. 모드를 바꿔도 같은 맵이 있으면 유지한다.</summary>
        private void FillMaps(string wantedId)
        {
            _maps = InstalledMaps();

            _map.Items.Clear();
            foreach (GameMap m in _maps) _map.Items.Add(m.Name);

            int index = Array.FindIndex(_maps, m => m.Id == wantedId);
            if (index < 0) index = Array.FindIndex(_maps, m => m.Id == GameData.DefaultMap);
            if (_maps.Length > 0) index = Math.Max(0, index);

            // 왼쪽 탭은 고른 맵이 있는 쪽을 연다 — 창작마당 맵을 골라 둔 채 켜면 창작마당 칸부터
            _showWorkshop = index >= 0 && _maps[index].IsWorkshop;
            RenderTiles();

            if (index < 0) return;   // 설치된 맵이 없으면 고를 것도 없다 (빈 목록에 SelectedIndex를 주면 예외)
            _map.SelectedIndex = index;
            SyncTileSelection();   // 같은 자리를 다시 고르면 SelectedIndexChanged가 안 와서 직접 맞춘다
        }

        // ---------- 탭과 타일 ----------

        /// <summary>모드 탭. 게임 '연습' 탭의 순서 그대로다. 언어를 바꾸면 이름이 바뀌니 다시 만든다.</summary>
        private void BuildTabs()
        {
            _tabs.Controls.Clear();
            int count = GameData.Modes.Length;
            int width = (_tabs.Width - (count - 1) * 4) / count;
            for (int i = 0; i < count; i++)
            {
                int index = i;
                var tab = new RadioButton
                {
                    Text = GameData.Modes[i].Name,
                    Appearance = Appearance.Button,
                    AutoCheck = false,              // 고른 것은 _mode가 정한다. 눌렀다고 먼저 바뀌면 둘이 어긋난다
                    TextAlign = ContentAlignment.MiddleCenter,
                    Location = new Point(i * (width + 4), 0),
                    Size = new Size(width, _tabs.Height),
                    TabStop = false,
                };
                // CS2 메뉴 탭처럼 상자 없이 글자와 밑줄만. 고른 탭은 금색 글자 + 금색 밑줄
                Theme.Flat(tab, Theme.TabBack, Theme.TabBack, Theme.SubText);
                tab.FlatAppearance.BorderSize = 0;
                tab.FlatAppearance.CheckedBackColor = tab.BackColor;
                tab.Paint += (s, e) =>
                {
                    var t = (RadioButton)s;
                    if (!t.Checked) return;
                    using (var under = new SolidBrush(Theme.Gold))
                        e.Graphics.FillRectangle(under, 6, t.Height - 3, t.Width - 12, 3);
                };
                tab.Click += (s, e) => OnTabClick(index);
                _tips.SetToolTip(tab, Strings.ModeTip(GameData.Modes[i].Key));
                _tabs.Controls.Add(tab);
            }
            SyncTabs();
        }

        private void OnTabClick(int index)
        {
            if (index == _mode.SelectedIndex) { RescanMaps(this, EventArgs.Empty); return; }
            _mode.SelectedIndex = index;   // OnModeChanged가 맵 타일을 다시 채운다
        }

        private void SyncTabs()
        {
            for (int i = 0; i < _tabs.Controls.Count; i++)
            {
                var tab = (RadioButton)_tabs.Controls[i];
                tab.Checked = i == _mode.SelectedIndex;
                tab.ForeColor = tab.Checked ? Theme.Gold : Theme.SubText;
                tab.Font = Theme.UiFont(10.5f, tab.Checked ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        /// <summary>
        /// 빈 칸에 흐린 안내 글(EM_SETCUEBANNER). 비어 있는 「찾기」 칸은 무엇을 치는 곳인지 안 보였다(2026-11-29 처음 보는 눈).
        /// 핸들이 아직 없으면 생길 때 단다.
        /// </summary>
        private static void SetCue(TextBox box, string cue)
        {
            if (box.IsHandleCreated) Native.SetCue(box, cue);
            else box.HandleCreated += (s, e) => Native.SetCue(box, cue);
        }

        /// <summary>
        /// 찾기 칸 — 한 글자마다 타일을 전부 다시 만들었다(2026-11-30 코드 점검). 치는 동안 잠깐 기다렸다 한 번 거른다.
        /// 창이 안 떠 있으면(확인기) 바로 거른다.
        /// </summary>
        private readonly Timer _searchDelay = new Timer { Interval = 150 };

        private void OnSearchTyped()
        {
            _searchDelay.Stop();
            if (!Visible) { ApplyFilter(); return; }
            _searchDelay.Start();
        }

        /// <summary>언어를 바꿀 때 종류 칸을 다시 채우는 동안은 거르기를 다시 돌리지 않는다.</summary>
        private bool _filling;

        private void ApplyFilter()
        {
            if (_filling || _loading) return;
            RenderTiles();
            GameMap selected = SelectedMap;
            foreach (MapTile tile in Tiles) tile.Selected = selected != null && tile.Map.Id == selected.Id;
        }

        private bool Filtering
        {
            get { return _search.Text.Trim().Length > 0 || _kindFilter.SelectedIndex > 0; }
        }

        /// <summary>
        /// 찾기 — 이름(한·영)·맵 파일 이름·메모에서 대소문자 없이. 종류 — 단 표시가 먼저, 없으면 이름 앞부분 짐작.
        /// 짐작한 폭탄 맵(`de_`)은 지점 수를 모르지만 거의 2곳이라 「2곳」에 넣는다. 「종류 없음」은 직접 단 종류가 없는 맵
        /// (짐작 딱지만 있는 맵 포함) — 그게 생기며 「기타」는 기타로 단 맵만 남겼다(2026-11-29 디렉터).
        /// </summary>
        private bool PassesFilter(GameMap map)
        {
            string query = _search.Text.Trim();
            if (query.Length > 0)
            {
                string hay = string.Join(" ", map.TileName, map.Ko, map.En, map.Id, map.WorkshopMapName, _settings.NoteOf(map.Id));
                if (hay.IndexOf(query, StringComparison.OrdinalIgnoreCase) < 0) return false;
            }

            int pick = _kindFilter.SelectedIndex;
            if (pick <= 0) return true;
            string want = KindFilterValues[pick];
            string chosen = _settings.KindOf(map.Id);
            if (want == KindUnset) return chosen == null;
            string kind = chosen ?? MapKind.Guess(map);
            if (kind == MapKind.Bomb) kind = MapKind.Bomb2;
            return kind == want;
        }

        /// <summary>_maps 중 왼쪽 탭이 가리키는 쪽만 타일로.</summary>
        private void RenderTiles()
        {
            _tileArea.SuspendLayout();
            // 말풍선(_tips)은 단 컨트롤을 붙잡고 있어서, 떼지 않고 버리면 다시 그릴 때마다 옛 타일이 쌓였다
            foreach (Control old in _tileArea.Controls.Cast<Control>().ToArray()) { _tips.SetToolTip(old, null); old.Dispose(); }
            _tileArea.Controls.Clear();

            for (int i = 0; i < _maps.Length; i++)
            {
                if (_maps[i].IsWorkshop != _showWorkshop) continue;
                if (!PassesFilter(_maps[i])) continue;
                int index = i;
                var tile = new MapTile(_maps[i]) { Favorite = _settings.IsFavorite(_maps[i].Id) };
                ApplyKind(tile);
                ApplyNote(tile);
                tile.Click += (s, e) => _map.SelectedIndex = index;
                tile.StarClicked += (s, e) => ToggleFavorite(((MapTile)s).Map.Id);
                tile.PicturesRequested += (s, e) => ShowPictures(((MapTile)s).Map);
                tile.MouseUp += (s, e) => { if (e.Button == MouseButtons.Right && !((MapTile)s).IsDisposed) ShowKindMenu((MapTile)s, e.Location); };
                if (!_tileSize.IsEmpty) tile.Size = _tileSize;
                _tileArea.Controls.Add(tile);
            }

            // 스크롤 범위가 마지막 줄 타일의 아래 여백·칸 안쪽 여백을 안 쳐서, 끝까지 내려도 맨 아랫줄 이름이
            // 잘렸다(B 실기). 마지막 타일 뒤에서 줄을 끊고 빈 칸 하나를 둬 그만큼 더 내려가게 한다
            if (!Tiles.Any() && Filtering)
                _tileArea.Controls.Add(new Label
                {
                    Text = Strings.FilterNoMatch, AutoSize = true, ForeColor = Theme.SubText,
                    BackColor = Color.Transparent, Margin = new Padding(10, 12, 0, 0),
                });

            MapTile last = _tileArea.Controls.OfType<MapTile>().LastOrDefault();
            if (last != null)
            {
                _tileArea.SetFlowBreak(last, true);
                _tileArea.Controls.Add(new Control { Size = new Size(1, _tileArea.Padding.Bottom + 2), Margin = new Padding(0) });
            }

            _tileArea.AutoScrollPosition = new Point(0, 0);
            _tileArea.ResumeLayout();
            SyncKindTabs();
        }

        /// <summary>왼쪽 탭 — 지금 보이는 쪽을 켜고, 맵 수를 붙인다. 창작마당 맵이 없는 모드면 그 탭은 흐리게.</summary>
        private void SyncKindTabs()
        {
            int workshop = _maps.Count(m => m.IsWorkshop);
            _kindBuiltIn.Text = Strings.KindBuiltIn + "\n" + (_maps.Length - workshop);
            _kindWorkshop.Text = Strings.KindWorkshop + "\n" + workshop;
            _kindWorkshop.Enabled = workshop > 0;

            foreach (RadioButton kind in new[] { _kindBuiltIn, _kindWorkshop })
            {
                kind.Checked = (kind == _kindWorkshop) == _showWorkshop;
                kind.BackColor = kind.Checked ? Theme.BlueFill : Theme.Panel;
                kind.FlatAppearance.CheckedBackColor = Theme.BlueFill;
                kind.FlatAppearance.BorderColor = kind.Checked ? Theme.Blue : Theme.Edge;
                kind.ForeColor = kind.Checked ? Theme.Text : Theme.SubText;
                kind.Font = Theme.UiFont(10, kind.Checked ? FontStyle.Bold : FontStyle.Regular);
            }
        }

        // ---------- 즐겨찾기 별 · 맵 종류 딱지 ----------

        /// <summary>사용자가 단 종류가 있으면 진하게, 없으면 이름 앞부분으로 짐작해 흐리게.</summary>
        private void ApplyKind(MapTile tile)
        {
            string chosen = _settings.KindOf(tile.Map.Id);
            if (chosen != null) tile.SetKind(chosen, false);
            else tile.SetKind(MapKind.Guess(tile.Map), true);
        }

        /// <summary>별을 찍으면 그 맵이 칸 맨 앞으로 간다. 보던 칸·고른 맵·스크롤 자리는 그대로.</summary>
        private void ToggleFavorite(string mapId)
        {
            _settings.ToggleFavorite(mapId);
            _settings.Save();
            RefillKeepingView();
        }

        /// <summary>
        /// 목록을 다시 채우되 보던 것은 그대로 둔다 — 보던 칸(기본/창작마당), 고른 맵, 스크롤 자리.
        /// 별을 끄면 고른 맵 쪽으로 화면이 튀었다(다시 채우며 고른 타일로 내려 주는 것이 여기서도 돌아서, 2026-11-29 디렉터).
        /// 다 그릴 때까지 칸을 안 그려 중간 모습이 깜빡이지 않게 한다.
        /// </summary>
        /// <summary>
        /// 목록을 다시 채우며 고른 맵만 지킨다. 「고른 맵을 들고 → 불러오는 중으로 두고 → 채우고 → 되돌리는」 같은 줄이
        /// 다섯 군데 있었다(2026-11-30 코드 점검). 시작할 때도 불리므로 불러오는 중 표시는 원래대로 돌려 둔다.
        /// </summary>
        private void RefillKeepingPick()
        {
            GameMap keep = SelectedMap;
            bool wasLoading = _loading;
            _loading = true;
            try { FillMaps(keep != null ? keep.Id : null); }
            finally { _loading = wasLoading; }
        }

        private void RefillKeepingView()
        {
            bool viewing = _showWorkshop;
            int scroll = -_tileArea.AutoScrollPosition.Y;
            bool wasLoading = _loading;
            _loading = true;
            _holdScroll = true;
            Native.SetRedraw(_tileArea, false);
            try
            {
                RefillKeepingPick();
                // 창작마당 칸을 보다가 새 맵이 생겼으면 그 칸에 머문다 — 고른 맵 쪽으로 튀면 새 맵이 안 보인다
                if (viewing != _showWorkshop) ShowKind(viewing);
                _tileArea.PerformLayout();
                _tileArea.AutoScrollPosition = new Point(0, scroll);
                ScrollTilesBy(0);   // 칸이 줄었으면 끝에 맞춘다
            }
            finally
            {
                _holdScroll = false;
                _loading = wasLoading;
                Native.SetRedraw(_tileArea, true);
                _tileArea.Invalidate(true);
            }
        }

        /// <summary>RefillKeepingView 동안은 고른 타일로 스크롤하지 않는다.</summary>
        private bool _holdScroll;

        private ContextMenuStrip _kindMenu;

        /// <summary>오른쪽 클릭 — 맵 종류를 직접 단다. 지금 단 것에 체크.</summary>
        private void ShowKindMenu(MapTile tile, Point at)
        {
            if (_kindMenu != null) _kindMenu.Dispose();
            _kindMenu = new ContextMenuStrip { ShowImageMargin = false, ShowCheckMargin = true };
            _kindMenu.BackColor = Theme.Panel;
            _kindMenu.ForeColor = Theme.Text;
            _kindMenu.Renderer = Theme.MenuRenderer();

            // 그림 크게 보기 — 맨 위. 두 번 눌러도 열리지만 그건 눌러 봐야 안다
            GameMap map = tile.Map;
            var pictures = new ToolStripMenuItem(Strings.PicturesOpen) { ForeColor = Theme.Text };
            pictures.Click += (s, e) => ShowPictures(map);
            _kindMenu.Items.Add(pictures);
            _kindMenu.Items.Add(new ToolStripSeparator());

            string chosen = _settings.KindOf(tile.Map.Id);
            string id = tile.Map.Id;
            AddKindItem(MapKind.Bomb1, Strings.MarkBomb1, id, chosen);
            AddKindItem(MapKind.Bomb2, Strings.MarkBomb2, id, chosen);
            AddKindItem(MapKind.Hostage, Strings.MarkHostage, id, chosen);
            AddKindItem(MapKind.Other, Strings.MarkOther, id, chosen);
            _kindMenu.Items.Add(new ToolStripSeparator());
            var clear = new ToolStripMenuItem(Strings.MarkClear) { Enabled = chosen != null, ForeColor = chosen != null ? Theme.Text : Theme.Dim };
            clear.Click += (s, e) => SetMapKind(id, null);
            _kindMenu.Items.Add(clear);

            // 메모 — 종류와 따로 단다
            _kindMenu.Items.Add(new ToolStripSeparator());
            string note = _settings.NoteOf(id);
            string label = tile.Map.TileName;
            var write = new ToolStripMenuItem(note == null ? Strings.NoteAdd : Strings.NoteEdit) { ForeColor = Theme.Text };
            write.Click += (s, e) => EditNote(id, label);
            _kindMenu.Items.Add(write);
            if (note != null)
            {
                var drop = new ToolStripMenuItem(Strings.NoteClear) { ForeColor = Theme.Text };
                drop.Click += (s, e) => SetMapNote(id, null);
                _kindMenu.Items.Add(drop);
            }

            _kindMenu.Show(tile, at);
        }

        /// <summary>맵 그림 보기 창. 닫을 때까지 이 창은 기다린다 — 보고 나서 고르는 흐름이다.</summary>
        private void ShowPictures(GameMap map)
        {
            using (var viewer = new MapViewer(map, map.TileName)) viewer.ShowDialog(this);
        }

        /// <summary>톱니 메뉴 — 별·종류·메모를 다른 PC로 옮기기. 맵 하나가 아니라 전부라 타일 메뉴에서 뺐다.</summary>
        private void ShowSettingsMenu()
        {
            if (_settingsMenu != null) _settingsMenu.Dispose();
            _settingsMenu = new ContextMenuStrip { ShowImageMargin = false };
            _settingsMenu.BackColor = Theme.Panel;
            _settingsMenu.ForeColor = Theme.Text;
            _settingsMenu.Renderer = Theme.MenuRenderer();

            var export = new ToolStripMenuItem(Strings.MarksExport) { ForeColor = Theme.Text };
            export.Click += (s, e) => ExportMarks();
            _settingsMenu.Items.Add(export);
            var import = new ToolStripMenuItem(Strings.MarksImport) { ForeColor = Theme.Text };
            import.Click += (s, e) => ImportMarks();
            _settingsMenu.Items.Add(import);

            // 버튼 아래, 오른쪽 끝을 버튼에 맞춘다 — 창 오른쪽 끝이라 왼쪽으로 펼친다
            _settingsMenu.Show(_settingsButton, new Point(_settingsButton.Width, _settingsButton.Height), ToolStripDropDownDirection.BelowLeft);
        }

        /// <summary>톱니 — 글꼴마다 ⚙ 모양이 달라(맑은 고딕엔 없다) 직접 그린다. 이빨 여덟 개와 가운데 구멍.</summary>
        private static void DrawGear(Graphics g, Rectangle box)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float cx = box.Width / 2f, cy = box.Height / 2f;
            const int Teeth = 8;
            const float Outer = 9.5f, Inner = 7f, Hole = 3f;
            var points = new PointF[Teeth * 4];
            for (int i = 0; i < Teeth; i++)
            {
                double a = i * 2 * Math.PI / Teeth;
                double w = Math.PI / Teeth * 0.45;   // 이빨 반 폭(각도)
                points[i * 4 + 0] = new PointF(cx + (float)(Math.Cos(a - w * 1.5) * Inner), cy + (float)(Math.Sin(a - w * 1.5) * Inner));
                points[i * 4 + 1] = new PointF(cx + (float)(Math.Cos(a - w) * Outer), cy + (float)(Math.Sin(a - w) * Outer));
                points[i * 4 + 2] = new PointF(cx + (float)(Math.Cos(a + w) * Outer), cy + (float)(Math.Sin(a + w) * Outer));
                points[i * 4 + 3] = new PointF(cx + (float)(Math.Cos(a + w * 1.5) * Inner), cy + (float)(Math.Sin(a + w * 1.5) * Inner));
            }
            using (var path = new GraphicsPath())
            {
                path.AddPolygon(points);
                path.AddEllipse(cx - Hole, cy - Hole, Hole * 2, Hole * 2);   // 짝홀 채우기라 구멍이 뚫린다
                using (var ink = new SolidBrush(Theme.Text)) g.FillPath(ink, path);
            }
        }

        private void AddKindItem(string kind, string text, string mapId, string chosen)
        {
            var item = new ToolStripMenuItem(text) { Checked = kind == chosen, ForeColor = Theme.Text };
            item.Click += (s, e) => SetMapKind(mapId, kind);
            _kindMenu.Items.Add(item);
        }

        /// <summary>kind가 null이면 표시를 지운다(다시 짐작으로 돌아간다).</summary>
        private void SetMapKind(string mapId, string kind)
        {
            _settings.SetKind(mapId, kind);
            _settings.Save();
            foreach (MapTile tile in Tiles.Where(t => t.Map.Id == mapId)) ApplyKind(tile);
            // 종류로 거르는 중이면 그 맵이 남을지가 바뀐다 — 「종류 없음」에서 종류를 달면 거기서 빠져야 한다
            if (Filtering) RefillKeepingView();
        }

        private void ExportMarks()
        {
            using (var dialog = new SaveFileDialog())
            {
                dialog.Filter = Strings.MarksFilter;
                dialog.FileName = "cs2-practice-host-marks.json";
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { _settings.ExportMarks(dialog.FileName); }
                catch (Exception) { Tell(Strings.MarksCannotSave); return; }
                Tell(Strings.MarksExported(dialog.FileName));
            }
        }

        /// <summary>합친 뒤 별 순서가 바뀔 수 있어서 타일을 다시 채운다(보던 칸·고른 맵은 그대로).</summary>
        private void ImportMarks()
        {
            using (var dialog = new OpenFileDialog())
            {
                dialog.Filter = Strings.MarksFilter;
                dialog.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (dialog.ShowDialog(this) != DialogResult.OK) return;

                // 읽다 실패하면 반쯤 합친 상태가 남지 않게, 지금 설정을 다시 읽은 사본에 합쳐 본다
                Settings trial = Settings.Load();
                int maps;
                try { maps = trial.ImportMarks(dialog.FileName); }
                catch (Exception) { Tell(Strings.MarksBadFile); return; }

                _settings.ImportMarks(dialog.FileName);
                _settings.Save();
                RefillKeepingView();
                Tell(Strings.MarksImported(maps));
            }
        }

        /// <summary>메모를 타일에 싣고, 마우스를 올리면 전체가 보이게 한다.</summary>
        private void ApplyNote(MapTile tile)
        {
            tile.Note = _settings.NoteOf(tile.Map.Id);
            _tips.SetToolTip(tile, tile.Note);
        }

        private void SetMapNote(string mapId, string note)
        {
            _settings.SetNote(mapId, note);
            _settings.Save();
            foreach (MapTile tile in Tiles.Where(t => t.Map.Id == mapId)) ApplyNote(tile);
            if (Filtering) RefillKeepingView();   // 메모로 찾는 중이면 맞는지가 바뀐다
        }

        /// <summary>한 줄 메모 창. 비우고 저장하면 지운 것으로 본다.</summary>
        private void EditNote(string mapId, string mapLabel)
        {
            using (var dialog = new Form())
            {
                dialog.Text = Strings.NoteTitle(mapLabel);
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.MinimizeBox = false;
                dialog.MaximizeBox = false;
                dialog.ShowInTaskbar = false;
                dialog.BackColor = Theme.Panel;
                dialog.ForeColor = Theme.Text;
                dialog.Font = Theme.UiFont(10);
                dialog.ClientSize = new Size(420, 150);

                var hint = new Label { Text = Strings.NoteHint, ForeColor = Theme.SubText, AutoSize = false,
                                       Location = new Point(14, 10), Size = new Size(392, 40) };   // 영어는 한 줄에 안 들어갔다(처음 보는 눈)
                var box = new TextBox { Text = _settings.NoteOf(mapId) ?? "", MaxLength = Settings.NoteMaxLength,
                                        Location = new Point(14, 56), Size = new Size(392, 26),
                                        BackColor = Theme.Well, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
                var save = new Button { Text = Strings.NoteSave, DialogResult = DialogResult.OK,
                                        Location = new Point(222, 102), Size = new Size(88, 32) };
                var cancel = new Button { Text = Strings.NoteCancel, DialogResult = DialogResult.Cancel,
                                          Location = new Point(318, 102), Size = new Size(88, 32) };
                Theme.FlatGold(save);
                Theme.FlatPlain(cancel);
                dialog.Controls.AddRange(new Control[] { hint, box, save, cancel });
                dialog.AcceptButton = save;
                dialog.CancelButton = cancel;
                dialog.Shown += (s, e) => { box.Focus(); box.SelectAll(); };

                if (dialog.ShowDialog(this) == DialogResult.OK) SetMapNote(mapId, box.Text);
            }
        }

        private IEnumerable<MapTile> Tiles
        {
            get { return _tileArea.Controls.OfType<MapTile>(); }
        }

        private void SyncTileSelection()
        {
            GameMap selected = SelectedMap;
            foreach (MapTile tile in Tiles)
            {
                tile.Selected = selected != null && tile.Map.Id == selected.Id;
                if (tile.Selected && !_holdScroll) ScrollTo(tile);
            }
        }

        /// <summary>
        /// 고른 타일이 칸 밖이면 보이게 내린다. 창이 뜨기 전엔 먹지 않아서 Shown 뒤에 한 번 더 부른다.
        /// </summary>
        private void ScrollTo(MapTile tile)
        {
            if (!_tileArea.IsHandleCreated) return;
            _tileArea.PerformLayout();   // 막 다시 채운 직후면 타일이 아직 제자리가 아니라 위치를 잘못 잰다
            _tileArea.ScrollControlIntoView(tile);
            UpdateThumb();
        }

        private void OnModeChanged(object sender, EventArgs e)
        {
            // 목록을 비우는 동안에도 불린다. 그때는 고른 모드가 없어 읽을 것이 없다
            if (_mode.SelectedIndex < 0) return;

            RefillKeepingPick();
            SaveAll();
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

            bool wasLoading = _loading;
            _loading = true;

            ApplyFonts();

            SetStaticText();
            FillChoices();

            _mode.SelectedIndex = Math.Max(0, GameData.IndexOfMode(mode));
            FillMaps(mapId);
            if (bots >= 0 && bots < _bots.Items.Count) _bots.SelectedIndex = bots;
            if (level >= 0) _level.SelectedIndex = level;
            if (team >= 0) _team.SelectedIndex = team;

            _loading = wasLoading;
            SaveAll();
            RefreshStatus();
        }

        // ---------- 저장 ----------

        private void SaveAll()
        {
            // 하나라도 아직 안 정해졌으면 저장하지 않는다 (되살리는 도중에 불릴 수 있다)
            if (_loading) return;
            foreach (ComboBox box in new[] { _mode, _map, _bots, _level, _team })
                if (box.SelectedIndex < 0) return;

            GameMode mode = SelectedMode;
            GameMap map = SelectedMap;

            SyncBotBoxes(mode);

            CfgWriter.WriteMatchCfgs(mode, map);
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
            _settings.Save();

            if (_launching) return;   // 서버 여는 중에는 진행 상황 문구를 유지한다

            string note = mode.BotsConfigurable ? OneSidedBotNote() : Strings.ModeBotsNote(mode.Key);
            if (map.IsWorkshop) note += Strings.WorkshopF10Note;
            if (mode.Key != ModeKey.Wingman && Cs2Watcher.ServerIsInWingman()) note += Strings.WingmanLeaveF10Note;
            note += Notices.For(mode.Key, map.IsWorkshop);
            _status.Text = _savedText = Strings.Saved(mode.Name, map.Name, note, _savedHead);
        }

        /// <summary>탈환·러시는 모드 규칙이 봇을 정해서 설정이 먹지 않는다 — 봇 칸 셋을 잠근다.</summary>
        private void SyncBotBoxes(GameMode mode)
        {
            foreach (ComboBox box in RowBoxes) box.Enabled = mode.BotsConfigurable;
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
            using (Process.Start(Cs2Paths.SteamExe, LaunchArguments(mode, map))) { }

            _launchedAt = DateTime.Now;
            _launching = true;
            _sawCs2 = false;
            _launch.Enabled = false;
            _status.Text = Strings.Launching(mode.Name, map.Name);
        }

        /// <summary>-condebug·바인드까지 인자로 붙여 사용자가 Steam 설정을 건드릴 일이 없게 한다.</summary>
        private static string LaunchArguments(GameMode mode, GameMap map)
        {
            return "-applaunch " + Cs2Paths.AppId + " -condebug" +
                   " +exec " + CfgWriter.BindCfg +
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
