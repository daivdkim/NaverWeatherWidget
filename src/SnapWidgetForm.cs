using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Web.WebView2.WinForms;

namespace NaverWeatherWidget
{
    public abstract class SnapWidgetForm : Form
    {
        protected const int WM_NCHITTEST = 0x0084;
        protected const int WM_NCLBUTTONDOWN = 0xA1;
        protected const int WM_WINDOWPOSCHANGING = 0x0046;
        protected const int WM_ENTERSIZEMOVE = 0x0231;
        protected const int WM_EXITSIZEMOVE = 0x0232;
        protected const int SWP_NOSIZE = 0x0001;
        protected const int SWP_NOMOVE = 0x0002;
        protected const int SNAP_DIST = 10;
        protected const int HTCAPTION = 2;
        protected const int HTLEFT = 10;
        protected const int HTRIGHT = 11;
        protected const int HTBOTTOM = 15;
        protected const int HTBOTTOMLEFT = 16;
        protected const int HTBOTTOMRIGHT = 17;
        protected const int WS_EX_TOOLWINDOW = 0x00000080;

        private static readonly string[] SIBLING_TITLES = new string[] { "GoogleCalendar WebView2", "NaverWeather WebView2" };

        [StructLayout(LayoutKind.Sequential)]
        protected struct MARGINS
        {
            public int Left, Right, Top, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        protected struct RECT
        {
            public int Left, Top, Right, Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        protected struct WINDOWPOS
        {
            public IntPtr hwnd;
            public IntPtr hwndInsertAfter;
            public int x;
            public int y;
            public int cx;
            public int cy;
            public int flags;
        }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern int GetWindowRgnBox(IntPtr hWnd, out RECT lprc);

        [DllImport("user32.dll")]
        protected static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        protected static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        [DllImport("dwmapi.dll")]
        protected static extern int DwmExtendFrameIntoClientArea(IntPtr hWnd, ref MARGINS pMarInset);

        protected int InsetX = 2;
        protected int InsetY = 9;
        protected float CornerRadius = 16f;
        protected Color CardFillColor = Color.White;
        protected Color CardBorderColor = Color.FromArgb(255, 229, 229, 229);
        protected Color WebBgColor = Color.White;

        protected Panel _webHost;
        protected WebView2 _webView;
        protected bool _webReady = false;
        protected bool _jsReady = false;

        private bool _inSizeMove = false;
        private bool _dragStartValid = false;
        private int _dragHitTest = 0;
        private Point _dragStartMouse;
        private Rectangle _dragStartBounds;
        private List<Rectangle> _snapSiblings = null;

        public bool AllowClose { get; set; }

        protected SnapWidgetForm()
        {
            this.FormBorderStyle = FormBorderStyle.None;
            this.StartPosition = FormStartPosition.Manual;
            this.ShowInTaskbar = false;
            this.BackColor = Color.Black;
            this.DoubleBuffered = true;

            this.Resize += OnBaseResize;
            this.Move += OnBaseMove;
            this.ResizeEnd += OnBaseResizeEnd;
            this.FormClosing += OnBaseFormClosing;
        }

        protected void InitWebViewControl()
        {
            _webView = new WebView2();
            _webView.DefaultBackgroundColor = WebBgColor;
            _webHost = new Panel();
            _webHost.BackColor = WebBgColor;
            _webHost.Controls.Add(_webView);
            this.Controls.Add(_webHost);
            LayoutWebView();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_TOOLWINDOW;
                return cp;
            }
        }

        protected void EnableDwmTransparency()
        {
            if (!this.IsHandleCreated) return;
            MARGINS m = new MARGINS { Left = -1, Right = -1, Top = -1, Bottom = -1 };
            DwmExtendFrameIntoClientArea(this.Handle, ref m);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            EnableDwmTransparency();
        }

