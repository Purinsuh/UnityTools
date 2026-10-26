using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// Onglet Personnages : style, ombres, liseré, reflets et contour (une couleur par partie : cheveux, peau, vêtements,
// visage) des personnages sélectionnés. Le décor a son onglet (ShaderToolsWindow.Decor.cs).
public partial class ShaderToolsWindow
{
    private void DrawCharactersTab()
    {
        var mats = GetCompatibleMaterials();

        TabHelp("Règle l'apparence des personnages sélectionnés, contour compris.\n" +
            "1. Sélectionne un personnage dans la scène ou la Hierarchy (son objet principal : tous ses morceaux suivent).\n" +
            "2. Choisis un style de base.\n" +
            "3. Déplie « Contour » et donne une partie à chaque material (cheveux, peau, vêtements, visage). Ctrl+Z annule.\n" +
            "Les murs, meubles et objets se règlent dans l'onglet « 2 Décor ».");

        if (mats.Count == 0)
        {
            DrawNoCompatibleMaterials();
            return;
        }
        DrawSelectedMaterialNames(mats);

        scroll = EditorGUILayout.BeginScrollView(scroll);

        var toonMats = mats.Where(m => m.shader.name == ShaderToon).ToList();
        if (toonMats.Count > 0)
            DrawCharacterToonSettings(toonMats);

        var mangaMats = mats.Where(m => m.shader.name != ShaderToon).ToList();
        if (mangaMats.Count > 0)
            DrawMangaDotsSettings(mangaMats);

        EditorGUILayout.EndScrollView();
    }

    private void DrawCharacterToonSettings(List<Material> mats)
    {
        Material reference = mats[0];
        EditorGUILayout.LabelField("Toon Advanced (" + mats.Count + " material(s))", EditorStyles.largeLabel);
        DrawStyleButtons(mats, false);
        DrawTwoSided(mats, reference, "Deux faces (mèches, jupes, rubans)",
            "Pour les surfaces fines vues des deux côtés : sans ça, elles disparaissent vues de dos. " +
            "Cache aussi les taches sombres du contour à l'intérieur des vêtements.");

        // Mêmes clés qu'avant l'onglet Décor : les sections restent dépliées comme l'utilisateur les avait laissées
        if (Section("Ombres", "Ombres", "Couleur des ombres, netteté de la limite ombre / lumière, ombres projetées."))
        {
            DrawRampChoice(mats, reference);
            DrawShadowSliders(mats, reference);
        }
        DrawRimSection("Rim", mats, reference, "Fine ligne claire (ou sombre en mode Encre) sur les bords du personnage.");
        DrawReflectionsSection("Reflets", mats, reference);
        DrawLightsSection("Lumiere", mats, reference);
        if (reference.HasProperty("_Outline") &&
            Section("Contour", "Contour", "Trait autour du personnage, avec une couleur par partie (cheveux, peau, vêtements, visage)."))
            DrawOutlineSettings(mats);
        if (Section("Perso_Ramp", "Créer ou retoucher une ramp", RampGeneratorSummary +
            " Un atlas peut avoir une ligne par zone du personnage (peau, cheveux, tissus...)."))
            DrawRampGenerator(mats);
    }

    // =====================================================================
    // Contour des personnages : une "partie" par material (cheveux, peau, vetements) avec sa couleur,
    // masque peau pour les materials qui melangent peau et vetements, objets sans contour (yeux...).
    // =====================================================================

    private const string NoOutlineSuffix = "_SansContour";

    private struct OutlineZone
    {
        public string label;
        public Color color;
        public float outerFade;
    }

