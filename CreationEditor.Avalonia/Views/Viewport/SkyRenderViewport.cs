using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.OpenGL;
using Avalonia.OpenGL.Controls;
using Avalonia.Rendering;
using Avalonia.Threading;
using CreationEditor.Avalonia.Services.Viewport.SkyRender;
using OpenTK;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using ReactiveUI.Primitives;
using Serilog;
using SkyRender;
using SkyRender.World;
using TK = OpenTK.Mathematics.Vector3;

namespace CreationEditor.Avalonia.Views.Viewport;

/// <summary>
/// A 3D viewport rendering a cell with SkyRender. The camera orbits the target: left drag orbits,
/// right drag looks around, middle drag pans, the wheel zooms, WASDQE flies, Home resets the view.
/// </summary>
public sealed class SkyRenderViewport : OpenGlControlBase, ICustomHitTest {
    private const double InstallBudgetMs = 8;

    private readonly ILogger _logger;
    private readonly SkyRenderSceneController _sceneController;
    private readonly Action? _onGlInitialized;
    private GlRenderer? _renderer;
    private CellScene? _scene;
    private PreparedScene? _pendingScene;
    private IDisposable? _sceneSubscription;
    private readonly OrbitCamera _camera = new();
    private readonly Stopwatch _clock = Stopwatch.StartNew();
    private long _lastFrame;
    private readonly HashSet<Key> _pressedKeys = [];
    private bool _looking;
    private Point _lookFrom;
    private string? _lastRenderError;

    public SkyRenderViewport(ILogger logger, SkyRenderSceneController sceneController, Action? onGlInitialized = null) {
        _logger = logger;
        _sceneController = sceneController;
        _onGlInitialized = onGlInitialized;

        Focusable = true;
        LostFocus += (_, _) => _pressedKeys.Clear();
    }

    // OpenGlControlBase renders through a composition child visual and never produces a draw list,
    // so without this the control is invisible to pointer hit testing and receives no mouse input.
    public bool HitTest(Point point) => Bounds.Contains(point);

    protected override void OnOpenGlInit(GlInterface gl) {
        GL.LoadBindings(new AvaloniaBindingsContext(gl));

        _logger.Here().Information("GL version: {Version}, GLSL: {Glsl}",
            GL.GetString(StringName.Version),
            GL.GetString(StringName.ShadingLanguageVersion));

        _renderer = new GlRenderer();
        _renderer.Initialize(ModuleResourceLocator.ShaderDirectory);

        // Prepared scenes arrive on a worker thread; they are queued and swapped in on the GL thread.
        _sceneSubscription?.Dispose();
        _sceneSubscription = _sceneController.SceneReady.SubscribePrimitives(ShowScene);
        _onGlInitialized?.Invoke();
    }

    protected override void OnOpenGlRender(GlInterface gl, int fb) {
        if (_renderer is null) return;

        try {
            GL.BindFramebuffer(FramebufferTarget.Framebuffer, fb);

            // A prepared scene is swapped in here, on the GL thread: the old scene's meshes and
            // textures are freed before the new one starts installing.
            if (_pendingScene is {} pending) {
                _pendingScene = null;
                _scene?.Dispose();
                _scene = new CellScene(_renderer, _sceneController, pending);
                FrameCamera(pending.Data);
            }

            var now = _clock.ElapsedMilliseconds;
            var dt = (float) Math.Min(0.1, (now - _lastFrame) / 1000.0);
            _lastFrame = now;

            Fly(dt);
            _scene?.Step(InstallBudgetMs);

            var eye = _camera.GetEyePosition();
            _scene?.UpdateLights(eye);
            if (_scene is { Data.SunShadows: true }) {
                // The sun's shadow map follows the view: centred on what the camera looks at, wide
                // enough for the view's near ground, capped so it keeps its detail.
                var radius = Math.Clamp(_camera.Distance * 1.2f + 1500f, 2500f, 12000f);
                _renderer.ShadowBounds = (_camera.Target, radius);
            }

            var scaling = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1.0;
            var width = Math.Max(1, (int) (Bounds.Width * scaling));
            var height = Math.Max(1, (int) (Bounds.Height * scaling));
            _renderer.Render(_camera, width, height);
            _lastRenderError = null;
        } catch (Exception ex) {
            // Log each distinct failure once rather than every frame.
            if (ex.Message == _lastRenderError) return;

            _lastRenderError = ex.Message;
            _logger.Here().Error(ex, "Render failed");
        } finally {
            RequestNextFrameRendering();
        }
    }

    protected override void OnOpenGlDeinit(GlInterface gl) {
        _sceneSubscription?.Dispose();
        _sceneSubscription = null;
        _scene?.Dispose();
        _scene = null;
        _pendingScene = null;
        _renderer?.ClearMeshes();
        _renderer?.Dispose();
        _renderer = null;
    }

    protected override void OnOpenGlLost() {
        _sceneSubscription?.Dispose();
        _sceneSubscription = null;
        _scene = null;
        _renderer = null;
    }

