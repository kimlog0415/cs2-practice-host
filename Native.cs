using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace CS2PracticeHost
{
    /// <summary>
    /// WinForms가 안 열어 주는 윈도우 메시지 몇 개를 한곳에 모은다. 화면 스레드에서만 부른다.
    /// </summary>
    internal static class Native
    {
        private const int WM_SETREDRAW = 0x000B;
        private const int EM_SETCUEBANNER = 0x1501;
        private const uint RDW_INVALIDATE = 0x0001, RDW_ERASE = 0x0004, RDW_ALLCHILDREN = 0x0080,
                           RDW_UPDATENOW = 0x0100, RDW_FRAME = 0x0400;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, string lParam);

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect { public int Left, Top, Right, Bottom; }

        [DllImport("user32.dll")]
        private static extern bool GetClientRect(IntPtr hWnd, out Rect rect);

        /// <summary>창이 지금 작업 표시줄로 내려가 있나. Form.WindowState는 바뀌는 도중에 옛 값을 줄 때가 있어 창에 직접 묻는다.</summary>
        public static bool IsMinimized(Control control)
        {
            return control.IsHandleCreated && IsIconic(control.Handle);
        }

        /// <summary>
        /// 최소화돼 있거나, 되살아나는 도중이라 창 안쪽이 아직 0×0인가. 되살릴 때 윈도우는 창을 0×0으로 한 번 놓았다가
        /// 제 크기로 편다(그 사이엔 IsIconic도 이미 false다). WinForms의 ClientSize는 들고 있는 값이라 창에 직접 묻는다.
        /// </summary>
        public static bool HasNoRoom(Control control)
        {
            if (!control.IsHandleCreated) return false;
            if (IsIconic(control.Handle)) return true;
            return GetClientRect(control.Handle, out Rect r) && (r.Right - r.Left <= 0 || r.Bottom - r.Top <= 0);
        }

        [DllImport("user32.dll")]
        private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, uint flags);

        /// <summary>그리기를 잠깐 멈추거나 다시 켠다. 다시 켠 뒤에는 직접 다시 그려야 한다.</summary>
        public static void SetRedraw(Control control, bool on)
        {
            if (!control.IsHandleCreated) return;
            SendMessage(control.Handle, WM_SETREDRAW, (IntPtr)(on ? 1 : 0), IntPtr.Zero);
        }

        /// <summary>창 틀·안쪽 컨트롤까지 전부 지금 다시 그린다.</summary>
        public static void RedrawAll(Control control)
        {
            if (!control.IsHandleCreated) return;
            RedrawWindow(control.Handle, IntPtr.Zero, IntPtr.Zero,
                         RDW_INVALIDATE | RDW_ERASE | RDW_FRAME | RDW_ALLCHILDREN | RDW_UPDATENOW);
        }

        /// <summary>빈 입력 칸에 흐린 안내 글(EM_SETCUEBANNER). 핸들이 있어야 한다.</summary>
        public static void SetCue(TextBox box, string cue)
        {
            SendMessage(box.Handle, EM_SETCUEBANNER, (IntPtr)1, cue);
        }
    }
}