    // Index = valeur de _OutlineZone (0 = personnalise : l'outil ne change rien)
    private static readonly OutlineZone[] OutlineZones =
    {
        new OutlineZone { label = "Personnalise" },
        new OutlineZone { label = "Cheveux", color = new Color(0.45f, 0.4f, 0.45f), outerFade = 0f },
        new OutlineZone { label = "Peau", color = new Color(0.8f, 0.55f, 0.5f), outerFade = 0f },
        // Gris bleu, et bord exterieur adouci : les vetements clairs ne sont pas cernes de sombre
        new OutlineZone { label = "Vetements", color = new Color(0.42f, 0.47f, 0.62f), outerFade = 0.6f },
        new OutlineZone { label = "Peau + vetements (masque)", color = new Color(0.42f, 0.47f, 0.62f), outerFade = 0.6f },
        // Contour de peau, eclairage en sphere et pas d'ombres portees (ToonFaceNormals.cs)
        new OutlineZone { label = "Visage", color = new Color(0.8f, 0.55f, 0.5f), outerFade = 0f },
    };

    private const int FaceZone = 5;
    // Recul du contour du visage : le cache sur le rebord des paupieres (l'oeil est enfonce d'environ 1 cm)
    // tout en le gardant sur le menton et les joues
    private const float FaceZOffset = 0.02f;

    private static bool IsNoOutlineVariant(Material mat) => mat.name.EndsWith(NoOutlineSuffix);

    private static int GetOutlineZone(Material mat) =>
        mat.HasProperty("_OutlineZone") ? Mathf.Clamp(Mathf.RoundToInt(mat.GetFloat("_OutlineZone")), 0, OutlineZones.Length - 1) : 0;

    private void DrawOutlineSettings(List<Material> allMats)
    {
        if (!allMats[0].HasProperty("_Outline")) return;

        // Les variantes "sans contour" (yeux...) ne suivent pas les reglages du personnage
        var mats = allMats.Where(m => !IsNoOutlineVariant(m)).ToList();
        if (mats.Count > 0)
        {
            Material reference = mats[0];
            // Le drawer [ToonOutline] du shader active / coupe la passe Outline en meme temps que la valeur
            DrawToggle(mats, reference, "_Outline", "Activer");
            if (reference.GetFloat("_Outline") > 0.5f)
            {
                DrawOutlineZones(mats);
                EditorGUILayout.LabelField("Tout le personnage", EditorStyles.miniBoldLabel);
                DrawFloatSlider(mats, reference, "_OutlineTextureTint", "Teinte par la texture", 0f, 1f);
                DrawFloatSlider(mats, reference, "_OutlineDistance", "Distance de reference (m)", 0.5f, 20f);
                // Taches sombres a l'interieur des vetements vus de dos : case "Deux faces" en haut de l'onglet
                if (mats.Any(m => m.HasProperty("_OutlineOuterFade") && m.GetFloat("_OutlineOuterFade") > 0f))
                    DrawDepthWarning("la « silhouette extérieure plus claire » ne sait plus quels traits sont à l'extérieur.");
                DrawOutlineNormalsButton();
            }
        }
        DrawNoOutlineObjects();
    }

