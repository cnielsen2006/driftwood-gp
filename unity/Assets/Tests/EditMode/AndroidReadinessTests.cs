using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using DriftwoodGP.UI;

namespace DriftwoodGP.Tests
{
    /// <summary>What can be verified without a phone: quality tiers, Android player settings, frame-rate target, render-scale cap, safe-area mapping.</summary>
    public class AndroidReadinessTests
    {
        [Test]
        public void MobileUrpTierIsTheAndroidDefault()
        {
            Assert.AreEqual(2, QualitySettings.count, "Desktop + Mobile tiers");
            var desktop = QualitySettings.GetRenderPipelineAssetAt(0) as UniversalRenderPipelineAsset;
            var mobile = QualitySettings.GetRenderPipelineAssetAt(1) as UniversalRenderPipelineAsset;
            Assert.NotNull(desktop); Assert.NotNull(mobile); Assert.AreNotSame(desktop, mobile);
            Assert.AreEqual(2, mobile.msaaSampleCount, "mobile: MSAA 2x"); Assert.AreEqual(1024, mobile.mainLightShadowmapResolution, "mobile: 1024 shadow map");
            Assert.AreEqual(1, mobile.shadowCascadeCount, "mobile: one cascade"); Assert.AreEqual(4, desktop.msaaSampleCount);
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]);
            var pd = qs.FindProperty("m_PerPlatformDefaultQuality"); bool android = false;
            for (int i = 0; i < pd.arraySize; i++)
            {
                var e = pd.GetArrayElementAtIndex(i); string n = e.FindPropertyRelative("first").stringValue; int level = e.FindPropertyRelative("second").intValue;
                if (n == "Android") { android = true; Assert.AreEqual(1, level, "Android starts on the Mobile tier"); }
                if (n == "Standalone") Assert.AreEqual(0, level);
            }
            Assert.IsTrue(android, "Android has an explicit default quality level");
        }

        [Test]
        public void AndroidPlayerSettings()
        {
            Assert.AreEqual(ColorSpace.Linear, PlayerSettings.colorSpace);
            Assert.AreEqual(ScriptingImplementation.IL2CPP, PlayerSettings.GetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android));
            Assert.AreEqual(AndroidArchitecture.ARM64, PlayerSettings.Android.targetArchitectures);
            Assert.IsTrue(PlayerSettings.allowedAutorotateToLandscapeLeft && PlayerSettings.allowedAutorotateToLandscapeRight);
            Assert.IsFalse(PlayerSettings.allowedAutorotateToPortrait || PlayerSettings.allowedAutorotateToPortraitUpsideDown, "landscape only");
            Assert.IsTrue(PlayerSettings.Android.renderOutsideSafeArea, "full-bleed 3D; the UI obeys Screen.safeArea"); Assert.IsTrue(PlayerSettings.Android.optimizedFramePacing);
            Assert.GreaterOrEqual((int)PlayerSettings.Android.minSdkVersion, 26);
        }

        [Test]
        public void SixtyFpsOnPhonesAndScaledRenderResolution()
        {
            Assert.AreEqual(60, Bootstrap.TargetFrameRate(true, false)); Assert.AreEqual(-1, Bootstrap.TargetFrameRate(false, false)); Assert.AreEqual(-1, Bootstrap.TargetFrameRate(true, true));
            Assert.AreEqual(1f, Quality.MobileScaleCap(1280), "small phone screens render at native");
            Assert.AreEqual(0.8f, Quality.MobileScaleCap(2400), 1e-4f, "2400x1080 renders 1920 wide");
            Assert.LessOrEqual(Quality.MobileScaleCap(3200), 0.6f + 1e-4f);
            var s = new SaveSettings();
            var phone = Quality.Resolve(s, true, 2400); var desk = Quality.Resolve(s, false, 2400);
            Assert.AreEqual(0.8f, phone.renderScale, 1e-4f); Assert.AreEqual(1f, desk.renderScale); Assert.LessOrEqual(phone.shadowSize, 1024);
        }

        [Test]
        public void SafeAreaInsetsMapScreenPixelsToPanelUnits()
        {
            // 2400x1080 screen, notch on the left (120 px), gesture bar at the bottom (60 px); panel 1431 x 644 units
            var v = SafeArea.Insets(new Rect(120, 60, 2280, 1020), 2400, 1080, 1431.5f, 644.4f);
            Assert.AreEqual(120f / 2400f * 1431.5f, v.x, 1e-3f); Assert.AreEqual(0f, v.y, 1e-3f); Assert.AreEqual(0f, v.z, 1e-3f); Assert.AreEqual(60f / 1080f * 644.4f, v.w, 1e-3f);
            Assert.AreEqual(Vector4.zero, SafeArea.Insets(new Rect(0, 0, 2400, 1080), 2400, 1080, 1431.5f, 644.4f), "full-screen safe area = no insets");
            var top = SafeArea.Insets(new Rect(0, 0, 2400, 1000), 2400, 1080, 1200f, 540f); Assert.AreEqual(40f, top.y, 1e-3f, "top inset measured from the top edge");
        }

        /// <summary>Shader.Find finds a shader in a player only when it is in Always Included Shaders or in a Resources folder: every shader of the game is one of the two.</summary>
        [Test]
        public void EveryRuntimeShaderIsAlwaysIncludedOrInResources()
        {
            var gs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]); var arr = gs.FindProperty("m_AlwaysIncludedShaders");
            var always = new System.Collections.Generic.HashSet<Shader>(); for (int i = 0; i < arr.arraySize; i++) { var sh = arr.GetArrayElementAtIndex(i).objectReferenceValue as Shader; if (sh != null) always.Add(sh); }
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[] { "Assets/Shaders" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid); var sh = AssetDatabase.LoadAssetAtPath<Shader>(path); n++;
                Assert.IsTrue(path.Contains("/Resources/") || always.Contains(sh), path + " (" + sh.name + ") is neither under Resources nor in Always Included Shaders: Shader.Find returns null in a player");
            }
            Assert.GreaterOrEqual(n, 15);
        }

        /// <summary>The synth renders on the audio thread: the project pins the DSP buffer (1024 frames, ~21 ms at 48 kHz) so weak phones do not crackle.</summary>
        [Test]
        public void AudioDspBufferIsPinnedForPhones()
        {
            var am = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/AudioManager.asset")[0]);
            Assert.AreEqual(DriftwoodGP.Editor.ProjectSetup.DspBufferSize, am.FindProperty("m_DSPBufferSize").intValue); Assert.AreEqual(DriftwoodGP.Editor.ProjectSetup.OutputSampleRate, am.FindProperty("m_OutputSamplingRate").intValue);
        }

        /// <summary>URP writes its asset's MSAA setting into QualitySettings.antiAliasing every frame the editor renders; ProjectSetup owns the same values so the file never changes.</summary>
        [Test]
        public void QualitySettingsAntiAliasingMatchesTheUrpAssets()
        {
            var qs = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]); var levels = qs.FindProperty("m_QualitySettings");
            Assert.AreEqual(4, levels.GetArrayElementAtIndex(0).FindPropertyRelative("antiAliasing").intValue); Assert.AreEqual(2, levels.GetArrayElementAtIndex(1).FindPropertyRelative("antiAliasing").intValue);
            Assert.IsFalse(EditorSettings.asyncShaderCompilation, "async compilation draws the cyan fallback shader for the first frames");
        }
    }
}
