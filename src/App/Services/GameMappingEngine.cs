using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace IPhoneMirror.App.Services;

public sealed class VirtualJoystickConfig
{
    public bool Enabled { get; set; } = true;
    public int UpVirtualKey { get; set; } = 0x57;     // W
    public int DownVirtualKey { get; set; } = 0x53;   // S
    public int LeftVirtualKey { get; set; } = 0x41;   // A
    public int RightVirtualKey { get; set; } = 0x44;  // D
    public int? WalkModifierVirtualKey { get; set; }  // Optional walk modifier (null by default so Shift can be Dash in Genshin)
    public int? SprintModifierVirtualKey { get; set; }
    public double CenterX { get; set; } = 0.15;
    public double CenterY { get; set; } = 0.76;
    public double Radius { get; set; } = 0.085;
    public double WalkRadiusRatio { get; set; } = 0.45;
    public double SprintRadiusRatio { get; set; } = 1.25;
    public int SmoothingMs { get; set; } = 45;
    public int TickIntervalMs { get; set; } = 16;
    public double MicroJitter { get; set; } = 0.0015;

    public void Validate()
    {
        CenterX = Math.Clamp(CenterX, 0.02, 0.98);
        CenterY = Math.Clamp(CenterY, 0.02, 0.98);
        Radius = Math.Clamp(Radius, 0.02, 0.35);
        WalkRadiusRatio = Math.Clamp(WalkRadiusRatio, 0.15, 0.95);
        SprintRadiusRatio = Math.Clamp(SprintRadiusRatio, 1.0, 1.8);
        SmoothingMs = Math.Clamp(SmoothingMs, 0, 250);
        TickIntervalMs = Math.Clamp(TickIntervalMs, 8, 50);
        MicroJitter = Math.Clamp(MicroJitter, 0.0, 0.01);
    }
}

public sealed class RelativeMouseLookConfig
{
    public bool Enabled { get; set; } = true;
    public int ToggleVirtualKey { get; set; } = 0xC0;     // '~' / '`'
    public int? AltToggleVirtualKey { get; set; } = 0x71; // F2 backup (works even under Chinese IME)
    public double CenterX { get; set; } = 0.65;
    public double CenterY { get; set; } = 0.45;
    public double SafeZoneHalfWidth { get; set; } = 0.18;
    public double SafeZoneHalfHeight { get; set; } = 0.24;
    public double SensitivityX { get; set; } = 0.00055;
    public double SensitivityY { get; set; } = 0.00055;
    public bool InvertY { get; set; }
    public int TickIntervalMs { get; set; } = 8;
    public int EdgeResetDelayMs { get; set; } = 8;
    public int IdleReleaseMs { get; set; } = 120;

    public void Validate()
    {
        CenterX = Math.Clamp(CenterX, 0.1, 0.9);
        CenterY = Math.Clamp(CenterY, 0.1, 0.9);
        SafeZoneHalfWidth = Math.Clamp(SafeZoneHalfWidth, 0.05, 0.45);
        SafeZoneHalfHeight = Math.Clamp(SafeZoneHalfHeight, 0.05, 0.45);
        SensitivityX = Math.Clamp(SensitivityX, 0.00005, 0.01);
        SensitivityY = Math.Clamp(SensitivityY, 0.00005, 0.01);
        TickIntervalMs = Math.Clamp(TickIntervalMs, 4, 33);
        EdgeResetDelayMs = Math.Clamp(EdgeResetDelayMs, 2, 40);
        IdleReleaseMs = Math.Clamp(IdleReleaseMs, 0, 5000);
    }
}