    // Une ligne par material pour choisir sa partie, puis les reglages de chaque partie
    private void DrawOutlineZones(List<Material> mats)
    {
        EditorGUILayout.LabelField("Partie de chaque material (survoler une ligne l'allume dans la vue Scene)", EditorStyles.miniBoldLabel);
        var labels = OutlineZones.Select(z => z.label).ToArray();
        // Une ligne par material : vignette de sa texture, nom court (sans le debut commun a tous), et sa partie
        var shortNames = GetShortNames(mats);
        for (int i = 0; i < mats.Count; i++)
        {
            var mat = mats[i];
            var baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            var row = EditorGUILayout.BeginHorizontal();
            DrawMaterialThumbnail(GUILayoutUtility.GetRect(32, 32, GUILayout.Width(32), GUILayout.Height(32)), mat, baseMap);
            EditorGUILayout.BeginVertical();
            EditorGUILayout.LabelField(new GUIContent(shortNames[i], mat.name + (baseMap != null ? "\nTexture : " + baseMap.name : "")), EditorStyles.boldLabel);
            int zone = GetOutlineZone(mat);
            int previousZone = zone;
            EditorGUI.BeginChangeCheck();
            zone = EditorGUILayout.Popup(zone, labels);
            if (EditorGUI.EndChangeCheck())
            {
                SetOutlineZone(mat, zone, mats);
                if ((previousZone == FaceZone) != (zone == FaceZone))
                    SetFaceMarks(CollectFaceParts(new[] { mat }, false, out _), zone == FaceZone);
            }
            EditorGUILayout.EndVertical();
            EditorGUILayout.EndHorizontal();
            TrackHover(row, mat);
        }

        // Peau : materials "Peau" + la partie peau (masque) des materials "Peau + vetements"
        var mixed = mats.Where(m => GetOutlineZone(m) == 4).ToList();
        var faces = mats.Where(m => GetOutlineZone(m) == FaceZone).ToList();
        DrawZoneSettings("Cheveux", mats.Where(m => GetOutlineZone(m) == 1).ToList(), new List<Material>());
        DrawZoneSettings("Visage", faces, new List<Material>(), true);
        if (faces.Count > 0) DrawFaceStatus(faces);
        DrawZoneSettings("Peau", mats.Where(m => GetOutlineZone(m) == 2).ToList(), mixed);
        DrawZoneSettings("Vetements", mats.Where(m => GetOutlineZone(m) == 3 || GetOutlineZone(m) == 4).ToList(), new List<Material>());
        DrawZoneSettings("Personnalise", mats.Where(m => GetOutlineZone(m) == 0).ToList(), new List<Material>());

        // Materials peau + vetements : il leur faut un masque pour savoir ou est la peau
        if (mixed.Count > 0)
        {
            DrawTexture(mixed, mixed[0], "_OutlineSkinMask", "Masque peau (blanc = peau)");
            var missing = mixed.Where(m => m.GetTexture("_OutlineSkinMask") == null).ToList();
            if (missing.Count > 0)
                EditorGUILayout.HelpBox("Sans masque, la couleur et la largeur de la peau ne sont pas utilisees sur ces materials.", MessageType.Warning);
            if (GUILayout.Button(new GUIContent(missing.Count > 0 ? "Creer le masque peau (detection automatique)" : "Recreer le masque peau",
                "Cherche dans la texture les pixels de la couleur de la peau. Le masque (PNG) peut etre retouche dans un logiciel de dessin.")))
            {
                foreach (var mat in mixed)
                {
                    var mask = CreateSkinMask(mat.GetTexture("_BaseMap") as Texture2D, rampFolder);
                    if (mask == null) continue;
                    Undo.RecordObject(mat, "Masque peau");
                    mat.SetTexture("_OutlineSkinMask", mask);
                    EditorUtility.SetDirty(mat);
                }
                SceneView.RepaintAll();
            }
        }
    }

    // Reglages d'une partie, partages par tous ses materials. "skinOfMixed" : materials peau + vetements, dont seules
    // la couleur et la largeur de la peau (masque) suivent cette partie ; le recul et la silhouette sont ceux des vetements.
    private void DrawZoneSettings(string label, List<Material> main, List<Material> skinOfMixed, bool face = false)
    {
        if (main.Count == 0 && skinOfMixed.Count == 0) return;
        // Survoler le bloc d'une partie allume tous ses materials dans la vue Scene
        var block = EditorGUILayout.BeginVertical();
        EditorGUILayout.LabelField(label, EditorStyles.miniBoldLabel);
        EditorGUI.indentLevel++;
        DrawZoneValue(main, "_OutlineColor", skinOfMixed, "_OutlineSkinColor", label, "Couleur", true, 0f, 0f);
        DrawZoneValue(main, "_OutlineWidth", skinOfMixed, "_OutlineSkinWidth", label, "Largeur (pixels en 1080p)", false, 0f, 8f);
        if (main.Count > 0)
        {
            DrawZoneValue(main, "_OutlineZOffset", null, null, label, "Recul (m)", false, 0f, 0.05f);
            DrawZoneValue(main, "_OutlineOuterFade", null, null, label, "Silhouette exterieure plus claire", false, 0f, 1f);
        }
        // Visage : 1 = s'eclaire comme une forme ronde (une seule limite d'ombre), 0 = selon son relief
        if (face && main[0].HasProperty("_FaceSphere"))
        {
            DrawZoneValue(main, "_FaceSphere", null, null, label, "Eclairage en sphere", false, 0f, 1f);
            DrawZoneValue(main, "_ReceiveShadowStrength", null, null, label, "Ombres portees (meches, tete)", false, 0f, 1f);
        }
        EditorGUI.indentLevel--;
        EditorGUILayout.EndVertical();
        foreach (var mat in main.Concat(skinOfMixed))
            TrackHover(block, mat);
    }

