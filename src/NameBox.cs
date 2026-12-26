using System;
using System.Drawing;
using System.Windows.Forms;

namespace AiDeck
{
    /// <summary>
    /// The name of a window, being changed right in its title bar. Enter or a click anywhere else keeps the new name,
    /// Esc puts the old one back, and an empty name is never kept.
    /// </summary>
    class NameBox : TextBox, IMessageFilter
    {
        readonly string old; readonly Action<string> done; bool over;
        public NameBox(string name, Font font, Action<string> done)
        {
            old = name; this.done = done; Font = font; BorderStyle = BorderStyle.None; BackColor = Theme.Card; ForeColor = Theme.Text; MaxLength = 60; Text = name; Application.AddMessageFilter(this);
        }
        /// <summary>What the name will be: the new text without blanks around it, or the old name.</summary>
        public static string Result(string old, string text, bool keep) { var s = (text ?? "").Trim(); return keep && s != "" ? s : old; }
        public void Finish(bool keep)
        {
            if (over) return; over = true; Application.RemoveMessageFilter(this); done(Result(old, Text, keep));
        }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Finish(true); }
        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == Keys.Enter) { Finish(true); return true; }
            if (k == Keys.Escape) { Finish(false); return true; }
            return base.ProcessCmdKey(ref m, k);
        }
        /// <summary>Title bars and buttons don't take the focus, so a click on them has to be noticed here.</summary>
        public bool PreFilterMessage(ref Message m)
        {
            if ((m.Msg == 0x201 || m.Msg == 0x204 || m.Msg == 0x207 || m.Msg == 0xA1 || m.Msg == 0xA4) && IsHandleCreated && m.HWnd != Handle) Finish(true); return false;
        }
        protected override void Dispose(bool all) { if (!over) { over = true; Application.RemoveMessageFilter(this); } base.Dispose(all); }
    }
}