public sealed class GameButtonMapping
{
    public string Name { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;

    /// <summary>
    /// Win32 VirtualKey code (e.g. 69 = E, 81 = Q, 32 = Space, 160 = LeftShift).
    /// Set to 0 when using MouseButton instead.
    /// </summary>
    public int VirtualKey { get; set; }

    /// <summary>
    /// Optional mouse button trigger when camera is locked: "Left", "Right", or "Middle".
    /// </summary>
    public string? MouseButton { get; set; }

    public double X { get; set; } = 0.5;
    public double Y { get; set; } = 0.5;

    /// <summary>
    /// "hold" (press down while key/button is held, release on key up — ideal for Attack/Charged Attack, E skill, Dash, Jump)
    /// or "tap" (quick tap on press).
    /// </summary>
    public string Mode { get; set; } = "hold";

    public int TapDurationMs { get; set; } = 45;
    public double MicroJitter { get; set; } = 0.0015;

    public void Validate()
    {
        X = Math.Clamp(X, 0.01, 0.99);
        Y = Math.Clamp(Y, 0.01, 0.99);
        TapDurationMs = Math.Clamp(TapDurationMs, 20, 400);
        MicroJitter = Math.Clamp(MicroJitter, 0.0, 0.01);
        Mode = string.Equals(Mode, "tap", StringComparison.OrdinalIgnoreCase) ? "tap" : "hold";
        if (!string.IsNullOrWhiteSpace(MouseButton))
        {
            MouseButton = MouseButton.Trim();
        }
    }
}

public sealed class GameMappingProfile
{
    public int SchemaVersion { get; set; } = 2;
    public string Name { get; set; } = "Genshin Impact PC-Style Preset";
    public bool Enabled { get; set; } = true;
    public bool ShowOverlay { get; set; } = true;
    public int ToggleOverlayVirtualKey { get; set; } = 0x78;
    public int ReloadVirtualKey { get; set; } = 0x77; // F8 hot-reload JSON without restarting app
    public VirtualJoystickConfig Joystick { get; set; } = new();
    public RelativeMouseLookConfig MouseLook { get; set; } = new();
    public List<GameButtonMapping> Buttons { get; set; } = [];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static List<GameButtonMapping> CreateDefaultGenshinButtons() =>
    [
        new() { Name = "普攻/重击 (鼠标左键)", MouseButton = "Left", X = 0.89, Y = 0.78, Mode = "hold" },
        new() { Name = "冲刺/闪避 (鼠标右键)", MouseButton = "Right", X = 0.79, Y = 0.85, Mode = "hold" },
        new() { Name = "冲刺/闪避 (左Shift)", VirtualKey = 0xA0, X = 0.79, Y = 0.85, Mode = "hold" },
        new() { Name = "跳跃/滑翔 (Space)", VirtualKey = 0x20, X = 0.93, Y = 0.62, Mode = "hold" },
        new() { Name = "元素战技 (E 点按/长按)", VirtualKey = 0x45, X = 0.78, Y = 0.68, Mode = "hold" },
        new() { Name = "元素爆发 (Q)", VirtualKey = 0x51, X = 0.70, Y = 0.80, Mode = "tap" },
        new() { Name = "交互/拾取 (F)", VirtualKey = 0x46, X = 0.63, Y = 0.50, Mode = "tap" },
        new() { Name = "1号角色 (1)", VirtualKey = 0x31, X = 0.93, Y = 0.28, Mode = "tap" },
        new() { Name = "2号角色 (2)", VirtualKey = 0x32, X = 0.93, Y = 0.37, Mode = "tap" },
        new() { Name = "3号角色 (3)", VirtualKey = 0x33, X = 0.93, Y = 0.46, Mode = "tap" },
        new() { Name = "4号角色 (4)", VirtualKey = 0x34, X = 0.93, Y = 0.55, Mode = "tap" },
        new() { Name = "弓箭瞄准 (R)", VirtualKey = 0x52, X = 0.72, Y = 0.62, Mode = "tap" },
        new() { Name = "地图 (M)", VirtualKey = 0x4D, X = 0.09, Y = 0.14, Mode = "tap" },
        new() { Name = "背包 (B)", VirtualKey = 0x42, X = 0.84, Y = 0.08, Mode = "tap" },
        new() { Name = "角色 (C)", VirtualKey = 0x43, X = 0.89, Y = 0.08, Mode = "tap" }
    ];

    public void Validate()
    {
        Joystick ??= new VirtualJoystickConfig();
        MouseLook ??= new RelativeMouseLookConfig();
        Buttons ??= [];
        Joystick.Validate();
        MouseLook.Validate();
        foreach (var b in Buttons) b.Validate();
    }