    private void DrawZoneValue(List<Material> main, string mainProperty, List<Material> secondary, string secondaryProperty,
        string zoneLabel, string label, bool isColor, float min, float max)
    {
        secondary = secondary ?? new List<Material>();
        var first = main.Count > 0 ? main[0] : secondary[0];
        string firstProperty = main.Count > 0 ? mainProperty : secondaryProperty;
        // Valeurs differentes entre les materials de la partie : affiche "-" comme l'Inspector
        bool mixedValues = main.Select(m => isColor ? (object)m.GetColor(mainProperty) : m.GetFloat(mainProperty))
            .Concat(secondary.Select(m => isColor ? (object)m.GetColor(secondaryProperty) : m.GetFloat(secondaryProperty)))
            .Distinct().Count() > 1;
        EditorGUI.showMixedValue = mixedValues;
        EditorGUI.BeginChangeCheck();
        Color color = default;
        float value = 0f;
        if (isColor) color = EditorGUILayout.ColorField(label, first.GetColor(firstProperty));
        else value = EditorGUILayout.Slider(label, first.GetFloat(firstProperty), min, max);
        EditorGUI.showMixedValue = false;
        if (!EditorGUI.EndChangeCheck()) return;

        void Apply(Material mat, string property)
        {
            Undo.RecordObject(mat, label + " " + zoneLabel);
            if (isColor) mat.SetColor(property, color);
            else mat.SetFloat(property, value);
            EditorUtility.SetDirty(mat);
        }
        foreach (var mat in main) Apply(mat, mainProperty);
        foreach (var mat in secondary) Apply(mat, secondaryProperty);
        SceneView.RepaintAll();
    }

    public static void SetOutlineZone(Material mat, int zone, List<Material> others)
    {
        Undo.RecordObject(mat, "Partie du contour");
        int previousZone = GetOutlineZone(mat);
        bool wasFace = previousZone == FaceZone;
        mat.SetFloat("_OutlineZone", zone);
        if (zone > 0)
        {
            // Reprend les reglages deja choisis pour cette partie sur un autre material, sinon ceux par defaut
            // (la largeur et le recul restent alors ceux du material)
            int sameZone = zone == 4 ? 3 : zone;
            var sibling = others.FirstOrDefault(m => m != mat && (GetOutlineZone(m) == sameZone || (sameZone == 3 && GetOutlineZone(m) == 4)));
            if (sibling != null)
            {
                mat.SetColor("_OutlineColor", sibling.GetColor("_OutlineColor"));
                mat.SetFloat("_OutlineWidth", sibling.GetFloat("_OutlineWidth"));
                mat.SetFloat("_OutlineZOffset", sibling.GetFloat("_OutlineZOffset"));
                mat.SetFloat("_OutlineOuterFade", sibling.GetFloat("_OutlineOuterFade"));
            }
            else if (zone == FaceZone)
            {
                // Premier visage : meme trait que la peau (la sienne s'il etait deja "Peau"), mais recule pour ne
                // pas souligner les paupieres
                var skin = previousZone == 2 ? mat : others.FirstOrDefault(m => m != mat && GetOutlineZone(m) == 2);
                mat.SetColor("_OutlineColor", skin != null ? skin.GetColor("_OutlineColor") : OutlineZones[zone].color);
                if (skin != null) mat.SetFloat("_OutlineWidth", skin.GetFloat("_OutlineWidth"));
                mat.SetFloat("_OutlineZOffset", Mathf.Max(skin != null ? skin.GetFloat("_OutlineZOffset") : 0f, FaceZOffset));
                mat.SetFloat("_OutlineOuterFade", skin != null ? skin.GetFloat("_OutlineOuterFade") : OutlineZones[zone].outerFade);
            }
            else
            {
                mat.SetColor("_OutlineColor", OutlineZones[zone].color);
                mat.SetFloat("_OutlineOuterFade", OutlineZones[zone].outerFade);
            }
            if (zone == 4)
            {
                var skin = others.FirstOrDefault(m => m != mat && GetOutlineZone(m) == 2);
                mat.SetColor("_OutlineSkinColor", skin != null ? skin.GetColor("_OutlineColor") : OutlineZones[2].color);
                mat.SetFloat("_OutlineSkinWidth", skin != null ? skin.GetFloat("_OutlineWidth") : mat.GetFloat("_OutlineWidth"));
            }
        }
        // Visage : eclairage en sphere et pas d'ombres portees (les meches y feraient des taches dures),
        // comme sur un autre visage deja regle. En quittant cette partie, le material retrouve un eclairage normal.
        if (mat.HasProperty("_FaceSphere"))
        {
            if (zone == FaceZone)
            {
                var face = others.FirstOrDefault(m => m != mat && GetOutlineZone(m) == FaceZone);
                mat.SetFloat("_FaceSphere", face != null ? face.GetFloat("_FaceSphere") : 1f);
                mat.SetFloat("_ReceiveShadowStrength", face != null ? face.GetFloat("_ReceiveShadowStrength") : 0f);
            }
            else if (wasFace)
            {
                mat.SetFloat("_FaceSphere", 0f);
                mat.SetFloat("_ReceiveShadowStrength", 1f);
            }
        }
        EditorUtility.SetDirty(mat);
        SceneView.RepaintAll();
    }

