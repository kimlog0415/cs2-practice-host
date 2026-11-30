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
    /// 아래 줄은 작은 그림이다 — 「그림 1·2·3」 글자 버튼은 못생겼다(디렉터, 1.4.8을 켜 보고).
    /// 그림은 뒤에서 한 장씩 다 읽어 작은 그림을 채우고, 창을 닫으면 버린다(맵마다 수십 MB라 들고 있지 않는다).
    /// </summary>
    internal sealed class MapViewer : Form
    {
        /// <summary>처음 열 때 그림 칸 크기 — 720p 그림이 16:9라 그 비율로.</summary>
        private static readonly Size StageSize = new Size(960, 540);
        private static readonly Size SmallestWindow = new Size(480, 320);

        /// <summary>아래 줄의 작은 그림 — 16:9, 사이 간격, 줄 위아래 여백.</summary>
        private static readonly Size ChipSize = new Size(96, 54);
        private const int ChipGap = 8, StripPadding = 10;
        private static readonly int StripHeight = ChipSize.Height + StripPadding * 2;
        private const int HintWidth = 220;

        /// <summary>그림 양옆을 누르면 넘어간다. 그 폭(그림 칸 폭에 대한 비율).</summary>
        private const float FlipZone = 0.18f;

        private readonly GameMap _map;
        private readonly Stage _stage;
        private readonly FlowLayoutPanel _strip;
        private readonly Label _hint;
        private readonly ToolTip _tips = new ToolTip();
        private readonly List<Chip> _chips = new List<Chip>();

        /// <summary>그림마다 읽기 한 번. 다 읽은 것은 결과(못 읽었으면 null)를 들고 있다. 화면 스레드에서만 만진다.</summary>
        private readonly Dictionary<int, Task<Image>> _loads = new Dictionary<int, Task<Image>>();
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

            var bottom = new Panel { Dock = DockStyle.Bottom, Height = StripHeight, BackColor = Theme.Bottom };
            _strip = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill, WrapContents = false, AutoScroll = false,
                Padding = new Padding(StripPadding, StripPadding, 0, 0), BackColor = Theme.Bottom,
            };
            _hint = new Label
            {
                Dock = DockStyle.Right, Width = HintWidth, Text = Strings.PicturesHint, ForeColor = Theme.Dim,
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
                // 큰 그림은 칸을 꽉 채우고, 미니맵은 다 보이게 넣고 이름을 얹는다(그림 1·2는 이름이 없어도 그림이 말한다)
                var chip = new Chip(pictures[i].Label, pictures[i].IsRadar)
                {
                    Size = ChipSize, Margin = new Padding(0, 0, ChipGap, 0),
                };
                chip.Click += (s, ev) => ShowPicture(index);
                _tips.SetToolTip(chip, pictures[i].Label);
                _chips.Add(chip);
                _strip.Controls.Add(chip);
            }
            ShowPicture(0);

            // 나머지도 차례로 읽어 작은 그림을 채운다 — 한꺼번에 돌리면 큰 미니맵 여럿이 동시에 풀린다
            for (int i = 0; i < pictures.Count; i++)
            {
                Image image = await LoadAsync(i);
                if (IsDisposed) return;
                _chips[i].SetPicture(image);
            }
        }

        /// <summary>그 그림 읽기. 이미 읽었거나 읽는 중이면 그것을 돌려준다.</summary>
        private Task<Image> LoadAsync(int index)
        {
            Task<Image> load;
            if (!_loads.TryGetValue(index, out load))
            {
                MapPicture picture = _pictures[index];
                load = Task.Run(() => picture.Load());
                _loads[index] = load;
            }
            return load;
        }

        private async void ShowPicture(int index)
        {
            if (_pictures == null || index < 0 || index >= _pictures.Count) return;
            _current = index;
            for (int i = 0; i < _chips.Count; i++) _chips[i].Selected = i == index;
            _stage.Arrows = _pictures.Count > 1;
            _hint.Visible = _pictures.Count > 1;   // 한 장뿐이면 넘길 게 없다

            Task<Image> load = LoadAsync(index);
            if (!load.IsCompleted)
            {
                _stage.Picture = null;
                _stage.Message = Strings.PicturesLoading;
                _stage.Invalidate();
            }
            Image image = await load;
            if (IsDisposed || _current != index) return;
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
            // 읽는 중이던 것은 끝나는 대로 버린다
            foreach (Task<Image> load in _loads.Values)
                load.ContinueWith(t => { if (t.Result != null) t.Result.Dispose(); }, TaskScheduler.Default);
            _loads.Clear();
            _tips.Dispose();
            base.OnFormClosed(e);
        }

        /// <summary>그림을 비율 지켜 칸 안에 다 넣는 자리(contain). 미니맵 끝이 잘리면 안 된다.</summary>
        private static Rectangle Contain(Size image, Rectangle area)
        {
            float scale = Math.Min((float)area.Width / image.Width, (float)area.Height / image.Height);
            return Centered(image, area, scale);
        }

        /// <summary>그림을 비율 지켜 칸을 꽉 채우는 자리(cover). 넘치는 쪽은 칸 밖으로 나가 잘린다.</summary>
        private static Rectangle Cover(Size image, Rectangle area)
        {
            float scale = Math.Max((float)area.Width / image.Width, (float)area.Height / image.Height);
            return Centered(image, area, scale);
        }

        private static Rectangle Centered(Size image, Rectangle area, float scale)
        {
            int w = (int)(image.Width * scale), h = (int)(image.Height * scale);
            return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }

        /// <summary>그림 칸. 비율을 지켜 칸 안에 다 들어가게 그린다(타일과 달리 잘라 내지 않는다).</summary>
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
        }

        /// <summary>
        /// 아래 줄의 작은 그림 한 칸. 고른 칸은 금 테두리, 나머지는 살짝 어둡게(올리면 밝아진다).
        /// 큰 그림을 매번 줄여 그리면 느려서 받을 때 한 번 줄여 들고 있다.
        /// </summary>
        private sealed class Chip : Control
        {
            private const int Border = 2, Radius = 4, LabelHeight = 18;
            private static readonly Color Veil = Color.FromArgb(110, 0, 0, 0);

            private readonly bool _isRadar;
            private Bitmap _small;
            private bool _selected, _hover, _loaded;

            public Chip(string label, bool isRadar)
            {
                Text = label;
                _isRadar = isRadar;
                Cursor = Cursors.Hand;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                         ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            /// <summary>확인기가 읽는다 — 칸마다 어떤 그림인지.</summary>
            public string Label { get { return Text; } }
            public bool HasPicture { get { return _small != null; } }

            /// <summary>읽기가 끝났나(그림이 있든 못 읽었든).</summary>
            public bool Settled { get { return _loaded; } }

            public bool Selected
            {
                get { return _selected; }
                set { if (_selected == value) return; _selected = value; Invalidate(); }
            }

            /// <summary>읽은 그림을 받는다. 못 읽었으면 null — 이름만 보인다.</summary>
            public void SetPicture(Image image)
            {
                _loaded = true;
                if (image != null)
                {
                    // 화면 배율이 커도 흐리지 않게 두 배로 줄여 둔다
                    var small = new Bitmap(Width * 2, Height * 2);
                    var area = new Rectangle(Point.Empty, small.Size);
                    using (Graphics g = Graphics.FromImage(small))
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.Clear(_isRadar ? Theme.Well : Color.Black);
                        g.DrawImage(image, _isRadar ? Contain(image.Size, area) : Cover(image.Size, area));
                    }
                    if (_small != null) _small.Dispose();
                    _small = small;
                }
                Invalidate();
            }

            protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.Clear(Theme.Bottom);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                var box = new Rectangle(0, 0, Width - 1, Height - 1);

                using (GraphicsPath shape = Theme.Rounded(box, Radius))
                {
                    g.SetClip(shape);
                    using (var well = new SolidBrush(Theme.Well)) g.FillRectangle(well, box);
                    if (_small != null)
                    {
                        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                        g.DrawImage(_small, ClientRectangle);
                    }

                    // 이름 — 미니맵 칸, 아직 그림이 없는 칸, 못 읽은 칸에만
                    if (_isRadar || _small == null)
                    {
                        var band = new Rectangle(0, Height - LabelHeight, Width, LabelHeight);
                        Rectangle textArea = _small == null ? ClientRectangle : band;
                        if (_small != null)
                            using (var shade = new SolidBrush(Color.FromArgb(170, Theme.Bottom))) g.FillRectangle(shade, band);
                        TextRenderer.DrawText(g, _small == null && !_loaded ? "…" : ShortLabel(), Theme.UiFont(8), textArea,
                                              _selected ? Theme.Text : Theme.SubText,
                                              TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                              TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
                    }

                    if (!_selected && !_hover)
                        using (var veil = new SolidBrush(Veil)) g.FillRectangle(veil, box);
                    g.ResetClip();
                }

                using (GraphicsPath edge = Theme.Rounded(_selected ? Rectangle.Inflate(box, -Border / 2, -Border / 2) : box, Radius))
                using (var pen = new Pen(_selected ? Theme.Gold : _hover ? Theme.SubText : Theme.Edge, _selected ? Border : 1))
                    g.DrawPath(pen, edge);
            }

            /// <summary>칸 위 이름은 짧게 — 「미니맵 아래층」은 칸이 좁아 「아래층」만(전체 이름은 말풍선에).</summary>
            private string ShortLabel()
            {
                if (Text == Strings.PictureRadarUpper) return Strings.PictureFloorUpper;
                if (Text == Strings.PictureRadarLower) return Strings.PictureFloorLower;
                return Text;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && _small != null) { _small.Dispose(); _small = null; }
                base.Dispose(disposing);
            }
        }
    }
}
