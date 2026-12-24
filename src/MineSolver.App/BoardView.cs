using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MineSolver.Core;
using MineSolver.Vision;

namespace MineSolver.App;

/// <summary>Desenha o tabuleiro real (imagem) ou o interpretado (símbolos), com os mesmos destaques e a mesma malha.</summary>
internal sealed class BoardView : FrameworkElement
{
    private static readonly Typeface Face = new(new FontFamily("Consolas"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
    private static readonly Typeface Small = new("Segoe UI");
    private static readonly Color[] Digits = [Colors.Transparent, Color.FromRgb(5, 2, 222), Color.FromRgb(16, 131, 18), Color.FromRgb(220, 30, 30),
        Color.FromRgb(126, 30, 148), Color.FromRgb(125, 0, 0), Color.FromRgb(0, 125, 125), Colors.Black, Color.FromRgb(110, 110, 110)];
    private static readonly Color[] NightDigits = [Colors.Transparent, Color.FromRgb(120, 160, 255), Color.FromRgb(95, 207, 107), Color.FromRgb(255, 107, 107),
        Color.FromRgb(208, 140, 255), Color.FromRgb(255, 150, 130), Color.FromRgb(79, 209, 209), Color.FromRgb(225, 225, 225), Color.FromRgb(170, 170, 170)];
    private static readonly Brush Safe = Frozen(Color.FromRgb(0, 150, 70)), Mine = Frozen(Color.FromRgb(205, 30, 30)),
        Unsure = Frozen(Color.FromRgb(170, 0, 190)), Gold = Frozen(Color.FromRgb(214, 140, 0)), Conflict = Frozen(Color.FromRgb(240, 130, 0)), Text = Frozen(Color.FromRgb(90, 96, 110));

    public BitmapSource? Image { get; set; }
    public Reading? Reading { get; set; }
    public Analysis? Analysis { get; set; }
    /// <summary>Modo da partida: escolhe o símbolo das regiões não jogáveis. Sem modo conhecido, elas continuam com X.</summary>
    public GameMode? Mode { get; set; }
    public bool ShowSafe { get; set; } = true;
    public bool ShowMines { get; set; } = true;
    public bool ShowUnknown { get; set; } = true;
    public (int R, int C)? Hover { get; set; }
    public event Action<(int R, int C)?>? HoverChanged;

    public static Brush Frozen(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }

    private const double Margin0 = 22;

    private (double X, double Y, double Side)? Layout0()
    {
        if (Reading?.Board is not { } b) return null;
        var side = Math.Min((ActualWidth - Margin0 - 4) / b.Cols, (ActualHeight - Margin0 - 4) / b.Rows);
        if (side < 4) return null;
        side = Math.Min(side, 80);
        return (Margin0 + (ActualWidth - Margin0 - side * b.Cols) / 2, Margin0 + (ActualHeight - Margin0 - side * b.Rows) / 2, side);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        (int, int)? cell = null;
        if (Layout0() is { } l && Reading!.Board is { } b)
        {
            var p = e.GetPosition(this);
            int c = (int)Math.Floor((p.X - l.X) / l.Side), r = (int)Math.Floor((p.Y - l.Y) / l.Side);
            if (r >= 0 && r < b.Rows && c >= 0 && c < b.Cols) cell = (r, c);
        }
        if (cell != Hover) HoverChanged?.Invoke(cell);
    }

    protected override void OnMouseLeave(MouseEventArgs e) => HoverChanged?.Invoke(null);

    private static FormattedText Label(string s, Typeface face, double size, Brush brush)
        => new(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, face, size, brush, 1.0);

    private static void Center(DrawingContext dc, FormattedText t, double x, double y) => dc.DrawText(t, new Point(x - t.Width / 2, y - t.Height / 2));

    protected override void OnRender(DrawingContext dc)
    {
        dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize)); // recebe o mouse em toda a área
        if (Layout0() is not { } l || Reading is not { Board: { } b, Grid: { } g })
        {
            // Sem grade confiável ainda se mostra a captura inteira, para o usuário ver o que foi analisado.
            if (Image is null || ActualWidth < 10 || ActualHeight < 10) return;
            var k = Math.Min(ActualWidth / Image.PixelWidth, ActualHeight / Image.PixelHeight);
            double w = Image.PixelWidth * k, h = Image.PixelHeight * k;
            dc.DrawImage(Image, new Rect((ActualWidth - w) / 2, (ActualHeight - h) / 2, w, h));
            return;
        }
        var (x0, y0, s) = l;

        if (Image is not null)
        {
            var cut = new Int32Rect((int)Math.Round(g.Left), (int)Math.Round(g.Top), (int)Math.Round(g.Right - g.Left), (int)Math.Round(g.Bottom - g.Top));
            dc.DrawImage(new CroppedBitmap(Image, cut), new Rect(x0, y0, s * b.Cols, s * b.Rows));
        }

        // Numeração a partir de 1, igual à da lista de jogadas; pulada quando não cabe.
        var step = s >= 18 ? 1 : 5;
        var axis = Theme.Dark ? NightText : Text;
        for (var c = 0; c < b.Cols; c++) if (step == 1 || (c + 1) % step == 0) Center(dc, Label($"{c + 1}", Small, 10.5, axis), x0 + (c + .5) * s, y0 - 9);
        for (var r = 0; r < b.Rows; r++) if (step == 1 || (r + 1) % step == 0) Center(dc, Label($"{r + 1}", Small, 10.5, axis), x0 - 11, y0 + (r + .5) * s);

        for (var r = 0; r < b.Rows; r++)
            for (var c = 0; c < b.Cols; c++)
            {
                var q = new Rect(x0 + c * s, y0 + r * s, s, s);
                if (Image is null) Symbol(dc, b[r, c], q);
                Highlight(dc, b, r, c, q);
            }
        if (Image is null && ModeSymbols.Has(Mode)) foreach (var region in BlockedRegions.Find(b)) Emblem(dc, b, region, x0, y0, s);

        if (Hover is { } u) dc.DrawRectangle(null, new Pen(Theme.Dark && Image is null ? Brushes.White : Brushes.Black, 2) { DashStyle = DashStyles.Dash }, new Rect(x0 + u.C * s + 1, y0 + u.R * s + 1, s - 2, s - 2));
    }