        protected void LayoutWebView()
        {
            if (_webView == null || _webHost == null) return;
            int hostW = Math.Max(100, this.ClientSize.Width - InsetX * 2);
            int hostH = Math.Max(100, this.ClientSize.Height - InsetY * 2);
            _webHost.Bounds = new Rectangle(InsetX, InsetY, hostW, hostH);
            _webView.Bounds = new Rectangle(0, 0, hostW, hostH);
        }

        private void OnBaseResize(object sender, EventArgs e)
        {
            LayoutWebView();
            this.Invalidate();
            OnBoundsLiveChanged();
        }

        private void OnBaseMove(object sender, EventArgs e)
        {
            OnBoundsLiveChanged();
        }

        private void OnBaseResizeEnd(object sender, EventArgs e)
        {
            OnBoundsCommitted();
        }

        private void OnBaseFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!AllowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                this.Hide();
                OnHiddenByUser();
                return;
            }
            OnBoundsLiveChanged();
            OnWidgetShutdown();
        }

        protected virtual void OnBoundsLiveChanged() { }
        protected virtual void OnBoundsCommitted() { }
        protected virtual void OnHiddenByUser() { }
        protected virtual void OnWidgetShutdown() { }

        private List<Rectangle> GetSiblingRects()
        {
            List<Rectangle> list = new List<Rectangle>();
            IntPtr self = this.IsHandleCreated ? this.Handle : IntPtr.Zero;
            EnumWindows(delegate(IntPtr hWnd, IntPtr lParam)
            {
                if (hWnd == self || !IsWindowVisible(hWnd)) return true;
                StringBuilder sb = new StringBuilder(128);
                if (GetWindowText(hWnd, sb, 128) <= 0) return true;
                string title = sb.ToString();
                bool match = false;
                for (int i = 0; i < SIBLING_TITLES.Length; i++)
                {
                    if (title == SIBLING_TITLES[i]) { match = true; break; }
                }
                if (!match) return true;
                RECT wr;
                if (!GetWindowRect(hWnd, out wr)) return true;
                RECT rgn;
                int rgnType = GetWindowRgnBox(hWnd, out rgn);
                Rectangle rect;
                if (rgnType == 2 || rgnType == 3)
                {
                    rect = new Rectangle(wr.Left + rgn.Left, wr.Top + rgn.Top, rgn.Right - rgn.Left, rgn.Bottom - rgn.Top);
                }
                else
                {
                    rect = new Rectangle(wr.Left, wr.Top, wr.Right - wr.Left, wr.Bottom - wr.Top);
                }
                if (rect.Width > 0 && rect.Height > 0) list.Add(rect);
                return true;
            }, IntPtr.Zero);
            return list;
        }

        private static void TrySnap(int candidateDelta, ref int bestDelta, ref bool hasSnap)
        {
            int abs = Math.Abs(candidateDelta);
            if (abs < SNAP_DIST && (!hasSnap || abs < Math.Abs(bestDelta)))
            {
                bestDelta = candidateDelta;
                hasSnap = true;
            }
        }

        protected void BeginNativeDrag()
        {
            Point cur = Control.MousePosition;
            IntPtr lp = (IntPtr)(int)((cur.Y << 16) | (cur.X & 0xFFFF));
            _dragHitTest = HTCAPTION;
            _dragStartValid = true;
            _dragStartMouse = cur;
            _dragStartBounds = this.Bounds;
            _snapSiblings = GetSiblingRects();
            ReleaseCapture();
            SendMessage(this.Handle, WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, lp);
            _dragStartValid = false;
            _dragHitTest = 0;
            _snapSiblings = null;
        }