    /// <summary>Queues a prepared scene for the next frame (called on a worker thread).</summary>
    public void ShowScene(PreparedScene scene) {
        Dispatcher.UIThread.Post(() => _pendingScene = scene);
    }

    // ---- camera ----

    private void FrameCamera(SceneData data) {
        var c = data.Camera;
        _camera.Target = ReferencePlacement.ToMeshSpace(c.Target);
        _camera.Azimuth = c.Azimuth;
        _camera.Elevation = c.Elevation;
        _camera.Distance = c.Distance;
        _camera.FieldOfView = c.FieldOfView;
        _camera.MinDistance = 1f;
        _camera.MaxDistance = 400000f;
        // The game's near plane (fNearDistance 15); the far plane reaches past the loaded cells.
        _camera.NearPlane = data.Interior ? 5f : 15f;
        _camera.FarPlane = data.Interior ? 60000f : 131072f;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e) {
        base.OnPointerPressed(e);
        Focus();
        var point = e.GetCurrentPoint(this);
        var p = e.GetPosition(this);
        if (point.Properties.IsRightButtonPressed) {
            _looking = true;
            _lookFrom = p;
        } else {
            _camera.OnMouseDown((float) p.X,
                (float) p.Y,
                point.Properties.IsLeftButtonPressed,
                point.Properties.IsMiddleButtonPressed);
        }
        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e) {
        base.OnPointerMoved(e);
        var p = e.GetPosition(this);
        if (_looking) {
            // Look around: turn the view about the eye (the orbit's target moves, the eye stays).
            var eye = _camera.GetEyePosition();
            _camera.Azimuth -= (float) (p.X - _lookFrom.X) * 0.25f;
            _camera.Elevation = Math.Clamp(_camera.Elevation + (float) (p.Y - _lookFrom.Y) * 0.25f, -89f, 89f);
            _camera.Target = eye - OrbitOffset();
            _lookFrom = p;
        } else {
            _camera.OnMouseMove((float) p.X, (float) p.Y, (float) Bounds.Height);
        }
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e) {
        base.OnPointerReleased(e);
        if (e.InitialPressMouseButton == MouseButton.Right) {
            _looking = false;
        } else {
            _camera.OnMouseUp();
        }
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e) {
        base.OnPointerWheelChanged(e);
        _camera.OnMouseWheel((float) (e.Delta.Y * 120));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e) {
        base.OnKeyDown(e);
        if (e.Key == Key.Home && _scene is {} scene) {
            FrameCamera(scene.Data);
        } else {
            _pressedKeys.Add(e.Key);
        }
        e.Handled = true;
    }

    protected override void OnKeyUp(KeyEventArgs e) {
        base.OnKeyUp(e);
        _pressedKeys.Remove(e.Key);
        e.Handled = true;
    }

    /// <summary>The eye's offset from the target (OrbitCamera's spherical coordinates).</summary>
    private TK OrbitOffset() {
        var az = MathHelper.DegreesToRadians(_camera.Azimuth);
        var el = MathHelper.DegreesToRadians(_camera.Elevation);
        return new TK(MathF.Cos(el) * MathF.Sin(az), MathF.Sin(el), MathF.Cos(el) * MathF.Cos(az)) * _camera.Distance;
    }

    /// <summary>Fly: W A S D along the view, Q / E down and up; the eye and target move together.</summary>
    private void Fly(float dt) {
        if (_pressedKeys.Count == 0 || dt <= 0f) return;

        var move = TK.Zero;
        var forward = -OrbitOffset().Normalized();
        var right = TK.Cross(forward, TK.UnitY);
        if (right.LengthSquared < 1e-6f) right = TK.UnitX;
        right.Normalize();
        if (_pressedKeys.Contains(Key.W)) move += forward;
        if (_pressedKeys.Contains(Key.S)) move -= forward;
        if (_pressedKeys.Contains(Key.D)) move += right;
        if (_pressedKeys.Contains(Key.A)) move -= right;
        if (_pressedKeys.Contains(Key.E)) move += TK.UnitY;
        if (_pressedKeys.Contains(Key.Q)) move -= TK.UnitY;
        if (move.LengthSquared < 1e-6f) return;

        var speed = _scene?.Data.Interior ?? false ? 400f : 1500f;
        if (_pressedKeys.Contains(Key.LeftShift) || _pressedKeys.Contains(Key.RightShift)) speed *= 4f;
        _camera.Target += move.Normalized() * speed * dt;
    }

    private sealed class AvaloniaBindingsContext(GlInterface gl) : IBindingsContext {
        public IntPtr GetProcAddress(string procName) => gl.GetProcAddress(procName);
    }

