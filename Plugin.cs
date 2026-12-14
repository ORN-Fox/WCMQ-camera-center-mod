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
    private const string PluginVersion = "1.1.0";
    private const bool DefaultCenteringEnabled = true;
    private const string DefaultCameraObjectName = "";
    private const string DefaultTargetTransformName = "[Swapper]";
    private const float DefaultTargetScreenX = 0.5f;
    private const float DefaultTargetHeightOffset = 1.0f;
    private const float DefaultMaxShiftPerRender = 2.0f;

    internal static ManualLogSource PluginLog { get; private set; }
    internal static ConfigEntry<bool> CenteringEnabled { get; private set; }
    internal static ConfigEntry<string> CameraObjectName { get; private set; }
    internal static ConfigEntry<string> TargetTransformName { get; private set; }
    internal static ConfigEntry<float> TargetScreenX { get; private set; }
    internal static ConfigEntry<float> TargetHeightOffset { get; private set; }
    internal static ConfigEntry<float> MaxShiftPerRender { get; private set; }

    private CameraCenterBehaviour _behaviour;
    private Il2CppSystem.Action<ScriptableRenderContext, Camera> _renderCallback;

    public override void Load()
    {
        PluginLog = Log;
        CenteringEnabled = Config.Bind(
            "Centering",
            "Enabled",
            DefaultCenteringEnabled,
            "Enable horizontal camera centering.");
        CameraObjectName = Config.Bind(
            "Centering",
            "CameraObjectName",
            DefaultCameraObjectName,
            "Exact gameplay camera name. Leave empty to use Camera.main.");
        TargetTransformName = Config.Bind(
            "Centering",
            "TargetTransformName",
            DefaultTargetTransformName,
            "Exact active character transform name.");
        TargetScreenX = Config.Bind(
            "Centering",
            "TargetScreenX",
            DefaultTargetScreenX,
            "Horizontal screen position: 0 is left, 0.5 is center, 1 is right.");
        TargetHeightOffset = Config.Bind(
            "Centering",
            "TargetHeightOffset",
            DefaultTargetHeightOffset,
            "World-space height above the character transform to center.");
        MaxShiftPerRender = Config.Bind(
            "Centering",
            "MaxShiftPerRender",
            DefaultMaxShiftPerRender,
            "Maximum camera translation in world units per render.");

        _behaviour = AddComponent<CameraCenterBehaviour>();
        _renderCallback =
            DelegateSupport.ConvertDelegate<Il2CppSystem.Action<ScriptableRenderContext, Camera>>(
                new Action<ScriptableRenderContext, Camera>(_behaviour.OnBeginCameraRendering));
        RenderPipelineManager.beginCameraRendering += _renderCallback;

        Log.LogInfo(
            $"Loaded v{PluginVersion}. Centering enabled={CenteringEnabled.Value}, " +
            $"target='{TargetTransformName.Value}', screenX={TargetScreenX.Value:0.00}.");
    }

    /// <summary>Removes the render pipeline callback during plugin unload.</summary>
    /// <returns>True so BepInEx completes the unload operation.</returns>
    public override bool Unload()
    {
        if (_renderCallback != null)
        {
            RenderPipelineManager.beginCameraRendering -= _renderCallback;
        }

        return true;
    }
}
