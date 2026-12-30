using UnityEngine;

namespace Tirt.Core
{
    /// <summary>Color utility and WCAG contrast extensions.</summary>
    public static class ColorExtensions
    {
        /// <summary>Returns a copy of <paramref name="color"/> with the specified alpha.</summary>
        public static Color WithAlpha(this Color color, float alpha) => new(color.r, color.g, color.b, alpha);

        /// <summary>WCAG relative luminance (0 = black, 1 = white) of an sRGB colour, ignoring alpha.</summary>
        public static float RelativeLuminance(this Color color)
        {
            Color linear = color.linear;
            return 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
        }

        /// <summary>
        /// True when black text contrasts more than white text against <paramref name="background"/>, using the WCAG
        /// contrast ratio. Backgrounds lighter than about 18% luminance prefer dark text.
        /// </summary>
        public static bool PrefersDarkText(this Color background)
        {
            float luminance = background.RelativeLuminance();
            float contrastWithWhite = 1.05f / (luminance + 0.05f);
            float contrastWithBlack = (luminance + 0.05f) / 0.05f;
            return contrastWithBlack > contrastWithWhite;
        }

        /// <summary>WCAG contrast ratio between two colours, from 1 (identical) to 21 (black on white).</summary>
        public static float ContrastRatio(this Color a, Color b)
        {
            float la = a.RelativeLuminance();
            float lb = b.RelativeLuminance();
            return (Mathf.Max(la, lb) + 0.05f) / (Mathf.Min(la, lb) + 0.05f);
        }

        /// <summary>
        /// Lowers <paramref name="background"/>'s brightness, keeping its hue and saturation, only as far as needed for
        /// <paramref name="foreground"/> to reach <paramref name="minimumContrast"/>.
        /// </summary>
        public static Color DarkenUntilContrast(this Color background, Color foreground, float minimumContrast)
        {
            if (background.ContrastRatio(foreground) >= minimumContrast)
                return background;

            Color.RGBToHSV(background, out float hue, out float saturation, out float brightness);
            float low = 0f;
            float high = brightness;
            for (int i = 0; i < 12; i++)
            {
                float mid = (low + high) * 0.5f;
                if (Color.HSVToRGB(hue, saturation, mid).ContrastRatio(foreground) >= minimumContrast)
                    low = mid;
                else
                    high = mid;
            }

            return Color.HSVToRGB(hue, saturation, low).WithAlpha(background.a);
        }

        /// <summary>
        /// Blends <paramref name="color"/> toward white or black, whichever stands out more on
        /// <paramref name="background"/>, only as far as needed to reach <paramref name="minimumContrast"/>.
        /// </summary>
        public static Color PushUntilContrast(this Color color, Color background, float minimumContrast)
        {
            if (color.ContrastRatio(background) >= minimumContrast)
                return color;

            Color target = background.PrefersDarkText() ? Color.black : Color.white;
            float low = 0f;
            float high = 1f;
            for (int i = 0; i < 12; i++)
            {
                float mid = (low + high) * 0.5f;
                if (Color.Lerp(color, target, mid).ContrastRatio(background) >= minimumContrast)
                    high = mid;
                else
                    low = mid;
            }

            return Color.Lerp(color, target, high).WithAlpha(color.a);
        }
    }
}
