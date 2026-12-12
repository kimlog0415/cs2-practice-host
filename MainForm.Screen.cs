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
    /// <summary>본 창 화면 짜기 — 배치(Frame)·머리·타일 칸·콤보 줄·안내 칸·버튼 줄·업데이트 덮개·그리기.</summary>
    internal sealed partial class MainForm
    {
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
            if (Native.HasNoRoom(this)) return;   // 0×0에 맞추면 되살릴 때 다시 펼쳐지는 게 보인다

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
            const int WM_SYSCOMMAND = 0x0112, SC_MAXIMIZE = 0xF030, SC_RESTORE = 0xF120,
                      WM_WINDOWPOSCHANGED = 0x0047, WM_SIZE = 0x0005, WM_MOVE = 0x0003;
            if ((m.Msg == WM_WINDOWPOSCHANGED || m.Msg == WM_SIZE || m.Msg == WM_MOVE) && IsHandleCreated)
            {
                SkipBoundsWhileMinimized(ref m);
                return;
            }
            int command = m.Msg == WM_SYSCOMMAND ? (int)((long)m.WParam & 0xFFF0) : 0;
            if ((command != SC_MAXIMIZE && command != SC_RESTORE) || !IsHandleCreated || Native.IsMinimized(this))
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
        /// 최소화하면 창 안쪽이 0×0으로 바뀌어 칸들이 0에 맞춰 찌그러지고(▶ 폭 0, 타일 칸 0), 되살릴 때 다시 펼쳐지는 게
        /// 보였다(2026-12-03 디렉터 「깨졌다 다시 모임」). 내려가 있는 동안의 자리·크기 소식(창 위치 바뀜·크기·이동 셋)은 창 틀(DefWndProc)만 알게 하고
        /// WinForms에는 넘기지 않는다 — WinForms는 최소화 전 크기를 그대로 들고 있어, 같은 크기로 되살아나면 맞출 것이 없다.
        /// 되살릴 때도 창이 0×0을 한 번 거쳐 가서 그 순간도 넘기지 않는다. 배치를 멈춰 두는(SuspendLayout) 방법은 되살릴 때 앱이 멈춰서 버렸다.
        /// </summary>
        private void SkipBoundsWhileMinimized(ref Message m)
        {
            if (Native.HasNoRoom(this)) DefWndProc(ref m);
            else base.WndProc(ref m);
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
            foreach (Label caption in _rowLabels.Concat(new[] { _searchLabel, _kindFilterLabel, _sortLabel }))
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
            foreach (Label caption in new[] { _searchLabel, _kindFilterLabel, _sortLabel })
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

            // 정렬 — 종류 아래. 창작마당 칸에서만 보인다(SyncKindTabs)
            _sortLabel.Location = new Point(Frame.Edge, y + 116);
            _sort.DropDownStyle = ComboBoxStyle.DropDownList;
            _sort.FlatStyle = FlatStyle.Flat;
            _sort.BackColor = Theme.Panel;
            _sort.ForeColor = Theme.Text;
            _sort.Location = new Point(Frame.Edge, y + 134);
            _sort.Width = Frame.SideWidth;
            _sort.DropDownWidth = 120;
            _sort.ItemHeight = 24;
            _sort.DrawMode = DrawMode.OwnerDrawFixed;
            _sort.DrawItem += DrawComboItem;
            _sort.SelectedIndexChanged += (s, e) => OnSortPicked();
            Controls.Add(_sort);
        }

        /// <summary>정렬을 바꾸면 저장하고 다시 채운다. 고른 맵·보던 칸은 그대로, 칸은 맨 위부터 — 새 순서의 앞이 보이게.</summary>
        private void OnSortPicked()
        {
            if (_filling || _loading || _sort.SelectedIndex < 0) return;
            _settings.WorkshopSort = SortValues[_sort.SelectedIndex];
            _settings.Save();
            RefillKeepingView();
            _tileArea.AutoScrollPosition = new Point(0, 0);
            UpdateThumb();
        }

        /// <summary>창작마당 맵을 고른 정렬대로. 같은 때 받은 것(구독 하나에 맵 여럿)은 이름순.</summary>
        private IEnumerable<GameMap> SortWorkshop(IEnumerable<GameMap> maps)
        {
            switch (_settings.WorkshopSort)
            {
                case "newest": return maps.OrderByDescending(m => m.Received).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase);
                case "oldest": return maps.OrderBy(m => m.Received).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase);
                default: return maps;   // 이름순 — WorkshopMaps가 이미 이름순으로 준다
            }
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

            _sortLabel.Text = Strings.SortLabel;
            _tips.SetToolTip(_sort, Strings.SortTip);
            _sort.Items.Clear();
            _sort.Items.AddRange(new object[] { Strings.SortName, Strings.SortNewest, Strings.SortOldest });
            _sort.SelectedIndex = Math.Max(0, Array.IndexOf(SortValues, _settings.WorkshopSort));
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
                .Concat(SortWorkshop(WorkshopMaps.For(SelectedMode)))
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
    }
}
