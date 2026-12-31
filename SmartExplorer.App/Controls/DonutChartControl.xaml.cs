using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using SmartExplorer.App.ViewModels;

namespace SmartExplorer.App.Controls;

public partial class DonutChartControl : UserControl
{
    public static readonly DependencyProperty SegmentsProperty =
        DependencyProperty.Register(
            nameof(Segments),
            typeof(IEnumerable<StorageLegendItem>),
            typeof(DonutChartControl),
            new PropertyMetadata(null, OnSegmentsChanged));

    public static readonly DependencyProperty CenterTextProperty =
        DependencyProperty.Register(
            nameof(CenterText),
            typeof(string),
            typeof(DonutChartControl),
            new PropertyMetadata("0%", OnCenterTextChanged));

    public IEnumerable<StorageLegendItem>? Segments
    {
        get => (IEnumerable<StorageLegendItem>?)GetValue(SegmentsProperty);
        set => SetValue(SegmentsProperty, value);
    }

    public string CenterText
    {
        get => (string)GetValue(CenterTextProperty);
        set => SetValue(CenterTextProperty, value);
    }

    public DonutChartControl()
    {
        InitializeComponent();
        Loaded += (_, _) => Redraw();
    }

    private static void OnCenterTextChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is DonutChartControl chart)
            chart.PercentLabel.Text = e.NewValue as string ?? "0%";
    }

    private static void OnSegmentsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not DonutChartControl chart) return;

        if (e.OldValue is INotifyCollectionChanged oldCollection)
            oldCollection.CollectionChanged -= chart.OnCollectionChanged;

        if (e.NewValue is INotifyCollectionChanged newCollection)
            newCollection.CollectionChanged += chart.OnCollectionChanged;

        chart.Redraw();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Redraw();

    private void Redraw()
    {
        RingCanvas.Children.Clear();

        const double cx = 78;
        const double cy = 78;
        const double radius = 62;
        const double thickness = 18;

        // Background track ring
        var track = new Ellipse
        {
            Width = radius * 2,
            Height = radius * 2,
            Stroke = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#1E293B")),
            StrokeThickness = thickness
        };
        Canvas.SetLeft(track, cx - radius);
        Canvas.SetTop(track, cy - radius);
        RingCanvas.Children.Add(track);

        var items = Segments?.Where(s => s.Value > 0).ToList();
        if (items is null || items.Count == 0) return;

        double total = items.Sum(i => i.Value);
        if (total <= 0) return;

        double startAngle = -90;
        foreach (var item in items)
        {
            double sweep = item.Value / total * 359.5;
            if (sweep < 1.5) continue;

            var color = (Color)ColorConverter.ConvertFromString(item.ColorHex);
            var path = new System.Windows.Shapes.Path
            {
                Stroke = new SolidColorBrush(color),
                StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Flat,
                StrokeEndLineCap = PenLineCap.Flat,
                Data = CreateArcGeometry(cx, cy, radius, startAngle, startAngle + sweep)
            };

            RingCanvas.Children.Add(path);
            startAngle += sweep + 0.5;
        }
    }

    private static Geometry CreateArcGeometry(double cx, double cy, double radius, double startDeg, double endDeg)
    {
        double startRad = startDeg * Math.PI / 180.0;
        double endRad = endDeg * Math.PI / 180.0;

        var startPoint = new Point(cx + radius * Math.Cos(startRad), cy + radius * Math.Sin(startRad));
        var endPoint = new Point(cx + radius * Math.Cos(endRad), cy + radius * Math.Sin(endRad));
        bool isLargeArc = (endDeg - startDeg) > 180.0;

        var figure = new PathFigure { StartPoint = startPoint, IsClosed = false };
        figure.Segments.Add(new ArcSegment
        {
            Point = endPoint,
            Size = new Size(radius, radius),
            IsLargeArc = isLargeArc,
            SweepDirection = SweepDirection.Clockwise
        });

        var geometry = new PathGeometry();
        geometry.Figures.Add(figure);
        return geometry;
    }
}