using System;
using System.Linq;
using System.Windows.Media;

namespace Nabiz
{
    internal sealed class Theme
    {
        public string Key;
        public Color Background, Label, Value, Accent, Alert;
    }

    internal static class Themes
    {
        public const string CustomKey = "ozel";

        public static readonly Theme[] BuiltIn =
        {
            Make("gece",     "#12161F", "#8C96A8", "#EEF2F8", "#5AA9FF", "#FF6B5E"),
            Make("oled",     "#000000", "#8A8A8A", "#FFFFFF", "#3DDC97", "#FF5A4F"),
            Make("terminal", "#06120A", "#4F9A66", "#7CFFA0", "#35C765", "#FFB020"),
            Make("kehribar", "#1A1206", "#B08A4A", "#FFC861", "#E09A1F", "#FF5B3A"),
            Make("murdum",   "#1E1226", "#A88DB8", "#F6E9FF", "#FF7AC6", "#FFB020"),
            Make("gunduz",   "#F6F8FB", "#5A6577", "#141A24", "#1F6FEB", "#C62828"),
        };

        public static bool Exists(string key) => key == CustomKey || BuiltIn.Any(t => t.Key == key);

        public static Theme Resolve(AppSettings s) => s.Theme == CustomKey ? Custom(s) : BuiltIn.First(t => t.Key == s.Theme);

        public static Theme Custom(AppSettings s)
        {
            var fallback = BuiltIn[0];
            var bg = Parse(s.CustomBackground, fallback.Background);
            bool light = 0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B > 140;
            return new Theme
            {
                Key = CustomKey,
                Background = bg,
                Label = Parse(s.CustomLabel, fallback.Label),
                Value = Parse(s.CustomValue, fallback.Value),
                Accent = Parse(s.CustomAccent, fallback.Accent),
                Alert = light ? BuiltIn[5].Alert : fallback.Alert,
            };
        }

        public static Color Parse(string text, Color fallback)
        {
            try { var c = (Color)ColorConverter.ConvertFromString(text); c.A = 255; return c; }
            catch (Exception e) when (e is FormatException || e is NullReferenceException || e is InvalidCastException) { return fallback; }
        }

        public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        private static Theme Make(string key, string bg, string label, string value, string accent, string alert)
        {
            Color C(string hex) => (Color)ColorConverter.ConvertFromString(hex);
            return new Theme { Key = key, Background = C(bg), Label = C(label), Value = C(value), Accent = C(accent), Alert = C(alert) };
        }
    }
}
