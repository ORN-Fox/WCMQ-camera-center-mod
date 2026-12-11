using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime;
using UnityEngine;
using UnityEngine.Rendering;

namespace CameraCenter;

[BepInPlugin(PluginGuid, PluginName, PluginVersion)]
public sealed class CameraCenterPlugin : BasePlugin
{
    private const string PluginGuid = "winx.camera-center";
    private const string PluginName = "Winx Camera Center";
    private const string PluginVersion = "1.0.0";

    internal static ManualLogSource PluginLog { get; private set; }
    internal static ConfigEntry<bool> CenteringEnabled { get; private set; }
    internal static ConfigEntry<string> CameraObjectName { get; private set; }
    internal static ConfigEntry<string> TargetTransformName { get; private set; }
    internal static ConfigEntry<float> TargetScreenX { get; private set; }
    internal static ConfigEntry<float> TargetHeightOffset { get; private set; }
    internal static ConfigEntry<float> MaxShiftPerRender { get; private set; }
    internal static ConfigEntry<float> Smoothing { get; private set; }

    private CameraCenterBehaviour _behaviour;
    private Il2CppSystem.Action<ScriptableRenderContext, Camera> _renderCallback;

    public override void Load()
    {
        PluginLog = Log;
        CenteringEnabled = Config.Bind(
            "Centering",
            "Enabled",
            true,
            "Enable horizontal camera centering.");
        CameraObjectName = Config.Bind(
            "Centering",
            "CameraObjectName",
            "",
            "Exact gameplay camera name. Leave empty to use Camera.main.");
        TargetTransformName = Config.Bind(
            "Centering",
            "TargetTransformName",
            "[Swapper]",
            "Exact active character transform name.");
        TargetScreenX = Config.Bind(
            "Centering",
            "TargetScreenX",
            0.5f,
            "Horizontal screen position: 0 is left, 0.5 is center, 1 is right.");
        TargetHeightOffset = Config.Bind(
            "Centering",
            "TargetHeightOffset",
            1.0f,
            "World-space height above the character transform to center.");
        MaxShiftPerRender = Config.Bind(
            "Centering",
            "MaxShiftPerRender",
            2.0f,
            "Maximum camera translation in world units per render.");
        Smoothing = Config.Bind(
            "Centering",
            "Smoothing",
            0.0f,
            "Correction response speed. Set to 0 for immediate correction.");

        _behaviour = AddComponent<CameraCenterBehaviour>();
        _renderCallback =
            DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Camera>>(
                new Action<ScriptableRenderContext, Camera>(_behaviour.OnBeginCameraRendering));
        RenderPipelineManager.beginCameraRendering += _renderCallback;

        Log.LogInfo(
            $"Loaded v{PluginVersion}. Centering enabled={CenteringEnabled.Value}, " +
            $"target='{TargetTransformName.Value}', screenX={TargetScreenX.Value:0.00}.");
    }

    public override bool Unload()
    {
        if (_renderCallback != null)
        {
            RenderPipelineManager.beginCameraRendering -= _renderCallback;
        }

        return true;
    }
}

public sealed class CameraCenterBehaviour : MonoBehaviour
{
    private const float RefreshIntervalSeconds = 1.0f;
    private const float ScanIntervalSeconds = 2.0f;
    private const float PixelDeadZone = 0.5f;

    private Camera _camera;
    private Transform _target;
    private float _nextRefreshTime;
    private float _nextScanTime;
    private bool _centeringEnabled;
    private float _targetScreenX;
    private float _targetHeightOffset;
    private float _maxShiftPerRender;
    private float _smoothing;
    private string _cameraObjectName;
    private string _targetTransformName;
    private string _resolvedTargetName;
    private string _lastCameraStatus;
    private string _lastTargetStatus;

    public CameraCenterBehaviour(IntPtr pointer) : base(pointer)
    {
    }

    public void Update()
    {
        var currentTime = Time.unscaledTime;
        if (currentTime >= _nextRefreshTime)
        {
            _nextRefreshTime = currentTime + RefreshIntervalSeconds;
            RefreshSettings();
        }

        if (currentTime < _nextScanTime)
        {
            return;
        }

        _nextScanTime = currentTime + ScanIntervalSeconds;
        ResolveCamera();
        ResolveTarget();
    }

    public void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (!_centeringEnabled)
        {
            return;
        }
        
        if (_camera == null || camera != _camera || _target == null)
        {
            return;
        }

        if (!_target.gameObject.activeInHierarchy)
        {
            return;
        }

        var viewport = camera.pixelRect;
        if (viewport.width <= 0.0f || camera.pixelWidth <= 0)
        {
            return;
        }

        var targetPosition = _target.position + Vector3.up * _targetHeightOffset;
        var screenPosition = camera.WorldToScreenPoint(targetPosition);
        if (screenPosition.z <= 0.0f)
        {
            return;
        }

        var targetPixelX = viewport.xMin + viewport.width * _targetScreenX;
        var pixelError = screenPosition.x - targetPixelX;
        if (Mathf.Abs(pixelError) < PixelDeadZone)
        {
            return;
        }