        protected void BeginNativeResize(string edge)
        {
            int ht = HTBOTTOM;
            if (edge == "left") ht = HTLEFT;
            else if (edge == "right") ht = HTRIGHT;
            else if (edge == "bl") ht = HTBOTTOMLEFT;
            else if (edge == "br") ht = HTBOTTOMRIGHT;
            Point cur = Control.MousePosition;
            IntPtr lp = (IntPtr)(int)((cur.Y << 16) | (cur.X & 0xFFFF));
            _dragHitTest = ht;
            _dragStartValid = true;
            _dragStartMouse = cur;
            _dragStartBounds = this.Bounds;
            _snapSiblings = GetSiblingRects();
            ReleaseCapture();
            SendMessage(this.Handle, WM_NCLBUTTONDOWN, (IntPtr)ht, lp);
            _dragStartValid = false;
            _dragHitTest = 0;
            _snapSiblings = null;
        }

        private void SnapWindowPos(ref WINDOWPOS wp)
        {
            bool moving = (_dragHitTest == HTCAPTION) && (wp.flags & SWP_NOMOVE) == 0;
            bool sizing = (_dragHitTest == HTLEFT || _dragHitTest == HTRIGHT || _dragHitTest == HTBOTTOM || _dragHitTest == HTBOTTOMLEFT || _dragHitTest == HTBOTTOMRIGHT) && (wp.flags & SWP_NOSIZE) == 0;
            bool bypass = (Control.ModifierKeys & (Keys.Control | Keys.Shift)) != 0;
            List<Rectangle> siblings = _snapSiblings ?? GetSiblingRects();

            if (moving)
            {
                if (_dragStartValid)
                {
                    Point cur = Control.MousePosition;
                    wp.x = _dragStartBounds.Left + (cur.X - _dragStartMouse.X);
                    wp.y = _dragStartBounds.Top + (cur.Y - _dragStartMouse.Y);
                }
                if (bypass) return;

                int cx = _dragStartValid ? _dragStartBounds.Width : this.Width;
                int cy = _dragStartValid ? _dragStartBounds.Height : this.Height;
                Rectangle wa = Screen.FromRectangle(new Rectangle(wp.x, wp.y, Math.Max(1, cx), Math.Max(1, cy))).WorkingArea;

                int bestDx = 0;
                bool hasX = false;
                TrySnap(wa.Left - wp.x, ref bestDx, ref hasX);
                TrySnap(wa.Right - (wp.x + cx), ref bestDx, ref hasX);
                for (int i = 0; i < siblings.Count; i++)
                {
                    Rectangle o = siblings[i];
                    if (wp.y < o.Bottom && wp.y + cy > o.Top)
                    {
                        TrySnap(o.Right - wp.x, ref bestDx, ref hasX);
                        TrySnap(o.Left - (wp.x + cx), ref bestDx, ref hasX);
                    }
                    if (wp.y <= o.Bottom && wp.y + cy >= o.Top)
                    {
                        TrySnap(o.Left - wp.x, ref bestDx, ref hasX);
                        TrySnap(o.Right - (wp.x + cx), ref bestDx, ref hasX);
                    }
                }
                if (hasX) wp.x += bestDx;

                int bestDy = 0;
                bool hasY = false;
                TrySnap(wa.Top - wp.y, ref bestDy, ref hasY);
                TrySnap(wa.Bottom - (wp.y + cy), ref bestDy, ref hasY);
                for (int i = 0; i < siblings.Count; i++)
                {
                    Rectangle o = siblings[i];
                    if (wp.x < o.Right && wp.x + cx > o.Left)
                    {
                        TrySnap(o.Bottom - wp.y, ref bestDy, ref hasY);
                        TrySnap(o.Top - (wp.y + cy), ref bestDy, ref hasY);
                    }
                    if (wp.x <= o.Right && wp.x + cx >= o.Left)
                    {
                        TrySnap(o.Top - wp.y, ref bestDy, ref hasY);
                        TrySnap(o.Bottom - (wp.y + cy), ref bestDy, ref hasY);
                    }
                }
                if (hasY) wp.y += bestDy;

                if (hasY && !hasX)
                {
                    int alignDx = 0;
                    bool hasAlignX = false;
                    for (int i = 0; i < siblings.Count; i++)
                    {
                        Rectangle o = siblings[i];
                        if (wp.y == o.Bottom || wp.y + cy == o.Top)
                        {
                            TrySnap(o.Left - wp.x, ref alignDx, ref hasAlignX);
                            TrySnap(o.Right - (wp.x + cx), ref alignDx, ref hasAlignX);
                        }
                    }
                    if (hasAlignX) wp.x += alignDx;
                }
            }
            else if (sizing)
            {
                int minW = this.MinimumSize.Width;
                int minH = this.MinimumSize.Height;
                bool sizeLeft = (_dragHitTest == HTLEFT || _dragHitTest == HTBOTTOMLEFT);
                bool sizeRight = (_dragHitTest == HTRIGHT || _dragHitTest == HTBOTTOMRIGHT);
                bool sizeBottom = (_dragHitTest == HTBOTTOM || _dragHitTest == HTBOTTOMLEFT || _dragHitTest == HTBOTTOMRIGHT);

                if (_dragStartValid)
                {
                    Point cur = Control.MousePosition;
                    if (sizeLeft)
                    {
                        int fixedRight = _dragStartBounds.Right;
                        int newW = Math.Max(minW, _dragStartBounds.Width - (cur.X - _dragStartMouse.X));
                        wp.x = fixedRight - newW;
                        wp.cx = newW;
                    }
                    if (sizeRight)
                    {
                        wp.cx = Math.Max(minW, _dragStartBounds.Width + (cur.X - _dragStartMouse.X));
                    }
                    if (sizeBottom)
                    {
                        wp.cy = Math.Max(minH, _dragStartBounds.Height + (cur.Y - _dragStartMouse.Y));
                    }
                }
                if (bypass) return;

                int right = wp.x + wp.cx;
                int bottom = wp.y + wp.cy;
                Rectangle wa = Screen.FromRectangle(new Rectangle(wp.x, wp.y, Math.Max(1, wp.cx), Math.Max(1, wp.cy))).WorkingArea;

                if (sizeLeft)
                {
                    int dx = 0;
                    bool hasX = false;
                    TrySnap(wa.Left - wp.x, ref dx, ref hasX);
                    for (int i = 0; i < siblings.Count; i++)
                    {
                        Rectangle o = siblings[i];
                        if (wp.y < o.Bottom && bottom > o.Top) TrySnap(o.Right - wp.x, ref dx, ref hasX);
                        if (wp.y <= o.Bottom && bottom >= o.Top) TrySnap(o.Left - wp.x, ref dx, ref hasX);
                    }
                    if (hasX && wp.cx - dx >= minW)
                    {
                        wp.x += dx;
                        wp.cx -= dx;
                    }
                }

                if (sizeRight)
                {
                    int dx = 0;
                    bool hasX = false;
                    TrySnap(wa.Right - right, ref dx, ref hasX);
                    for (int i = 0; i < siblings.Count; i++)
                    {
                        Rectangle o = siblings[i];
                        if (wp.y < o.Bottom && bottom > o.Top) TrySnap(o.Left - right, ref dx, ref hasX);
                        if (wp.y <= o.Bottom && bottom >= o.Top) TrySnap(o.Right - right, ref dx, ref hasX);
                    }
                    if (hasX && wp.cx + dx >= minW) wp.cx += dx;
                }

                if (sizeBottom)
                {
                    int dy = 0;
                    bool hasY = false;
                    int newRight = wp.x + wp.cx;
                    TrySnap(wa.Bottom - bottom, ref dy, ref hasY);
                    for (int i = 0; i < siblings.Count; i++)
                    {
                        Rectangle o = siblings[i];
                        if (wp.x < o.Right && newRight > o.Left) TrySnap(o.Top - bottom, ref dy, ref hasY);
                        if (wp.x <= o.Right && newRight >= o.Left) TrySnap(o.Bottom - bottom, ref dy, ref hasY);
                    }
                    if (hasY && wp.cy + dy >= minH) wp.cy += dy;
                }
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_NCLBUTTONDOWN)
            {
                _dragHitTest = m.WParam.ToInt32();
                _dragStartValid = true;
                _dragStartMouse = Control.MousePosition;
                _dragStartBounds = this.Bounds;
                _snapSiblings = GetSiblingRects();
            }
            if (m.Msg == WM_ENTERSIZEMOVE)
            {
                _inSizeMove = true;
                if (!_dragStartValid)
                {
                    _dragStartValid = (_dragHitTest != 0) || ((Control.MouseButtons & MouseButtons.Left) != 0);
                    _dragStartMouse = Control.MousePosition;
                    _dragStartBounds = this.Bounds;
                    _snapSiblings = GetSiblingRects();
                }
                base.WndProc(ref m);
                return;
            }
            if (m.Msg == WM_EXITSIZEMOVE)
            {
                _inSizeMove = false;
                _dragStartValid = false;
                _dragHitTest = 0;
                _snapSiblings = null;
                base.WndProc(ref m);
                return;
            }
            if (m.Msg == WM_WINDOWPOSCHANGING && _inSizeMove && m.LParam != IntPtr.Zero)
            {
                WINDOWPOS wp = (WINDOWPOS)Marshal.PtrToStructure(m.LParam, typeof(WINDOWPOS));
                SnapWindowPos(ref wp);
                Marshal.StructureToPtr(wp, m.LParam, true);
                base.WndProc(ref m);
                return;
            }
            if (m.Msg == WM_NCHITTEST)
            {
                base.WndProc(ref m);
                int lp = m.LParam.ToInt32();
                int sx = (short)(lp & 0xFFFF);
                int sy = (short)((lp >> 16) & 0xFFFF);
                Point pt = this.PointToClient(new Point(sx, sy));
                if (pt.X <= 14 && pt.Y >= this.ClientSize.Height - 14)
                {
                    m.Result = (IntPtr)HTBOTTOMLEFT;
                    return;
                }
                if (pt.X >= this.ClientSize.Width - 14 && pt.Y >= this.ClientSize.Height - 14)
                {
                    m.Result = (IntPtr)HTBOTTOMRIGHT;
                    return;
                }
                if (pt.Y >= this.ClientSize.Height - 10)
                {
                    m.Result = (IntPtr)HTBOTTOM;
                    return;
                }
                if (pt.X <= 6)
                {
                    m.Result = (IntPtr)HTLEFT;
                    return;
                }
                if (pt.X >= this.ClientSize.Width - 6)
                {
                    m.Result = (IntPtr)HTRIGHT;
                    return;
                }
                if (InsetY > 0 && pt.Y <= InsetY)
                {
                    m.Result = (IntPtr)HTCAPTION;
                    return;
                }
                return;
            }
            base.WndProc(ref m);
        }

        private static GraphicsPath CreateRoundedRectPath(float x, float y, float w, float h, float r)
        {
            GraphicsPath path = new GraphicsPath();
            float d = r * 2f;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.CompositingMode = CompositingMode.SourceCopy;
            e.Graphics.Clear(Color.FromArgb(0, 0, 0, 0));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.CompositingMode = CompositingMode.SourceCopy;
            g.Clear(Color.FromArgb(0, 0, 0, 0));

            g.CompositingMode = CompositingMode.SourceOver;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float w = this.ClientSize.Width - 1f;
            float h = this.ClientSize.Height - 1f;
            if (w <= 4f || h <= 4f) return;

            using (GraphicsPath path = CreateRoundedRectPath(0.5f, 0.5f, w, h, CornerRadius))
            using (SolidBrush fill = new SolidBrush(CardFillColor))
            using (Pen border = new Pen(CardBorderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }
        }
    }
}
