using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using IPhoneMirror.App.Services;

namespace IPhoneMirror.App.Windows;

internal sealed class GameMappingOverlayWindow : Window
{
    private readonly Canvas _canvas = new() { IsHitTestVisible = false };
    private readonly nint _ownerHwnd;
    private bool _closed;

    internal bool IsClosed => _closed;

    internal GameMappingOverlayWindow(nint ownerHwnd)
    {
        _ownerHwnd = ownerHwnd;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Focusable = false;
        IsHitTestVisible = false;
        ResizeMode = ResizeMode.NoResize;
        Content = _canvas;

        SourceInitialized += (_, _) => ApplyClickThroughStyle();
        Closed += (_, _) => _closed = true;

        if (_ownerHwnd != 0)
        {
            new WindowInteropHelper(this).Owner = _ownerHwnd;
        }
    }

    private void ApplyClickThroughStyle()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == 0) return;
        const int gwlExStyle = -20;
        const nint wsExTransparent = 0x00000020;
        const nint wsExToolWindow = 0x00000080;
        const nint wsExNoActivate = 0x08000000;
        var exStyle = GetWindowLongPtr(hwnd, gwlExStyle);
        _ = SetWindowLongPtr(hwnd, gwlExStyle, exStyle | wsExTransparent | wsExToolWindow | wsExNoActivate);
    }

    internal void UpdateOverlay(nint targetWindowHwnd, GameMappingProfile profile, bool cameraLocked, bool visible)
    {
        if (_closed) return;

        if (!visible || !profile.Enabled || targetWindowHwnd == 0 || !GetWindowRect(targetWindowHwnd, out var rect))
        {
            if (IsVisible) Hide();
            return;
        }

        int pxW = rect.Right - rect.Left;
        int pxH = rect.Bottom - rect.Top;
        if (pxW <= 20 || pxH <= 20)
        {
            if (IsVisible) Hide();
            return;
        }

        if (!IsVisible) Show();

        var source = PresentationSource.FromVisual(this);
        double scaleX = source?.CompositionTarget?.TransformFromDevice.M11 ?? 1.0;
        double scaleY = source?.CompositionTarget?.TransformFromDevice.M22 ?? 1.0;

        double dipLeft = rect.Left * scaleX;
        double dipTop = rect.Top * scaleY;
        double dipWidth = pxW * scaleX;
        double dipHeight = pxH * scaleY;

        if (Math.Abs(Left - dipLeft) > 0.5) Left = dipLeft;
        if (Math.Abs(Top - dipTop) > 0.5) Top = dipTop;
        if (Math.Abs(Width - dipWidth) > 0.5) Width = dipWidth;
        if (Math.Abs(Height - dipHeight) > 0.5) Height = dipHeight;

        RenderMarkers(dipWidth, dipHeight, profile, cameraLocked);
    }

    private void RenderMarkers(double w, double h, GameMappingProfile profile, bool cameraLocked)
    {
        _canvas.Children.Clear();
        _canvas.Width = w;
        _canvas.Height = h;

        // Top HUD status pill
        var hudBorder = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(165, 16, 20, 28)),
            BorderBrush = new SolidColorBrush(cameraLocked ? Color.FromArgb(220, 74, 222, 128) : Color.FromArgb(180, 96, 165, 250)),
            BorderThickness = new Thickness(1.2),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(8, 3, 8, 3),
            Child = new TextBlock
            {
                Text = cameraLocked
                    ? "视角已锁定 (~/F2/Esc 解锁) · F8 重载 · F9 隐标点"
                    : "游戏映射就绪 (~/F2 锁视角) · F8 重载 · F9 隐标点",
                Foreground = Brushes.White,
                FontSize = 11,
                FontWeight = FontWeights.SemiBold
            }
        };
        Canvas.SetLeft(hudBorder, 10);
        Canvas.SetTop(hudBorder, 8);
        _canvas.Children.Add(hudBorder);

        // 1. WASD Virtual Joystick Circle
        var joy = profile.Joystick;
        if (joy.Enabled)
        {
            double cx = joy.CenterX * w;
            double cy = joy.CenterY * h;
            double rx = joy.Radius * w;
            double ry = joy.Radius * h;

            var ring = new Ellipse
            {
                Width = rx * 2,
                Height = ry * 2,
                Fill = new SolidColorBrush(Color.FromArgb(42, 56, 189, 248)),
                Stroke = new SolidColorBrush(Color.FromArgb(200, 56, 189, 248)),
                StrokeThickness = 1.6
            };
            Canvas.SetLeft(ring, cx - rx);
            Canvas.SetTop(ring, cy - ry);
            _canvas.Children.Add(ring);

            AddSmallLabel(cx, cy - ry + 10, "W");
            AddSmallLabel(cx, cy + ry - 10, "S");
            AddSmallLabel(cx - rx + 10, cy, "A");
            AddSmallLabel(cx + rx + 10, cy, "D");
            AddCoordTag(cx, cy, $"{joy.CenterX:F2},{joy.CenterY:F2}");
        }

        // 2. Camera Look Safe Zone
        var ml = profile.MouseLook;
        if (ml.Enabled)
        {
            double bx = (ml.CenterX - ml.SafeZoneHalfWidth) * w;
            double by = (ml.CenterY - ml.SafeZoneHalfHeight) * h;
            double bw = ml.SafeZoneHalfWidth * 2 * w;
            double bh = ml.SafeZoneHalfHeight * 2 * h;

            var box = new Rectangle
            {
                Width = Math.Max(10, bw),
                Height = Math.Max(10, bh),
                RadiusX = 8,
                RadiusY = 8,
                Fill = new SolidColorBrush(cameraLocked ? Color.FromArgb(24, 74, 222, 128) : Color.FromArgb(16, 148, 163, 184)),
                Stroke = new SolidColorBrush(cameraLocked ? Color.FromArgb(190, 74, 222, 128) : Color.FromArgb(130, 148, 163, 184)),
                StrokeThickness = 1.2,
                StrokeDashArray = new DoubleCollection { 4, 3 }
            };
            Canvas.SetLeft(box, bx);
            Canvas.SetTop(box, by);
            _canvas.Children.Add(box);

            var lookTag = new TextBlock
            {
                Text = cameraLocked ? "视角区 [已锁]" : "视角区 (~/F2)",
                Foreground = new SolidColorBrush(cameraLocked ? Color.FromArgb(230, 134, 239, 172) : Color.FromArgb(200, 226, 232, 240)),
                FontSize = 10,
                FontWeight = FontWeights.SemiBold
            };
            Canvas.SetLeft(lookTag, bx + 6);
            Canvas.SetTop(lookTag, by + 4);
            _canvas.Children.Add(lookTag);
        }

        // 3. Discrete & Mouse Buttons
        foreach (var btn in profile.Buttons)
        {
            if (!btn.Enabled) continue;
            double x = btn.X * w;
            double y = btn.Y * h;
            string shortKey = FormatShortKey(btn);
            bool isMouse = !string.IsNullOrWhiteSpace(btn.MouseButton);

            var pill = new Border
            {
                Background = new SolidColorBrush(isMouse ? Color.FromArgb(175, 234, 88, 12) : Color.FromArgb(170, 15, 23, 42)),
                BorderBrush = new SolidColorBrush(isMouse ? Color.FromArgb(230, 253, 186, 116) : Color.FromArgb(215, 226, 232, 240)),
                BorderThickness = new Thickness(1.3),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(6, 2, 6, 2),
                Child = new StackPanel
                {
                    Orientation = Orientation.Vertical,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Children =
                    {
                        new TextBlock
                        {
                            Text = shortKey,
                            Foreground = Brushes.White,
                            FontSize = 11,
                            FontWeight = FontWeights.Bold,
                            HorizontalAlignment = HorizontalAlignment.Center
                        },
                        new TextBlock
                        {
                            Text = $"{btn.X:F2},{btn.Y:F2}",
                            Foreground = new SolidColorBrush(Color.FromArgb(210, 203, 213, 225)),
                            FontSize = 8.5,
                            HorizontalAlignment = HorizontalAlignment.Center
                        }
                    }
                }
            };

            pill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(pill, x - pill.DesiredSize.Width / 2.0);
            Canvas.SetTop(pill, y - pill.DesiredSize.Height / 2.0);
            _canvas.Children.Add(pill);
        }
    }

    private void AddSmallLabel(double cx, double cy, string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            Foreground = Brushes.White,
            FontSize = 11,
            FontWeight = FontWeights.Bold
        };
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(tb, cx - tb.DesiredSize.Width / 2.0);
        Canvas.SetTop(tb, cy - tb.DesiredSize.Height / 2.0);
        _canvas.Children.Add(tb);
    }

    private void AddCoordTag(double cx, double cy, string text)
    {
        var tb = new TextBlock
        {
            Text = text,
            Foreground = new SolidColorBrush(Color.FromArgb(220, 224, 242, 254)),
            FontSize = 9.5
        };
        tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Canvas.SetLeft(tb, cx - tb.DesiredSize.Width / 2.0);
        Canvas.SetTop(tb, cy - tb.DesiredSize.Height / 2.0);
        _canvas.Children.Add(tb);
    }

    private static string FormatShortKey(GameButtonMapping btn)
    {
        if (!string.IsNullOrWhiteSpace(btn.MouseButton))
        {
            return btn.MouseButton.ToLowerInvariant() switch
            {
                "left" => "左键",
                "right" => "右键",
                "middle" => "中键",
                _ => btn.MouseButton
            };
        }

        return btn.VirtualKey switch
        {
            0x20 => "Space",
            0x10 or 0xA0 or 0xA1 => "Shift",
            0x11 or 0xA2 or 0xA3 => "Ctrl",
            0x12 or 0xA4 or 0xA5 => "Alt",
            0x09 => "Tab",
            >= 0x30 and <= 0x39 => ((char)btn.VirtualKey).ToString(),
            >= 0x41 and <= 0x5A => ((char)btn.VirtualKey).ToString(),
            >= 0x70 and <= 0x7B => $"F{btn.VirtualKey - 0x6F}",
            _ => string.IsNullOrWhiteSpace(btn.Name) ? $"VK{btn.VirtualKey}" : btn.Name
        };
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(nint hWnd, out NativeRect lpRect);

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);
}
