// SPDX-FileCopyrightText: 2026 Younes BENMOUSSA <younes.benmoussa@bit-crafts.com>
// SPDX-License-Identifier: LGPL-3.0-or-later

using Avalonia.Media;

namespace Core.UI.Adwaita;

internal static class AccentTone
{
    private const double MinimumContrast = 4.6;

    private static readonly Color LightCard = Color.FromRgb(0xFB, 0xFC, 0xFA);
    private static readonly Color DarkCard = Color.FromRgb(0x22, 0x30, 0x2B);
    private static readonly Color DarkPage = Color.FromRgb(0x1A, 0x26, 0x22);

    internal static readonly Color DefaultLightAccent = Color.FromRgb(0x04, 0x78, 0x57);
    internal static readonly Color DefaultDarkAccent = Color.FromRgb(0x6F, 0xC7, 0xA6);

    internal static AccentTones ForLight(Color anchor)
    {
        var accent = EnsureLightAccent(anchor);
        var (hue, saturation, lightness) = ToHsl(accent);
        var strong = FromHsl(hue, Clamp(saturation * 0.95, 0, 1), lightness * 0.815);
        if (Contrast(strong, LightCard) < MinimumContrast)
        {
            strong = EnsureLightAccent(strong);
        }

        var wash = Blend(LightCard, accent, 0.06);
        var hover = Blend(LightCard, accent, 0.105);
        var selection = Blend(LightCard, accent, 0.22);
        return new AccentTones(
            accent,
            strong,
            strong,
            wash,
            BestForeground(accent),
            hover,
            selection);
    }

    internal static AccentTones ForDark(Color anchor)
    {
        var accent = EnsureDarkAccent(anchor);
        var (hue, saturation, lightness) = ToHsl(accent);
        var strong = FromHsl(
            hue,
            Clamp(saturation * 1.08, 0, 0.95),
            Math.Min(0.92, lightness + ((1 - lightness) * 0.214)));
        var wash = EnsureMaximumLuminance(
            FromHsl(hue, Clamp(saturation * 0.62, 0.18, 0.42), 0.175),
            0.06);
        var hover = EnsureMaximumLuminance(
            FromHsl(hue, Clamp(saturation * 0.38, 0.12, 0.32), 0.224),
            0.075);
        var selection = EnsureMaximumLuminance(
            FromHsl(hue, Clamp(saturation * 0.78, 0.22, 0.50), 0.259),
            0.095);
        return new AccentTones(
            accent,
            strong,
            accent,
            wash,
            BestForeground(accent),
            hover,
            selection);
    }

    private static Color EnsureLightAccent(Color color)
    {
        if (Contrast(color, LightCard) >= MinimumContrast &&
            Contrast(color, Colors.White) >= MinimumContrast)
        {
            return color;
        }

        var (hue, saturation, lightness) = ToHsl(color);
        for (var step = 0; step < 200; step++)
        {
            lightness = Math.Max(0, lightness - 0.005);
            var candidate = FromHsl(hue, saturation, lightness);
            if (Contrast(candidate, LightCard) >= MinimumContrast &&
                Contrast(candidate, Colors.White) >= MinimumContrast)
            {
                return candidate;
            }
        }

        return Colors.Black;
    }

    private static Color EnsureDarkAccent(Color color)
    {
        if (Contrast(color, DarkCard) >= MinimumContrast &&
            Contrast(color, DarkPage) >= MinimumContrast)
        {
            return color;
        }

        var (hue, saturation, lightness) = ToHsl(color);
        for (var step = 0; step < 200; step++)
        {
            lightness = Math.Min(1, lightness + 0.005);
            var candidate = FromHsl(hue, saturation, lightness);
            if (Contrast(candidate, DarkCard) >= MinimumContrast &&
                Contrast(candidate, DarkPage) >= MinimumContrast)
            {
                return candidate;
            }
        }

        return Colors.White;
    }

    private static Color EnsureMaximumLuminance(Color color, double maximumLuminance)
    {
        if (RelativeLuminance(color) <= maximumLuminance)
        {
            return color;
        }

        var (hue, saturation, lightness) = ToHsl(color);
        for (var step = 0; step < 200; step++)
        {
            lightness = Math.Max(0, lightness - 0.005);
            var candidate = FromHsl(hue, saturation, lightness);
            if (RelativeLuminance(candidate) <= maximumLuminance)
            {
                return candidate;
            }
        }

        return Colors.Black;
    }