    private static readonly Brush ClosedFace = Frozen(Color.FromRgb(214, 219, 228)), OpenFace = Frozen(Color.FromRgb(246, 247, 249)), UnknownFace = Frozen(Color.FromRgb(247, 226, 250));
    private static readonly Brush BlockedFace = Frozen(Color.FromRgb(196, 197, 200));
    private static readonly Pen Line = new(Frozen(Color.FromRgb(170, 176, 188)), 1);

    private static readonly Brush NightClosed = Frozen(Color.FromRgb(70, 76, 90)), NightOpen = Frozen(Color.FromRgb(40, 43, 52)),
        NightUnknown = Frozen(Color.FromRgb(74, 44, 82)), NightBlocked = Frozen(Color.FromRgb(56, 58, 66)), NightText = Frozen(Color.FromRgb(160, 167, 181));
    private static readonly Pen NightLine = new(Frozen(Color.FromRgb(90, 96, 112)), 1);

    /// <summary>Região não jogável: fundo contínuo no formato dela, contorno e um só símbolo do modo.</summary>
    private void Emblem(DrawingContext dc, VisualBoard b, BlockedRegion region, double x0, double y0, double s)
    {
        var face = Theme.Dark ? NightBlocked : BlockedFace;
        var shape = new GeometryGroup { FillRule = FillRule.Nonzero };
        foreach (var i in region.Cells) shape.Children.Add(new RectangleGeometry(new Rect(x0 + i % b.Cols * s, y0 + i / b.Cols * s, s, s)));
        dc.DrawGeometry(face, null, shape);
        foreach (var i in region.Cells)
        {
            int r = i / b.Cols, c = i % b.Cols;
            double x = x0 + c * s, y = y0 + r * s;
            void Edge(bool inside, double xa, double ya, double xb, double yb) { if (!inside) dc.DrawLine(Theme.Dark ? NightLine : Line, new Point(xa, ya), new Point(xb, yb)); }
            Edge(region.Cells.Contains(i - b.Cols), x, y, x + s, y);
            Edge(region.Cells.Contains(i + b.Cols), x, y + s, x + s, y + s);
            Edge(c > 0 && region.Cells.Contains(i - 1), x, y, x, y + s);
            Edge(c < b.Cols - 1 && region.Cells.Contains(i + 1), x + s, y, x + s, y + s);
        }
        ModeSymbols.Draw(dc, Mode!.Value, new Rect(x0 + region.Col * s, y0 + region.Row * s, region.Cols * s, region.Rows * s), Theme.Dark ? NightEmblem : EmblemInk);
    }

    private static readonly Brush EmblemInk = Frozen(Color.FromRgb(104, 110, 124)), NightEmblem = Frozen(Color.FromRgb(168, 175, 190));

