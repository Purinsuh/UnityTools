using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Valeurs globales lues par le shader Custom/ToonAdvanced, mises a jour avant chaque image (jeu et editeur) :
// _ToonAmbientColor = couleur moyenne de l'ambiance de la scene (bande L0 des harmoniques spheriques).
// Unity ne donne pas l'ambiance aux objets precalcules (lightmap) par leurs harmoniques : sans cette valeur,
// leur "Lumiere ambiante" resterait a zero, de jour comme de nuit.
public static class ToonShaderGlobals
{
    private static readonly int AmbientColorId = Shader.PropertyToID("_ToonAmbientColor");

#if UNITY_EDITOR
    [UnityEditor.InitializeOnLoadMethod]
#endif
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Register()
    {
        RenderPipelineManager.beginContextRendering -= BeforeRendering;
        RenderPipelineManager.beginContextRendering += BeforeRendering;
    }

    private static void BeforeRendering(ScriptableRenderContext context, List<Camera> cameras)
    {
        var sh = RenderSettings.ambientProbe;
        var ambient = new Color(sh[0, 0], sh[1, 0], sh[2, 0]);
        // Les harmoniques sont en lineaire ; un projet en Gamma attend des couleurs en gamma
        if (QualitySettings.activeColorSpace == ColorSpace.Gamma) ambient = ambient.gamma;
        Shader.SetGlobalVector(AmbientColorId, ambient);
    }
}
