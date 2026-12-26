using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    public enum IconKind
    {
        None, Back, Forward, Close, Settings, Undo, Restart, Hint, Star, StarEmpty, Lock, Later, Crystal, Check, Book, Calendar, Endless, Grid, Play
    }

    /// <summary>A vector icon drawn on a 24 x 24 grid. It takes the USS text colour.</summary>
    [UxmlElement]
    public partial class Icon : VisualElement
    {
        private IconKind _kind;

        [UxmlAttribute]
        public IconKind Kind
        {
            get => _kind;
            set { if (_kind == value) return; _kind = value; MarkDirtyRepaint(); }
        }

        public Icon()
        {
            AddToClassList("icon");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        public Icon(IconKind kind, string className = null) : this()
        {
            _kind = kind;
            if (className != null) AddToClassList(className);
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (_kind == IconKind.None || r.width < 1f || r.height < 1f) return;
            float s = Mathf.Min(r.width, r.height) / 24f;
            var pen = new Pen(context.painter2D, r.center - new Vector2(12f, 12f) * s, s, resolvedStyle.color);
            switch (_kind)
            {
                case IconKind.Back: pen.Line(14.5f, 5, 7.5f, 12, 14.5f, 19); break;
                case IconKind.Forward: pen.Line(9.5f, 5, 16.5f, 12, 9.5f, 19); break;
                case IconKind.Close: pen.Line(6, 6, 18, 18); pen.Line(18, 6, 6, 18); break;
                case IconKind.Settings:
                    pen.Line(4, 8, 11.5f, 8); pen.Line(16.5f, 8, 20, 8); pen.Ring(14, 8, 2.5f);
                    pen.Line(4, 16, 7.5f, 16); pen.Line(12.5f, 16, 20, 16); pen.Ring(10, 16, 2.5f);
                    break;
                case IconKind.Undo:
                    pen.Line(8, 4.5f, 4, 8.5f, 8, 12.5f);
                    pen.Begin(4.5f, 8.5f).To(14, 8.5f).Curve(18, 8.5f, 20, 11, 20, 14).Curve(20, 17, 18, 19.5f, 14, 19.5f).To(9, 19.5f).Stroke();
                    break;
                case IconKind.Restart:
                    pen.Arc(12, 12.5f, 7.5f, -50, 220);
                    pen.Line(17.2f, 2.6f, 17.2f, 7f, 12.8f, 7f);
                    break;
                case IconKind.Hint:
                    pen.Begin(9, 17).Curve(9, 14, 5.5f, 13, 5.5f, 9).Curve(5.5f, 5.2f, 8.4f, 2.8f, 12, 2.8f)
                       .Curve(15.6f, 2.8f, 18.5f, 5.2f, 18.5f, 9).Curve(18.5f, 13, 15, 14, 15, 17).Close().Stroke();
                    pen.Line(9.8f, 20.6f, 14.2f, 20.6f);
                    break;
                case IconKind.Star: pen.Star(12, 12.6f, 10.4f, true); break;
                case IconKind.StarEmpty: pen.Star(12, 12.6f, 10f, false); break;
                case IconKind.Lock:
                    pen.Begin(5.5f, 11).To(18.5f, 11).To(18.5f, 20).To(5.5f, 20).Close().Stroke();
                    pen.Begin(8.2f, 11).To(8.2f, 8).Curve(8.2f, 2.8f, 15.8f, 2.8f, 15.8f, 8).To(15.8f, 11).Stroke();
                    break;
                case IconKind.Later: pen.Begin(6.5f, 3.5f).To(17.5f, 3.5f).To(17.5f, 20.5f).To(12, 15.5f).To(6.5f, 20.5f).Close().Fill(); break;
                case IconKind.Crystal:
                    pen.Begin(12, 2.5f).To(18.5f, 9).To(12, 21.5f).To(5.5f, 9).Close().Stroke();
                    pen.Line(5.5f, 9, 18.5f, 9); pen.Line(9.2f, 9, 12, 21.5f, 14.8f, 9);
                    break;
                case IconKind.Check: pen.Line(5, 12.5f, 10, 17.5f, 19, 7); break;
                case IconKind.Book:
                    pen.Begin(12, 6).Curve(9.5f, 4, 6, 4, 3, 4.6f).To(3, 18.6f).Curve(6, 18, 9.5f, 18, 12, 20)
                       .Curve(14.5f, 18, 18, 18, 21, 18.6f).To(21, 4.6f).Curve(18, 4, 14.5f, 4, 12, 6).Close().Stroke();
                    pen.Line(12, 6, 12, 20);
                    break;
                case IconKind.Calendar:
                    pen.Begin(4, 5.5f).To(20, 5.5f).To(20, 20).To(4, 20).Close().Stroke();
                    pen.Line(4, 10, 20, 10); pen.Line(8.5f, 3, 8.5f, 7); pen.Line(15.5f, 3, 15.5f, 7);
                    pen.Dot(12, 15, 1.7f);
                    break;
                case IconKind.Endless:
                    pen.Begin(12, 12).Curve(9.5f, 8.5f, 8.2f, 7.5f, 6.5f, 7.5f).Curve(1.2f, 7.5f, 1.2f, 16.5f, 6.5f, 16.5f)
                       .Curve(8.2f, 16.5f, 9.5f, 15.5f, 12, 12).Curve(14.5f, 8.5f, 15.8f, 7.5f, 17.5f, 7.5f)
                       .Curve(22.8f, 7.5f, 22.8f, 16.5f, 17.5f, 16.5f).Curve(15.8f, 16.5f, 14.5f, 15.5f, 12, 12).Stroke();
                    break;
                case IconKind.Grid:
                    for (int i = 0; i < 4; i++)
                    {
                        float x = i % 2 == 0 ? 4 : 13.5f, y = i < 2 ? 4 : 13.5f;
                        pen.Begin(x, y).To(x + 6.5f, y).To(x + 6.5f, y + 6.5f).To(x, y + 6.5f).Close().Stroke();
                    }
                    break;
                case IconKind.Play: pen.Begin(8, 5).To(19, 12).To(8, 19).Close().Fill(); break;
            }
        }
    }

    /// <summary>Short drawing calls on a 24 x 24 grid.</summary>
    internal readonly struct Pen
    {
        private readonly Painter2D _p;
        private readonly Vector2 _origin;
        private readonly float _scale;

        public Pen(Painter2D painter, Vector2 origin, float scale, Color color, float width = 1.9f)
        {
            _p = painter;
            _origin = origin;
            _scale = scale;
            painter.strokeColor = color;
            painter.fillColor = color;
            painter.lineWidth = width * scale;
            painter.lineCap = LineCap.Round;
            painter.lineJoin = LineJoin.Round;
        }

        private Vector2 P(float x, float y) => _origin + new Vector2(x, y) * _scale;

        public Pen Color(Color color) { _p.strokeColor = color; _p.fillColor = color; return this; }
        public Pen Width(float width) { _p.lineWidth = width * _scale; return this; }
        public Pen Begin(float x, float y) { _p.BeginPath(); _p.MoveTo(P(x, y)); return this; }
        public Pen To(float x, float y) { _p.LineTo(P(x, y)); return this; }
        public Pen Curve(float ax, float ay, float bx, float by, float x, float y) { _p.BezierCurveTo(P(ax, ay), P(bx, by), P(x, y)); return this; }
        public Pen Close() { _p.ClosePath(); return this; }
        public void Stroke() => _p.Stroke();
        public void Fill() => _p.Fill();
        public void Line(float ax, float ay, float bx, float by) => Begin(ax, ay).To(bx, by).Stroke();
        public void Line(float ax, float ay, float bx, float by, float cx, float cy) => Begin(ax, ay).To(bx, by).To(cx, cy).Stroke();
        public void Arc(float x, float y, float radius, float from, float to)
        {
            _p.BeginPath();
            _p.Arc(P(x, y), radius * _scale, Angle.Degrees(from), Angle.Degrees(to));
            _p.Stroke();
        }
        public void Ring(float x, float y, float radius) => Arc(x, y, radius, 0, 360);
        public void Dot(float x, float y, float radius)
        {
            _p.BeginPath();
            _p.Arc(P(x, y), radius * _scale, Angle.Degrees(0), Angle.Degrees(360));
            _p.Fill();
        }
        public void Star(float x, float y, float radius, bool filled)
        {
            _p.BeginPath();
            for (int i = 0; i < 10; i++)
            {
                float a = (i * 36f - 90f) * Mathf.Deg2Rad, d = i % 2 == 0 ? radius : radius * 0.46f;
                var point = P(x + Mathf.Cos(a) * d, y + Mathf.Sin(a) * d);
                if (i == 0) _p.MoveTo(point); else _p.LineTo(point);
            }
            _p.ClosePath();
            if (filled) _p.Fill();
            // The outline rounds the points.
            _p.Stroke();
        }
    }
}
