using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Creates (or reuses) everything the game-feel post-processing needs. Safe to run any number
/// of times: assets and the renderer feature are looked up first and only created if missing.
///   - Assets/Settings/FeelVolume.asset   Volume profile: Color Adjustments, Vignette 0.18, Film Grain
///                                        0.04, Bloom (threshold 1.1, intensity 0.4), Lens Distortion
///                                        (unused). CA is off: it runs masked in the glitch pass.
///   - Assets/Settings/FeelGlitch.mat     material for the full-screen glitch pass
///   - "FeelGlitch" Full Screen Pass Renderer Feature on Assets/Settings/Renderer2D.asset
///     (Fetch Color Buffer, before post-processing, off until FeelPost turns it on)
/// </summary>
public static class FeelSetup
{
    const string ProfilePath = "Assets/Settings/FeelVolume.asset";
    const string GlitchMatPath = "Assets/Settings/FeelGlitch.mat";
    const string RendererPath = "Assets/Settings/Renderer2D.asset";
    const string FeatureName = "FeelGlitch";

    public struct Result
    {
        public VolumeProfile profile;
        public Material glitchMaterial;
        public ScriptableRendererFeature glitchFeature;
    }

    [MenuItem("Tools/Game Feel/Set Up Post-Processing")]
    public static void SetUpMenu()
    {
        var r = Ensure();
        Debug.Log($"Game feel set up: profile={r.profile != null}, glitch feature={r.glitchFeature != null}");
    }

    public static Result Ensure()
    {
        var r = new Result
        {
            profile = EnsureProfile(),
            glitchMaterial = EnsureMaterial(GlitchMatPath, "Hidden/Feel/Glitch"),
        };
        r.glitchFeature = EnsureFeature(r.glitchMaterial);
        AssetDatabase.SaveAssets();
        return r;
    }

    // ---- volume profile ----

    static VolumeProfile EnsureProfile()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
        if (!profile)
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(profile, ProfilePath);
        }

        var bloom = Get<Bloom>(profile);
        bloom.threshold.value = 1.1f;             // plain UI never exceeds 1.0: text and white posts never bloom
        bloom.intensity.value = 0.4f;
        bloom.scatter.value = 0.6f;

        var vignette = Get<Vignette>(profile);
        vignette.intensity.value = 0.18f;
        vignette.smoothness.value = 0.45f;

        var ca = Get<ChromaticAberration>(profile);
        ca.intensity.value = 0f;
        ca.active = false;                        // CA lives in the screen-masked glitch pass now

        var grain = Get<FilmGrain>(profile);      // always-on paper grain
        grain.type.value = FilmGrainLookup.Thin1;
        grain.intensity.value = 0.04f;
        grain.response.value = 0.8f;

        var color = Get<ColorAdjustments>(profile);
        color.contrast.value = 0f; color.postExposure.value = 0f; color.saturation.value = 0f;
        color.colorFilter.value = Color.white;

        var lens = Get<LensDistortion>(profile);
        lens.intensity.value = 0f; lens.scale.value = 1f;

        EditorUtility.SetDirty(profile);
        return profile;
    }

    static T Get<T>(VolumeProfile profile) where T : VolumeComponent
    {
        if (!profile.TryGet(out T c))
        {
            c = profile.Add<T>(true);                    // every parameter overridden, so runtime values apply
            c.name = typeof(T).Name;
            AssetDatabase.AddObjectToAsset(c, profile);
        }
        foreach (var p in c.parameters) p.overrideState = true;
        EditorUtility.SetDirty(c);
        return c;
    }

    // ---- materials ----

    static Material EnsureMaterial(string path, string shaderName)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find(shaderName);
        if (!shader) { Debug.LogError("FeelSetup: shader not found: " + shaderName); return mat; }
        if (!mat)
        {
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (mat.shader != shader) mat.shader = shader;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ---- renderer feature ----

    static ScriptableRendererFeature EnsureFeature(Material glitchMaterial)
    {
        var data = AssetDatabase.LoadAssetAtPath<ScriptableRendererData>(RendererPath);
        if (!data) { Debug.LogError("FeelSetup: renderer data not found at " + RendererPath); return null; }

        // Already there? (by type and name) — never add a second one.
        var feature = data.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(f => f && f.name == FeatureName);
        if (!feature)
        {
            feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
            feature.name = FeatureName;
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
            // Same bookkeeping as URP's own "Add Renderer Feature" button: the list and its id map.
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++;
            map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedProperties();
        }

        feature.passMaterial = glitchMaterial;
        feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
        feature.fetchColorBuffer = true;
        feature.SetActive(false);                       // FeelPost switches it on only while glitching
        EditorUtility.SetDirty(feature);
        EditorUtility.SetDirty(data);
        return feature;
    }
}
