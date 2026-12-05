using System;
using System.IO;
using System.Linq;
using System.Reflection;
using MossBot;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if !MOSS_CHECK
using UnityEngine.Rendering.Universal;
#endif

/// <summary>
/// Batchmode entry points:
///   -executeMethod BuildTools.Setup        (player settings, legacy input, URP asset + renderer, materials, Main scene)
///   -executeMethod BuildTools.BuildWindows (Builds/Win/MossBot.exe)
/// Screenshots are taken by the built player:  MossBot.exe -mossshots C:\path\to\dir
/// </summary>
public static class BuildTools
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string SettingsDir = "Assets/Settings";
    const string MatDir = "Assets/Resources/Materials";

    [MenuItem("MossBot/Setup Project")]
    public static void Setup()
    {
        PlayerSettings.companyName = "Kshyeon";
        PlayerSettings.productName = "MossBot";
        PlayerSettings.colorSpace = ColorSpace.Linear;
        PlayerSettings.defaultScreenWidth = 1600;
        PlayerSettings.defaultScreenHeight = 900;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;
        PlayerSettings.runInBackground = true;
        PlayerSettings.visibleInBackground = true;
        PlayerSettings.allowFullscreenSwitch = true;
        try { PlayerSettings.SplashScreen.show = false; } catch (Exception e) { Debug.Log("[MossBot] splash: " + e.Message); }
        SetLegacyInput();

        Directory.CreateDirectory(SettingsDir);
        Directory.CreateDirectory(MatDir);
        SetupUrp();
        CreateMaterials();

        Directory.CreateDirectory("Assets/Scenes");
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var go = new GameObject("Bootstrap");
        go.AddComponent<Bootstrap>();
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[MossBot] Setup done.");
    }

    static void SetLegacyInput()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (assets == null || assets.Length == 0) { Debug.LogWarning("[MossBot] ProjectSettings.asset not found"); return; }
        var so = new SerializedObject(assets[0]);
        var prop = so.FindProperty("activeInputHandler");
        if (prop != null) { prop.intValue = 0; so.ApplyModifiedProperties(); Debug.Log("[MossBot] activeInputHandler = Input Manager (old)"); }
    }

    static Type FindType(string fullName)
    {
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
        {
            var t = a.GetType(fullName, false);
            if (t != null) return t;
        }
        return null;
    }

    static void SetField(UnityEngine.Object o, string prop, Action<SerializedProperty> set)
    {
        var so = new SerializedObject(o);
        var p = so.FindProperty(prop);
        if (p == null) { Debug.LogWarning("[MossBot] property not found: " + prop); return; }
        set(p);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ URP
    static void SetupUrp()
    {
#if !MOSS_CHECK
        string assetPath = SettingsDir + "/MossURP.asset";
        string rendPath = SettingsDir + "/MossURP_Renderer.asset";
        var asset = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (asset == null)
        {
            ScriptableRendererData data = null;
            try
            {
                var m = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset", BindingFlags.NonPublic | BindingFlags.Static);
                var rtype = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.RendererType");
                object universal = Enum.ToObject(rtype, 1); // UniversalRenderer
                var ps = m.GetParameters();
                object[] args = ps.Length == 4 ? new object[] { rendPath, universal, false, "Renderer" } : new object[] { rendPath, universal, false };
                data = (ScriptableRendererData)m.Invoke(null, args);
            }
            catch (Exception e) { Debug.LogWarning("[MossBot] CreateRendererAsset via reflection failed: " + e); }
            asset = UniversalRenderPipelineAsset.Create(data);
            AssetDatabase.CreateAsset(asset, assetPath);
            if (data == null) asset.LoadBuiltinRendererData();
        }

        asset.supportsHDR = true;
        asset.msaaSampleCount = 4;
        asset.renderScale = 1f;
        asset.shadowDistance = 75f;
        asset.shadowCascadeCount = 2;
        asset.cascade2Split = 0.28f;
        asset.mainLightShadowmapResolution = 2048;
        asset.shadowDepthBias = 1.0f;
        asset.shadowNormalBias = 0.8f;
        asset.supportsCameraDepthTexture = true;
        asset.supportsCameraOpaqueTexture = false;
        try { SetField(asset, "m_SoftShadowsSupported", p => p.boolValue = true); } catch { }
        try { SetField(asset, "m_SoftShadowQuality", p => p.intValue = 3); } catch { } // High
        try { SetField(asset, "m_MainLightShadowsSupported", p => p.boolValue = true); } catch { }
        EditorUtility.SetDirty(asset);

        // SSAO renderer feature (soft contact shadows between low-poly props)
        try
        {
            UniversalRendererData urd = null;
            {
                var so0 = new SerializedObject(asset);
                var list = so0.FindProperty("m_RendererDataList");
                if (list != null && list.arraySize > 0) urd = list.GetArrayElementAtIndex(0).objectReferenceValue as UniversalRendererData;
            }
            if (urd == null) Debug.LogWarning("[MossBot] renderer data not found for SSAO");
            if (urd != null && !urd.rendererFeatures.Any(f => f is ScreenSpaceAmbientOcclusion))
            {
                var ssao = ScriptableObject.CreateInstance<ScreenSpaceAmbientOcclusion>();
                ssao.name = "SSAO";
                AssetDatabase.AddObjectToAsset(ssao, urd);
                urd.rendererFeatures.Add(ssao);
                try
                {
                    var so = new SerializedObject(ssao);
                    var s = so.FindProperty("m_Settings");
                    if (s != null)
                    {
                        var p = s.FindPropertyRelative("Intensity"); if (p != null) p.floatValue = 0.55f;
                        p = s.FindPropertyRelative("Radius"); if (p != null) p.floatValue = 0.4f;
                        p = s.FindPropertyRelative("DirectLightingStrength"); if (p != null) p.floatValue = 0.2f;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                catch (Exception e) { Debug.LogWarning("[MossBot] SSAO settings: " + e.Message); }
                // keep the rendererFeatureMap in sync
                try
                {
                    var so = new SerializedObject(urd);
                    var map = so.FindProperty("m_RendererFeatureMap");
                    if (map != null)
                    {
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(ssao, out string _, out long localId);
                        map.arraySize++;
                        map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                catch (Exception e) { Debug.LogWarning("[MossBot] SSAO map: " + e.Message); }
                EditorUtility.SetDirty(urd);
            }
        }
        catch (Exception e) { Debug.LogWarning("[MossBot] SSAO not added: " + e.Message); }

        GraphicsSettings.defaultRenderPipeline = asset;
        int cur = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = asset;
        }
        QualitySettings.SetQualityLevel(cur, false);

        try
        {
            var gs = FindType("UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings");
            var ensure = gs?.GetMethod("Ensure", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
            if (ensure != null)
            {
                var ps = ensure.GetParameters();
                ensure.Invoke(null, ps.Select(p => p.HasDefaultValue ? p.DefaultValue : (p.ParameterType.IsValueType ? Activator.CreateInstance(p.ParameterType) : null)).ToArray());
            }
        }
        catch (Exception e) { Debug.LogWarning("[MossBot] global settings: " + e.Message); }
        AssetDatabase.SaveAssets();
        Debug.Log("[MossBot] URP asset assigned: " + assetPath);
#endif
    }

    // ------------------------------------------------------------------ materials
    static Material Mat(string name, string shaderName)
    {
        string path = MatDir + "/" + name + ".mat";
        var sh = Shader.Find(shaderName);
        if (sh == null) { Debug.LogError("[MossBot] shader not found: " + shaderName); sh = Shader.Find("Universal Render Pipeline/Unlit"); }
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        else m.shader = sh;
        return m;
    }

    static void KeywordsBase(Material m)
    {
        try
        {
            var t = FindType("UnityEditor.BaseShaderGUI");
            var mi = t?.GetMethods(BindingFlags.Public | BindingFlags.Static).FirstOrDefault(x => x.Name == "SetMaterialKeywords" && x.GetParameters().Length == 3);
            if (mi != null) mi.Invoke(null, new object[] { m, null, null });
            else Debug.LogWarning("[MossBot] BaseShaderGUI.SetMaterialKeywords not found");
        }
        catch (Exception e) { Debug.LogWarning("[MossBot] keywords " + m.name + ": " + e); }
    }

    static void KeywordsParticle(Material m)
    {
        try
        {
            var t = FindType("UnityEditor.Rendering.Universal.ShaderGUI.ParticleGUI");
            var mi = t?.GetMethod("SetMaterialKeywords", BindingFlags.Public | BindingFlags.Static);
            mi?.Invoke(null, new object[] { m });
        }
        catch (Exception e) { Debug.LogWarning("[MossBot] particle keywords: " + e); }
    }

    static void Transparent(Material m, bool cullOff = false)
    {
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        if (m.HasProperty("_Cull")) m.SetFloat("_Cull", cullOff ? 0f : 2f);
        KeywordsBase(m);
        // explicit fallback in case the GUI helper is unavailable
        m.SetOverrideTag("RenderType", "Transparent");
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
    }

    static void CreateMaterials()
    {
        var vlit = Mat("VLit", "MossBot/VertexLit");
        vlit.SetColor("_BaseColor", Color.white);
        vlit.SetFloat("_Smoothness", 0.18f);
        vlit.SetFloat("_SpecularHighlights", 0f);
        vlit.SetColor("_SpecColor", new Color(0.1f, 0.1f, 0.1f, 1f));
        vlit.DisableKeyword("_SPECULAR_COLOR");
        vlit.enableInstancing = true;

        var spec = Mat("VLitSpec", "MossBot/VertexLit");
        spec.SetColor("_BaseColor", Color.white);
        spec.SetFloat("_Smoothness", 0.68f);
        spec.SetFloat("_SpecularHighlights", 1f);
        spec.SetColor("_SpecColor", new Color(0.32f, 0.32f, 0.3f, 1f));
        spec.EnableKeyword("_SPECULAR_COLOR");
        spec.enableInstancing = true;

        var glass = Mat("Glass", "Universal Render Pipeline/Simple Lit");
        glass.SetColor("_BaseColor", new Color(0.78f, 0.9f, 0.92f, 0.22f));
        glass.SetFloat("_Smoothness", 0.9f);
        glass.SetFloat("_SpecularHighlights", 1f);
        glass.SetColor("_SpecColor", new Color(0.5f, 0.5f, 0.5f, 1f));
        Transparent(glass, true);
        glass.EnableKeyword("_SPECULAR_COLOR");

        var water = Mat("Water", "Universal Render Pipeline/Simple Lit");
        water.SetColor("_BaseColor", new Color(0.42f, 0.7f, 0.78f, 0.62f));
        water.SetFloat("_Smoothness", 0.92f);
        water.SetFloat("_SpecularHighlights", 1f);
        water.SetColor("_SpecColor", new Color(0.55f, 0.55f, 0.55f, 1f));
        Transparent(water);
        water.EnableKeyword("_SPECULAR_COLOR");

        var ghost = Mat("Ghost", "Universal Render Pipeline/Unlit");
        ghost.SetColor("_BaseColor", new Color(0.45f, 1f, 0.55f, 0.38f));
        Transparent(ghost, true);

        var bad = Mat("GhostBad", "Universal Render Pipeline/Unlit");
        bad.SetColor("_BaseColor", new Color(1f, 0.4f, 0.35f, 0.38f));
        Transparent(bad, true);

        foreach (var n in new[] { "Particle", "Shaft" })
        {
            var p = Mat(n, "Universal Render Pipeline/Particles/Unlit");
            p.SetColor("_BaseColor", Color.white);
            Transparent(p, true);
            KeywordsParticle(p);
            KeywordsBase(p);
            p.SetFloat("_ZWrite", 0f);
            p.renderQueue = 3000;
        }

        var sky = Mat("Sky", "Skybox/Procedural");
        sky.SetFloat("_SunSize", 0.035f);
        sky.SetFloat("_SunSizeConvergence", 6f);
        sky.SetFloat("_AtmosphereThickness", 0.72f);
        sky.SetColor("_SkyTint", new Color(0.62f, 0.7f, 0.72f));
        sky.SetColor("_GroundColor", new Color(0.55f, 0.52f, 0.46f));
        sky.SetFloat("_Exposure", 1.05f);

        foreach (var name in new[] { "VLit", "VLitSpec", "Glass", "Water", "Ghost", "GhostBad", "Particle", "Shaft", "Sky" })
            EditorUtility.SetDirty(AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + name + ".mat"));
        AssetDatabase.SaveAssets();
        Debug.Log("[MossBot] materials created");
    }

    /// <summary>Batchmode screenshots: enters Play mode; Game reads -mossshots DIR and exits the editor when done.</summary>
    public static void CaptureShots()
    {
        if (!File.Exists(ScenePath)) Setup();
        EditorSettings.enterPlayModeOptionsEnabled = false;
        EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        EditorApplication.EnterPlaymode();
        Debug.Log("[MossBot] entering play mode for capture");
    }

    // ------------------------------------------------------------------ build
    [MenuItem("MossBot/Build Windows")]
    public static void BuildWindows()
    {
        if (!File.Exists(ScenePath)) Setup();
        Directory.CreateDirectory("Builds/Win");
        var opts = new BuildPlayerOptions
        {
            scenes = new[] { ScenePath },
            locationPathName = "Builds/Win/MossBot.exe",
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };
        var report = BuildPipeline.BuildPlayer(opts);
        Debug.Log("[MossBot] Build result: " + report.summary.result + " size=" + report.summary.totalSize + " errors=" + report.summary.totalErrors);
        if (Application.isBatchMode && report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