    // Sous-maillages des objets selectionnes qui utilisent ces materials de visage (ou leur variante sans contour :
    // yeux...), regroupes par fichier modele. "onlyMissing" : seulement ceux dont l'eclairage n'est pas encore calcule.
    private Dictionary<string, List<string>> CollectFaceParts(IEnumerable<Material> faceMats, bool onlyMissing, out bool notModel)
    {
        var mats = new HashSet<Material>(faceMats);
        var byModel = new Dictionary<string, List<string>>();
        notModel = false;
        foreach (var r in GetSelectedRenderers())
        {
            if (r == null) continue;
            var shared = r.sharedMaterials;
            Mesh mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                : r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
            if (mesh == null) continue;
            string path = null;
            for (int i = 0; i < shared.Length && i < mesh.subMeshCount; i++)
            {
                var m = shared[i];
                if (m == null || !(mats.Contains(m) || (IsNoOutlineVariant(m) && m.parent != null && mats.Contains(m.parent)))) continue;
                if (path == null) path = AssetDatabase.GetAssetPath(mesh);
                // Maillage cree par script ou enregistre a part (.asset) : pas d'import, donc pas de calcul possible
                if (string.IsNullOrEmpty(path) || !(AssetImporter.GetAtPath(path) is ModelImporter)) { notModel = true; break; }
                string part = ToonFaceNormals.PartName(mesh, i);
                if (onlyMissing && ToonFaceNormals.IsMarked(path, part)) continue;
                if (!byModel.TryGetValue(path, out var parts)) byModel[path] = parts = new List<string>();
                if (!parts.Contains(part)) parts.Add(part);
            }
        }
        return byModel;
    }

    // Reimporte les modeles apres le dessin de la fenetre (un import pendant OnGUI casserait la mise en page)
    private static void SetFaceMarks(Dictionary<string, List<string>> byModel, bool marked)
    {
        if (byModel.Count == 0) return;
        EditorApplication.delayCall += () =>
        {
            foreach (var pair in byModel)
                ToonFaceNormals.SetMarked(pair.Key, pair.Value, marked);
            SceneView.RepaintAll();
        };
    }

