using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using IPhoneMirror.App.Services;

namespace IPhoneMirror.App;

public partial class MainWindow
{
    private GameMappingEngine? _gameMappingEngine;
    private bool _gameRawMouseRegistered;
    private bool _gameCursorHidden;

    private bool IsGameCameraLocked => _gameMappingEngine?.IsCameraLocked == true;

    private void InitializeGameMapping()
    {
        if (Application.Current is App { IsUiPreviewMode: true }) return;

        var profilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "iPhoneMirror",
            "game_mapping.json");

        var profile = GameMappingProfile.LoadOrCreateDefault(profilePath);
        _gameMappingEngine = new GameMappingEngine(
            profilePath,
            profile,
            CaptureGameMappingRoute,
            ApplyGameCameraPlatformLock);
    }

    private void ApplyGameCameraPlatformLock(bool locked, nint previewHwnd)
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(() => ApplyGameCameraPlatformLock(locked, previewHwnd));
            return;
        }

        var mainHwnd = _windowSource?.Handle ?? 0;
        if (locked)
        {
            if (!_rawMouseInputEnabled && mainHwnd != 0 && !_gameRawMouseRegistered)
            {
                var devices = new[]
                {
                    new RawInputDevice
                    {
                        UsagePage = 0x01,
                        Usage = 0x02,
                        Flags = RidevInputSink | RidevNoLegacy,
                        Target = mainHwnd
                    }
                };
                _gameRawMouseRegistered = RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RawInputDevice>());
            }

            MainPreviewHost.SuppressMouseMove = true;
            MainPreviewHost.SuppressLegacyMouseButtons = true;

            var clipHwnd = previewHwnd != 0 ? previewHwnd : mainHwnd;
            if (clipHwnd != 0 && GameMappingGetClientRect(clipHwnd, out var rect))
            {
                var tl = new GameMappingPoint { X = rect.Left, Y = rect.Top };
                var br = new GameMappingPoint { X = rect.Right, Y = rect.Bottom };
                GameMappingClientToScreen(clipHwnd, ref tl);
                GameMappingClientToScreen(clipHwnd, ref br);
                var sr = new GameMappingRect { Left = tl.X, Top = tl.Y, Right = br.X, Bottom = br.Y };
                GameMappingClipCursor(ref sr);
            }

            if (!_gameCursorHidden)
            {
                GameMappingShowCursor(false);
                _gameCursorHidden = true;
            }
        }
        else
        {
            GameMappingClipCursorZero(IntPtr.Zero);
            if (_gameCursorHidden)
            {
                GameMappingShowCursor(true);
                _gameCursorHidden = false;
            }

            if (_gameRawMouseRegistered && !_rawMouseInputEnabled)
            {
                var devices = new[]
                {
                    new RawInputDevice
                    {
                        UsagePage = 0x01,
                        Usage = 0x02,
                        Flags = RidevRemove,
                        Target = 0
                    }
                };
                _ = RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf<RawInputDevice>());
                _gameRawMouseRegistered = false;
            }

            MainPreviewHost.SuppressMouseMove = _rawMouseInputEnabled;
            MainPreviewHost.SuppressLegacyMouseButtons = _rawMouseInputEnabled;
        }
    }

    private MappedTouchRoute? CaptureGameMappingRoute()
    {
        if (!Dispatcher.CheckAccess())
        {
            return Dispatcher.Invoke(CaptureGameMappingRoute);
        }

        if (_mappingClosing || !MappingFocusAllows() || _viewModel.GetMappingTargetStatus() != "MappingReady")
            return null;

        var geometry = MappingGeometry();
        var generation = _mappingGeneration;
        var foreground = _keyboardForegroundWindow();
        var focusGeneration = _mappingFocus?.Generation;
        var portrait = _viewModel.AppliedBluetoothPortraitMouseDirection;
        var landscape = _viewModel.AppliedBluetoothLandscapeMouseDirection;
        var reverseX = _viewModel.AppliedBluetoothMouseReverseHorizontal;
        var reverseY = _viewModel.AppliedBluetoothMouseReverseVertical;

        return _viewModel.CaptureMappingRoute(
            () => !_mappingClosing && generation == _mappingGeneration &&
                  foreground == _keyboardForegroundWindow() &&
                  focusGeneration == _mappingFocus?.Generation &&
                  MappingFocusAllows() && geometry == MappingGeometry(),
            (x, y) => BluetoothMouseOrientationMapper.MapNormalized(
                x, y, geometry.Width, geometry.Height, geometry.Rotation,
                portrait, landscape, reverseX, reverseY));
    }

    private bool TryHandleGameMappingKey(MappedKey key, bool down, nint window)
    {
        if (_gameMappingEngine is null || !_gameMappingEngine.IsEnabled || _mappingClosing)
            return false;

        if (!MappingFocusAllows() || _viewModel.GetMappingTargetStatus() != "MappingReady")
            return false;

        return _gameMappingEngine.HandleKeyEvent(key.VirtualKey, down, window != 0 ? window : (_windowSource?.Handle ?? 0));
    }

    private bool TryHandleGameRawMouseInput(RawInput input, bool includeMouseMovement)
    {
        if (_gameMappingEngine is null || !_gameMappingEngine.IsCameraLocked)
            return false;

        var virtualDesktop = (input.Mouse.Flags & 2) != 0;
        _gameMappingEngine.HandleRawMouseInput(
            input.Header.Device,
            input.Mouse.Flags,
            input.Mouse.LastX,
            input.Mouse.LastY,
            GetSystemMetrics(virtualDesktop ? 78 : 0),
            GetSystemMetrics(virtualDesktop ? 79 : 1),
            includeMouseMovement,
            input.Mouse.ButtonFlags);

        return true;
    }

    private void ReleaseGameMapping()
    {
        if (_gameMappingEngine is not null)
        {
            _ = _gameMappingEngine.ReleaseAllAsync();
        }
    }

    private void DisposeGameMapping()
    {
        var engine = _gameMappingEngine;
        _gameMappingEngine = null;
        if (engine is not null)
        {
            _ = engine.DisposeAsync();
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GameMappingRect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct GameMappingPoint { public int X, Y; }

    [DllImport("user32.dll", EntryPoint = "GetClientRect")]
    private static extern bool GameMappingGetClientRect(nint hWnd, out GameMappingRect lpRect);

    [DllImport("user32.dll", EntryPoint = "ClientToScreen")]
    private static extern bool GameMappingClientToScreen(nint hWnd, ref GameMappingPoint lpPoint);

    [DllImport("user32.dll", EntryPoint = "ClipCursor")]
    private static extern bool GameMappingClipCursor(ref GameMappingRect lpRect);

    [DllImport("user32.dll", EntryPoint = "ClipCursor")]
    private static extern bool GameMappingClipCursorZero(nint lpRect);

    [DllImport("user32.dll", EntryPoint = "ShowCursor")]
    private static extern int GameMappingShowCursor(bool bShow);
}
