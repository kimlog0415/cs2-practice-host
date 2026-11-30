using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>
    /// 맵 그림 보기 창 — 큰 그림 여러 장과 미니맵을 넘겨 본다(2026-11-30 디렉터: 「지난번 그 맵」을 타일 그림
    /// 한 장으로는 못 알아본다). 타일을 두 번 누르거나 오른쪽 클릭 메뉴의 「그림 크게 보기」로 연다.
    /// 그림은 처음 볼 때 뒤에서 읽고, 창을 닫으면 버린다(맵마다 수 MB라 들고 있지 않는다).
    /// </summary>
    internal sealed class MapViewer : Form
    {
        /// <summary>처음 열 때 그림 칸 크기 — 720p 그림이 16:9라 그 비율로.</summary>
        private static readonly Size StageSize = new Size(960, 540);
        private static readonly Size SmallestWindow = new Size(480, 320);

        private const int StripHeight = 52;
        private const int HintWidth = 220;
        private const int ButtonHeight = 30, ButtonMinWidth = 70, ButtonGap = 6;

        /// <summary>그림 양옆을 누르면 넘어간다. 그 폭(그림 칸 폭에 대한 비율).</summary>
        private const float FlipZone = 0.18f;

        private readonly GameMap _map;
        private readonly Stage _stage;
        private readonly FlowLayoutPanel _strip;
        private readonly Label _hint;
        private readonly List<Button> _buttons = new List<Button>();
        private readonly Dictionary<int, Image> _loaded = new Dictionary<int, Image>();
        private readonly HashSet<int> _failed = new HashSet<int>();
        private List<MapPicture> _pictures;
        private int _current = -1;

        public MapViewer(GameMap map, string label)
        {
            _map = map;
            Text = Strings.PicturesTitle(label);
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            BackColor = Theme.Bottom;
            ForeColor = Theme.Text;
            Font = Theme.UiFont(9.5f);
            ClientSize = new Size(StageSize.Width, StageSize.Height + StripHeight);
            MinimumSize = SmallestWindow;
            KeyPreview = true;

            _stage = new Stage { Dock = DockStyle.Fill };
            _stage.MouseClick += OnStageClick;
            _stage.MouseMove += (s, e) => _stage.Cursor = ZoneAt(e.X) != 0 ? Cursors.Hand : Cursors.Default;

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = StripHeight, BackColor = Theme.Panel };
            _strip = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, AutoScroll = false,
                Padding = new Padding(10, 10, 0, 0), BackColor = Theme.Panel,
            };
            _hint = new Label
            {
                Dock = DockStyle.Right, Width = HintWidth, Text = Strings.PicturesHint, ForeColor = Theme.SubText,
                TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, 0, 12, 0),
            };
            bottom.Controls.Add(_strip);
            bottom.Controls.Add(_hint);

            Controls.Add(_stage);
            Controls.Add(bottom);
            _stage.Message = Strings.PicturesLoading;
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            GameMap map = _map;
            List<MapPicture> pictures = await Task.Run(() => MapPictures.Of(map));
            if (IsDisposed) return;
            _pictures = pictures;
            if (pictures.Count == 0) { _stage.Message = Strings.PicturesNone; _stage.Invalidate(); return; }

            for (int i = 0; i < pictures.Count; i++)
            {
                int index = i;
                var button = new Button
                {
                    Text = pictures[i].Label, AutoSize = true, Height = ButtonHeight, Margin = new Padding(0, 0, ButtonGap, 0),
                    MinimumSize = new Size(ButtonMinWidth, ButtonHeight), TabStop = false,
                };
                button.Click += (s, ev) => ShowPicture(index);
                _buttons.Add(button);
                _strip.Controls.Add(button);
            }
            ShowPicture(0);
        }

        private async void ShowPicture(int index)
        {
            if (_pictures == null || index < 0 || index >= _pictures.Count) return;
            _current = index;
            for (int i = 0; i < _buttons.Count; i++)
            {
                if (i == index) Theme.FlatGold(_buttons[i]);
                else Theme.FlatPlain(_buttons[i]);
            }
            _stage.Arrows = _pictures.Count > 1;
            _hint.Visible = _pictures.Count > 1;   // 한 장뿐이면 넘길 게 없다

            Image image;
            if (_loaded.TryGetValue(index, out image) || _failed.Contains(index))
            {
                ShowLoaded(index);
                return;
            }

            _stage.Picture = null;
            _stage.Message = Strings.PicturesLoading;
            _stage.Invalidate();
            MapPicture picture = _pictures[index];
            image = await Task.Run(() => picture.Load());
            if (IsDisposed) { if (image != null) image.Dispose(); return; }
            if (_loaded.ContainsKey(index)) { if (image != null) image.Dispose(); }   // 그사이 다시 눌러 두 번 읽었다
            else if (image == null) _failed.Add(index);
            else _loaded[index] = image;
            if (_current == index) ShowLoaded(index);
        }

        private void ShowLoaded(int index)
        {
            Image image;
            _loaded.TryGetValue(index, out image);
            _stage.Picture = image;
            _stage.Fill = _pictures[index].IsRadar ? Theme.Bottom : Color.Black;
            _stage.Message = image == null ? Strings.PictureFailed : null;
            _stage.Invalidate();
        }

        private void Flip(int step)
        {
            if (_pictures == null || _pictures.Count < 2) return;
            ShowPicture((_current + step + _pictures.Count) % _pictures.Count);
        }

        /// <summary>-1이면 왼쪽 넘김 자리, 1이면 오른쪽, 0이면 가운데.</summary>
        private int ZoneAt(int x)
        {
            if (_pictures == null || _pictures.Count < 2) return 0;
            int zone = (int)(_stage.Width * FlipZone);
            return x < zone ? -1 : x > _stage.Width - zone ? 1 : 0;
        }

        private void OnStageClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            int zone = ZoneAt(e.X);
            if (zone != 0) Flip(zone);
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.Left: Flip(-1); return true;
                case Keys.Right: Flip(1); return true;
                case Keys.Escape: Close(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            foreach (Image image in _loaded.Values) image.Dispose();
            _loaded.Clear();
            base.OnFormClosed(e);
        }

        /// <summary>그림 칸. 비율을 지켜 칸 안에 다 들어가게 그린다(타일과 달리 잘라 내지 않는다 — 미니맵 끝이 잘리면 안 된다).</summary>
        private sealed class Stage : Control
        {
            public Image Picture;
            public string Message;
            public bool Arrows;
            public Color Fill = Color.Black;

            // 넘김 화살표 — 가장자리에서 떨어진 거리, 동그라미 반지름, 꺾쇠 반 폭·반 높이
            private const int ArrowInset = 28, ArrowRadius = 18, ChevronHalfWidth = 5, ChevronHalfHeight = 9;

            public Stage()
            {
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                using (var back = new SolidBrush(Fill)) g.FillRectangle(back, ClientRectangle);

                if (Picture != null)
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(Picture, Contain(Picture.Size, ClientRectangle));
                }
                if (Message != null)
                    TextRenderer.DrawText(g, Message, Theme.UiFont(11), ClientRectangle, Theme.SubText,
                                          TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak);
                if (Arrows)
                {
                    DrawArrow(g, new Point(ArrowInset, Height / 2), -1);
                    DrawArrow(g, new Point(Width - ArrowInset, Height / 2), 1);
                }
            }

            /// <summary>넘김 화살표. 그림이 밝아도 보이게 어두운 동그라미 위에.</summary>
            private static void DrawArrow(Graphics g, Point center, int direction)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                const int R = ArrowRadius;
                using (var back = new SolidBrush(Color.FromArgb(150, Theme.Bottom)))
                    g.FillEllipse(back, center.X - R, center.Y - R, R * 2, R * 2);
                using (var pen = new Pen(Theme.Text, 2.5f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                {
                    int dx = ChevronHalfWidth * direction, dy = ChevronHalfHeight;
                    g.DrawLines(pen, new[]
                    {
                        new Point(center.X - dx, center.Y - dy), new Point(center.X + dx, center.Y), new Point(center.X - dx, center.Y + dy),
                    });
                }
            }

            private static Rectangle Contain(Size image, Rectangle area)
            {
                float scale = Math.Min((float)area.Width / image.Width, (float)area.Height / image.Height);
                int w = (int)(image.Width * scale), h = (int)(image.Height * scale);
                return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
            }
        }
    }
}
