using PrismPulse.Core.Light;
using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    /// <summary>One line of the colour legend: lights run together and end in a crystal of the colour they make. Drawn on a 62 x 26 grid.</summary>
    [UxmlElement]
    public partial class Recipe : Drawing
    {
        private const float Middle = 13, Meet = 34, Gem = 51;

        // The colours of the board (Palette in the Board assembly, which the interface does not know).
        private static readonly Color32[] Lights =
        {
            new Color32(0, 0, 0, 255), new Color32(0xFF, 0x3B, 0x4E, 255), new Color32(0x2E, 0xE6, 0x6B, 255), new Color32(0xFF, 0xD2, 0x3D, 255),
            new Color32(0x3D, 0x7B, 0xFF, 255), new Color32(0xFF, 0x4F, 0xD8, 255), new Color32(0x35, 0xE0, 0xF0, 255), new Color32(0xF4, 0xF7, 0xFF, 255)
        };
        private static readonly LightColor[] Primaries = { LightColor.Red, LightColor.Green, LightColor.Blue };
        private static readonly Color Ink = new Color(0.04f, 0.04f, 0.11f, 0.92f);

        private LightColor _result = LightColor.White;
        private bool _symbols;

        /// <summary>The mixed colour. Its lights follow from it.</summary>
        [UxmlAttribute] public LightColor Result { get => _result; set { if (_result == value) return; _result = value; MarkDirtyRepaint(); } }
        /// <summary>Also draw the shape of each colour, as on the board.</summary>
        public bool Symbols { get => _symbols; set { if (_symbols == value) return; _symbols = value; MarkDirtyRepaint(); } }

        public Recipe() => AddToClassList("recipe");

        public static Color Shown(LightColor light) => Lights[(int)light & 7];

        protected override void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width < 1f || r.height < 1f) return;
            float s = Mathf.Min(r.width / 62f, r.height / 26f);
            var p = context.painter2D;
            var pen = new Pen(p, r.center - new Vector2(31f, Middle) * s, s, Color.white);
            var mixed = Shown(_result);

            int count = 0, k = 0;
            foreach (var light in Primaries) if ((_result & light) != 0) count++;
            // Wide and faint first, so the light glows.
            for (int layer = 0; layer < 3; layer++)
            {
                float width = layer == 0 ? 6.5f : layer == 1 ? 3.8f : 1.7f, alpha = layer == 0 ? 0.10f : layer == 1 ? 0.20f : 1f;
                p.lineCap = LineCap.Butt; // round ends would shine twice where the lights meet
                k = 0;
                foreach (var light in Primaries)
                {
                    if ((_result & light) == 0) continue;
                    float y = Y(k++, count);
                    pen.Width(width);
                    p.strokeGradient = Blend(Shown(light), mixed, alpha);
                    pen.Begin(6, y).Curve(20, y, 21, Middle, Meet, Middle).Stroke();
                }
                p.strokeGradient = null;
                // As bright as the lights are where they lie over each other, so no step shows.
                pen.Color(Faded(mixed, 1 - Mathf.Pow(1 - alpha, count))).Width(width).Line(Meet, Middle, Gem, Middle);
            }

            float dot = _symbols ? 4f : 3.1f;
            k = 0;
            foreach (var light in Primaries)
            {
                if ((_result & light) == 0) continue;
                float y = Y(k++, count);
                pen.Color(Faded(Shown(light), 0.22f)).Dot(6, y, dot + 1.8f);
                pen.Color(Shown(light)).Dot(6, y, dot);
                if (_symbols) Symbol(pen, light, 6, y, 3.4f);
                else pen.Color(new Color(1, 1, 1, 0.75f)).Dot(6, y, 1.2f);
            }

            pen.Color(Faded(mixed, 0.10f)).Dot(Gem, Middle, 10.5f);
            pen.Color(Faded(mixed, 0.16f)).Dot(Gem, Middle, 8.8f);
            pen.Color(new Color(0.06f, 0.07f, 0.16f, 1)).Dot(Gem, Middle, 7f);
            pen.Color(mixed).Width(1.5f).Ring(Gem, Middle, 7f);
            Facets(pen, 5f);
            pen.Color(mixed).Fill();
            if (_symbols) { Symbol(pen, _result, Gem, Middle, 5f); return; }
            Facets(pen, 2.7f);
            pen.Color(Color.Lerp(mixed, Color.white, 0.6f)).Fill();
        }

        private static float Y(int k, int count) => count == 2 ? (k == 0 ? 6f : 20f) : 4.5f + 8.5f * k;

        private static Color Faded(Color c, float alpha) { c.a = alpha; return c; }

        private static Gradient Blend(Color from, Color to, float alpha)
        {
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(from, 0), new GradientColorKey(from, 0.55f), new GradientColorKey(to, 1) },
                new[] { new GradientAlphaKey(alpha, 0), new GradientAlphaKey(alpha, 1) });
            return g;
        }

        /// <summary>The outline of a cut crystal, eight sides.</summary>
        private static void Facets(Pen pen, float radius)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = (i + 0.5f) * Mathf.PI / 4, x = Gem + Mathf.Cos(a) * radius, y = Middle + Mathf.Sin(a) * radius;
                if (i == 0) pen.Begin(x, y); else pen.To(x, y);
            }
            pen.Close();
        }

        /// <summary>The same shapes as SYMBOL in Fx.shader.</summary>
        private static void Symbol(Pen pen, LightColor light, float x, float y, float size)
        {
            pen.Color(Ink).Width(size * 0.12f);
            float s = size * 0.62f;
            switch (light)
            {
                case LightColor.Red: pen.Begin(x, y - s).To(x + s * 0.9f, y + s * 0.6f).To(x - s * 0.9f, y + s * 0.6f).Close().Fill(); break;
                case LightColor.Green: pen.Dot(x, y, s * 0.75f); break;
                case LightColor.Yellow: pen.Star(x, y, s, true); break;
                case LightColor.Blue: Bar(0, s * 0.68f, s * 0.68f); break;
                case LightColor.Magenta: pen.Begin(x, y - s).To(x + s * 0.75f, y).To(x, y + s).To(x - s * 0.75f, y).Close().Fill(); break;
                case LightColor.Cyan: Bar(-s * 0.45f, s * 0.85f, s * 0.24f); Bar(s * 0.45f, s * 0.85f, s * 0.24f); break;
                case LightColor.White: pen.Width(size * 0.24f).Ring(x, y, s * 0.72f); break;
            }
            void Bar(float dy, float w, float h) => pen.Begin(x - w, y + dy - h).To(x + w, y + dy - h).To(x + w, y + dy + h).To(x - w, y + dy + h).Close().Fill();
        }
    }
}
