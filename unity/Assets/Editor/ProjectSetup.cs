// Idempotent project setup, run from the command line (tools/unity.sh run DriftwoodGP.Editor.ProjectSetup.Run) and automatically before builds.
// Everything is generated from code (nobody clicks in the editor): URP pipeline + renderer assets (desktop and cheaper mobile tier), quality
// tiers, graphics settings, linear colour space, player settings for Windows and Android, PanelSettings, Assets/Scenes/Main.unity with the
// Bootstrap object registered in the build settings. Running it twice changes nothing.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UIElements;

namespace DriftwoodGP.Editor
{
    public static class ProjectSetup
    {
        public const string SettingsDir = "Assets/Settings";
        public const string ScenePath = "Assets/Scenes/Main.unity";
        public const string DesktopPipeline = SettingsDir + "/DriftwoodURP-Desktop.asset", MobilePipeline = SettingsDir + "/DriftwoodURP-Mobile.asset";
        public const string DesktopRenderer = SettingsDir + "/DriftwoodRenderer-Desktop.asset", MobileRenderer = SettingsDir + "/DriftwoodRenderer-Mobile.asset";
        public const string PanelPath = SettingsDir + "/DriftwoodPanelSettings.asset", ThemePath = SettingsDir + "/DriftwoodTheme.tss";
        static readonly string[] ShaderNames = { "Driftwood/VertexLit", "Driftwood/Unlit", "Driftwood/Particle", "Driftwood/Water", "Driftwood/Sky",
            "Driftwood/Lava", "Driftwood/Ripple", "Driftwood/Aurora", "Driftwood/KitPoints" };

        /// <summary>Entry point: executeMethod DriftwoodGP.Editor.ProjectSetup.Run</summary>
        public static void Run()
        {
            Directory.CreateDirectory(SettingsDir); Directory.CreateDirectory("Assets/Scenes");
            AssetDatabase.Refresh();
            PlayerSettings.colorSpace = ColorSpace.Linear;
            EditorSettings.asyncShaderCompilation = false;    // async compile draws URP's cyan "FallbackLoading" shader for the first frames (empty portraits, cyan shots)
            var desktop = CreatePipeline(DesktopPipeline, DesktopRenderer, mobile: false);
            var mobile = CreatePipeline(MobilePipeline, MobileRenderer, mobile: true);
            ConfigureGraphics(desktop);
            ConfigureQuality(desktop, mobile);
            ConfigurePlayer();
            ConfigureAudio();
            FontSetup.Run();                                  // UI font asset + theme (before the PanelSettings pick the theme up) + start banner
            var panel = CreatePanelSettings();
            CreateScene(panel);
            AssetDatabase.SaveAssets(); AssetDatabase.Refresh();
            Debug.Log("[ProjectSetup] done");
        }

        // ---------------------------------------------------------------- URP
        static UniversalRenderPipelineAsset CreatePipeline(string path, string rendererPath, bool mobile)
        {
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rendererPath);
            }
            rd.renderingMode = RenderingMode.Forward;
            rd.depthPrimingMode = DepthPrimingMode.Disabled;
            EditorUtility.SetDirty(rd);

            var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(path);
            if (asset == null)
            {
                asset = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(asset, path);
            }
            // desktop: MSAA 4x, 2 shadow cascades, soft shadows; mobile: MSAA 2x, 1 cascade, smaller map, hard shadows. LDR (the look has no HDR).
            asset.supportsHDR = false;
            asset.msaaSampleCount = mobile ? 2 : 4;
            asset.renderScale = 1f;
            asset.mainLightShadowmapResolution = mobile ? 1024 : 2048;
            asset.shadowDistance = mobile ? 90f : 130f;
            asset.shadowCascadeCount = mobile ? 1 : 2;
            asset.shadowDepthBias = 1.0f; asset.shadowNormalBias = 1.0f;
            asset.supportsCameraDepthTexture = false; asset.supportsCameraOpaqueTexture = false;
            asset.useSRPBatcher = true;
            var so = new SerializedObject(asset);
            SetInt(so, "m_AdditionalLightsRenderingMode", 0);          // disabled
            SetInt(so, "m_MainLightRenderingMode", 1);                  // per pixel
            SetBool(so, "m_SupportsMainLightShadows", true);
            SetFloat(so, "m_Cascade2Split", 0.22f);
            SetBool(so, "m_SoftShadowsSupported", !mobile);
            SetInt(so, "m_SoftShadowQuality", mobile ? 1 : 2);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        static void SetInt(SerializedObject so, string n, int v) { var p = so.FindProperty(n); if (p != null) p.intValue = v; }
        static void SetBool(SerializedObject so, string n, bool v) { var p = so.FindProperty(n); if (p != null) p.boolValue = v; }
        static void SetFloat(SerializedObject so, string n, float v) { var p = so.FindProperty(n); if (p != null) p.floatValue = v; }

