using PrismPulse.Core.Light;
using UnityEngine;

namespace PrismPulse.Board
{
    /// <summary>The design palette, indexed by <see cref="LightColor"/>. Shader values are linear.</summary>
    public static class Palette
    {
        private static readonly Color[] Srgb =
        {
            Color.black, Hex(0xFF3B4E), Hex(0x2EE66B), Hex(0xFFD23D), Hex(0x3D7BFF), Hex(0xFF4FD8), Hex(0x35E0F0), Hex(0xF4F7FF)
        };
        // Pushed a little away from white, because glow and bloom wash colours out.
        private static readonly Vector4[] LinearLight = Build();

        public static Color Display(LightColor color) => Srgb[(int)color & 7];
        public static Vector4 Light(LightColor color) => LinearLight[(int)color & 7];

        /// <summary>Linear light scaled by a brightness, for HDR shader values.</summary>
        public static Vector4 Light(LightColor color, float gain, float alpha = 1)
        {
            var c = LinearLight[(int)color & 7];
            return new Vector4(c.x * gain, c.y * gain, c.z * gain, alpha);
        }

        public static Vector4 Linear(Color c, float alpha = 1)
        {
            var l = c.linear;
            return new Vector4(l.r, l.g, l.b, alpha);
        }

        private static Vector4[] Build()
        {
            var result = new Vector4[8];
            for (int i = 1; i < 8; i++)
            {
                var c = Srgb[i].linear;
                float grey = c.r * 0.3f + c.g * 0.5f + c.b * 0.2f;
                float s = i == 7 ? 1f : 1.12f;
                result[i] = new Vector4(
                    Mathf.Max(0, grey + (c.r - grey) * s), Mathf.Max(0, grey + (c.g - grey) * s), Mathf.Max(0, grey + (c.b - grey) * s), 1);
            }
            return result;
        }

        private static Color Hex(int rgb) => new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1);
    }
}
