using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Jour/nuit de la scene pour le shader Custom/ToonAdvanced : un seul curseur pilote
//  - les ramps (lignes de nuit des atlas), via la variable globale _ToonNightBlend
//  - la couleur / l'intensite de la lumiere principale
//  - l'ambiance "plate" lue par le shader
// ExecuteAlways : le curseur agit aussi en mode edition, pour regler l'ambiance sans lancer le jeu.
[ExecuteAlways]
public class ToonDayNight : MonoBehaviour
{
    [Header("0 = plein jour, 1 = pleine nuit")]
    [Range(0f, 1f)] public float night;

    [Header("Lumiere principale (soleil / lune)")]
    [SerializeField] private Light mainLight;
    [SerializeField] private Color dayLightColor = new Color(1f, 0.96f, 0.9f);
    [SerializeField] private float dayLightIntensity = 1f;
    [SerializeField] private Color nightLightColor = new Color(0.55f, 0.65f, 1f);
    [SerializeField] private float nightLightIntensity = 0.75f;

    [Header("Ambiance")]
    [SerializeField] private bool driveAmbient = true;
    [SerializeField] private Color dayAmbient = new Color(0.42f, 0.47f, 0.6f);
    [SerializeField] private Color nightAmbient = new Color(0.22f, 0.26f, 0.45f);

    [Header("Reflets de l'environnement (vitres, materials Lit)")]
    // Les reflets sont precalcules a partir du ciel de jour : sans ca, les vitres refletent le jour en pleine nuit
    [SerializeField] private bool driveReflections = true;
    [SerializeField] private float dayReflectionIntensity = 1f;
    [SerializeField] private float nightReflectionIntensity = 0.2f;

    private static readonly int NightBlendId = Shader.PropertyToID("_ToonNightBlend");
    // Composants allumes, du plus ancien au plus recent : pendant un changement de scene, l'ancienne et la nouvelle
    // sont chargees en meme temps, et c'est le plus recent qui pilote
    private static readonly List<ToonDayNight> enabledInstances = new List<ToonDayNight>();
    private float appliedNight = -1f;

    public Light MainLight => mainLight;
    public bool DrivesAmbient => driveAmbient;

    private void OnEnable()
    {
        enabledInstances.Remove(this);
        enabledInstances.Add(this);
        Apply();
    }

    private void OnValidate()
    {
        // Appele aussi sur un composant desactive (Inspector, chargement) : lui ne pilote rien
        if (isActiveAndEnabled)
            Apply();
    }

    private void Update()
    {
        // Seulement quand la valeur change (animation, script de cycle jour/nuit...)
        if (!Mathf.Approximately(night, appliedNight))
            Apply();
    }

    private void OnDisable()
    {
        enabledInstances.Remove(this);
        appliedNight = -1f;
        // Un autre jour/nuit reste allume (scene suivante deja chargee) : c'est lui qui pilote
        if (enabledInstances.Count > 0)
        {
            enabledInstances[enabledInstances.Count - 1].Apply();
            return;
        }
        // Sans ce composant, la scene revient au jour : ramps et ciel, mais aussi le soleil, l'ambiance et les reflets
        // (sinon ils resteraient de nuit)
        Shader.SetGlobalFloat(NightBlendId, 0f);
        ApplyLight(0f);
        // Reglages d'eclairage de la scene active : pendant un changement de scene, la nouvelle est parfois deja active
        // quand l'ancienne s'eteint, on ne touche pas aux siens
        if (gameObject.scene == SceneManager.GetActiveScene())
            ApplyEnvironment(0f);
    }

    public void Apply()
    {
        appliedNight = night;
        Shader.SetGlobalFloat(NightBlendId, night);
        ApplyLight(night);
        ApplyEnvironment(night);
    }

    private void ApplyLight(float n)
    {
        if (mainLight == null) return;
        mainLight.color = Color.Lerp(dayLightColor, nightLightColor, n);
        mainLight.intensity = Mathf.Lerp(dayLightIntensity, nightLightIntensity, n);
    }

    private void ApplyEnvironment(float n)
    {
        if (driveAmbient)
        {
            // Le shader lit la couleur moyenne des harmoniques spheriques (ambientProbe) :
            // on la remplit directement, ce qui marche aussi en jeu sans recalcul d'eclairage.
            Color ambient = Color.Lerp(dayAmbient, nightAmbient, n);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = ambient;
            var probe = new SphericalHarmonicsL2();
            probe.AddAmbientLight(ambient.linear); // les harmoniques sont en espace lineaire
            RenderSettings.ambientProbe = probe;
        }

        if (driveReflections)
            RenderSettings.reflectionIntensity = Mathf.Lerp(dayReflectionIntensity, nightReflectionIntensity, n);
    }

    // Le soleil a-t-il encore les valeurs calculees pour la nuit actuelle ? (sinon il a ete change a la main)
    public bool LightIsUpToDate() =>
        mainLight == null || (mainLight.color == Color.Lerp(dayLightColor, nightLightColor, night)
            && Mathf.Approximately(mainLight.intensity, Mathf.Lerp(dayLightIntensity, nightLightIntensity, night)));

#if UNITY_EDITOR
    // Editeur (appele par ToonDayNightSync) : en plein jour ou en pleine nuit, ce qui a ete change a la main sur le
    // soleil, l'ambiance (fenetre Lighting) ou les reflets devient la valeur de jour (ou de nuit). Sans ca, le prochain
    // Apply (recompilation, ouverture de la scene) remettrait les anciennes valeurs sans prevenir.
    // Entre les deux, tout est calcule : rien n'est garde.
    public bool KeepManualChanges()
    {
        if (night > 0f && night < 1f) return false;
        // Nuit pas encore appliquee (animation en cours) : le soleil montre encore l'ancienne valeur
        if (!Mathf.Approximately(night, appliedNight)) return false;
        bool isNight = night >= 1f;
        bool changed = false;
        if (mainLight != null)
        {
            if (isNight) changed |= Keep(ref nightLightColor, mainLight.color) | Keep(ref nightLightIntensity, mainLight.intensity);
            else changed |= Keep(ref dayLightColor, mainLight.color) | Keep(ref dayLightIntensity, mainLight.intensity);
        }
        // Source d'ambiance changee (Skybox...) : rien a garder, Apply la remettra en couleur unie
        if (driveAmbient && RenderSettings.ambientMode == AmbientMode.Flat)
        {
            if (isNight) changed |= Keep(ref nightAmbient, RenderSettings.ambientLight);
            else changed |= Keep(ref dayAmbient, RenderSettings.ambientLight);
        }
        if (driveReflections)
        {
            if (isNight) changed |= Keep(ref nightReflectionIntensity, RenderSettings.reflectionIntensity);
            else changed |= Keep(ref dayReflectionIntensity, RenderSettings.reflectionIntensity);
        }
        if (changed)
        {
            UnityEditor.EditorUtility.SetDirty(this);
            if (UnityEditor.PrefabUtility.IsPartOfPrefabInstance(this))
                UnityEditor.PrefabUtility.RecordPrefabInstancePropertyModifications(this);
            // L'ambiance changee dans Lighting ne remplit pas les harmoniques lues par le shader : on les remet
            ApplyEnvironment(night);
        }
        return changed;
    }

    private static bool Keep(ref Color stored, Color current)
    {
        if (stored == current) return false;
        stored = current;
        return true;
    }

    private static bool Keep(ref float stored, float current)
    {
        if (Mathf.Approximately(stored, current)) return false;
        stored = current;
        return true;
    }
#endif
}
