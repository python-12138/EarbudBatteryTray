// @AI-GEN
// Generator: CC
// Date: 2026-12-22
using System;
using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using EarbudBatteryTray.Presentation.ViewModels;

namespace EarbudBatteryTray.Presentation.Views
{
    public partial class MainWindow : Window
    {
        public MainViewModel ViewModel { get; }
        public bool ExitRequested { get; set; }

        private Point? _dragStartPoint;

        public MainWindow(MainViewModel vm)
        {
            InitializeComponent();
            ViewModel = vm;
            DataContext = vm;
        }

        private void DeviceCard_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is not Border card || e.OriginalSource is not DependencyObject source)
            {
                _dragStartPoint = null;
                return;
            }

            for (DependencyObject? element = source; element is not null && !ReferenceEquals(element, card); element = VisualTreeHelper.GetParent(element))
            {
                if (element is ButtonBase or TextBoxBase)
                {
                    _dragStartPoint = null;
                    return;
                }
            }

            _dragStartPoint = e.GetPosition(this);
        }

        private void DeviceCard_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (e.LeftButton != MouseButtonState.Pressed || _dragStartPoint is not Point startPoint ||
                sender is not Border card || card.DataContext is not ReadingVm reading)
                return;

            Point currentPoint = e.GetPosition(this);
            if (Math.Abs(currentPoint.X - startPoint.X) < SystemParameters.MinimumHorizontalDragDistance &&
                Math.Abs(currentPoint.Y - startPoint.Y) < SystemParameters.MinimumVerticalDragDistance)
                return;

            _dragStartPoint = null;
            card.BeginAnimation(OpacityProperty, new DoubleAnimation(0.62, TimeSpan.FromMilliseconds(100)));
            try
            {
                DragDrop.DoDragDrop(card, new DataObject(typeof(ReadingVm), reading), DragDropEffects.Move);
            }
            finally
            {
                card.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(180))
                {
                    EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
                });
            }
        }

        private void DeviceCard_DragOver(object sender, DragEventArgs e)
        {
            if (sender is Border card && e.Data.GetDataPresent(typeof(ReadingVm)) &&
                e.Data.GetData(typeof(ReadingVm)) is ReadingVm source &&
                card.DataContext is ReadingVm target && !ReferenceEquals(source, target))
            {
                e.Effects = DragDropEffects.Move;
                card.BorderBrush = Brushes.DodgerBlue;
                e.Handled = true;
                return;
            }

            e.Effects = DragDropEffects.None;
            e.Handled = true;
        }

        private void DeviceCard_DragLeave(object sender, DragEventArgs e)
        {
            if (sender is Border card) card.BorderBrush = Brushes.Transparent;
        }

        private void DeviceCard_Drop(object sender, DragEventArgs e)
        {
            if (sender is not Border card) return;
            card.BorderBrush = Brushes.Transparent;

            if (!e.Data.GetDataPresent(typeof(ReadingVm)) ||
                e.Data.GetData(typeof(ReadingVm)) is not ReadingVm source ||
                card.DataContext is not ReadingVm target)
                return;

            Point dropPoint = e.GetPosition(card);
            bool insertAfter = dropPoint.X >= card.ActualWidth / 2;
            ViewModel.MoveReading(source, target, insertAfter);
            e.Handled = true;
            AnimateDroppedCard(source);
        }

        private void AnimateDroppedCard(ReadingVm reading)
        {
            if (DeviceItemsControl.ItemContainerGenerator.ContainerFromItem(reading) is not DependencyObject container ||
                FindVisualChild<Border>(container) is not Border card ||
                card.RenderTransform is not TransformGroup transforms ||
                transforms.Children.Count < 2 ||
                transforms.Children[0] is not ScaleTransform scale ||
                transforms.Children[1] is not TranslateTransform translate)
                return;

            double restingScale = card.IsMouseOver ? 1.035 : 1;
            var spring = new BackEase { Amplitude = 0.25, EasingMode = EasingMode.EaseOut };
            var duration = TimeSpan.FromMilliseconds(240);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.92, restingScale, duration)
            {
                EasingFunction = spring,
                FillBehavior = FillBehavior.Stop
            });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.92, restingScale, duration)
            {
                EasingFunction = spring,
                FillBehavior = FillBehavior.Stop
            });
            translate.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-5, 0, duration)
            {
                EasingFunction = spring,
                FillBehavior = FillBehavior.Stop
            });
        }

        private static T? FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int index = 0; index < VisualTreeHelper.GetChildrenCount(parent); index++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, index);
                if (child is T match) return match;
                if (FindVisualChild<T>(child) is T descendant) return descendant;
            }
            return null;
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (!ExitRequested)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnClosing(e);
        }
    }
}