    /// <summary>
    /// The GL half of a loaded cell: uploads a <see cref="PreparedScene"/> into the renderer a slice
    /// at a time (so the window keeps responding while a large exterior goes in), and owns every GL
    /// resource that cell made. <see cref="Dispose"/> removes and frees all of it. Every call is on
    /// the GL thread.
    /// </summary>
    private sealed class CellScene : IDisposable {
        private readonly GlRenderer _renderer;
        private readonly GameAssetResolver _resolver;
        private readonly IRenderLogger _log;
        private readonly GlTextureManager _textures;
        private readonly IEnumerator<string> _work;
        private readonly List<PointLight> _lights = [];
        private readonly MaterialBindOptions _bind = new() { RenderMissingTextureAsWireframe = false };
        private bool _disposed;

        public CellScene(GlRenderer renderer, SkyRenderSceneController controller, PreparedScene scene) {
            _renderer = renderer;
            _resolver = controller.Resolver;
            _log = controller.RenderLogger;
            Data = scene.Data;
            Models = scene.Models;
            _textures = new GlTextureManager(controller.Assets, _log);
            _textures.Initialize();

            // The cell's light: weather or cell lighting, image space, fog, sky.
            renderer.ApplyEnvironment(Data.Environment);
            renderer.EnableShadows = Data.SunShadows;
            renderer.ShadowBounds = null;
            renderer.PointLights.Clear();
            foreach (var l in Data.Lights) {
                _lights.Add(new PointLight(ReferencePlacement.ToMeshSpace(l.Position), new TK(l.Color.X, l.Color.Y, l.Color.Z), l.Radius) {
                    CastsShadow = l.CastsShadow,
                });
            }
            _work = Install().GetEnumerator();
        }

        public SceneData Data { get; }
        private Dictionary<string, PreparedModel> Models { get; }
        private bool Installed { get; set; }
        private int MeshCount { get; set; }

        /// <summary>Runs installation work for about <paramref name="budgetMs"/>.</summary>
        public void Step(double budgetMs) {
            if (Installed || _disposed) return;

            var slice = Stopwatch.StartNew();
            while (slice.Elapsed.TotalMilliseconds < budgetMs) {
                if (!_work.MoveNext()) {
                    Installed = true;
                    break;
                }
            }
        }

        /// <summary>The installation, one yield per unit of work.</summary>
        private IEnumerable<string> Install() {
            foreach (var cell in Data.Terrain) {
                GlWorldFactory.CreateTerrain(cell, _textures).AddTo(_renderer);
                MeshCount += 4;
                yield return "terrain";
            }

            var ground = new TerrainHeightField(Data.Terrain);
            foreach (var surface in Data.Water) {
                _renderer.AddMesh(GlWorldFactory.CreateWater(surface, ground, _textures));
                MeshCount++;
                yield return "water";
            }

            var done = 0;
            foreach (var placed in Data.Models) {
                if (Models.TryGetValue(placed.ModelPath, out var model)) AddModel(placed, model);
                if (++done % 4 == 0) yield return $"objects {done}/{Data.Models.Count}";
            }
        }

        private void AddModel(PlacedModel placed, PreparedModel model) {
            var transform = ReferencePlacement.ModelTransform(placed.Position, placed.Rotation, placed.Scale, model.Root);
            foreach (var b in model.Shapes) {
                if (b.Positions.Length == 0 || b.Indices.Length == 0) continue;

                // The editor's stand-in shapes (the Creation Kit draws them, the game hides them).
                if (b.ShapeName.StartsWith("EditorMarker", StringComparison.OrdinalIgnoreCase)) continue;

                // A lighting shape with a normal map in its diffuse slot (a heat-shimmer plane, for one)
                // only draws normal-map colours here: the engine refracts through it, SkyRender does not.
                if (!b.HasEffectShader
                 && b.TexturePaths.TryGetValue(0, out var slot0)
                 && slot0.EndsWith("_n.dds", StringComparison.OrdinalIgnoreCase)) {
                    continue;
                }

                var mesh = GlMeshFactory.Create(b);
                NifMaterialBinder.Bind(_textures, _resolver, mesh, b, b.TexturePaths, _bind);
                mesh.ModelTransform = transform;
                _renderer.AddMesh(mesh);
                MeshCount++;
            }
        }

        /// <summary>Per frame: the point lights nearest the eye, up to the renderer's limit.</summary>
        public void UpdateLights(TK eye) {
            if (_lights.Count == 0) return;

            _renderer.PointLights.Clear();
            if (_lights.Count <= GlRenderer.MaxPointLights) {
                _renderer.PointLights.AddRange(_lights);
            } else {
                _renderer.PointLights.AddRange(_lights.OrderBy(l => (l.Position - eye).LengthSquared).Take(GlRenderer.MaxPointLights));
            }
        }

        public void Dispose() {
            if (_disposed) return;

            _disposed = true;
            _work.Dispose();
            _renderer.ClearMeshes(); // disposes every mesh this cell added
            _renderer.PointLights.Clear();
            _renderer.ShadowBounds = null;
            _textures.Dispose();
            _log.LogMessage($"Released {MeshCount} mesh(es) of {Data.Title}.");
        }
    }
}
