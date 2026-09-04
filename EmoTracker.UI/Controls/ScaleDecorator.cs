using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace EmoTracker.UI.Controls
{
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
