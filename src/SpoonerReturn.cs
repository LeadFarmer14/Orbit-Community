using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

partial class Orbit {
    SpoonerReturnWindow spoonerReturn;

    void ShowSpoonerReturn(Process started) {
        SpoonerReturnWindow next = null;
        try {
            if (spoonerReturn != null) spoonerReturn.Close();
            next = new SpoonerReturnWindow(this, started);
            spoonerReturn = next;
            next.Disposed += (s,e) => { if (spoonerReturn == next) spoonerReturn = null; };
            next.Show(this);
            next.WatchCompanion();
        } catch {
            if (next != null) next.Dispose();
            else started.Dispose();
            MessageBox.Show(this, "Spooner Systems opened, but the return button could not be shown. Use Alt+Tab to switch back to Orbit.",
                SpoonerAction, MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    static Rectangle SpoonerReturnBounds(Rectangle area, Size desired) {
        int width = Math.Min(desired.Width, Math.Max(1, area.Width - 16));
        int height = Math.Min(desired.Height, Math.Max(1, area.Height - 16));
        return new Rectangle(area.Left + (area.Width - width) / 2,
            area.Bottom - height - Math.Min(8, Math.Max(0, area.Height - height)), width, height);
    }

    // This is an ordinary Orbit window, not an overlay injected into the companion.
    sealed class SpoonerReturnWindow : Form {
        readonly Orbit orbit;
        Process companion;
        readonly Font buttonFont;

        public SpoonerReturnWindow(Orbit owner, Process started) {
            orbit = owner;
            companion = started;
            Text = "Orbit Community companion controls";
            AccessibleName = Text;
            StartPosition = FormStartPosition.Manual;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = owner.gold;
            float scale;
            using (var dc = owner.CreateGraphics()) scale = dc.DpiX / 96f;
            int inset = Math.Max(1, (int)Math.Round(scale));
            Padding = new Padding(inset);
            Bounds = SpoonerReturnBounds(Screen.FromControl(owner).WorkingArea,
                new Size((int)Math.Round(242 * scale), (int)Math.Round(50 * scale)));
            buttonFont = new Font("Segoe UI", 10f, FontStyle.Bold);

            var back = new Button {
                Name = "SpoonerReturnButton",
                Text = "‹  Return to ORBIT",
                AccessibleName = "Return to Orbit",
                AccessibleDescription = "Switches to Orbit without closing Spooner Systems.",
                Dock = DockStyle.Fill,
                Font = buttonFont,
                BackColor = owner.panel,
                ForeColor = owner.gold,
                UseVisualStyleBackColor = false,
                FlatStyle = FlatStyle.Flat,
                TabIndex = 0
            };
            back.FlatAppearance.BorderSize = 0;
            back.Click += (s,e) => {
                Close();
                if (orbit.IsDisposed) return;
                if (!orbit.Visible) orbit.Show();
                if (orbit.WindowState == FormWindowState.Minimized) orbit.WindowState = FormWindowState.Normal;
                orbit.Activate();
            };
            var dismiss = new Button {
                Name = "SpoonerDismissButton",
                Text = "×",
                AccessibleName = "Dismiss the return button",
                Dock = DockStyle.Right,
                Width = Math.Min((int)Math.Round(44 * scale), Math.Max(1, ClientSize.Width / 3)),
                Font = buttonFont,
                BackColor = owner.panel,
                ForeColor = owner.ink,
                UseVisualStyleBackColor = false,
                FlatStyle = FlatStyle.Flat,
                TabIndex = 1
            };
            dismiss.FlatAppearance.BorderSize = 0;
            dismiss.Click += (s,e) => Close();
            Controls.Add(back);
            Controls.Add(dismiss);
            AcceptButton = back;
            CancelButton = dismiss;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void WatchCompanion() {
            if (companion == null) return;
            try {
                companion.Exited += OnCompanionExit;
                companion.EnableRaisingEvents = true;
                if (companion.HasExited) Close();
            } catch (InvalidOperationException) { }
              catch (Win32Exception) { }
        }

        void OnCompanionExit(object sender, EventArgs e) {
            try { BeginInvoke((MethodInvoker)(() => { if (!IsDisposed) Close(); })); }
            catch (InvalidOperationException) { }
        }

        protected override void Dispose(bool disposing) {
            if (disposing && companion != null) {
                companion.Exited -= OnCompanionExit;
                companion.Dispose();
                companion = null;
            }
            base.Dispose(disposing);
            if (disposing && buttonFont != null) buttonFont.Dispose();
        }
    }
}
