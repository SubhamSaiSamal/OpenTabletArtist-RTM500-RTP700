using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using OpenTabletArtist.Helpers;

namespace OpenTabletArtist.Controls;

/// <summary>
/// A live vertical touch-strip / scrollbar gauge: a clean vertical line track with subtle end ticks,
/// a sliding marker dot with a fading motion trail streaming behind it, and subtle top/bottom direction
/// arrows when sliding up or down. Bound to a WheelEditor in the Touch Strip tab.
/// </summary>
public sealed class WheelGauge : Control
{
    private static readonly IBrush Track = new SolidColorBrush(Color.FromArgb(0x2E, 0x88, 0x88, 0x90));
    private static readonly IBrush Muted = new SolidColorBrush(Color.FromArgb(0x88, 0x88, 0x88, 0x90));
    private static readonly IBrush DotRing = Brushes.White;
    private static Typeface UiFace => AppFonts.UiTypeface();
    private static readonly Color FallbackAccent = Color.FromRgb(0xE0, 0x21, 0x8A);

    public static readonly StyledProperty<double?> PositionProperty =
        AvaloniaProperty.Register<WheelGauge, double?>(nameof(Position));
    public static readonly StyledProperty<bool> TurningClockwiseProperty =
        AvaloniaProperty.Register<WheelGauge, bool>(nameof(TurningClockwise));
    public static readonly StyledProperty<bool> TurningCounterClockwiseProperty =
        AvaloniaProperty.Register<WheelGauge, bool>(nameof(TurningCounterClockwise));
    public static readonly StyledProperty<IBrush?> AccentBrushProperty =
        AvaloniaProperty.Register<WheelGauge, IBrush?>(nameof(AccentBrush));

    public double? Position { get => GetValue(PositionProperty); set => SetValue(PositionProperty, value); }
    public bool TurningClockwise { get => GetValue(TurningClockwiseProperty); set => SetValue(TurningClockwiseProperty, value); }
    public bool TurningCounterClockwise { get => GetValue(TurningCounterClockwiseProperty); set => SetValue(TurningCounterClockwiseProperty, value); }
    public IBrush? AccentBrush { get => GetValue(AccentBrushProperty); set => SetValue(AccentBrushProperty, value); }

    private sealed class TrailDot { public double Norm; public double Life; }
    private readonly List<TrailDot> _trail = new();
    private double? _lastNorm;
    private double _speed;
    private DispatcherTimer? _decay;

    private const int MaxTrail = 16;
    private const double DecayPerTick = 0.08;

    static WheelGauge()
    {
        AffectsRender<WheelGauge>(PositionProperty, TurningClockwiseProperty,
            TurningCounterClockwiseProperty, AccentBrushProperty);
    }

