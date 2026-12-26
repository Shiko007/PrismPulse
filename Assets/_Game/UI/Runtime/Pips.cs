using UnityEngine;
using UnityEngine.UIElements;

namespace PrismPulse.UI
{
    public enum PipShape { Shard, Card, Star }

    /// <summary>A row of small marks that shows progress: shards, story cards or stars. Takes the USS text colour.</summary>
    [UxmlElement]
    public partial class Pips : VisualElement
    {
        private int _count = 12;
        private int _filled;
        private int _fresh;
        private PipShape _shape;

        [UxmlAttribute] public int Count { get => _count; set { if (_count == value) return; _count = value; MarkDirtyRepaint(); } }
        [UxmlAttribute] public PipShape Shape { get => _shape; set { if (_shape == value) return; _shape = value; MarkDirtyRepaint(); } }

        public Pips()
        {
            AddToClassList("pips");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Draw;
        }

        /// <param name="fresh">1-based mark to draw larger because it is new, or 0.</param>
        public void Set(int filled, int fresh = 0)
        {
            if (_filled == filled && _fresh == fresh) return;
            _filled = filled;
            _fresh = fresh;
            MarkDirtyRepaint();
        }

        private void Draw(MeshGenerationContext context)
        {
            var r = contentRect;
            if (_count < 1 || r.width < 1f || r.height < 1f) return;
            float step = Mathf.Min(r.width / _count, r.height * 1.6f);
            float size = Mathf.Min(r.height, step * 0.92f);
            var p = context.painter2D;
            var on = resolvedStyle.color;
            var off = new Color(1f, 1f, 1f, 0.2f * on.a);
            float x0 = r.x + step * 0.5f;
            if (resolvedStyle.unityTextAlign == TextAnchor.MiddleCenter) x0 = r.center.x - step * (_count - 1) * 0.5f;
            for (int i = 0; i < _count; i++)
            {
                bool full = i < _filled;
                float h = size * (i + 1 == _fresh ? 0.5f : 0.38f);
                var pen = new Pen(p, new Vector2(x0 + step * i, r.center.y), 1f, full ? on : off, size * 0.09f);
                switch (_shape)
                {
                    case PipShape.Shard: pen.Begin(0, -h).To(h * 0.62f, -h * 0.25f).To(0, h).To(-h * 0.62f, -h * 0.25f).Close(); break;
                    case PipShape.Card: pen.Begin(-h * 0.62f, -h * 0.85f).To(h * 0.62f, -h * 0.85f).To(h * 0.62f, h * 0.85f).To(-h * 0.62f, h * 0.85f).Close(); break;
                    case PipShape.Star: pen.Star(0, h * 0.06f, h, true); continue;
                }
                p.Fill();
                p.Stroke();
            }
        }
    }
}
