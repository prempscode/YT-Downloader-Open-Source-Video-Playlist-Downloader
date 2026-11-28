using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YTDownloader
{
    internal enum ButtonKind
    {
        Primary,
        Secondary,
        Danger
    }

    internal sealed class RoundedPanel : Panel
    {
        private int radius = Theme.CardRadius;
        private Color borderColor = Theme.Border;

        internal int Radius
        {
            get { return radius; }
            set { radius = value; UpdateRegion(); Invalidate(); }
        }

        internal Color BorderColor
        {
            get { return borderColor; }
            set { borderColor = value; Invalidate(); }
        }

        internal RoundedPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            UpdateRegion();
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
        }

        private void UpdateRegion()
        {
            ApplyRoundedRegion(this, radius, false);
        }

        internal static void ApplyRoundedRegion(Control control, int cornerRadius, bool circular)
        {
            if (control.Width < 2 || control.Height < 2) return;
            using (var path = new GraphicsPath())
            {
                if (circular) path.AddEllipse(new Rectangle(0, 0, control.Width, control.Height));
                else
                {
                    using (var rounded = CreatePath(new Rectangle(0, 0, control.Width, control.Height), cornerRadius))
                        path.AddPath(rounded, false);
                }
                var previous = control.Region;
                control.Region = new Region(path);
                if (previous != null) previous.Dispose();
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = CreatePath(ClientRectangle, radius))
            using (var brush = new SolidBrush(BackColor))
                e.Graphics.FillPath(brush, path);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = CreatePath(new Rectangle(0, 0, Width - 1, Height - 1), radius))
            using (var pen = new Pen(borderColor, Theme.BorderWidth))
                e.Graphics.DrawPath(pen, path);
        }

        internal static GraphicsPath CreatePath(Rectangle bounds, int cornerRadius)
        {
            var path = new GraphicsPath();
            var diameter = Math.Max(1, Math.Min(cornerRadius * 2,
                Math.Min(bounds.Width, bounds.Height)));
            var arc = new Rectangle(bounds.Left, bounds.Top, diameter, diameter);
            path.AddArc(arc, 180, 90);
            arc.X = bounds.Right - diameter;
            path.AddArc(arc, 270, 90);
            arc.Y = bounds.Bottom - diameter;
            path.AddArc(arc, 0, 90);
            arc.X = bounds.Left;
            path.AddArc(arc, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class ModernButton : Button
    {
        private bool hovered;
        private bool pressed;
        private bool selected;
        private ButtonKind kind;
        private bool iconOnly;

        internal ButtonKind Kind
        {
            get { return kind; }
            set { kind = value; Invalidate(); }
        }
        internal bool IconOnly
        {
            get { return iconOnly; }
            set { iconOnly = value; UpdateRegion(); Invalidate(); }
        }
        internal bool Selected
        {
            get { return selected; }
            set { selected = value; Invalidate(); }
        }

        internal ModernButton()
        {
            Kind = ButtonKind.Secondary;
            Size = new Size(Theme.ButtonMinWidth, Theme.ControlHeight);
            MaximumSize = new Size(0, Theme.DownloadButtonHeight);
            Padding = new Padding(Theme.Space8, Theme.Space4, Theme.Space8, Theme.Space4);
            Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Bold);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; pressed = false; Invalidate(); };
            MouseDown += delegate { pressed = true; Invalidate(); };
            MouseUp += delegate { pressed = false; Invalidate(); };
            EnabledChanged += delegate { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); };
            GotFocus += delegate { Invalidate(); };
            LostFocus += delegate { Invalidate(); };
        }

        protected override Size DefaultSize
        {
            get { return new Size(Theme.ButtonMinWidth, Theme.ControlHeight); }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateRegion();
            Invalidate();
        }

        private void UpdateRegion()
        {
            RoundedPanel.ApplyRoundedRegion(this, Theme.ControlRadius, IconOnly);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            var fill = Theme.Surface;
            var border = hovered ? Theme.BorderHover : Theme.Border;
            var text = Enabled ? Theme.Text : Theme.TextDisabled;

            if (Kind == ButtonKind.Primary)
            {
                fill = pressed ? Theme.AccentPressed : hovered ? Theme.AccentHover : Theme.Accent;
                border = fill;
                text = Theme.PrimaryText;
            }
            else if (Kind == ButtonKind.Danger)
            {
                fill = pressed ? Theme.DangerPressed : hovered ? Theme.DangerHover : Theme.Surface;
                border = hovered || pressed ? Theme.Danger : Theme.Border;
                text = hovered || pressed ? Theme.OnDanger : Theme.Danger;
            }
            else if (Selected)
            {
                fill = Theme.Accent;
                border = Theme.Accent;
                text = Theme.PrimaryText;
            }
            else if (pressed || hovered)
            {
                fill = Theme.SurfaceHover;
            }

            if (!Enabled)
            {
                fill = Theme.DisabledButtonSurface;
                border = Theme.DisabledButtonBorder;
                text = Theme.DisabledButtonText;
            }

            using (var path = IconOnly
                ? new GraphicsPath()
                : RoundedPanel.CreatePath(bounds, Theme.ControlRadius))
            using (var brush = new SolidBrush(IconOnly && !hovered && !pressed ? Theme.Surface : fill))
            using (var pen = new Pen(Focused ? Theme.Accent : border, Theme.BorderWidth))
            {
                if (IconOnly)
                {
                    e.Graphics.FillEllipse(brush, bounds);
                    if (hovered || pressed || Focused || !Enabled)
                        e.Graphics.DrawEllipse(pen, bounds);
                }
                else
                {
                    e.Graphics.FillPath(brush, path);
                    e.Graphics.DrawPath(pen, path);
                }
            }
            var textBounds = IconOnly
                ? bounds
                : new Rectangle(bounds.Left + Padding.Left, bounds.Top + Padding.Top,
                    Math.Max(0, bounds.Width - Padding.Horizontal),
                    Math.Max(0, bounds.Height - Padding.Vertical));
            var textFont = Font;
            if (!IconOnly && !String.IsNullOrEmpty(Text))
            {
                for (var size = Font.Size; size >= 8f; size -= 0.5f)
                {
                    var candidate = size == Font.Size ? Font : Theme.CreateFont(size, Font.Style);
                    var measured = TextRenderer.MeasureText(Text, candidate, Size.Empty,
                        TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
                    if (measured.Width <= textBounds.Width)
                    {
                        textFont = candidate;
                        break;
                    }
                    textFont = candidate;
                }
            }
            TextRenderer.DrawText(e.Graphics, Text, textFont, textBounds, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine);
        }
    }

    internal sealed class ModernTextBox : UserControl
    {
        private const int EmSetCueBanner = 0x1501;
        private readonly TextBox editor;
        private bool hovered;
        private ModernButton trailingButton;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, string text);

        internal TextBox Editor { get { return editor; } }

        public override string Text
        {
            get { return editor.Text; }
            set { editor.Text = value; }
        }

        internal ModernTextBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            BackColor = Theme.SurfaceInput;
            ForeColor = Theme.Text;
            Height = Theme.InputHeight;
            MinimumSize = new Size(Theme.TextBoxMinimumWidth, Theme.TextBoxMinimumHeight);
            MaximumSize = new Size(0, Theme.InputHeight);
            Margin = Padding.Empty;
            AccessibleRole = AccessibleRole.Text;
            Padding = new Padding(Theme.Space12, Theme.Space8, Theme.Space12, Theme.Space8);
            editor = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Theme.SurfaceInput,
                ForeColor = Theme.Text,
                Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Regular),
                Location = new Point(Padding.Left, Padding.Top),
                Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top,
                Width = Math.Max(1, Width - Padding.Horizontal),
                Height = Theme.TextBoxEditorHeight,
                TabIndex = 0
            };
            editor.TextChanged += delegate { OnTextChanged(EventArgs.Empty); };
            editor.Enter += delegate { Invalidate(); };
            editor.Leave += delegate { Invalidate(); };
            editor.KeyDown += delegate(object sender, KeyEventArgs e) { OnKeyDown(e); };
            Controls.Add(editor);
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; Invalidate(); };
            Click += delegate { editor.Focus(); };
        }

        protected override Size DefaultSize
        {
            get { return new Size(320, Theme.InputHeight); }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            RoundedPanel.ApplyRoundedRegion(this, Theme.ControlRadius, false);
            if (editor != null) LayoutEditor();
            Invalidate();
        }

        internal void SetPlaceholder(string placeholder)
        {
            if (String.IsNullOrEmpty(AccessibleName)) AccessibleName = placeholder;
            AccessibleDescription = placeholder;
            if (editor.IsHandleCreated) SendMessage(editor.Handle, EmSetCueBanner, (IntPtr)1, placeholder);
            else editor.HandleCreated += delegate { SendMessage(editor.Handle, EmSetCueBanner, (IntPtr)1, placeholder); };
        }

        internal void RefreshTheme()
        {
            BackColor = Theme.SurfaceInput;
            ForeColor = Enabled ? Theme.Text : Theme.TextDisabled;
            editor.BackColor = Theme.SurfaceInput;
            editor.ForeColor = Enabled ? Theme.Text : Theme.TextDisabled;
            Invalidate();
        }

        internal ModernButton AddTrailingButton(string label, EventHandler click)
        {
            if (trailingButton != null) Controls.Remove(trailingButton);
            trailingButton = new ModernButton
            {
                Text = label,
                Kind = ButtonKind.Secondary,
                MinimumSize = new Size(Theme.TrailingButtonWidth, Theme.Space32),
                Size = new Size(Theme.TrailingButtonWidth, Theme.Space32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                TabIndex = 1
            };
            trailingButton.Click += click;
            Controls.Add(trailingButton);
            trailingButton.BringToFront();
            LayoutEditor();
            LayoutTrailingButton();
            return trailingButton;
        }

        private void LayoutEditor()
        {
            editor.Location = new Point(Padding.Left, Math.Max(2, (Height - editor.PreferredHeight) / 2));
            editor.Width = Math.Max(1, Width - Padding.Horizontal - (trailingButton == null ? 0 : trailingButton.Width + Theme.Space8));
            editor.Height = editor.PreferredHeight;
            LayoutTrailingButton();
        }

        private void LayoutTrailingButton()
        {
            if (trailingButton == null) return;
            trailingButton.Location = new Point(Width - trailingButton.Width - Theme.Space8,
                (Height - trailingButton.Height) / 2);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            var border = editor.Focused ? Theme.Accent : hovered ? Theme.BorderHover : Theme.Border;
            using (var path = RoundedPanel.CreatePath(bounds, Theme.ControlRadius))
            using (var brush = new SolidBrush(Enabled ? Theme.SurfaceInput : Theme.Surface))
            using (var pen = new Pen(border, Theme.BorderWidth))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            base.OnPaint(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            editor.Enabled = Enabled;
            editor.ForeColor = Enabled ? Theme.Text : Theme.TextDisabled;
            Invalidate();
        }
    }

    internal sealed class ModernComboBox : UserControl
    {
        internal sealed class ObjectCollection
        {
            private readonly List<object> values = new List<object>();
            internal event EventHandler Changed;
            internal int Count { get { return values.Count; } }
            internal object this[int index] { get { return values[index]; } }
            internal void AddRange(object[] items)
            {
                values.AddRange(items);
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            internal void Add(object item)
            {
                values.Add(item);
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            internal void Clear()
            {
                values.Clear();
                if (Changed != null) Changed(this, EventArgs.Empty);
            }
            internal IEnumerable<object> Values { get { return values; } }
        }

        private readonly ObjectCollection items = new ObjectCollection();
        private readonly ToolStripDropDown popup;
        private readonly ListBox list;
        private int selectedIndex = -1;
        private int hotIndex = -1;
        private bool hovered;
        private bool pressed;

        internal ObjectCollection Items { get { return items; } }
        internal event EventHandler SelectedIndexChanged;
        internal int SelectedIndex
        {
            get { return selectedIndex; }
            set { SetSelectedIndex(value, true); }
        }
        internal object SelectedItem
        {
            get { return selectedIndex >= 0 && selectedIndex < items.Count ? items[selectedIndex] : null; }
            set
            {
                var index = -1;
                for (var i = 0; i < items.Count; i++)
                    if (Object.Equals(items[i], value)) { index = i; break; }
                SetSelectedIndex(index, true);
            }
        }

        internal ModernComboBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            Height = Theme.ControlHeight;
            MinimumSize = new Size(Theme.ComboMinimumWidth, Theme.ControlHeight);
            Margin = Padding.Empty;
            Cursor = Cursors.Hand;
            BackColor = Theme.SurfaceInput;
            ForeColor = Theme.Text;
            Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Regular);
            list = new ListBox
            {
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Theme.ComboItemHeight,
                IntegralHeight = false,
                BackColor = Theme.Surface,
                ForeColor = Theme.Text,
                Font = Font
            };
            list.DrawItem += DrawItem;
            list.MouseMove += ListMouseMove;
            list.MouseClick += ListMouseClick;
            list.KeyDown += ListKeyDown;
            var host = new ToolStripControlHost(list)
            {
                AutoSize = false,
                Margin = Padding.Empty,
                Padding = new Padding(Theme.Space4),
                Size = new Size(Theme.ComboPopupMinimumWidth + Theme.Space8, Theme.ComboPopupHeight),
                BackColor = Theme.Border
            };
            popup = new ToolStripDropDown { Padding = Padding.Empty, AutoClose = true, BackColor = Theme.Border };
            popup.Items.Add(host);
            AccessibleRole = AccessibleRole.ComboBox;
            Theme.EnableDarkScrollbars(list);
            popup.Closed += delegate { hotIndex = -1; Invalidate(); };
            items.Changed += delegate { SyncItems(); };
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; pressed = false; Invalidate(); };
            MouseDown += delegate { if (Enabled) { pressed = true; Invalidate(); } };
            MouseUp += delegate { pressed = false; Invalidate(); };
            Click += delegate { TogglePopup(); };
            KeyDown += ComboKeyDown;
            Enter += delegate { Invalidate(); };
            Leave += delegate { Invalidate(); };
        }

        protected override Size DefaultSize
        {
            get { return new Size(160, Theme.ControlHeight); }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            RoundedPanel.ApplyRoundedRegion(this, Theme.ControlRadius, false);
            Invalidate();
        }

        private void SyncItems()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (var item in items.Values) list.Items.Add(Convert.ToString(item));
            list.EndUpdate();
            if (selectedIndex >= items.Count) SetSelectedIndex(items.Count - 1, true);
            Invalidate();
        }

        internal void RefreshTheme()
        {
            BackColor = Theme.SurfaceInput;
            ForeColor = Theme.Text;
            list.BackColor = Theme.Surface;
            list.ForeColor = Theme.Text;
            Invalidate();
        }

        private void SetSelectedIndex(int value, bool notify)
        {
            value = value < 0 || value >= items.Count ? -1 : value;
            if (selectedIndex == value) return;
            selectedIndex = value;
            Invalidate();
            if (notify && SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        private void TogglePopup()
        {
            if (!Enabled) return;
            if (popup.Visible) { popup.Close(); return; }
            list.SelectedIndex = selectedIndex;
            var host = popup.Items[0] as ToolStripControlHost;
            if (host != null)
            {
                host.Size = new Size(Math.Max(Width, Theme.ComboPopupMinimumWidth) + Theme.Space8,
                    Math.Min(items.Count * Theme.ComboItemHeight + Theme.Space8, Theme.ComboMaxHeight));
                list.Size = new Size(host.Width - Theme.Space8, host.Height - Theme.Space8);
            }
            popup.Show(this, new Point(0, Height));
            list.Focus();
        }

        private void DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var isSelected = e.Index == selectedIndex;
            var isHot = e.Index == hotIndex;
            var background = isSelected
                ? Theme.SelectionTint
                : isHot ? Theme.SurfaceHover : Theme.Surface;
            using (var brush = new SolidBrush(background)) e.Graphics.FillRectangle(brush, e.Bounds);
            TextRenderer.DrawText(e.Graphics, Convert.ToString(list.Items[e.Index]), Font,
                Rectangle.Inflate(e.Bounds, -Theme.Space12, 0),
                isSelected ? Theme.Accent : Theme.Text, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private void ListMouseMove(object sender, MouseEventArgs e)
        {
            var index = list.IndexFromPoint(e.Location);
            if (hotIndex == index) return;
            hotIndex = index;
            list.Invalidate();
        }

        private void ListMouseClick(object sender, MouseEventArgs e)
        {
            if (list.SelectedIndex >= 0)
            {
                SetSelectedIndex(list.SelectedIndex, true);
                popup.Close();
                Focus();
            }
        }

        private void ListKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                if (list.SelectedIndex >= 0) SetSelectedIndex(list.SelectedIndex, true);
                popup.Close();
                Focus();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Escape)
            {
                popup.Close();
                Focus();
                e.Handled = true;
            }
        }

        private void ComboKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down)
            {
                TogglePopup();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up && selectedIndex > 0) SetSelectedIndex(selectedIndex - 1, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width - 1, Height - 1);
            var border = popup.Visible || Focused ? Theme.Accent : hovered ? Theme.BorderHover : Theme.Border;
            using (var path = RoundedPanel.CreatePath(bounds, Theme.ControlRadius))
            using (var brush = new SolidBrush(!Enabled ? Theme.Surface : pressed ? Theme.SurfaceHover : Theme.SurfaceInput))
            using (var pen = new Pen(border, Theme.BorderWidth))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            var text = SelectedItem == null ? "" : Convert.ToString(SelectedItem);
            var textColor = Enabled ? Theme.Text : Theme.TextDisabled;
            TextRenderer.DrawText(e.Graphics, text, Font,
                new Rectangle(Theme.Space12, 0, Width - Theme.Space32, Height),
                textColor, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            var centerX = Width - Theme.Space16;
            var centerY = Height / 2;
            using (var pen = new Pen(Theme.TextMuted, 1.6f))
            {
                e.Graphics.DrawLine(pen, centerX - Theme.Space4, centerY - 2, centerX, centerY + 2);
                e.Graphics.DrawLine(pen, centerX, centerY + 2, centerX + Theme.Space4, centerY - 2);
            }
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    internal sealed class ModernCheckBox : Control
    {
        private bool isChecked;
        private bool hovered;
        private bool pressed;
        internal event EventHandler CheckedChanged;

        internal bool Checked
        {
            get { return isChecked; }
            set
            {
                if (isChecked == value) return;
                isChecked = value;
                Invalidate();
                if (CheckedChanged != null) CheckedChanged(this, EventArgs.Empty);
            }
        }

        internal ModernCheckBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
            TabStop = true;
            AutoSize = false;
            Height = Theme.ControlHeight;
            MinimumSize = new Size(0, Theme.ControlHeight);
            Cursor = Cursors.Hand;
            Font = Theme.CreateFont(Theme.BodyFont, FontStyle.Regular);
            MouseEnter += delegate { hovered = true; Invalidate(); };
            MouseLeave += delegate { hovered = false; pressed = false; Invalidate(); };
            MouseDown += delegate { if (Enabled) { pressed = true; Invalidate(); } };
            MouseUp += delegate { pressed = false; Invalidate(); };
            Click += delegate { if (Enabled) Checked = !Checked; };
            KeyDown += delegate(object sender, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Space && Enabled) { Checked = !Checked; e.Handled = true; }
            };
            AccessibleRole = AccessibleRole.CheckButton;
            EnabledChanged += delegate { Cursor = Enabled ? Cursors.Hand : Cursors.Default; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var box = new Rectangle(2, (Height - 18) / 2, 18, 18);
            var fill = Checked ? (pressed ? Theme.AccentPressed : Theme.Accent) : hovered ? Theme.SurfaceHover : Theme.SurfaceInput;
            var stroke = Focused ? Theme.Accent : hovered ? Theme.BorderHover : Theme.Border;
            using (var path = RoundedPanel.CreatePath(box, 4))
            using (var brush = new SolidBrush(Enabled ? fill : Theme.Surface))
            using (var pen = new Pen(Enabled ? stroke : Theme.TextDisabled, Theme.BorderWidth))
            {
                e.Graphics.FillPath(brush, path);
                e.Graphics.DrawPath(pen, path);
            }
            if (Checked)
            {
                using (var pen = new Pen(Enabled ? Theme.OnAccent : Theme.TextDisabled, 2f))
                {
                    pen.StartCap = LineCap.Round;
                    pen.EndCap = LineCap.Round;
                    e.Graphics.DrawLines(pen, new[] { new Point(6, box.Top + 9), new Point(9, box.Top + 12), new Point(16, box.Top + 5) });
                }
            }
            TextRenderer.DrawText(e.Graphics, Text, Font,
                new Rectangle(Theme.Space32, 0, Width - Theme.Space32, Height),
                Enabled ? Theme.Text : Theme.TextDisabled,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            if (Focused) ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -2, -2));
        }
    }

    internal sealed class ModernProgressBar : Control
    {
        private int value;
        private int maximum = 100;
        private int marqueeOffset;
        private bool indeterminate;
        private readonly Timer timer;

        internal int Maximum
        {
            get { return maximum; }
            set { maximum = Math.Max(1, value); Invalidate(); }
        }

        internal int Value
        {
            get { return value; }
            set { this.value = Math.Max(0, Math.Min(maximum, value)); Invalidate(); }
        }

        internal bool Indeterminate
        {
            get { return indeterminate; }
            set
            {
                indeterminate = value;
                if (indeterminate) timer.Start();
                else timer.Stop();
                Invalidate();
            }
        }

        internal ModernProgressBar()
        {
            Height = Theme.ProgressTrackHeight;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            timer = new Timer { Interval = Theme.ProgressAnimationInterval };
            timer.Tick += delegate
            {
                marqueeOffset = (marqueeOffset + 6) % Math.Max(1, Width);
                Invalidate();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(0, 0, Width, Height);
            using (var path = RoundedPanel.CreatePath(bounds, Height / 2))
            using (var brush = new SolidBrush(Theme.SurfaceHover))
                e.Graphics.FillPath(brush, path);
            var fillWidth = indeterminate ? Math.Max(Width / 3, 1) : (int)Math.Round((double)Width * value / maximum);
            if (fillWidth <= 0) return;
            var left = indeterminate ? marqueeOffset - fillWidth : 0;
            var fillBounds = new Rectangle(left, 0, fillWidth, Height);
            using (var path = RoundedPanel.CreatePath(fillBounds, Height / 2))
            using (var brush = new SolidBrush(Theme.Accent))
                e.Graphics.FillPath(brush, path);
        }

    }

    internal sealed class StatusIndicator : Control
    {
        internal Color IndicatorColor { get; set; }

        internal StatusIndicator()
        {
            IndicatorColor = Theme.Accent;
            Size = new Size(Theme.StatusDotSize, Theme.StatusDotSize);
            MinimumSize = Size;
            MaximumSize = Size;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var brush = new SolidBrush(IndicatorColor))
                e.Graphics.FillEllipse(brush, 0, 0, Width - 1, Height - 1);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    internal sealed class ModernSpinner : Control
    {
        private readonly Timer timer;
        private int angle;

        internal ModernSpinner()
        {
            Size = new Size(Theme.SpinnerSize, Theme.SpinnerSize);
            MinimumSize = Size;
            MaximumSize = Size;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw, true);
            timer = new Timer { Interval = Theme.ProgressAnimationInterval };
            timer.Tick += delegate { angle = (angle + Theme.SpinnerStep) % 360; Invalidate(); };
            VisibleChanged += delegate
            {
                if (Visible) timer.Start();
                else timer.Stop();
            };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var bounds = new Rectangle(2, 2, Width - Theme.Space4, Height - Theme.Space4);
            using (var track = new Pen(Theme.Border, Theme.SpinnerStrokeWidth))
                e.Graphics.DrawEllipse(track, bounds);
            using (var arc = new Pen(Theme.Accent, Theme.SpinnerStrokeWidth))
            {
                arc.StartCap = LineCap.Round;
                arc.EndCap = LineCap.Round;
                e.Graphics.DrawArc(arc, bounds, angle, Theme.SpinnerArcDegrees);
            }
        }
    }
}