    public static GameMappingProfile LoadOrCreateDefault(string path)
    {
        GameMappingProfile? loaded = null;
        bool needsSave = false;

        if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
        {
            try
            {
                var json = File.ReadAllText(path);
                loaded = JsonSerializer.Deserialize<GameMappingProfile>(json, JsonOptions);
            }
            catch
            {
            }
        }

        if (loaded is null)
        {
            loaded = new GameMappingProfile
            {
                Buttons = CreateDefaultGenshinButtons()
            };
            needsSave = true;
        }
        else if (loaded.SchemaVersion < 2)
        {
            loaded.SchemaVersion = 2;
            loaded.Name = "Genshin Impact PC-Style Preset";
            loaded.ReloadVirtualKey = 0x77;
            loaded.MouseLook.AltToggleVirtualKey ??= 0x71;
            loaded.Joystick.WalkModifierVirtualKey = null;
            if (loaded.Buttons is null || loaded.Buttons.Count == 0)
            {
                loaded.Buttons = CreateDefaultGenshinButtons();
            }
            needsSave = true;
        }

        loaded.Validate();

        if (needsSave && !string.IsNullOrWhiteSpace(path))
        {
            try
            {
                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.WriteAllText(path, JsonSerializer.Serialize(loaded, JsonOptions));
            }
            catch
            {
            }
        }

        return loaded;
    }
}

internal sealed class VirtualJoystickController : IAsyncDisposable
{
    private readonly Func<MappedTouchRoute?> _routeFactory;
    private readonly object _stateLock = new();
    private VirtualJoystickConfig _config;

    private bool _upPressed;
    private bool _downPressed;
    private bool _leftPressed;
    private bool _rightPressed;
    private bool _walkHeld;
    private bool _sprintHeld;

    private double _currentX;
    private double _currentY;
    private double _targetX;
    private double _targetY;

    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;

    internal VirtualJoystickController(Func<MappedTouchRoute?> routeFactory, VirtualJoystickConfig config)
    {
        _routeFactory = routeFactory ?? throw new ArgumentNullException(nameof(routeFactory));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _config.Validate();
    }

    internal void UpdateConfig(VirtualJoystickConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        lock (_stateLock) _config = config;
    }

    internal bool HandleKey(int virtualKey, bool isDown)
    {
        bool startLoop = false;
        bool stopLoop = false;

        lock (_stateLock)
        {
            if (!_config.Enabled) return false;

            bool matched = false;
            if (virtualKey == _config.UpVirtualKey) { _upPressed = isDown; matched = true; }
            else if (virtualKey == _config.DownVirtualKey) { _downPressed = isDown; matched = true; }
            else if (virtualKey == _config.LeftVirtualKey) { _leftPressed = isDown; matched = true; }
            else if (virtualKey == _config.RightVirtualKey) { _rightPressed = isDown; matched = true; }
            else if (_config.WalkModifierVirtualKey.HasValue && virtualKey == _config.WalkModifierVirtualKey.Value)
            {
                _walkHeld = isDown;
                if (HasDirectionLocked()) RecomputeTargetLocked();
                return false;
            }
            else if (_config.SprintModifierVirtualKey.HasValue && virtualKey == _config.SprintModifierVirtualKey.Value)
            {
                _sprintHeld = isDown;
                if (HasDirectionLocked()) RecomputeTargetLocked();
                return false;
            }

            if (!matched) return false;

            if (HasDirectionLocked())
            {
                RecomputeTargetLocked();
                if (_loopCts is null) startLoop = true;
            }
            else if (_loopCts is not null)
            {
                stopLoop = true;
            }
        }

        if (startLoop) StartLoop();
        else if (stopLoop) _ = ReleaseAsync();
        return true;
    }

    internal async Task ReleaseAsync()
    {
        CancellationTokenSource? cts;
        Task? task;
        lock (_stateLock)
        {
            _upPressed = _downPressed = _leftPressed = _rightPressed = _walkHeld = _sprintHeld = false;
            cts = _loopCts;
            task = _loopTask;
            _loopCts = null;
            _loopTask = null;
        }

        if (cts is not null) { try { cts.Cancel(); } catch { } }
        if (task is not null) { try { await task.ConfigureAwait(false); } catch { } }
        cts?.Dispose();
    }