    private void DrawFaceStatus(List<Material> faces)
    {
        var missing = CollectFaceParts(faces, true, out bool notModel);
        if (notModel)
            EditorGUILayout.HelpBox("Visage : un des objets n'a pas de fichier modele (FBX...) : il garde son eclairage selon le relief.", MessageType.Info);
        if (missing.Count == 0) return;
        EditorGUILayout.HelpBox("Visage : l'eclairage en sphere n'est pas encore calcule pour ce modele (calcul a l'import, " +
            "le fichier du modele n'est pas modifie).", MessageType.Warning);
        if (GUILayout.Button("Calculer l'eclairage du visage"))
            SetFaceMarks(missing, true);
    }


    // Masque peau : les pixels qui ont la "chaleur" (rouge - bleu, vert - bleu) de la peau et sont assez clairs.
    // La teinte de reference est la mediane des pixels clairs et chauds de la texture elle-meme.
    public static Texture2D CreateSkinMask(Texture2D source, string folder)
    {
        if (source == null) return null;
        int w = source.width, h = source.height;
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
        Graphics.Blit(source, rt);
        var previous = RenderTexture.active;
        RenderTexture.active = rt;
        var readable = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
        readable.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        RenderTexture.active = previous;
        RenderTexture.ReleaseTemporary(rt);
        var pixels = readable.GetPixels();
        DestroyImmediate(readable);

        // Teinte de reference : un pixel sur 16 suffit (une texture 4096 en a 16 millions a trier sinon)
        var warm = new List<Color>();
        for (int i = 0; i < pixels.Length; i += 16)
        {
            var c = pixels[i];
            if (c.r > 0.75f && c.r - c.b > 0.08f && c.r - c.b < 0.35f) warm.Add(c);
        }
        if (warm.Count == 0)
        {
            EditorUtility.DisplayDialog("Masque peau", "Aucune couleur de peau trouvee dans '" + source.name + "'.", "OK");
            return null;
        }
        float Median(IEnumerable<float> values) { var sorted = values.OrderBy(v => v).ToList(); return sorted[sorted.Count / 2]; }
        var tone = new Color(Median(warm.Select(c => c.r)), Median(warm.Select(c => c.g)), Median(warm.Select(c => c.b)));
        float toneWarm = tone.r - tone.b, toneGreen = tone.g - tone.b, toneLum = (tone.r + tone.g + tone.b) / 3f;

        var mask = new Color[pixels.Length];
        for (int i = 0; i < pixels.Length; i++)
        {
            var c = pixels[i];
            float dw = (c.r - c.b) - toneWarm, dg = (c.g - c.b) - toneGreen;
            float hue = Mathf.Sqrt(dw * dw + 2f * dg * dg);
            float darker = toneLum - (c.r + c.g + c.b) / 3f;
            float s = (1f - Smooth(0.05f, 0.1f, hue)) * (1f - Smooth(0.15f, 0.3f, darker));
            mask[i] = new Color(s, s, s, 1f);
        }

        string path = folder + "/MasquePeau_" + source.name + ".png";
        EnsureFolderExists(folder);
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.SetPixels(mask);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.sRGBTexture = false; // un masque, pas une couleur
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // smoothstep du HLSL (Mathf.SmoothStep n'est pas la meme fonction)
    private static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }

