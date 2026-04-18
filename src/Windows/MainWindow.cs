using System;
using System.Collections.Generic;
using System.Numerics;

using Dalamud.Bindings.ImGui;

using PanacheUI.Components;
using PanacheUI.Core;
using PanacheUI.Layout;
using PanacheUI.Rendering;

namespace CustomizePlusHelper.Windows;

public sealed class MainWindow : IDisposable
{
    // ── Palette ───────────────────────────────────────────────────────────────
    private static readonly PColor  Accent     = PColor.FromHex("#C88AB0");
    private static readonly Vector4 ColAccent  = new(Accent.R / 255f, Accent.G / 255f, Accent.B / 255f, 1f);
    private static readonly Vector4 ColMuted   = new(0.55f, 0.52f, 0.58f, 1f);
    private static readonly Vector4 ColGreen   = new(0.40f, 0.85f, 0.50f, 1f);
    private static readonly Vector4 ColRed     = new(0.90f, 0.35f, 0.35f, 1f);
    private static readonly Vector4 ColYellow  = new(0.92f, 0.82f, 0.32f, 1f);

    // ── PanacheUI ─────────────────────────────────────────────────────────────
    private readonly LayoutEngine _layout   = new();
    private readonly SkiaRenderer _renderer = new();

    private RenderSurface?  _headerSurface;
    private TextureManager? _headerTextures;
    private Node?           _headerRoot;
    private ImTextureID?    _headerTex;
    private bool            _headerDirty = true;
    private int             _headerW;
    private const int       HeaderH = 56;

    // ── State ─────────────────────────────────────────────────────────────────
    private readonly Plugin _plugin;

    public bool IsOpen;

    private List<CpProfile> _profiles    = [];
    private string          _statusMsg   = "";
    private float           _nextRefresh = 0f;
    private const float     RefreshInterval = 2f;   // seconds between auto-refresh

    // ── ctor / dispose ────────────────────────────────────────────────────────

    public MainWindow(Plugin plugin)
    {
        _plugin = plugin;
    }

    public void Dispose()
    {
        _headerSurface?.Dispose();
        _headerTextures?.Dispose();
        _layout.Dispose();
        _renderer.Dispose();
    }

    // ── Draw ──────────────────────────────────────────────────────────────────

    public void Draw()
    {
        if (!IsOpen) return;

        // Auto-refresh profile list
        float now = (float)(Environment.TickCount64 / 1000.0);
        if (now >= _nextRefresh)
        {
            _profiles    = _plugin.Ipc.GetProfileList();
            _nextRefresh = now + RefreshInterval;
        }

        ImGui.SetNextWindowSize(new Vector2(460, 520), ImGuiCond.FirstUseEver);
        ImGui.SetNextWindowSizeConstraints(new Vector2(360, 340), new Vector2(800, 1000));

        var flags = ImGuiWindowFlags.NoTitleBar
                  | ImGuiWindowFlags.NoScrollbar
                  | ImGuiWindowFlags.NoScrollWithMouse;

        if (!ImGui.Begin("##cphelper_main", ref IsOpen, flags)) { ImGui.End(); return; }

        try
        {
            var avail = ImGui.GetContentRegionAvail();
            int w = Math.Max(200, (int)avail.X);

            try { DrawHeader(w); }
            catch (Exception ex) { Plugin.Log.Error(ex, "[CPHelper] DrawHeader"); }

            try { DrawStatusBar(); }
            catch (Exception ex) { Plugin.Log.Error(ex, "[CPHelper] DrawStatusBar"); }

            ImGui.Spacing();

            try { DrawProfileList(avail); }
            catch (Exception ex) { Plugin.Log.Error(ex, "[CPHelper] DrawProfileList"); SafeError(ex); }
        }
        catch (Exception ex)
        {
            Plugin.Log.Error(ex, "[CPHelper] Draw outer");
        }
        finally
        {
            ImGui.End();
        }
    }

    // ── Header ────────────────────────────────────────────────────────────────

    private void DrawHeader(int w)
    {
        if (_headerDirty || _headerRoot == null || w != _headerW)
        {
            _headerSurface?.Dispose();
            _headerTextures?.Dispose();
            _headerSurface  = new RenderSurface(w, HeaderH);
            _headerTextures = new TextureManager(Plugin.TextureProvider);
            _headerRoot     = BuildHeaderTree(w);
            _headerW        = w;
            var lh = _layout.Compute(_headerRoot, w, HeaderH);
            _renderer.Render(_headerSurface.Canvas, _headerRoot, lh, 0f);
            _headerTex   = _headerTextures.Upload(_headerSurface);
            _headerDirty = false;
        }

        if (_headerTex.HasValue)
            ImGui.Image(_headerTex.Value, new Vector2(_headerW, HeaderH));
    }

