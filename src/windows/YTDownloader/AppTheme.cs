using System.Drawing;

namespace YTDownloader
{
    internal static class AppTheme
    {
        internal static readonly int Spacing4 = 4;
        internal static readonly int Spacing8 = 8;
        internal static readonly int Spacing12 = 12;
        internal static readonly int Spacing16 = 16;
        internal static readonly int Spacing24 = 24;
        internal static readonly int CardRadius = 8;
        internal static readonly int ControlRadius = 6;

        internal static readonly Color Background = Color.FromArgb(11, 17, 26);
        internal static readonly Color Surface = Color.FromArgb(18, 26, 38);
        internal static readonly Color SurfaceElevated = Color.FromArgb(26, 36, 51);
        internal static readonly Color SurfaceHover = SurfaceElevated;
        internal static readonly Color Field = Color.FromArgb(21, 32, 43);
        internal static readonly Color Primary = Color.FromArgb(77, 163, 255);
        internal static readonly Color PrimaryHover = Color.FromArgb(105, 178, 255);
        internal static readonly Color PrimaryPressed = Color.FromArgb(56, 132, 216);
        internal static readonly Color Border = Color.FromArgb(36, 50, 71);
        internal static readonly Color BorderStrong = Primary;
        internal static readonly Color Text = Color.FromArgb(230, 237, 247);
        internal static readonly Color Muted = Color.FromArgb(143, 161, 184);
        internal static readonly Color DisabledText = Color.FromArgb(112, 126, 138);
        internal static readonly Color Success = Color.FromArgb(61, 214, 140);
        internal static readonly Color Warning = Color.FromArgb(234, 184, 92);
        internal static readonly Color Danger = Color.FromArgb(255, 92, 92);
        internal static readonly Color Error = Danger;

        internal static readonly Color LightBackground = Color.FromArgb(246, 248, 250);
        internal static readonly Color LightSurface = Color.White;
        internal static readonly Color LightField = Color.FromArgb(250, 251, 252);
        internal static readonly Color LightBorder = Color.FromArgb(202, 211, 219);
        internal static readonly Color LightMuted = Color.FromArgb(94, 112, 126);
        internal static readonly Color LightText = Color.FromArgb(22, 32, 41);
        internal static readonly Color LightError = Color.FromArgb(159, 24, 49);
    }
}
