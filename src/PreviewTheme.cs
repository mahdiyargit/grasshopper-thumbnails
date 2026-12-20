using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GrasshopperFilePreview
{
    internal sealed class PreviewTheme
    {
        readonly Stopwatch refresh = Stopwatch.StartNew();
        bool initialized, dark, highContrast;

        public void Apply(Control surface, Color background, Color foreground)
        {
            // Explorer can supply white even in dark mode. Read the app theme,
            // and refresh it because child windows may miss theme broadcasts.
            if (!initialized || refresh.ElapsedMilliseconds >= 1000)
            {
                dark = ReadDarkMode(dark);
                highContrast = SystemInformation.HighContrast;
                initialized = true;
                refresh.Restart();
            }
            Resolve(dark, highContrast, ref background, ref foreground);
            surface.BackColor = background;
            surface.ForeColor = foreground;
        }

        internal static void Resolve(bool dark, bool highContrast, ref Color background, ref Color foreground)
        {
            if (highContrast)
            {
                background = SystemColors.Window;
                foreground = SystemColors.WindowText;
            }
            else if (dark && background.ToArgb() == Color.White.ToArgb())
            {
                background = Color.FromArgb(25, 25, 25);
                foreground = Color.FromArgb(240, 240, 240);
            }
            // Preserve explicit host colors, including an already dark pane.
        }

        static bool ReadDarkMode(bool fallback)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    object value = key == null ? null : key.GetValue("AppsUseLightTheme");
                    return value is int && (int)value == 0;
                }
            }
            catch (SecurityException) { return fallback; }
            catch (UnauthorizedAccessException) { return fallback; }
            catch (IOException) { return fallback; }
        }
    }
}