    private static Color BestForeground(Color accent) =>
        Contrast(accent, Colors.Black) >= Contrast(accent, Colors.White)
            ? Colors.Black
            : Colors.White;

    private static Color Blend(Color background, Color overlay, double alpha)
    {
        return Color.FromRgb(
            Mix(background.R, overlay.R, alpha),
            Mix(background.G, overlay.G, alpha),
            Mix(background.B, overlay.B, alpha));
    }

    private static byte Mix(byte background, byte overlay, double alpha) =>
        ToByte((background * (1 - alpha)) + (overlay * alpha));

    private static double Contrast(Color first, Color second)
    {
        var firstLuminance = RelativeLuminance(first);
        var secondLuminance = RelativeLuminance(second);
        return (Math.Max(firstLuminance, secondLuminance) + 0.05)
            / (Math.Min(firstLuminance, secondLuminance) + 0.05);
    }

    private static double RelativeLuminance(Color color)
    {
        return (0.2126 * Linear(color.R))
            + (0.7152 * Linear(color.G))
            + (0.0722 * Linear(color.B));
    }

    private static double Linear(byte channel)
    {
        var value = channel / 255.0;
        return value <= 0.04045
            ? value / 12.92
            : Math.Pow((value + 0.055) / 1.055, 2.4);
    }

    private static (double Hue, double Saturation, double Lightness) ToHsl(Color color)
    {
        var red = color.R / 255.0;
        var green = color.G / 255.0;
        var blue = color.B / 255.0;
        var maximum = Math.Max(red, Math.Max(green, blue));
        var minimum = Math.Min(red, Math.Min(green, blue));
        var delta = maximum - minimum;
        var lightness = (maximum + minimum) / 2;

        if (delta == 0)
        {
            return (0, 0, lightness);
        }

        var saturation = lightness > 0.5
            ? delta / (2 - maximum - minimum)
            : delta / (maximum + minimum);
        double hue;
        if (maximum == red)
        {
            hue = 60 * (((green - blue) / delta) % 6);
        }
        else if (maximum == green)
        {
            hue = 60 * (((blue - red) / delta) + 2);
        }
        else
        {
            hue = 60 * (((red - green) / delta) + 4);
        }

        if (hue < 0)
        {
            hue += 360;
        }

        return (hue, saturation, lightness);
    }

    private static Color FromHsl(double hue, double saturation, double lightness)
    {
        saturation = Clamp(saturation, 0, 1);
        lightness = Clamp(lightness, 0, 1);

        if (saturation == 0)
        {
            var gray = ToByte(lightness * 255);
            return Color.FromRgb(gray, gray, gray);
        }

        var q = lightness < 0.5
            ? lightness * (1 + saturation)
            : lightness + saturation - (lightness * saturation);
        var p = (2 * lightness) - q;
        var normalizedHue = (hue % 360 + 360) % 360 / 360;
        return Color.FromRgb(
            ToByte(HueToChannel(p, q, normalizedHue + (1.0 / 3)) * 255),
            ToByte(HueToChannel(p, q, normalizedHue) * 255),
            ToByte(HueToChannel(p, q, normalizedHue - (1.0 / 3)) * 255));
    }

    private static double HueToChannel(double p, double q, double tint)
    {
        if (tint < 0)
        {
            tint += 1;
        }

        if (tint > 1)
        {
            tint -= 1;
        }

        if (tint < 1.0 / 6)
        {
            return p + ((q - p) * 6 * tint);
        }

        if (tint < 0.5)
        {
            return q;
        }

        if (tint < 2.0 / 3)
        {
            return p + ((q - p) * ((2.0 / 3) - tint) * 6);
        }

        return p;
    }

    private static double Clamp(double value, double minimum, double maximum) =>
        Math.Min(maximum, Math.Max(minimum, value));

    private static byte ToByte(double value) =>
        (byte)Math.Clamp((int)Math.Round(value, MidpointRounding.AwayFromZero), 0, 255);
}
