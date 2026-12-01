using System;
using System.IO;
using System.Windows;
using IPhoneMirror.App.Services;

namespace IPhoneMirror.App;

public partial class MainWindow
{
    private GameMappingEngine? _gameMappingEngine;

    private void InitializeGameMapping()
    {
        if (Application.Current is App { IsUiPreviewMode: true }) return;

        var profilePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "iPhoneMirror",
            "game_mapping.json");

        var profile = GameMappingProfile.LoadOrCreateDefault(profilePath);
        _gameMappingEngine = new GameMappingEngine(
            profile,
            CaptureGameMappingRoute,
            () => _rawMouseInputEnabled);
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

        if (includeMouseMovement)
        {
            var virtualDesktop = (input.Mouse.Flags & 2) != 0;
            _gameMappingEngine.HandleRawMouseInput(
                input.Header.Device,
                input.Mouse.Flags,
                input.Mouse.LastX,
                input.Mouse.LastY,
                GetSystemMetrics(virtualDesktop ? 78 : 0),
                GetSystemMetrics(virtualDesktop ? 79 : 1));
        }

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
}