    private static void Symbol(DrawingContext dc, VisualCell x, Rect q)
    {
        var unknown = x.Content == Content.Unknown && !x.IsBlocked;
        var night = Theme.Dark;
        dc.DrawRectangle(x.IsBlocked ? night ? NightBlocked : BlockedFace : x.Content == Content.Detonated ? Mine : unknown ? night ? NightUnknown : UnknownFace
            : x.Content == Content.Open ? night ? NightOpen : OpenFace : night ? NightClosed : ClosedFace, night ? NightLine : Line, q);
        double cx = q.X + q.Width / 2, cy = q.Y + q.Height / 2, s = q.Width;
        var ink = night ? Brushes.White : Brushes.Black;
        if (x.IsBlocked) { Center(dc, Label("X", Face, s * .6, night ? NightText : Text), cx, cy); return; }
        switch (x.Content)
        {
            case Content.Open when x.Number > 0: Center(dc, Label($"{x.Number}", Face, s * .72, Frozen((night ? NightDigits : Digits)[x.Number])), cx, cy); break;
            case Content.Question: Center(dc, Label("?", Face, s * .68, ink), cx, cy); break;
            case Content.Unknown: Center(dc, Label("U", Face, s * .6, Unsure), cx, cy); break;
            case Content.Treasure: Chest(dc, q); break;
            case Content.Detonated: dc.DrawEllipse(Brushes.Black, null, new Point(cx, cy), s * .24, s * .24); break;
            case Content.Flag:
                dc.DrawLine(new Pen(ink, Math.Max(1.5, s * .06)), new Point(cx + s * .06, cy - s * .26), new Point(cx + s * .06, cy + s * .26));
                dc.DrawGeometry(Frozen(Color.FromRgb(225, 50, 40)), null, Geometry.Parse(FormattableString.Invariant($"M {cx + s * .06},{cy - s * .28} L {cx - s * .24},{cy - s * .1} L {cx + s * .06},{cy + s * .06} Z")));
                break;
        }
    }

    private static void Chest(DrawingContext dc, Rect q)
    {
        var s = q.Width;
        dc.DrawRoundedRectangle(Gold, null, new Rect(q.X + s * .18, q.Y + s * .24, s * .64, s * .52), s * .14, s * .14);
        dc.DrawRectangle(Brushes.Black, null, new Rect(q.X + s * .18, q.Y + s * .44, s * .64, Math.Max(1, s * .05)));
        dc.DrawEllipse(Brushes.Black, null, new Point(q.X + s * .5, q.Y + s * .5), s * .07, s * .09);
    }

    private void Highlight(DrawingContext dc, VisualBoard b, int r, int c, Rect q)
    {
        var i = r * b.Cols + c;
        var w = Math.Max(2, q.Width * .07);
        void Frame(Brush color, double fill)
        {
            var tint = color.Clone(); tint.Opacity = fill;
            var inner = new Rect(q.X + w / 2 + .5, q.Y + w / 2 + .5, q.Width - w - 1, q.Height - w - 1);
            dc.DrawRectangle(tint, new Pen(color, w), inner);
        }
        double cx = q.X + q.Width / 2, cy = q.Y + q.Height / 2, k = q.Width * .17;
        if (Analysis?.Solution.Conflict.Contains(i) == true) Frame(Conflict, .35);
        var v = Analysis?.Solution.Verdicts[i] ?? Verdict.Undetermined;
        // A forma também diferencia: visto para segura, X para mina.
        if (v == Verdict.Safe && b.Cells[i].Content == Content.Flag && ShowSafe) Frame(Conflict, .3); // bandeira errada
        else if (v == Verdict.Safe && ShowSafe)
        {
            Frame(Safe, .28);
            if (b.Cells[i].Content == Content.Closed)
            {
                var pen = new Pen(Safe, w * 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(pen, new Point(cx - k, cy), new Point(cx - k * .2, cy + k * .8));
                dc.DrawLine(pen, new Point(cx - k * .2, cy + k * .8), new Point(cx + k * 1.2, cy - k * .9));
            }
        }
        else if (v == Verdict.Mine && ShowMines)
        {
            Frame(Mine, .24);
            if (b.Cells[i].Content == Content.Closed)
            {
                var pen = new Pen(Mine, w * 1.3) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                dc.DrawLine(pen, new Point(cx - k, cy - k), new Point(cx + k, cy + k));
                dc.DrawLine(pen, new Point(cx - k, cy + k), new Point(cx + k, cy - k));
            }
        }
        else if (b.Cells[i] is { Content: Content.Unknown, IsBlocked: false } && ShowUnknown) Frame(Unsure, .2);

        // Tesouro: losango onde ainda é possível; moldura dourada e baú onde está comprovado.
        if (Analysis?.Treasure is not { } hunt) return;
        if (hunt.Confirmed.Contains(i)) { Frame(Gold, .45); Chest(dc, q); }
        else if (hunt.Candidates.Contains(i))
        {
            var d = q.Width * (hunt.Candidates.Count <= 12 ? .26 : .13);
            dc.DrawGeometry(Gold, null, Geometry.Parse(FormattableString.Invariant($"M {cx},{cy - d} L {cx + d},{cy} L {cx},{cy + d} L {cx - d},{cy} Z")));
        }
    }
}