    protected override Size MeasureOverride(Size availableSize) => new(78, 184);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == PositionProperty)
            OnPositionChanged(change.GetNewValue<double?>());
    }

    private void OnPositionChanged(double? value)
    {
        if (value is not double norm) { _lastNorm = null; return; }
        norm = Clamp01(norm);
        if (_lastNorm is double prev)
        {
            double d = Math.Abs(norm - prev);
            d = Math.Min(d, 1 - d);
            if (d > 0.0008)
            {
                _trail.Insert(0, new TrailDot { Norm = prev, Life = 1 });
                if (_trail.Count > MaxTrail) _trail.RemoveRange(MaxTrail, _trail.Count - MaxTrail);
                _speed = Math.Min(1.0, _speed + d * 4.0);
                EnsureDecayRunning();
            }
        }
        _lastNorm = norm;
    }

    private void EnsureDecayRunning()
    {
        if (_decay != null) return;
        _decay = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(33) };
        _decay.Tick += (_, _) =>
        {
            double decay = DecayPerTick * (1.0 - 0.55 * _speed);
            for (int i = _trail.Count - 1; i >= 0; i--)
            {
                _trail[i].Life -= decay;
                if (_trail[i].Life <= 0) _trail.RemoveAt(i);
            }
            _speed *= 0.85;
            if (_trail.Count == 0) { _speed = 0; _decay?.Stop(); _decay = null; }
            InvalidateVisual();
        };
        _decay.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _decay?.Stop();
        _decay = null;
        _trail.Clear();
        _lastNorm = null;
        _speed = 0;
    }

    public override void Render(DrawingContext ctx)
    {
        var accent = (AccentBrush as ISolidColorBrush)?.Color ?? FallbackAccent;
        var accentBrush = new SolidColorBrush(accent);
        var b = Bounds;
        double lineX = Math.Round(b.Width * 0.36);
        double topY = 24;
        double bottomY = b.Height - 24;
        if (bottomY <= topY) return;

        // Vertical line strip track + 1..8 numbered tick marks.
        var trackPen = new Pen(Track, 4, lineCap: PenLineCap.Round);
        var tickPen = new Pen(Track, 1.5, lineCap: PenLineCap.Round);
        var activeTickPen = new Pen(accentBrush, 2, lineCap: PenLineCap.Round);
        ctx.DrawLine(trackPen, new Point(lineX, topY), new Point(lineX, bottomY));

        int? activeStep = Position is double activeNorm
            ? Math.Clamp((int)Math.Floor(Clamp01(activeNorm) * 8.0) + 1, 1, 8)
            : null;

        for (int i = 0; i < 8; i++)
        {
            int labelNum = i + 1;
            double y = topY + (i / 7.0) * (bottomY - topY);
            bool isStepActive = activeStep == labelNum;
            ctx.DrawLine(isStepActive ? activeTickPen : tickPen,
                new Point(lineX - 5, y), new Point(lineX + 6, y));
            DrawCentered(ctx, new Point(lineX + 18, y), labelNum.ToString(CultureInfo.InvariantCulture),
                isStepActive ? 12 : 11, isStepActive ? accentBrush : Muted);
        }

        // Top / bottom slide indicators (highlight in accent when sliding that direction).
        DrawCentered(ctx, new Point(lineX, 11), "↑", 13, TurningCounterClockwise ? accentBrush : Muted);
        DrawCentered(ctx, new Point(lineX, b.Height - 11), "↓", 13, TurningClockwise ? accentBrush : Muted);

        // Fading motion trail along the vertical line.
        foreach (var dot in _trail)
        {
            double y = PointY(topY, bottomY, dot.Norm);
            byte a = (byte)(dot.Life * (0x60 + 0x70 * _speed));
            var brush = new SolidColorBrush(Color.FromArgb(a, accent.R, accent.G, accent.B));
            double r = (2 + 3 * dot.Life) * (1 + 0.35 * _speed);
            ctx.DrawEllipse(brush, null, new Point(lineX, y), r, r);
        }

        // Active marker dot on the vertical line, or a calm idle notch in the middle.
        if (Position is double norm)
        {
            double y = PointY(topY, bottomY, norm);
            var marker = new Point(lineX, y);
            if (_speed > 0.02)
            {
                byte g = (byte)(0x55 * _speed);
                double gr = 8 + 10 * _speed;
                ctx.DrawEllipse(new SolidColorBrush(Color.FromArgb(g, accent.R, accent.G, accent.B)), null, marker, gr, gr);
            }
            ctx.DrawEllipse(accentBrush, new Pen(DotRing, 2), marker, 6.5, 6.5);
        }
        else if (TurningClockwise || TurningCounterClockwise)
        {
            double y = TurningClockwise ? bottomY - 12 : topY + 12;
            ctx.DrawEllipse(accentBrush, new Pen(DotRing, 2), new Point(lineX, y), 6, 6);
        }
    }

    private static double PointY(double topY, double bottomY, double norm) =>
        topY + Clamp01(norm) * (bottomY - topY);

    private static double Clamp01(double v) => v < 0 ? 0 : v > 1 ? 1 : v;

    private static void DrawCentered(DrawingContext ctx, Point center, string text, double size, IBrush brush)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, UiFace, size, brush);
        ctx.DrawText(ft, new Point(center.X - ft.Width / 2, center.Y - ft.Height / 2));
    }
}
