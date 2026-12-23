using System;
using System.Drawing;
using System.Windows.Forms;

namespace AiDeck
{
    class Dialog : Form
    {
        readonly TableLayoutPanel table = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(18, 14, 18, 14), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        readonly Label error = new Label { AutoSize = true, Margin = new Padding(0, 4, 0, 4) };
        public Func<string> Check;
        public Dialog(string title, Icon icon)
        {
            Text = L.T(title); Icon = icon; Font = new Font(Theme.FontName, 9.5f); AutoScaleMode = AutoScaleMode.Font;
            FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; ShowInTaskbar = false; StartPosition = FormStartPosition.CenterParent;
            TopMost = true; BackColor = Theme.Card; ForeColor = Theme.Text; AutoSize = true; AutoSizeMode = AutoSizeMode.GrowAndShrink;
            error.ForeColor = Theme.C(Theme.Dark ? "#FF8E8E" : "#C0392B");
            Controls.Add(table);
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Native.ThemeTitleBar(Handle, Theme.Dark, Theme.Card); }
        public TextBox Field(string label, string value, int width = 330)
        { var t = new TextBox { Text = value, Width = width, BackColor = Theme.Back, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 6, 0, 6) }; Row(label, t); return t; }
        public NumericUpDown Number(string label, int min, int max, int value)
        { var t = new NumericUpDown { Minimum = min, Maximum = max, Value = value, Width = 70, BackColor = Theme.Back, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 6, 0, 6) }; Row(label, t); return t; }
        void Row(string label, Control c)
        { int r = table.RowCount++; table.Controls.Add(new Label { Text = L.T(label), AutoSize = true, Anchor = AnchorStyles.Left, ForeColor = Theme.Dim, Margin = new Padding(0, 9, 12, 6) }, 0, r); table.Controls.Add(c, 1, r); }
        public void Note(string s) { int r = table.RowCount++; var l = new Label { Text = L.T(s), AutoSize = true, MaximumSize = new Size(420, 0), ForeColor = Theme.Dim, Margin = new Padding(0, 4, 0, 6) }; table.Controls.Add(l, 0, r); table.SetColumnSpan(l, 2); }
        static Button Btn(string s, Color back, Color fore, DialogResult r)
        { var b = new Button { Text = L.T(s), AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = back, ForeColor = fore, DialogResult = r, Padding = new Padding(12, 3, 12, 3), Margin = new Padding(8, 8, 0, 0) }; b.FlatAppearance.BorderSize = 0; return b; }
        public bool Ask(IWin32Window owner, string ok)
        {
            int r = table.RowCount++; table.Controls.Add(error, 0, r); table.SetColumnSpan(error, 2);
            var bar = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Anchor = AnchorStyles.Right, Margin = new Padding(0) };
            var yes = Btn(ok, Theme.Accent, Theme.Dark ? Color.FromArgb(16, 17, 22) : Color.White, DialogResult.OK); var no = Btn("取消", Theme.Hover, Theme.Text, DialogResult.Cancel);
            bar.Controls.Add(yes); bar.Controls.Add(no); r = table.RowCount++; table.Controls.Add(bar, 0, r); table.SetColumnSpan(bar, 2);
            AcceptButton = yes; CancelButton = no;
            FormClosing += (s, e) => { if (DialogResult != DialogResult.OK || Check == null) return; var m = Check(); if (m != null) { error.Text = L.T(m); e.Cancel = true; } };
            return ShowDialog(owner) == DialogResult.OK;
        }
    }

    /// <summary>Small message at the bottom of the canvas with an optional button. Never takes the focus.</summary>
    class Toast : Form
    {
        readonly Timer timer = new Timer(); Action act; string text = "", button = ""; Rectangle hit; readonly Func<Rectangle> area;
        public Toast(Func<Rectangle> area) { this.area = area; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; TopMost = true; DoubleBuffered = true; Font = new Font(Theme.FontName, 9.5f); timer.Tick += (s, e) => { timer.Stop(); Hide(); }; }
        protected override bool ShowWithoutActivation => true;
        protected override CreateParams CreateParams { get { var c = base.CreateParams; c.ExStyle |= 0x08000000 | 0x80; return c; } }
        public void Say(string text, string button = "", Action act = null, int ms = 5000)
        {
            text = L.T(text); button = L.T(button); this.text = text; this.button = button; this.act = act;
            float k = DeviceDpi / 96f; int H = (int)(40 * k), pad = (int)(16 * k);
            int a = TextRenderer.MeasureText(text, Font).Width, b = button == "" ? 0 : TextRenderer.MeasureText(button, Font).Width + pad;
            var r = area(); int w = Math.Min(r.Width, a + b + pad * 2);
            Bounds = new Rectangle(r.X + (r.Width - w) / 2, r.Bottom - H - pad, w, H);
            hit = new Rectangle(w - b - pad / 2, 0, b + pad / 2, H);
            using (var p = Theme.Round(new Rectangle(0, 0, w, H), H / 2)) { var old = Region; Region = new Region(p); old?.Dispose(); }
            if (!Visible) Show(); Invalidate(); timer.Stop(); timer.Interval = ms; timer.Start();
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Dark ? Theme.Text : Theme.C("#22252D")); var c = Theme.Dark ? Theme.C("#15161A") : Color.White; int pad = (int)(16 * DeviceDpi / 96f);
            TextRenderer.DrawText(e.Graphics, text, Font, new Rectangle(pad, 0, (button == "" ? Width : hit.X) - pad, Height), c, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (button != "") TextRenderer.DrawText(e.Graphics, button, Font, hit, Theme.C(Theme.Dark ? "#4B5CE0" : "#A9B4FF"), TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter);
        }
        protected override void OnMouseMove(MouseEventArgs e) { Cursor = button != "" && hit.Contains(e.Location) ? Cursors.Hand : Cursors.Default; }
        protected override void OnMouseClick(MouseEventArgs e) { bool go = button != "" && hit.Contains(e.Location); timer.Stop(); Hide(); if (go) act?.Invoke(); }
    }
}
