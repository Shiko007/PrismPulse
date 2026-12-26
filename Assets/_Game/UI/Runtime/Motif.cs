using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    /// <summary>A small line drawing of a chapter's phenomenon.</summary>
    [UxmlElement]
    public partial class Motif : VisualElement
    {
        private static readonly Color Red = new Color32(0xFF, 0x3B, 0x4E, 255), Green = new Color32(0x2E, 0xE6, 0x6B, 255),
            Blue = new Color32(0x5B, 0x90, 0xFF, 255), Yellow = new Color32(0xFF, 0xD2, 0x3D, 255), White = new Color32(0xF4, 0xF7, 0xFF, 255);

        private int _chapter = 1;

        [UxmlAttribute]
        public int Chapter { get => _chapter; set { if (_chapter == value) return; _chapter = value; MarkDirtyRepaint(); } }

        public Motif()
        {
            AddToClassList("motif");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width < 1f || r.height < 1f) return;
            float s = Mathf.Min(r.width, r.height) / 24f;
            var glass = resolvedStyle.color;
            var pen = new Pen(context.painter2D, r.center - new Vector2(12f, 12f) * s, s, glass, 1.5f);
            switch (_chapter)
            {
                case 1:
                    pen.Line(3, 20, 21, 20);
                    pen.Color(White).Line(3, 5, 12, 19, 21, 5);
                    break;
                case 2:
                    pen.Line(6, 18, 18, 6);
                    pen.Color(White).Line(2, 12, 22, 12); pen.Line(12, 12, 12, 2);
                    break;
                case 3:
                    pen.Width(1.7f).Color(Red).Ring(12, 8.6f, 5.6f); pen.Color(Green).Ring(8.2f, 14.8f, 5.6f); pen.Color(Blue).Ring(15.8f, 14.8f, 5.6f);
                    pen.Color(White).Dot(12, 12.8f, 1.5f);
                    break;
                case 4:
                    pen.Begin(9, 3).To(15, 3).To(15, 21).To(9, 21).Close().Stroke();
                    pen.Color(White).Line(1.5f, 12, 9, 12); pen.Color(Green).Line(15, 12, 22.5f, 12);
                    break;
                case 5:
                    pen.Ring(6, 17, 4); pen.Ring(18, 17, 4);
                    pen.Color(White).Dot(18, 17, 1.7f);
                    pen.Begin(6, 9.5f).Curve(8, 3, 15, 3, 17.4f, 8.6f).Stroke(); pen.Line(13.8f, 8.2f, 17.6f, 9, 19.2f, 5.4f);
                    break;
                case 6:
                    pen.Begin(11, 4).To(19, 19).To(3, 19).Close().Stroke();
                    pen.Color(White).Line(1, 14.5f, 7.2f, 11.5f);
                    pen.Color(Red).Line(14.6f, 10.6f, 23, 9); pen.Color(Green).Line(15.8f, 13, 23, 13.4f); pen.Color(Blue).Line(17, 15.4f, 23, 18);
                    break;
                case 7:
                    pen.Line(6, 18, 18, 6);
                    pen.Color(Yellow).Line(2, 12, 11, 12); pen.Color(Red).Line(12, 12, 12, 2); pen.Color(Green).Line(13, 12, 22, 12);
                    break;
                case 8:
                    pen.Begin(4, 13).To(20, 13).To(20, 21).To(4, 21).Close().Stroke();
                    pen.Color(White).Line(4, 2, 12, 13, 14.6f, 21);
                    break;
                case 9:
                    pen.Begin(2, 15).Curve(9, 15, 8, 4, 14, 4).Curve(18, 4, 19, 6, 22, 6).Stroke();
                    pen.Begin(2, 21).Curve(14, 21, 12, 10, 15, 10).Curve(18, 10, 19, 12, 22, 12).Stroke();
                    pen.Color(White).Width(1.2f).Begin(2, 18).To(7, 17).To(10.5f, 12.5f).To(12.4f, 7).To(17, 7.6f).To(22, 9).Stroke();
                    break;
                default:
                    for (int i = 0; i < 6; i++)
                    {
                        float x = 3 + i * 3.6f, top = 7 - Mathf.Sin(i * 1.2f) * 3.4f;
                        pen.Color(Color.Lerp(glass, Blue, i / 6f)).Width(1.9f).Line(x, top, x, top + 10 + (i % 2) * 2.5f);
                    }
                    pen.Color(White).Width(1.3f).Line(2, 21.5f, 22, 21.5f);
                    break;
            }
        }
    }

    /// <summary>A soft vertical fade in the USS text colour, so text stays readable above the 3D scene.</summary>
    [UxmlElement]
    public partial class Fade : VisualElement
    {
        [UxmlAttribute] public bool FromTop { get; set; }

        public Fade()
        {
            AddToClassList("fade");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        private static readonly ushort[] Quad = { 0, 1, 2, 2, 1, 3, 2, 3, 4, 4, 3, 5 };

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (r.width < 1f || r.height < 1f) return;
            var solid = resolvedStyle.color;
            var mesh = context.Allocate(6, 12);
            for (int row = 0; row < 3; row++)
            {
                float t = row * 0.5f;
                var c = solid;
                // Eased: strong at the edge, gone at the other side.
                c.a *= FromTop ? (1f - t) * (1f - t) : t * (2f - t);
                for (int side = 0; side < 2; side++)
                    mesh.SetNextVertex(new Vertex { position = new Vector3(side * r.width, r.height * t, Vertex.nearZ), tint = c });
            }
            for (int i = 0; i < Quad.Length; i++) mesh.SetNextIndex(Quad[i]);
        }
    }
}
