using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace YTDownloader
{
    internal static class Theme
    {
        internal const int Space4 = 4;
        internal const int Space8 = 8;
        internal const int Space12 = 12;
        internal const int Space16 = 16;
        internal const int Space24 = 24;
        internal const int Space32 = 32;
        internal const int CardPadding = 20;
        internal const int CardGap = 16;
        internal const int CardRadius = 10;
        internal const int ControlRadius = 8;
        internal const int BorderWidth = 1;
        internal const int MainMinWidth = 900;
        internal const int MainMinHeight = 640;
        internal const int ContentMaxWidth = 1000;
        internal const int MainWindowWidth = 1080;
        internal const int MainWindowHeight = 860;
        internal const int SettingsMinimumWidth = 640;
        internal const int SettingsMinimumHeight = 560;
        internal const int SettingsWindowWidth = 760;
        internal const int SettingsWindowHeight = 700;
        internal const int SettingsPadding = 24;
        internal const int SettingsFooterHeight = 72;
        internal const int SettingsLabelWidth = 240;
        internal const int SettingsSectionHeaderHeight = 40;
        internal const int SettingsDividerRowHeight = 9;
        internal const int SettingsRowHeight = 48;
        internal const int TemplateSettingsRowHeight = 88;
        internal const int TemplateRowHeight = 80;
        internal const int ToolStatusRowHeight = 92;
        internal const int ToolActionButtonWidth = 148;
        internal const int TemplatePresetWidth = 160;
        internal const int SaveButtonWidth = 140;
        internal const int CancelButtonWidth = 96;
        internal const int HeaderEyebrowHeight = 32;
        internal const int LogoFont = 18;
        internal const int VideoTitleFont = 17;
        internal const int MainTitleHeight = 48;
        internal const int MainSubtitleHeight = 28;
        internal const int ErrorLabelHeight = 34;
        internal const int ThumbnailWidth = 160;
        internal const int TitleTextHeight = 44;
        internal const int DisclaimerMaxHeight = 80;
        internal const int DisclaimerHeight = 44;
        internal const int SetupProgressInterval = 30;
        internal const int RetryButtonWidth = 100;
        internal const int BrowseButtonWidth = 96;
        internal const int BodyFont = 11;
        internal const int CaptionFont = 9;
        internal const int TitleFont = 28;
        internal const int SectionFont = 16;
        internal const int ComboItemHeight = 36;
        internal const int ComboMaxHeight = 252;
        internal const int TextBoxMinimumWidth = 80;
        internal const int TextBoxMinimumHeight = 40;
        internal const int TextBoxEditorHeight = 24;
        internal const int ComboMinimumWidth = 80;
        internal const int ComboPopupMinimumWidth = 120;
        internal const int ComboPopupHeight = 180;
        internal const int ProgressTrackHeight = 6;
        internal const int IconButtonFont = 9;
        internal const int HeadingBottomGap = 5;
        internal const int HeaderHeight = 64;
        internal const int SettingsButtonWidth = 132;
        internal const int DownloadsPanelHeight = 220;
        internal const int UrlAnalyzeButtonWidth = 144;
        internal const int AnalysisProgressWidth = 140;
        internal const int ThumbnailHeight = 90;
        internal const int EyebrowFont = 10;
        internal const int ErrorFont = 10;
        internal const int DownloadHeaderFont = 17;
        internal const int InputHeight = 44;
        internal const int ControlHeight = 40;
        internal const int ButtonMinWidth = 88;
        internal const int BrowseHeight = 40;
        internal const int DownloadButtonHeight = 48;
        internal const int QualityColumnWidth = 90;
        internal const int ContainerColumnWidth = 90;
        internal const int SizeColumnWidth = 100;
        internal const int QualityRowHeight = 40;
        internal const int QualityVisibleRows = 6;
        internal const int QualityHeaderHeight = 36;
        internal const int QualityListHeight = QualityHeaderHeight + QualityRowHeight * QualityVisibleRows;
        internal const int QualityDetailsMinWidth = 180;
        internal const int TrailingButtonWidth = 72;
        internal const int ProgressAnimationInterval = 30;
        internal const int SpinnerSize = 18;
        internal const int SpinnerStep = 12;
        internal const int SpinnerStrokeWidth = 2;
        internal const int SpinnerArcDegrees = 100;
        internal const int StatusDotSize = 8;
        internal const int EmptyStateHeight = 100;
        internal const int ClearButtonWidth = 144;
        internal const int ProgressHeight = 6;
        internal const int DetailButtonWidth = 110;
        internal const int JobActionHeight = 32;
        internal const int IconButtonSize = 32;
        internal const int IconGlyphFont = 15;
        internal const int RowImageWidth = 1;
        internal const int SelectedBarWidth = 3;
        internal const int ChipHeight = 20;
        internal const int ChipRadius = 6;
        internal const int SegmentedTabHeight = 36;
        internal const int SegmentedTabWidth = 120;
        internal const int SegmentedCombinedWidth = 140;

        private static bool light;
        private static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
        internal static bool IsLight { get { return light; } }

        internal static Color Background { get { return light ? Color.FromArgb(246, 248, 251) : Color.FromArgb(11, 17, 26); } }
        internal static Color Surface { get { return light ? Color.White : Color.FromArgb(18, 26, 38); } }
        internal static Color SurfaceHover { get { return light ? Color.FromArgb(235, 241, 248) : Color.FromArgb(26, 36, 51); } }
        internal static Color SurfaceElevated { get { return SurfaceHover; } }
        internal static Color SurfaceInput { get { return light ? Color.White : Color.FromArgb(15, 22, 33); } }
        internal static Color Border { get { return light ? Color.FromArgb(205, 215, 228) : Color.FromArgb(36, 50, 71); } }
        internal static Color BorderHover { get { return light ? Color.FromArgb(145, 166, 192) : Color.FromArgb(53, 73, 106); } }
        internal static Color Text { get { return light ? Color.FromArgb(22, 34, 50) : Color.FromArgb(230, 237, 247); } }
        internal static Color TextMuted { get { return light ? Color.FromArgb(83, 101, 125) : Color.FromArgb(143, 161, 184); } }
        internal static Color TextDisabled { get { return light ? Color.FromArgb(126, 140, 158) : Color.FromArgb(90, 107, 130); } }
        internal static Color Accent { get { return light ? Color.FromArgb(31, 120, 214) : Color.FromArgb(77, 163, 255); } }
        internal static Color AccentHover { get { return light ? Color.FromArgb(40, 136, 232) : Color.FromArgb(107, 179, 255); } }
        internal static Color AccentPressed { get { return light ? Color.FromArgb(26, 100, 182) : Color.FromArgb(58, 142, 230); } }
        internal static Color Primary { get { return Accent; } }
        internal static Color PrimaryHover { get { return AccentHover; } }
        internal static Color PrimaryPressed { get { return AccentPressed; } }
        internal static Color BorderStrong { get { return Accent; } }
        internal static Color Field { get { return SurfaceInput; } }
        internal static Color Muted { get { return TextMuted; } }
        internal static Color DisabledText { get { return TextDisabled; } }
        internal static Color Danger { get { return light ? Color.FromArgb(187, 42, 48) : Color.FromArgb(255, 92, 92); } }
        internal static Color DangerHover { get { return light ? Color.FromArgb(164, 34, 41) : Color.FromArgb(238, 72, 72); } }
        internal static Color DangerPressed { get { return light ? Color.FromArgb(140, 27, 35) : Color.FromArgb(214, 55, 59); } }
        internal static Color Success { get { return light ? Color.FromArgb(16, 130, 77) : Color.FromArgb(61, 214, 140); } }
        internal static Color PrimaryText { get { return light ? Color.White : Color.FromArgb(11, 17, 26); } }
        internal static Color OnAccent { get { return Color.White; } }
        internal static Color DisabledButtonSurface { get { return light ? Color.FromArgb(240, 243, 247) : Color.FromArgb(21, 30, 46); } }
        internal static Color DisabledButtonBorder { get { return light ? Color.FromArgb(215, 222, 231) : Color.FromArgb(30, 41, 59); } }
        internal static Color DisabledButtonText { get { return light ? Color.FromArgb(83, 101, 125) : Color.FromArgb(143, 161, 184); } }
        internal static Color OnDanger { get { return Color.White; } }
        internal static Color SelectionTint { get { return Color.FromArgb(46, Accent); } }
        internal static Color SelectedRowTint { get { return Color.FromArgb(46, Accent); } }
        internal static Color WarningChip { get { return Color.FromArgb(46, Warning); } }
        internal static Color Warning { get { return light ? Color.FromArgb(155, 102, 14) : Color.FromArgb(234, 184, 92); } }
        internal static Color Error { get { return Danger; } }

        internal static Color BackgroundLegacy { get { return Background; } }
        internal static Color SurfaceLegacy { get { return Surface; } }
        internal static Color FieldLegacy { get { return SurfaceInput; } }
        internal static Color PrimaryLegacy { get { return Accent; } }
        internal static Color PrimaryHoverLegacy { get { return AccentHover; } }
        internal static Color PrimaryPressedLegacy { get { return AccentPressed; } }
        internal static Color BorderStrongLegacy { get { return Accent; } }
        internal static Color MutedLegacy { get { return TextMuted; } }
        internal static Color DisabledTextLegacy { get { return TextDisabled; } }
        internal static Color LightBackground { get { return Color.FromArgb(246, 248, 251); } }
        internal static Color LightSurface { get { return Color.White; } }
        internal static Color LightField { get { return Color.White; } }
        internal static Color LightBorder { get { return Color.FromArgb(205, 215, 228); } }
        internal static Color LightMuted { get { return Color.FromArgb(83, 101, 125); } }
        internal static Color LightText { get { return Color.FromArgb(22, 34, 50); } }
        internal static Color LightError { get { return Color.FromArgb(187, 42, 48); } }

        internal static void SetLight(bool value)
        {
            light = value;
        }

        internal static Font CreateFont(float points, FontStyle style)
        {
            var key = points.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + (int)style;
            Font cached;
            if (fonts.TryGetValue(key, out cached)) return cached;
            var family = "Segoe UI";
            foreach (var installed in FontFamily.Families)
            {
                if (String.Equals(installed.Name, "Segoe UI Variable", StringComparison.OrdinalIgnoreCase))
                {
                    family = installed.Name;
                    break;
                }
            }
            cached = new Font(family, points, style, GraphicsUnit.Point);
            fonts.Add(key, cached);
            return cached;
        }

        [DllImport("uxtheme.dll", EntryPoint = "SetWindowTheme", CharSet = CharSet.Unicode)]
        private static extern int SetWindowThemeNative(IntPtr hwnd, string appName, string idList);

        internal static void EnableDarkScrollbars(Control control)
        {
            Action apply = delegate
            {
                if (control.IsHandleCreated) SetWindowThemeNative(control.Handle, "DarkMode_Explorer", null);
            };
            control.HandleCreated += delegate { apply(); };
            foreach (Control child in control.Controls) EnableDarkScrollbars(child);
            apply();
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        internal static void EnableDarkTitleBar(Form form)
        {
            form.HandleCreated += delegate
            {
                var enabled = 1;
                DwmSetWindowAttribute(form.Handle, 20, ref enabled, sizeof(int));
                DwmSetWindowAttribute(form.Handle, 19, ref enabled, sizeof(int));
            };
        }
    }
}