    private void StartLoop()
    {
        lock (_stateLock)
        {
            if (_loopCts is not null) return;
            _loopCts = new CancellationTokenSource();
            var ct = _loopCts.Token;
            _loopTask = Task.Run(() => RunLoopAsync(ct), ct);
        }
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        var route = _routeFactory();
        if (route is null || !route.IsCurrent())
        {
            ClearLoopHandle();
            return;
        }

        VirtualJoystickConfig cfg;
        double startX, startY;
        lock (_stateLock)
        {
            cfg = _config;
            var jx = cfg.MicroJitter > 0 ? (Random.Shared.NextDouble() * 2.0 - 1.0) * cfg.MicroJitter : 0.0;
            var jy = cfg.MicroJitter > 0 ? (Random.Shared.NextDouble() * 2.0 - 1.0) * cfg.MicroJitter : 0.0;
            startX = Math.Clamp(cfg.CenterX + jx, 0.0, 1.0);
            startY = Math.Clamp(cfg.CenterY + jy, 0.0, 1.0);
            _currentX = startX;
            _currentY = startY;
        }

        bool touchDown = false;
        double lastMappedX = startX, lastMappedY = startY;
        try
        {
            (lastMappedX, lastMappedY) = route.Transform(startX, startY);
            await route.SendAsync("down", lastMappedX, lastMappedY, ct).ConfigureAwait(false);
            touchDown = true;

            using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(cfg.TickIntervalMs));
            var sw = Stopwatch.StartNew();
            long lastMs = 0;

            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                if (!route.IsCurrent()) break;
                long nowMs = sw.ElapsedMilliseconds;
                double dtMs = Math.Max(1.0, nowMs - lastMs);
                lastMs = nowMs;

                double nextX, nextY;
                bool changed;
                lock (_stateLock)
                {
                    if (!HasDirectionLocked()) break;
                    double alpha = _config.SmoothingMs <= 0 ? 1.0 : Math.Clamp(dtMs / _config.SmoothingMs, 0.15, 1.0);
                    nextX = _currentX + (_targetX - _currentX) * alpha;
                    nextY = _currentY + (_targetY - _currentY) * alpha;
                    changed = Math.Abs(nextX - _currentX) > 1e-4 || Math.Abs(nextY - _currentY) > 1e-4;
                    if (changed) { _currentX = nextX; _currentY = nextY; }
                }

                if (changed)
                {
                    (lastMappedX, lastMappedY) = route.Transform(nextX, nextY);
                    await route.SendAsync("move", lastMappedX, lastMappedY, ct).ConfigureAwait(false);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch { }
        finally
        {
            if (touchDown)
            {
                try { await route.SendAsync("up", lastMappedX, lastMappedY, CancellationToken.None).ConfigureAwait(false); }
                catch { }
            }
            ClearLoopHandle();
        }
    }

    private void ClearLoopHandle()
    {
        lock (_stateLock)
        {
            if (_loopTask is not null && _loopTask.IsCompleted)
            {
                _loopCts?.Dispose();
                _loopCts = null;
                _loopTask = null;
            }
        }
    }

    private bool HasDirectionLocked()
    {
        int dx = (_rightPressed ? 1 : 0) - (_leftPressed ? 1 : 0);
        int dy = (_downPressed ? 1 : 0) - (_upPressed ? 1 : 0);
        return dx != 0 || dy != 0;
    }

    private void RecomputeTargetLocked()
    {
        double dx = (_rightPressed ? 1 : 0) - (_leftPressed ? 1 : 0);
        double dy = (_downPressed ? 1 : 0) - (_upPressed ? 1 : 0);
        double len = Math.Sqrt(dx * dx + dy * dy);
        if (len > 0) { dx /= len; dy /= len; }

        double r = _config.Radius;
        if (_walkHeld) r *= _config.WalkRadiusRatio;
        else if (_sprintHeld) r *= _config.SprintRadiusRatio;

        _targetX = Math.Clamp(_config.CenterX + dx * r, 0.0, 1.0);
        _targetY = Math.Clamp(_config.CenterY + dy * r, 0.0, 1.0);
    }

    public async ValueTask DisposeAsync() => await ReleaseAsync().ConfigureAwait(false);
}

internal sealed class GameButtonController : IAsyncDisposable
{
    private readonly Func<MappedTouchRoute?> _routeFactory;
    private readonly object _stateLock = new();
    private readonly Dictionary<string, (MappedTouchRoute Route, double X, double Y)> _activeHolds = [];
    private List<GameButtonMapping> _buttons = [];