        static void ConfigureGraphics(UniversalRenderPipelineAsset desktop)
        {
            GraphicsSettings.defaultRenderPipeline = desktop;
            // our shaders are looked up with Shader.Find at runtime: make sure every player build contains them
            var gs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset");
            if (gs.Length == 0) return;
            var so = new SerializedObject(gs[0]);
            var arr = so.FindProperty("m_AlwaysIncludedShaders");
            foreach (var n in ShaderNames)
            {
                var sh = Shader.Find(n); if (sh == null) { Debug.LogError("[ProjectSetup] shader not found: " + n); continue; }
                bool have = false;
                for (int i = 0; i < arr.arraySize; i++) if (arr.GetArrayElementAtIndex(i).objectReferenceValue == sh) { have = true; break; }
                if (!have) { arr.InsertArrayElementAtIndex(arr.arraySize); arr.GetArrayElementAtIndex(arr.arraySize - 1).objectReferenceValue = sh; }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void ConfigureQuality(UniversalRenderPipelineAsset desktop, UniversalRenderPipelineAsset mobile)
        {
            var qs = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset");
            if (qs.Length == 0) return;
            var so = new SerializedObject(qs[0]);
            var levels = so.FindProperty("m_QualitySettings");
            // two tiers: 0 = Desktop, 1 = Mobile (Quality.SelectTier picks by platform at runtime)
            while (levels.arraySize > 2) levels.DeleteArrayElementAtIndex(levels.arraySize - 1);
            for (int i = 0; i < 2; i++)
            {
                var l = levels.GetArrayElementAtIndex(i);
                l.FindPropertyRelative("name").stringValue = i == 0 ? "Desktop" : "Mobile";
                l.FindPropertyRelative("customRenderPipeline").objectReferenceValue = i == 0 ? (Object)desktop : mobile;
                l.FindPropertyRelative("pixelLightCount").intValue = 0;
                l.FindPropertyRelative("shadows").intValue = 0;                        // legacy built-in shadow settings are unused under URP
                l.FindPropertyRelative("antiAliasing").intValue = i == 0 ? 4 : 2;    // URP writes its asset's msaaSampleCount into this field every frame the editor renders: own that value so the file stays unchanged
                l.FindPropertyRelative("vSyncCount").intValue = i == 0 ? 1 : 0;
                l.FindPropertyRelative("anisotropicTextures").intValue = i == 0 ? 2 : 1;
                l.FindPropertyRelative("realtimeReflectionProbes").boolValue = false;
                l.FindPropertyRelative("billboardsFaceCameraPosition").boolValue = false;
                l.FindPropertyRelative("softParticles").boolValue = false;
                l.FindPropertyRelative("globalTextureMipmapLimit").intValue = 0;
            }
            so.FindProperty("m_CurrentQuality").intValue = 0;
            var pd = so.FindProperty("m_PerPlatformDefaultQuality");
            if (pd != null)
            {
                for (int i = 0; i < pd.arraySize; i++)
                {
                    var e = pd.GetArrayElementAtIndex(i); var name = e.FindPropertyRelative("first").stringValue;
                    e.FindPropertyRelative("second").intValue = (name == "Android" || name == "iPhone" || name == "tvOS") ? 1 : 0;
                }
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- audio
        /// <summary>The synth renders in OnAudioFilterRead on the audio thread: a 1024-frame DSP buffer (21 ms at 48 kHz, "Best performance") keeps weak phones free of crackle; latency stays well under a frame pair.</summary>
        public const int DspBufferSize = 1024, OutputSampleRate = 48000;
        static void ConfigureAudio()
        {
            var am = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset");
            if (am.Length == 0) return;
            var so = new SerializedObject(am[0]);
            SetInt(so, "m_DSPBufferSize", DspBufferSize); SetInt(so, "m_RequestedDSPBufferSize", 0); SetInt(so, "m_OutputSamplingRate", OutputSampleRate);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------------------------------------------------------------- player settings
        static void ConfigurePlayer()
        {
            PlayerSettings.companyName = "Driftwood";
            PlayerSettings.productName = "Driftwood GP";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.driftwood.gp");
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.driftwood.gp");
            PlayerSettings.bundleVersion = "0.1.0";
            // our own animated splash (Game/UI/Menus/Splash.cs) replaces Unity's start-up splash; the app icon is also the Windows exe icon
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            const string IconPath = "Assets/Branding/AppIcon.png";
            AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
            var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
            else Debug.LogWarning("[ProjectSetup] " + IconPath + " missing: the build keeps Unity's default icon (run python tools/make_icon.py and copy branding/icon-1024.png there)");
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true; PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.allowedAutorotateToPortrait = false; PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.runInBackground = true;
            PlayerSettings.allowFullscreenSwitch = false;             // Alt+Enter / F11 are handled by WindowMode (one toggle, no double switch)
            PlayerSettings.defaultScreenWidth = 1280; PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed; PlayerSettings.resizableWindow = true;
            // Windows: DX11 first, DX12 available
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12 });
            // Android: IL2CPP + ARM64, Vulkan with GLES3 fallback, landscape only, sustained 60 fps (Application.targetFrameRate in Bootstrap)
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;   // Unity 6000.6 dropped x86_64; the emulator runs this through its ARM translation
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan, GraphicsDeviceType.OpenGLES3 });
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
            PlayerSettings.Android.renderOutsideSafeArea = true;      // full-bleed 3D under the cut-out; HudView / TouchControlsView / SafeArea keep the UI inside Screen.safeArea
            PlayerSettings.Android.optimizedFramePacing = true;       // Swappy frame pacing for the 60 fps target
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Low);
            PlayerSettings.SetIl2CppCompilerConfiguration(NamedBuildTarget.Android, Il2CppCompilerConfiguration.Release);
            EditorUserBuildSettings.buildAppBundle = false;
        }