    // Objets sans contour (yeux, reflets des yeux...) : l'objet recoit une variante de son material
    // ("<nom>_SansContour") qui suit tous les autres reglages du material d'origine.
    private void DrawNoOutlineObjects()
    {
        var renderers = Selection.gameObjects.Select(go => go.GetComponent<Renderer>()).Where(r => r != null).ToList();
        if (renderers.Count == 0) return;
        bool anyCut = renderers.Any(r => r.sharedMaterials.Any(m => m != null && IsNoOutlineVariant(m)));
        bool anyOutlined = renderers.Any(r => r.sharedMaterials.Any(m => m != null && !IsNoOutlineVariant(m)
            && m.HasProperty("_Outline") && m.GetFloat("_Outline") > 0.5f));
        if (!anyCut && !anyOutlined) return;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Objets sans contour (yeux, sourcils...)", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        if (anyOutlined && GUILayout.Button(new GUIContent("Couper sur " + renderers.Count + " objet(s) selectionne(s)",
            "Selectionner seulement les objets concernes (ex. les iris) dans la Hierarchy.")))
            SetObjectsOutline(renderers, false);
        if (anyCut && GUILayout.Button("Remettre le contour"))
            SetObjectsOutline(renderers, true);
        EditorGUILayout.EndHorizontal();
    }

    private void SetObjectsOutline(List<Renderer> renderers, bool outlined)
    {
        foreach (var r in renderers)
        {
            var materials = r.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                var mat = materials[i];
                if (mat == null) continue;
                Material replacement = null;
                if (outlined && IsNoOutlineVariant(mat))
                    replacement = mat.parent;
                else if (!outlined && !IsNoOutlineVariant(mat) && mat.HasProperty("_Outline"))
                    replacement = GetOrCreateNoOutlineVariant(mat);
                if (replacement == null) continue;
                materials[i] = replacement;
                changed = true;
            }
            if (!changed) continue;
            Undo.RecordObject(r, outlined ? "Remettre le contour" : "Couper le contour");
            r.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(r);
        }
        sceneDataDirty = true;
        SceneView.RepaintAll();
    }

    public static Material GetOrCreateNoOutlineVariant(Material mat)
    {
        string matPath = AssetDatabase.GetAssetPath(mat);
        // Material cree par script (pas de fichier) ou range dans un package (lecture seule) : pas de variante possible
        if (string.IsNullOrEmpty(matPath) || !matPath.StartsWith("Assets"))
        {
            EditorUtility.DisplayDialog("Couper le contour", "Le material '" + mat.name + "' n'est pas un fichier du dossier Assets : " +
                "enregistre-le d'abord dans le projet (ou convertis-le).", "OK");
            return null;
        }
        // Material range dans un modele (.fbx, .glb) : la variante va dans le dossier du modele
        string folder = Path.GetDirectoryName(matPath).Replace('\\', '/');
        string path = folder + "/" + mat.name + NoOutlineSuffix + ".mat";
        var variant = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (variant != null) return variant;

        variant = new Material(mat);
        AssetDatabase.CreateAsset(variant, path);
        variant.parent = mat;
        variant.SetFloat("_Outline", 0f);
        variant.SetShaderPassEnabled(ToonOutlineDrawer.PassLightMode, false);
        EditorUtility.SetDirty(variant);
        AssetDatabase.SaveAssetIfDirty(variant);
        return variant;
    }

    // Normales lissees : bouchent les trous du contour aux aretes vives (calculees a l'import du modele)
    private void DrawOutlineNormalsButton()
    {
        var models = new HashSet<string>();
        foreach (var go in Selection.gameObjects)
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = r is SkinnedMeshRenderer skinned ? skinned.sharedMesh
                    : r.TryGetComponent<MeshFilter>(out var filter) ? filter.sharedMesh : null;
                string path = mesh != null ? AssetDatabase.GetAssetPath(mesh) : null;
                if (!string.IsNullOrEmpty(path) && AssetImporter.GetAtPath(path) is ModelImporter)
                    models.Add(path);
            }
        }
        if (models.Count == 0) return;

        bool allMarked = models.All(ToonOutlineNormals.IsMarked);
        EditorGUILayout.HelpBox(allMarked
            ? "Normales lissees actives sur le modele : le contour reste ferme aux aretes vives."
            : "Si le contour a des trous aux aretes vives (coutures, accessoires), lisser les normales du modele. " +
              "Le fichier du modele n'est pas modifie : c'est calcule a l'import.", MessageType.None);
        if (GUILayout.Button(allMarked ? "Retirer les normales lissees" : "Lisser les normales du contour"))
        {
            foreach (string path in models)
                ToonOutlineNormals.SetMarked(path, !allMarked);
            SceneView.RepaintAll();
            GUIUtility.ExitGUI(); // le modele vient d'etre reimporte : la mise en page de cette image ne correspond plus
        }
    }
}
