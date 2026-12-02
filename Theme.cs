using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>
    /// 화면 색. 앱 아이콘의 색(남색 바탕, 금 = T 쪽, 파랑 = CT 쪽)을 CS2 메뉴처럼 어두운 화면에 깐다(2026-10-24 디렉터 OK).
    /// 금은 「지금 할 것」(고른 모드, ▶)에만, 파랑은 「고른 것」(타일·왼쪽 탭·링크 버튼)에만 쓴다 — 섞으면 눈이 갈 곳을 잃는다.
    /// </summary>
    internal static class Theme
    {
        public static readonly Color Top = Color.FromArgb(19, 38, 58);        // 바탕 위 (#13263A)
        public static readonly Color Bottom = Color.FromArgb(11, 21, 32);     // 바탕 아래 (#0B1520)
        public static readonly Color Panel = Color.FromArgb(20, 39, 58);      // 칸·콤보 (#14273A)
        public static readonly Color Well = Color.FromArgb(14, 28, 42);       // 타일 칸 (#0E1C2A)
        public static readonly Color Note = Color.FromArgb(16, 34, 51);       // 안내 상자 (#102233)
        public static readonly Color Line = Color.FromArgb(31, 58, 84);       // 구분선 (#1F3A54)
        public static readonly Color Edge = Color.FromArgb(42, 69, 96);       // 칸 테두리 (#2A4560)

        public static readonly Color Text = Color.FromArgb(232, 238, 244);    // #E8EEF4
        public static readonly Color SubText = Color.FromArgb(147, 168, 189); // #93A8BD — 바탕에서 4.5:1 넘는다
        public static readonly Color Dim = Color.FromArgb(111, 135, 158);     // #6F879E — 꺼진 버튼 글자

        public static readonly Color Gold = Color.FromArgb(242, 178, 51);     // #F2B233 — 아이콘의 금
        public static readonly Color OnGold = Color.FromArgb(26, 18, 5);      // 금 위 글자
        public static readonly Color Blue = Color.FromArgb(91, 155, 213);     // #5B9BD5 — 아이콘의 파랑
        public static readonly Color BlueSoft = Color.FromArgb(142, 190, 232);
        public static readonly Color BlueFill = Color.FromArgb(30, 61, 92);   // 고른 왼쪽 탭 (#1E3D5C)
        public static readonly Color LinkFill = Color.FromArgb(23, 50, 75);   // 링크 버튼 (#17324B)
        public static readonly Color TabBack = Color.FromArgb(18, 36, 55);    // 모드 탭 바탕 (#122437)

        // 머리 오른쪽 상태 띠 — 꺼짐(회청) / 로그 없음(호박) / 서버 열림(초록). 「서버 없음」은 LinkFill·BlueSoft
        public static readonly Color BannerOffBack = Color.FromArgb(23, 41, 59);
        public static readonly Color BannerOffText = Color.FromArgb(180, 195, 210);
        public static readonly Color BannerNoLogBack = Color.FromArgb(58, 44, 12);
        public static readonly Color BannerNoLogText = Color.FromArgb(255, 211, 120);
        public static readonly Color BannerOpenBack = Color.FromArgb(19, 58, 38);
        public static readonly Color BannerOpenText = Color.FromArgb(169, 240, 191);

        // 그림 위에 까는 반투명 — 그림이 밝아도 글자·모양이 읽히게. 숫자가 클수록 진하다
        public static readonly Color ShadeClear = Color.FromArgb(0, Bottom);       // 타일 아래 그늘 — 시작(투명)
        public static readonly Color ShadeFade = Color.FromArgb(235, Bottom);      // 타일 아래 그늘 — 끝
        public static readonly Color ShadeNote = Color.FromArgb(200, Bottom);      // 타일 메모 띠
        public static readonly Color ShadeLabel = Color.FromArgb(170, Bottom);     // 그림 창 작은 그림 이름 띠
        public static readonly Color ShadeArrow = Color.FromArgb(150, Bottom);     // 그림 창 넘김 화살표 동그라미
        public static readonly Color StarIdle = Color.FromArgb(150, Text);         // 별 안 붙은 타일의 별 테두리
        public static readonly Color Veil = Color.FromArgb(110, 0, 0, 0);          // 그림 창 안 고른 작은 그림 가림

        private static readonly Dictionary<string, Font> Fonts = new Dictionary<string, Font>();

        /// <summary>
        /// 화면 글꼴. 같은 크기·굵기는 하나를 같이 쓴다 — 탭을 고를 때마다, 타일을 그릴 때마다 새 글꼴을 만들고
        /// 안 치워서 GDI 핸들이 쌓였다(2026-11-29 코드 점검). 크기는 0.25pt 단위로 맞춰 창을 끌어 키울 때
        /// 크기마다 새로 생기지 않게 한다. 글꼴 이름이 언어를 따라 바뀌니 이름도 열쇠에 넣는다. 화면 스레드에서만 부른다.
        /// </summary>
        public static Font UiFont(float size, FontStyle style = FontStyle.Regular)
        {
            float rounded = (float)Math.Round(size * 4) / 4;
            string key = Strings.UiFont + "|" + rounded + "|" + (int)style;
            Font font;
            if (!Fonts.TryGetValue(key, out font))
            {
                font = new Font(Strings.UiFont, rounded, style);
                Fonts[key] = font;
            }
            return font;
        }

        /// <summary>둥근 모서리 경로. 띠·버튼 모서리를 깎을 때 쓴다.</summary>
        public static GraphicsPath Rounded(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        /// <summary>
        /// 그림을 비율 지켜 칸을 꽉 채우는 자리(cover). 넘치는 쪽은 칸 밖으로 나가 잘린다 — 타일·작은 그림.
        /// 늘이면 맵이 찌그러져 보인다.
        /// </summary>
        public static Rectangle Cover(Size image, Rectangle area)
        {
            return Centered(image, area, Math.Max((float)area.Width / image.Width, (float)area.Height / image.Height));
        }

        /// <summary>그림을 비율 지켜 칸 안에 다 넣는 자리(contain). 미니맵 끝이 잘리면 안 된다.</summary>
        public static Rectangle Contain(Size image, Rectangle area)
        {
            return Centered(image, area, Math.Min((float)area.Width / image.Width, (float)area.Height / image.Height));
        }

        private static Rectangle Centered(Size image, Rectangle area, float scale)
        {
            int w = (int)(image.Width * scale), h = (int)(image.Height * scale);
            return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
        }

        /// <summary>
        /// 컨트롤 모서리를 둥글게 깎는다. 크기가 바뀌면 저절로 다시 깎는다 — 깎은 모양(Region)은 그 크기에 박혀서,
        /// 창을 키울 수 있게 한 1.4.3에서 타일·타일 칸·▶ 버튼이 만들 때 크기로 잘려 이름·별·글자가 사라졌다.
        /// </summary>
        public static void Round(Control control, int radius)
        {
            ApplyRound(control, radius);

            // 같은 컨트롤에 여러 번 불려도(스크롤 막대는 움직일 때마다) 크기 따라가기는 한 번만 건다
            object kept;
            if (Rounded_.TryGetValue(control, out kept)) { ((int[])kept)[0] = radius; return; }
            var holder = new[] { radius };
            Rounded_.Add(control, holder);
            control.SizeChanged += (s, e) => ApplyRound(control, holder[0]);
        }

        private static void ApplyRound(Control control, int radius)
        {
            if (control.Width <= 0 || control.Height <= 0) return;
            Region old = control.Region;
            using (GraphicsPath path = Rounded(new Rectangle(0, 0, control.Width, control.Height), radius))
                control.Region = new Region(path);
            if (old != null) old.Dispose();
        }

        // 컨트롤이 사라지면 같이 사라지게 약하게 잡는다(타일은 목록을 다시 채울 때마다 새로 만든다)
        private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> Rounded_ =
            new System.Runtime.CompilerServices.ConditionalWeakTable<Control, object>();

        /// <summary>
        /// 어두운 콤보. 항목 글자는 DrawItem으로 그려지지만 오른쪽 화살표 칸은 윈도우가 흰 상자로 그려서,
        /// 다 그린 뒤에 그 칸만 덮어 다시 그린다.
        /// </summary>
        internal sealed class DarkCombo : ComboBox
        {
            private const int WM_PAINT = 0x000F;

            protected override void WndProc(ref Message m)
            {
                base.WndProc(ref m);
                if (m.Msg != WM_PAINT) return;

                int w = SystemInformation.VerticalScrollBarWidth;
                var arrow = new Rectangle(Width - w - 1, 1, w, Height - 2);
                using (Graphics g = Graphics.FromHwnd(Handle))
                using (var back = new SolidBrush(Enabled ? Theme.Panel : Theme.Bottom))
                using (var edge = new Pen(Theme.Edge))
                using (var chevron = new Pen(Enabled ? Theme.SubText : Theme.Dim, 1.6f))
                {
                    g.FillRectangle(back, arrow);
                    g.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    int cx = arrow.X + arrow.Width / 2, cy = Height / 2;
                    g.DrawLines(chevron, new[] { new Point(cx - 4, cy - 2), new Point(cx, cy + 2), new Point(cx + 4, cy - 2) });
                }
            }
        }

        /// <summary>
        /// 어두운 메뉴. 메뉴의 BackColor만 바꾸면 윈도우 기본 그리기가 밝은 바탕을 덮어 칠해서
        /// 밝은 글자가 밝은 바탕 위에 놓였다 — 색 표를 통째로 어둡게 바꾼다.
        /// </summary>
        public static ToolStripRenderer MenuRenderer()
        {
            return new ToolStripProfessionalRenderer(new DarkMenuColors()) { RoundedEdges = false };
        }

        private sealed class DarkMenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Panel; } }
            public override Color MenuBorder { get { return Edge; } }
            public override Color MenuItemBorder { get { return Blue; } }
            public override Color MenuItemSelected { get { return BlueFill; } }
            public override Color MenuItemSelectedGradientBegin { get { return BlueFill; } }
            public override Color MenuItemSelectedGradientEnd { get { return BlueFill; } }
            public override Color ImageMarginGradientBegin { get { return Panel; } }
            public override Color ImageMarginGradientMiddle { get { return Panel; } }
            public override Color ImageMarginGradientEnd { get { return Panel; } }
            public override Color SeparatorDark { get { return Edge; } }
            public override Color SeparatorLight { get { return Panel; } }
            public override Color CheckBackground { get { return BlueFill; } }
            public override Color CheckSelectedBackground { get { return BlueFill; } }
            public override Color CheckPressedBackground { get { return BlueFill; } }
        }

        /// <summary>금 버튼 — 「지금 할 것」(▶·저장·새 버전 받기·고른 그림).</summary>
        public static void FlatGold(ButtonBase button) { Flat(button, Gold, Gold, OnGold); }

        /// <summary>보통 버튼 — 칸 바탕에 칸 테두리. 글자색만 다르게 줄 수 있다(덜 중요한 버튼은 SubText).</summary>
        public static void FlatPlain(ButtonBase button) { FlatPlain(button, Text); }
        public static void FlatPlain(ButtonBase button, Color fore) { Flat(button, Panel, Edge, fore); }

        /// <summary>납작한 버튼 — 바탕·테두리·글자색만 정한다.</summary>
        public static void Flat(ButtonBase button, Color back, Color border, Color fore)
        {
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = back;
            button.ForeColor = fore;
            button.FlatAppearance.BorderColor = border;
            button.FlatAppearance.BorderSize = 1;
            button.FlatAppearance.MouseOverBackColor = ControlPaint.Light(back, 0.15f);
            button.FlatAppearance.MouseDownBackColor = ControlPaint.Dark(back, 0.05f);
            button.UseVisualStyleBackColor = false;
        }
    }
}