        var worldUnitsPerPixel = camera.orthographic
            ? 2.0f * camera.orthographicSize * camera.aspect / camera.pixelWidth
            : 2.0f * screenPosition.z * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * 0.5f) *
              camera.aspect / camera.pixelWidth;
        var requestedShift = pixelError * worldUnitsPerPixel;
        var shift = Mathf.Clamp(requestedShift, -_maxShiftPerRender, _maxShiftPerRender);
        var response = _smoothing <= 0.0f
            ? 1.0f
            : 1.0f - Mathf.Exp(-_smoothing * Time.unscaledDeltaTime);

        camera.transform.position += camera.transform.right * (shift * response);
    }

    private void RefreshSettings()
    {
        _centeringEnabled = CameraCenterPlugin.CenteringEnabled.Value;
        _targetScreenX = Mathf.Clamp01(CameraCenterPlugin.TargetScreenX.Value);
        _targetHeightOffset = CameraCenterPlugin.TargetHeightOffset.Value;
        _maxShiftPerRender = Mathf.Max(0.0f, CameraCenterPlugin.MaxShiftPerRender.Value);
        _smoothing = Mathf.Max(0.0f, CameraCenterPlugin.Smoothing.Value);
        _cameraObjectName = CameraCenterPlugin.CameraObjectName.Value.Trim();
        _targetTransformName = CameraCenterPlugin.TargetTransformName.Value.Trim();

        if (!string.Equals(_targetTransformName, _resolvedTargetName, StringComparison.Ordinal))
        {
            _target = null;
            _resolvedTargetName = _targetTransformName;
            _lastTargetStatus = null;
        }
    }

    private void ResolveCamera()
    {
        var requestedName = _cameraObjectName;
        var matchCount = 0;
        _camera = requestedName.Length == 0
            ? Camera.main
            : FindUniqueActiveCamera(requestedName, out matchCount);

        var status = matchCount > 1
            ? $"Multiple active cameras named '{requestedName}' were found; centering is paused."
            : _camera == null
                ? requestedName.Length == 0
                    ? "The gameplay camera (Camera.main) was not found."
                    : $"No active camera named '{requestedName}' was found."
                : $"Using camera '{_camera.name}'.";

        if (!string.Equals(status, _lastCameraStatus, StringComparison.Ordinal))
        {
            if (matchCount > 1 || _camera == null)
            {
                CameraCenterPlugin.PluginLog.LogWarning(status);
            }
            else
            {
                CameraCenterPlugin.PluginLog.LogInfo(status);
            }

            _lastCameraStatus = status;
        }
    }

    private void ResolveTarget()
    {
        if (_targetTransformName.Length == 0)
        {
            _target = null;
            LogTargetStatus("No target transform name is configured.", false);
            return;
        }

        if (_target != null && _target.gameObject.activeInHierarchy)
        {
            return;
        }

        _target = FindUniqueActiveTransform(_targetTransformName, out var matchCount);
        var status = matchCount switch
        {
            0 => $"No active transform named '{_targetTransformName}' was found; will retry.",
            1 => $"Using character target '{GetHierarchyPath(_target)}'.",
            _ => $"Multiple active transforms named '{_targetTransformName}' were found; centering is paused."
        };

        LogTargetStatus(status, matchCount == 0 || matchCount > 1);
    }

    private void LogTargetStatus(string status, bool warning)
    {
        if (string.Equals(status, _lastTargetStatus, StringComparison.Ordinal))
        {
            return;
        }

        if (warning)
        {
            CameraCenterPlugin.PluginLog.LogWarning(status);
        }
        else
        {
            CameraCenterPlugin.PluginLog.LogInfo(status);
        }

        _lastTargetStatus = status;
    }

    private static Camera FindUniqueActiveCamera(string exactName, out int matchCount)
    {
        Camera match = null;
        matchCount = 0;

        foreach (var camera in Resources.FindObjectsOfTypeAll<Camera>())
        {
            if (camera == null ||
                !camera.enabled ||
                !camera.gameObject.activeInHierarchy ||
                !string.Equals(camera.gameObject.name, exactName, StringComparison.Ordinal))
            {
                continue;
            }

            match = camera;
            matchCount++;
        }

        return matchCount == 1 ? match : null;
    }

    private static Transform FindUniqueActiveTransform(string exactName, out int matchCount)
    {
        Transform match = null;
        matchCount = 0;

        foreach (var transform in Resources.FindObjectsOfTypeAll<Transform>())
        {
            if (transform == null ||
                !transform.gameObject.activeInHierarchy ||
                !string.Equals(transform.name, exactName, StringComparison.Ordinal))
            {
                continue;
            }

            match = transform;
            matchCount++;
        }

        return matchCount == 1 ? match : null;
    }

    private static string GetHierarchyPath(Transform transform)
    {
        var path = new Stack<string>();
        var current = transform;
        while (current != null)
        {
            path.Push(current.name);
            current = current.parent;
        }

        return string.Join("/", path);
    }
}
