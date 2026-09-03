using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace EmoTracker.UI.Controls
{
    /// <summary>
    /// Applies a layout-affecting uniform scale, and costs nothing when the scale
    /// is 1.
    ///
    /// Replaces <see cref="LayoutTransformControl"/> in the layout DataTemplates.
    /// Every layout node was getting an LTC whether or not it scaled: a pack that
    /// declares 33 scales in total produced 113 of them in the live tree, each
    /// adding a visual plus a transformed measure pass, nested up to 17 deep.
    /// At scale 1 this measures and arranges the child directly.
    /// </summary>
    public class ScaleDecorator : Decorator
    {
        public static readonly StyledProperty<double> ScaleProperty =
            AvaloniaProperty.Register<ScaleDecorator, double>(nameof(Scale), 1.0);

        public double Scale
        {
            get => GetValue(ScaleProperty);
            set => SetValue(ScaleProperty, value);
        }

        static ScaleDecorator()
        {
            AffectsMeasure<ScaleDecorator>(ScaleProperty);
            ScaleProperty.Changed.AddClassHandler<ScaleDecorator>((x, _) => x.ApplyTransform());
        }

        // NaN/0/negative come from packs and from unset bindings; treat them as "no scale"
        // rather than collapsing the subtree to nothing.
        bool IsIdentity
        {
            get
            {
                double s = Scale;
                return double.IsNaN(s) || s <= 0 || s == 1.0;
            }
        }

        void ApplyTransform()
        {
            var child = Child;
            if (child == null) return;
            if (IsIdentity)
            {
                child.RenderTransform = null;
                return;
            }
            child.RenderTransformOrigin = RelativePoint.TopLeft;
            child.RenderTransform = new ScaleTransform(Scale, Scale);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);
            if (change.Property == ChildProperty)
                ApplyTransform();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            var child = Child;
            if (child == null) return default;

            if (IsIdentity)
            {
                child.Measure(availableSize);
                return child.DesiredSize;
            }

            double s = Scale;
            child.Measure(new Size(availableSize.Width / s, availableSize.Height / s));
            return new Size(child.DesiredSize.Width * s, child.DesiredSize.Height * s);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            var child = Child;
            if (child == null) return finalSize;

            if (IsIdentity)
            {
                child.Arrange(new Rect(finalSize));
                return finalSize;
            }

            double s = Scale;
            child.Arrange(new Rect(0, 0, finalSize.Width / s, finalSize.Height / s));
            return finalSize;
        }
    }
}