    internal GameButtonController(Func<MappedTouchRoute?> routeFactory, List<GameButtonMapping> buttons)
    {
        _routeFactory = routeFactory ?? throw new ArgumentNullException(nameof(routeFactory));
        UpdateButtons(buttons);
    }

    internal void UpdateButtons(List<GameButtonMapping> buttons)
    {
        lock (_stateLock)
        {
            _buttons = buttons is null ? [] : [.. buttons];
        }
    }

    internal bool HandleKey(int virtualKey, bool isDown)
    {
        GameButtonMapping? match = null;
        lock (_stateLock)
        {
            foreach (var b in _buttons)
            {
                if (!b.Enabled || !string.IsNullOrWhiteSpace(b.MouseButton)) continue;
                if (MatchesVirtualKey(b.VirtualKey, virtualKey))
                {
                    match = b;
                    break;
                }
            }
        }

        if (match is null) return false;
        DispatchButton($"vk:{match.VirtualKey}", match, isDown);
        return true;
    }

    internal bool HandleMouseButton(string buttonName, bool isDown)
    {
        GameButtonMapping? match = null;
        lock (_stateLock)
        {
            foreach (var b in _buttons)
            {
                if (!b.Enabled || string.IsNullOrWhiteSpace(b.MouseButton)) continue;
                if (string.Equals(b.MouseButton, buttonName, StringComparison.OrdinalIgnoreCase))
                {
                    match = b;
                    break;
                }
            }
        }

        if (match is null) return false;
        DispatchButton($"mb:{buttonName.ToLowerInvariant()}", match, isDown);
        return true;
    }

    private static bool MatchesVirtualKey(int configuredVk, int incomingVk)
    {
        if (configuredVk == incomingVk) return true;
        // Treat generic Shift (0x10) as matching LShift (0xA0) / RShift (0xA1), and vice versa.
        if (configuredVk == 0x10 && incomingVk is 0xA0 or 0xA1) return true;
        if (configuredVk is 0xA0 or 0xA1 && incomingVk == 0x10) return true;
        return false;
    }

    private void DispatchButton(string id, GameButtonMapping mapping, bool isDown)
    {
        if (string.Equals(mapping.Mode, "tap", StringComparison.OrdinalIgnoreCase))
        {
            if (isDown) _ = RunTapAsync(mapping);
            return;
        }

        if (isDown)
        {
            lock (_stateLock)
            {
                if (_activeHolds.ContainsKey(id)) return; // ignore key-repeat
            }
            _ = BeginHoldAsync(id, mapping);
        }
        else
        {
            _ = EndHoldAsync(id);
        }
    }

    private async Task RunTapAsync(GameButtonMapping mapping)
    {
        var route = _routeFactory();
        if (route is null || !route.IsCurrent()) return;

        var (nx, ny) = ApplyJitter(mapping.X, mapping.Y, mapping.MicroJitter);
        var (tx, ty) = route.Transform(nx, ny);
        bool downSent = false;
        try
        {
            await route.SendAsync("down", tx, ty, CancellationToken.None).ConfigureAwait(false);
            downSent = true;
            await Task.Delay(mapping.TapDurationMs).ConfigureAwait(false);
        }
        catch { }
        finally
        {
            if (downSent)
            {
                try { await route.SendAsync("up", tx, ty, CancellationToken.None).ConfigureAwait(false); }
                catch { }
            }
        }
    }