    private Node BuildHeaderTree(int w)
    {
        var root = PUI.RootNode(w, HeaderH);

        // Gradient background
        var bg = new Node().WithStyle(s =>
        {
            s.WidthMode  = SizeMode.Fill; s.HeightMode = SizeMode.Fill;
            s.Flow       = Flow.Vertical;
            s.Background = PColor.Gradient(
                Theme.Base.WithOpacity(1f),
                Theme.Panel,
                GradientDirection.TopToBottom);
        });

        // Left accent bar
        var bar = new Node().WithStyle(s =>
        {
            s.WidthMode  = SizeMode.Fixed; s.Width      = 3;
            s.HeightMode = SizeMode.Fill;
            s.Background = Accent.WithOpacity(0.70f);
        });

        // Title block
        var titles = new Node().WithStyle(s =>
        {
            s.Flow       = Flow.Vertical; s.WidthMode = SizeMode.Fill; s.HeightMode = SizeMode.Fill;
            s.Gap        = 2; s.Padding = new EdgeSize(0, 0, 0, 12);
            s.Justify    = Justify.Center;
        });
        titles.AppendChild(new Node().WithText("Customize+ Helper").WithStyle(s =>
        {
            s.FontSize = 18f; s.Bold = true; s.Color = Accent;
            s.WidthMode = SizeMode.Fill; s.HeightMode = SizeMode.Fit;
        }));
        titles.AppendChild(new Node().WithText("Profile Manager & Utilities").WithStyle(s =>
        {
            s.FontSize = 10f; s.Color = Theme.TextMuted;
            s.WidthMode = SizeMode.Fill; s.HeightMode = SizeMode.Fit;
        }));

        var row = new Node().WithStyle(s =>
        {
            s.Flow = Flow.Horizontal; s.WidthMode = SizeMode.Fill; s.HeightMode = SizeMode.Fill;
            s.Gap  = 8;
        });
        row.AppendChild(bar);
        row.AppendChild(titles);

        bg.AppendChild(row);
        root.AppendChild(bg);
        return root;
    }

    // ── Status bar ────────────────────────────────────────────────────────────

    private void DrawStatusBar()
    {
        bool connected = _plugin.Ipc.IsAvailable;
        ImGui.SameLine(0, 0);

        if (connected)
        {
            var (breaking, feature) = _plugin.Ipc.GetApiVersion();
            string ver = breaking >= 0 ? $"v{breaking}.{feature}" : "unknown";
            ImGui.TextColored(ColGreen, $"  Customize+ connected ({ver})");
        }
        else
        {
            ImGui.TextColored(ColRed, "  Customize+ not detected");
        }

        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 60);
        if (ImGui.SmallButton("Refresh"))
        {
            _profiles    = _plugin.Ipc.GetProfileList();
            _nextRefresh = (float)(Environment.TickCount64 / 1000.0) + RefreshInterval;
        }

        if (_statusMsg != "")
        {
            ImGui.TextColored(ColMuted, _statusMsg);
        }
    }

    // ── Profile list ──────────────────────────────────────────────────────────

    private void DrawProfileList(Vector2 avail)
    {
        ImGui.TextColored(ColAccent, "Profiles");
        ImGui.Separator();
        ImGui.Spacing();

        if (_profiles.Count == 0)
        {
            ImGui.TextColored(ColMuted,
                _plugin.Ipc.IsAvailable
                    ? "No profiles found. Create profiles in Customize+."
                    : "Load Customize+ to see profiles.");
            return;
        }

        float listH = Math.Max(100f, avail.Y - 120f);
        bool childOpen = ImGui.BeginChild("##cphelper_profiles", new Vector2(-1, listH), false, ImGuiWindowFlags.None);
        try
        {
            if (!childOpen) return;

            foreach (var profile in _profiles)
            {
                DrawProfileRow(profile);
                ImGui.Spacing();
            }
        }
        finally { ImGui.EndChild(); }
    }

    private void DrawProfileRow(CpProfile profile)
    {
        var enableColor = profile.IsEnabled ? ColGreen : ColMuted;
        string stateLabel = profile.IsEnabled ? "[ON] " : "[OFF]";

        ImGui.TextColored(enableColor, stateLabel);
        ImGui.SameLine(0, 6);
        ImGui.TextColored(new Vector4(0.9f, 0.87f, 0.93f, 1f), profile.Name);

        if (profile.Characters.Count > 0)
        {
            ImGui.SameLine(0, 8);
            ImGui.TextColored(ColMuted, $"({profile.Characters.Count} char{(profile.Characters.Count != 1 ? "s" : "")})");
        }

        ImGui.SameLine(ImGui.GetContentRegionAvail().X - 110);

        if (profile.IsEnabled)
        {
            if (ImGui.SmallButton($"Disable##{profile.UniqueId}"))
            {
                var err = _plugin.Ipc.DisableProfile(profile.UniqueId);
                _statusMsg   = err == CpErrorCode.Success ? $"Disabled '{profile.Name}'" : $"Error: {err}";
                _nextRefresh = 0f;   // force immediate refresh
            }
        }
        else
        {
            if (ImGui.SmallButton($"Enable##{profile.UniqueId}"))
            {
                var err = _plugin.Ipc.EnableProfile(profile.UniqueId);
                _statusMsg   = err == CpErrorCode.Success ? $"Enabled '{profile.Name}'" : $"Error: {err}";
                _nextRefresh = 0f;
            }
        }

        ImGui.SameLine(0, 4);
        ImGui.TextColored(ColMuted, $"P:{profile.Priority}");
    }

    // ── Helpers ───────────────────────────────────────────────────────────────

    private static void SafeError(Exception ex)
    {
        try { ImGui.TextColored(new Vector4(1f, 0.3f, 0.3f, 1f), $"[Error: {ex.Message}]"); }
        catch { /* swallow */ }
    }
}