        // ---------------------------------------------------------------- UI Toolkit panel
        static PanelSettings CreatePanelSettings()
        {
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemePath);
            var ps = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelPath);
            if (ps == null) { ps = ScriptableObject.CreateInstance<PanelSettings>(); AssetDatabase.CreateAsset(ps, PanelPath); }
            ps.scaleMode = PanelScaleMode.ScaleWithScreenSize; ps.referenceResolution = new Vector2Int(1280, 720);
            ps.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight; ps.match = 0.5f;
            if (theme != null) ps.themeStyleSheet = theme;
            EditorUtility.SetDirty(ps);
            return ps;
        }

        // ---------------------------------------------------------------- scene
        static void CreateScene(PanelSettings panel)
        {
            // idempotent: keep an existing scene that already has the configured Bootstrap (regenerating would only churn fileIDs)
            if (File.Exists(ScenePath))
            {
                var existing = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                var b0 = Object.FindAnyObjectByType<Bootstrap>();
                if (b0 != null && new SerializedObject(b0).FindProperty("panelSettings").objectReferenceValue == panel)
                {
                    EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
                    return;
                }
            }
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Bootstrap");
            var b = go.AddComponent<Bootstrap>();
            var so = new SerializedObject(b); so.FindProperty("panelSettings").objectReferenceValue = panel; so.ApplyModifiedPropertiesWithoutUndo();
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }
    }
}
