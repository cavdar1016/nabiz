using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Nabiz
{
    /// <summary>Son ölçümlerin mini grafiği.</summary>
    internal sealed class Sparkline : Meter
    {
        /// <summary>Genişliğe sığan ölçüm sayısı.</summary>
        public int Points = 40;

        private readonly Queue<double> _history;
        private readonly double _minimumScale;
        private double _fromScale, _toScale, _scroll = 1;

        /// <param name="minimumScale">Grafiğin tepesi en az bu değer olur; boşta küçük oynamalar tavan yapmış gibi görünmez.</param>
        public Sparkline(Queue<double> history, double minimumScale)
        {
            _history = history;
            _minimumScale = minimumScale;
            _fromScale = _toScale = TargetScale();
        }

        // Kayarken sol kenar boş kalmasın diye görünenden bir nokta fazlası.
        private double[] Visible() => _history.Skip(_history.Count - Points - 1).ToArray();

        private double TargetScale() => Math.Max(_minimumScale, _history.Count == 0 ? 0 : Visible().Max());

        private double ShownScale => _fromScale + (_toScale - _fromScale) * _scroll;

        /// <summary>Geçmişe yeni nokta eklendikten sonra çağrılır; kayma baştan başlar.</summary>
        public void Advance()
        {
            _fromScale = ShownScale;
            _toScale = TargetScale();
            _scroll = 0;
        }

        /// <param name="progress">0: yeni nokta sağ kenarın dışında, 1: yerinde.</param>
        public void Scroll(double progress)
        {
            _scroll = progress;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (_history.Count < 2 || ActualWidth <= 0) return;
            double[] v = Visible();
            Color color = ((SolidColorBrush)Main).Color;
            Brush fill = Solid(Color.FromArgb(50, color.R, color.G, color.B));
            var pen = new Pen(Main, 1.3) { LineJoin = PenLineJoin.Round };
            pen.Freeze();
            double scale = Math.Max(1e-9, ShownScale);
            double step = ActualWidth / (Points - 1), height = ActualHeight - 2, shift = (1 - _scroll) * step;
            Point At(int i) => new Point(ActualWidth + shift - (v.Length - 1 - i) * step, 1 + height * (1 - Math.Min(1, v[i] / scale)));

            dc.PushClip(new RectangleGeometry(new Rect(0, 0, ActualWidth, ActualHeight)));
            var area = new StreamGeometry();
            using (var g = area.Open())
            {
                g.BeginFigure(new Point(At(0).X, ActualHeight), true, true);
                for (int i = 0; i < v.Length; i++) g.LineTo(At(i), false, false);
                g.LineTo(new Point(At(v.Length - 1).X, ActualHeight), false, false);
            }
            area.Freeze();
            dc.DrawGeometry(fill, null, area);

            var line = new StreamGeometry();
            using (var g = line.Open())
            {
                g.BeginFigure(At(0), false, false);
                for (int i = 1; i < v.Length; i++) g.LineTo(At(i), true, true);
            }
            line.Freeze();
            dc.DrawGeometry(null, pen, line);
            dc.Pop();
        }
    }
}
