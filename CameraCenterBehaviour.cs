using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace CameraCenter;

/// <summary>Handles camera and target resolution, then applies horizontal centering at render start.</summary>
public sealed class CameraCenterBehaviour : MonoBehaviour
{
    private const float PixelDeadZone = 0.5f;
    private const float OrthographicScale = 2.0f;
    private const float FieldOfViewScale = 0.5f;
    private const float Zero = 0.0f;
    private const int ZeroPixels = 0;

    private Camera _camera;
    private Transform _target;
    private bool _centeringEnabled;
    private float _targetScreenX;
    private float _targetHeightOffset;
    private float _maxShiftPerRender;
    private string _cameraObjectName;
    private string _targetTransformName;
    private string _lastCameraStatus;
    private string _lastTargetStatus;

    /// <summary>Initializes the IL2CPP wrapper for this Unity component.</summary>
    /// <param name="pointer">Native Unity object pointer.</param>
    public CameraCenterBehaviour(IntPtr pointer) : base(pointer)
    {
    }

    /// <summary>Reads plugin settings and resolves scene references once at component startup.</summary>
    private void Start()
    {
        RefreshSettings();
        ResolveCamera();
        ResolveTarget();
    }

    /// <summary>Moves the active gameplay camera horizontally before a frame is rendered.</summary>
    /// <param name="context">Current Scriptable Render Pipeline context.</param>
    /// <param name="camera">Camera that is about to render.</param>
    public void OnBeginCameraRendering(ScriptableRenderContext context, Camera camera)
    {
        if (!TryPrepareForRendering(camera))
        {
            return;
        }

        if (!TryGetTargetScreenPosition(camera, out var screenPosition))
        {
            return;
        }

        var targetPixelX = camera.pixelRect.xMin + camera.pixelRect.width * _targetScreenX;
        var pixelError = screenPosition.x - targetPixelX;
        if (Mathf.Abs(pixelError) < PixelDeadZone)
        {
            return;
        }

        var worldUnitsPerPixel = GetWorldUnitsPerPixel(camera, screenPosition.z);
        var requestedShift = pixelError * worldUnitsPerPixel;
        var shift = Mathf.Clamp(requestedShift, -_maxShiftPerRender, _maxShiftPerRender);

        camera.transform.position += camera.transform.right * shift;
    }

    /// <summary>Reads all settings used by the camera correction and removes configuration whitespace.</summary>
    private void RefreshSettings()
    {
        _centeringEnabled = CameraCenterPlugin.CenteringEnabled.Value;
        _targetScreenX = Mathf.Clamp01(CameraCenterPlugin.TargetScreenX.Value);
        _targetHeightOffset = CameraCenterPlugin.TargetHeightOffset.Value;
        _maxShiftPerRender = Mathf.Max(Zero, CameraCenterPlugin.MaxShiftPerRender.Value);
        _cameraObjectName = CameraCenterPlugin.CameraObjectName.Value.Trim();
        _targetTransformName = CameraCenterPlugin.TargetTransformName.Value.Trim();
    }

    /// <summary>Checks whether rendering can proceed and restores missing scene references.</summary>
    /// <param name="camera">Camera that is about to render.</param>
    /// <returns>True when centering can be applied to this camera.</returns>
    private bool TryPrepareForRendering(Camera camera)
    {
        if (!_centeringEnabled)
        {
            return false;
        }

        if (_camera == null || !_camera.enabled || !_camera.gameObject.activeInHierarchy)
        {
            ResolveCamera();
        }

        if (_target == null || !_target.gameObject.activeInHierarchy)
        {
            ResolveTarget();
        }

        return _camera != null &&
               camera == _camera &&
               _target != null &&
               _target.gameObject.activeInHierarchy &&
               camera.pixelRect.width > Zero &&
               camera.pixelWidth > ZeroPixels;
    }

    /// <summary>Projects the target point into viewport coordinates.</summary>
    /// <param name="camera">Camera used for the projection.</param>
    /// <param name="screenPosition">Projected target position.</param>
    /// <returns>True only when the target is in front of the camera.</returns>
    private bool TryGetTargetScreenPosition(Camera camera, out Vector3 screenPosition)
    {
        var targetPosition = _target.position + Vector3.up * _targetHeightOffset;
        screenPosition = camera.WorldToScreenPoint(targetPosition);
        return screenPosition.z > Zero;
    }

    /// <summary>Converts one horizontal screen pixel into a world-space camera distance.</summary>
    /// <param name="camera">Camera used for the conversion.</param>
    /// <param name="screenDepth">Depth of the target in front of the camera.</param>
    /// <returns>World-space distance represented by one pixel.</returns>
    private static float GetWorldUnitsPerPixel(Camera camera, float screenDepth)
    {
        if (camera.orthographic)
        {
            return OrthographicScale * camera.orthographicSize * camera.aspect / camera.pixelWidth;
        }

        var verticalWorldHeight =
            OrthographicScale * screenDepth * Mathf.Tan(camera.fieldOfView * Mathf.Deg2Rad * FieldOfViewScale);
        return verticalWorldHeight * camera.aspect / camera.pixelWidth;
    }

    /// <summary>Resolves the configured gameplay camera, or Camera.main when no exact name is configured.</summary>
    private void ResolveCamera()
    {
        var matchCount = 0;
        _camera = _cameraObjectName.Length == ZeroPixels
            ? Camera.main
            : FindUniqueActiveCamera(_cameraObjectName, out matchCount);

        var status = matchCount > 1
            ? $"Multiple active cameras named '{_cameraObjectName}' were found; centering is paused."
            : _camera == null
                ? _cameraObjectName.Length == ZeroPixels
                    ? "The gameplay camera (Camera.main) was not found."
                    : $"No active camera named '{_cameraObjectName}' was found."
                : $"Using camera '{_camera.name}'.";

        LogCameraStatus(status, matchCount > 1 || _camera == null);
    }

    /// <summary>Logs a camera resolution status only when it changes.</summary>
    /// <param name="status">Human-readable resolution status.</param>
    /// <param name="warning">True to log as warning; false to log as information.</param>
    private void LogCameraStatus(string status, bool warning)
    {
        if (string.Equals(status, _lastCameraStatus, StringComparison.Ordinal))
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

        _lastCameraStatus = status;
    }

    /// <summary>Resolves the configured character transform if it is available in the active scene hierarchy.</summary>
    private void ResolveTarget()
    {
        if (_targetTransformName.Length == ZeroPixels)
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

        LogTargetStatus(status, matchCount != 1);
    }

    /// <summary>Logs a target resolution status only when it changes.</summary>
    /// <param name="status">Human-readable resolution status.</param>
    /// <param name="warning">True to log as warning; false to log as information.</param>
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

    /// <summary>Finds the only enabled, active camera with an exact object name.</summary>
    /// <param name="exactName">Exact camera object name.</param>
    /// <param name="matchCount">Number of matching active cameras found.</param>
    /// <returns>The unique matching camera, or null if there is none or an ambiguity.</returns>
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

    /// <summary>Finds the only active transform with an exact name.</summary>
    /// <param name="exactName">Exact transform name.</param>
    /// <param name="matchCount">Number of matching active transforms found.</param>
    /// <returns>The unique matching transform, or null if there is none or an ambiguity.</returns>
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

    /// <summary>Gets an object's hierarchy path for logging.</summary>
    /// <param name="transform">Transform whose hierarchy path is requested.</param>
    /// <returns>Slash-separated hierarchy path.</returns>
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