    private async Task BeginHoldAsync(string id, GameButtonMapping mapping)
    {
        var route = _routeFactory();
        if (route is null || !route.IsCurrent()) return;

        var (nx, ny) = ApplyJitter(mapping.X, mapping.Y, mapping.MicroJitter);
        var (tx, ty) = route.Transform(nx, ny);
        lock (_stateLock)
        {
            if (_activeHolds.ContainsKey(id)) return;
            _activeHolds[id] = (route, tx, ty);
        }

        try
        {
            await route.SendAsync("down", tx, ty, CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            lock (_stateLock) _activeHolds.Remove(id);
        }
    }

    private async Task EndHoldAsync(string id)
    {
        (MappedTouchRoute Route, double X, double Y) entry;
        lock (_stateLock)
        {
            if (!_activeHolds.Remove(id, out entry)) return;
        }

        try
        {
            await entry.Route.SendAsync("up", entry.X, entry.Y, CancellationToken.None).ConfigureAwait(false);
        }
        catch { }
    }

    internal async Task ReleaseAllAsync()
    {
        List<(MappedTouchRoute Route, double X, double Y)> snapshot;
        lock (_stateLock)
        {
            if (_activeHolds.Count == 0) return;
            snapshot = [.. _activeHolds.Values];
            _activeHolds.Clear();
        }

        foreach (var (route, x, y) in snapshot)
        {
            try { await route.SendAsync("up", x, y, CancellationToken.None).ConfigureAwait(false); }
            catch { }
        }
    }

    private static (double X, double Y) ApplyJitter(double x, double y, double jitter)
    {
        if (jitter <= 0) return (x, y);
        var jx = (Random.Shared.NextDouble() * 2.0 - 1.0) * jitter;
        var jy = (Random.Shared.NextDouble() * 2.0 - 1.0) * jitter;
        return (Math.Clamp(x + jx, 0.0, 1.0), Math.Clamp(y + jy, 0.0, 1.0));
    }

    public async ValueTask DisposeAsync() => await ReleaseAllAsync().ConfigureAwait(false);
}

internal sealed class RelativeMouseLookController : IAsyncDisposable
{
    private readonly Func<MappedTouchRoute?> _routeFactory;
    private readonly Action<bool, nint> _applyPlatformLock;
    private readonly RawMouseDeltaTracker _deltaTracker = new();
    private readonly object _stateLock = new();

    private RelativeMouseLookConfig _config;
    private bool _isLocked;
    private double _pendingDx;
    private double _pendingDy;
    private long _lastInputMs;
    private CancellationTokenSource? _loopCts;
    private Task? _loopTask;

    internal bool IsLocked { get { lock (_stateLock) return _isLocked; } }

    internal RelativeMouseLookController(
        Func<MappedTouchRoute?> routeFactory,
        Action<bool, nint> applyPlatformLock,
        RelativeMouseLookConfig config)
    {
        _routeFactory = routeFactory ?? throw new ArgumentNullException(nameof(routeFactory));
        _applyPlatformLock = applyPlatformLock ?? throw new ArgumentNullException(nameof(applyPlatformLock));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _config.Validate();
    }

    internal void UpdateConfig(RelativeMouseLookConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();
        lock (_stateLock) _config = config;
    }

    internal bool HandleToggleKey(int virtualKey, bool isDown, nint previewHwnd)
    {
        lock (_stateLock)
        {
            if (!_config.Enabled) return false;
            bool matched = virtualKey == _config.ToggleVirtualKey ||
                           (_config.AltToggleVirtualKey.HasValue && virtualKey == _config.AltToggleVirtualKey.Value);
            if (!matched) return false;
        }

        if (isDown)
        {
            if (IsLocked) _ = UnlockAsync();
            else Lock(previewHwnd);
        }
        return true;
    }

    internal void Lock(nint previewHwnd)
    {
        lock (_stateLock)
        {
            if (!_config.Enabled || _isLocked) return;
            _isLocked = true;
            _pendingDx = 0;
            _pendingDy = 0;
            _deltaTracker.Reset();
            _lastInputMs = Environment.TickCount64;
            _loopCts = new CancellationTokenSource();
            var ct = _loopCts.Token;
            _loopTask = Task.Run(() => RunLoopAsync(ct), ct);
        }

        _applyPlatformLock(true, previewHwnd);
    }

    internal async Task UnlockAsync()
    {
        CancellationTokenSource? cts;
        Task? task;
        lock (_stateLock)
        {
            if (!_isLocked && _loopCts is null) return;
            _isLocked = false;
            _pendingDx = 0;
            _pendingDy = 0;
            cts = _loopCts;
            task = _loopTask;
            _loopCts = null;
            _loopTask = null;
        }

        _applyPlatformLock(false, 0);

        if (cts is not null) { try { cts.Cancel(); } catch { } }
        if (task is not null) { try { await task.ConfigureAwait(false); } catch { } }
        cts?.Dispose();
    }

    internal void AccumulateRawMouse(nint device, ushort flags, int x, int y, int screenWidth, int screenHeight)
    {
        var (dx, dy) = _deltaTracker.Translate(device, flags, x, y, screenWidth, screenHeight);
        if (dx == 0 && dy == 0) return;

        lock (_stateLock)
        {
            if (!_isLocked) return;
            _pendingDx += dx;
            _pendingDy += dy;
            _lastInputMs = Environment.TickCount64;
        }
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        int intervalMs;
        lock (_stateLock) intervalMs = _config.TickIntervalMs;

        MappedTouchRoute? activeRoute = null;
        double currentX = 0, currentY = 0;
        double lastMappedX = 0, lastMappedY = 0;

        async Task ReleaseActiveAsync()
        {
            if (activeRoute is null) return;
            var r = activeRoute;
            activeRoute = null;
            try { await r.SendAsync("up", lastMappedX, lastMappedY, CancellationToken.None).ConfigureAwait(false); }
            catch { }
        }

        async Task<bool> BeginAtCenterAsync(RelativeMouseLookConfig cfg)
        {
            var r = _routeFactory();
            if (r is null || !r.IsCurrent()) return false;
            currentX = cfg.CenterX;
            currentY = cfg.CenterY;
            (lastMappedX, lastMappedY) = r.Transform(currentX, currentY);
            await r.SendAsync("down", lastMappedX, lastMappedY, ct).ConfigureAwait(false);
            activeRoute = r;
            return true;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(intervalMs));
        try
        {
            while (await timer.WaitForNextTickAsync(ct).ConfigureAwait(false))
            {
                double dx, dy;
                RelativeMouseLookConfig cfg;
                bool idleExpired = false;

                lock (_stateLock)
                {
                    if (!_isLocked) break;
                    cfg = _config;
                    dx = _pendingDx;
                    dy = _pendingDy;
                    _pendingDx = 0;
                    _pendingDy = 0;

                    if (dx == 0 && dy == 0 && activeRoute is not null && cfg.IdleReleaseMs > 0 &&
                        Environment.TickCount64 - _lastInputMs >= cfg.IdleReleaseMs)
                    {
                        idleExpired = true;
                    }
                }

                if (idleExpired)
                {
                    await ReleaseActiveAsync().ConfigureAwait(false);
                    continue;
                }

                if (dx == 0 && dy == 0) continue;

                double travelX = dx * cfg.SensitivityX;
                double travelY = dy * cfg.SensitivityY * (cfg.InvertY ? -1.0 : 1.0);

                if (activeRoute is null || !activeRoute.IsCurrent())
                {
                    await ReleaseActiveAsync().ConfigureAwait(false);
                    if (!await BeginAtCenterAsync(cfg).ConfigureAwait(false)) continue;
                }

                double nextX = currentX + travelX;
                double nextY = currentY + travelY;
                double minX = Math.Clamp(cfg.CenterX - cfg.SafeZoneHalfWidth, 0.02, 0.98);
                double maxX = Math.Clamp(cfg.CenterX + cfg.SafeZoneHalfWidth, 0.02, 0.98);
                double minY = Math.Clamp(cfg.CenterY - cfg.SafeZoneHalfHeight, 0.02, 0.98);
                double maxY = Math.Clamp(cfg.CenterY + cfg.SafeZoneHalfHeight, 0.02, 0.98);

                if (nextX < minX || nextX > maxX || nextY < minY || nextY > maxY)
                {
                    await ReleaseActiveAsync().ConfigureAwait(false);
                    if (cfg.EdgeResetDelayMs > 0) await Task.Delay(cfg.EdgeResetDelayMs, ct).ConfigureAwait(false);
                    if (!await BeginAtCenterAsync(cfg).ConfigureAwait(false)) continue;
                    nextX = Math.Clamp(cfg.CenterX + travelX, minX, maxX);
                    nextY = Math.Clamp(cfg.CenterY + travelY, minY, maxY);
                }

                currentX = nextX;
                currentY = nextY;
                (lastMappedX, lastMappedY) = activeRoute!.Transform(currentX, currentY);
                await activeRoute.SendAsync("move", lastMappedX, lastMappedY, ct).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) { }
        catch { }
        finally
        {
            await ReleaseActiveAsync().ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync() => await UnlockAsync().ConfigureAwait(false);
}

internal sealed class GameMappingEngine : IAsyncDisposable
{
    private readonly string _profilePath;
    private readonly VirtualJoystickController _joystick;
    private readonly RelativeMouseLookController _mouseLook;
    private readonly GameButtonController _buttons;
    private GameMappingProfile _profile;

    internal bool IsEnabled => _profile.Enabled;
    internal bool IsCameraLocked => _mouseLook.IsLocked;
    internal GameMappingProfile CurrentProfile => _profile;
    internal bool ShowOverlay => _profile.ShowOverlay;

    internal GameMappingEngine(
        string profilePath,
        GameMappingProfile profile,
        Func<MappedTouchRoute?> routeFactory,
        Action<bool, nint> applyPlatformLock)
    {
        _profilePath = profilePath;
        _profile = profile ?? new GameMappingProfile();
        _profile.Validate();
        _joystick = new VirtualJoystickController(routeFactory, _profile.Joystick);
        _mouseLook = new RelativeMouseLookController(routeFactory, applyPlatformLock, _profile.MouseLook);
        _buttons = new GameButtonController(routeFactory, _profile.Buttons);
    }

    internal void ReloadFromDisk()
    {
        var reloaded = GameMappingProfile.LoadOrCreateDefault(_profilePath);
        _profile = reloaded;
        _joystick.UpdateConfig(reloaded.Joystick);
        _mouseLook.UpdateConfig(reloaded.MouseLook);
        _buttons.UpdateButtons(reloaded.Buttons);
    }

    internal bool HandleKeyEvent(int virtualKey, bool isDown, nint previewHwnd)
    {
        if (!_profile.Enabled) return false;

        if (isDown && virtualKey == _profile.ReloadVirtualKey)
        {
            _ = ReleaseAllAsync();
            ReloadFromDisk();
            return true;
        }

        if (isDown && virtualKey == _profile.ToggleOverlayVirtualKey)
        {
            _profile.ShowOverlay = !_profile.ShowOverlay;
            return true;
        }

        if (isDown && virtualKey == 0x1B && _mouseLook.IsLocked)
        {
            _ = _mouseLook.UnlockAsync();
            return true;
        }

        if (_mouseLook.HandleToggleKey(virtualKey, isDown, previewHwnd)) return true;
        if (_joystick.HandleKey(virtualKey, isDown)) return true;
        if (_buttons.HandleKey(virtualKey, isDown)) return true;
        return false;
    }

    internal void HandleRawMouseInput(
        nint device, ushort flags, int x, int y, int screenWidth, int screenHeight,
        bool includeMouseMovement, ushort buttonFlags)
    {
        if (!_profile.Enabled || !_mouseLook.IsLocked) return;

        if (includeMouseMovement)
        {
            _mouseLook.AccumulateRawMouse(device, flags, x, y, screenWidth, screenHeight);
        }

        // Win32 RI_MOUSE_* button flags
        if ((buttonFlags & 0x0001) != 0) _buttons.HandleMouseButton("Left", true);
        if ((buttonFlags & 0x0002) != 0) _buttons.HandleMouseButton("Left", false);
        if ((buttonFlags & 0x0004) != 0) _buttons.HandleMouseButton("Right", true);
        if ((buttonFlags & 0x0008) != 0) _buttons.HandleMouseButton("Right", false);
        if ((buttonFlags & 0x0010) != 0) _buttons.HandleMouseButton("Middle", true);
        if ((buttonFlags & 0x0020) != 0) _buttons.HandleMouseButton("Middle", false);
    }

    internal async Task ReleaseAllAsync()
    {
        await _mouseLook.UnlockAsync().ConfigureAwait(false);
        await _joystick.ReleaseAsync().ConfigureAwait(false);
        await _buttons.ReleaseAllAsync().ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        await ReleaseAllAsync().ConfigureAwait(false);
        await _mouseLook.DisposeAsync().ConfigureAwait(false);
        await _joystick.DisposeAsync().ConfigureAwait(false);
        await _buttons.DisposeAsync().ConfigureAwait(false);
    }
}
