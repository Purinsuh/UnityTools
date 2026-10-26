using UnityEngine;
using UnityEditor;
using UnityEngine.Rendering.Universal;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

// Onglet Décor : murs, sols, meubles et objets, sans contour (il est réservé aux personnages). Styles de base en
// version décor, couleur des ombres par matière (atlas de ramps jour / nuit), ombres portées adoucies.
public partial class ShaderToolsWindow
{
    private void DrawDecorTab()
    {
        TabHelp("Règle les murs, sols, meubles et objets sélectionnés (sans contour : il est réservé aux personnages).\n" +
            "1. Sélectionne des objets du décor dans la scène ou la Hierarchy (un parent : tous ses enfants suivent).\n" +
            "2. Choisis un style de base.\n" +
            "3. Dans « Matières », donne sa matière à chaque material (bois, pierre, métal, tissu...) : elle choisit la couleur de ses ombres, de jour et de nuit.\n" +
            "4. Déplie une section pour affiner. Ctrl+Z annule.");

        var all = GetCompatibleMaterials();
        if (all.Count == 0)
        {
            DrawNoCompatibleMaterials();
            return;
        }

        // Les personnages ont leur onglet : leurs materials ne sont pas touchés ici (un style décor leur couperait le liseré)
        var skinned = GetSkinnedMaterials();
        var characterMats = all.Where(m => IsCharacterMaterial(m, skinned)).ToList();
        var mats = all.Except(characterMats).ToList();
        if (characterMats.Count > 0)
            DrawCharactersInDecor(characterMats, skinned);
        if (mats.Count == 0) return;
        DrawSelectedMaterialNames(mats);

        scroll = EditorGUILayout.BeginScrollView(scroll);

        var toonMats = mats.Where(m => m.shader.name == ShaderToon).ToList();
        if (toonMats.Count > 0)
            DrawDecorToonSettings(toonMats);

        var mangaMats = mats.Where(m => m.shader.name != ShaderToon).ToList();
        if (mangaMats.Count > 0)
            DrawMangaDotsSettings(mangaMats);

        EditorGUILayout.EndScrollView();
    }

    // Material de personnage : porté par un modèle animé, contour allumé ou partie du contour choisie, ou variante
    // « sans contour » (yeux)
    private static bool IsCharacterMaterial(Material m, HashSet<Material> skinned) =>
        skinned.Contains(m) || GetOutlineZone(m) > 0 || IsNoOutlineVariant(m)
        || (m.HasProperty("_Outline") && m.GetFloat("_Outline") > 0.5f);

    private HashSet<Material> skinnedMaterialsCache;

    // Materials des maillages animés (SkinnedMeshRenderer) de la sélection, vidé avec le cache de la sélection
    private HashSet<Material> GetSkinnedMaterials()
    {
        if (skinnedMaterialsCache != null) return skinnedMaterialsCache;
        var set = new HashSet<Material>();
        foreach (var r in GetSelectedRenderers())
        {
            if (!(r is SkinnedMeshRenderer)) continue;
            foreach (var m in r.sharedMaterials)
                if (m != null) set.Add(m);
        }
        skinnedMaterialsCache = set;
        return set;
    }

    private void DrawCharactersInDecor(List<Material> characterMats, HashSet<Material> skinned)
    {
        EditorGUILayout.HelpBox(characterMats.Count + " material(s) de personnage dans la sélection (modèle animé, contour allumé, " +
            "ou parties du contour choisies) : ils se règlent dans l'onglet « Personnages » et ne sont pas modifiés ici.", MessageType.Info);
        // Contour allumé sur un objet fixe, sans partie choisie : un personnage pas encore réglé, ou un objet du décor
        // qui l'a par erreur (material copié d'un personnage). C'est à l'utilisateur de le dire.
        var outlinedProps = characterMats.Where(m => !skinned.Contains(m) && GetOutlineZone(m) == 0 && !IsNoOutlineVariant(m)).ToList();
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Aller à « Personnages »")) tab = TabCharacters;
        if (outlinedProps.Count > 0 && GUILayout.Button(new GUIContent("C'est du décor : couper le contour (" + outlinedProps.Count + ")",
            "Seulement les materials d'objets non animés dont le contour est allumé sans partie choisie. " +
            "Sur le décor, le contour fait dessiner chaque objet une fois de plus.")))
            SetFloatWithKeywords(outlinedProps, "_Outline", 0f, "Couper le contour");
        EditorGUILayout.EndHorizontal();
        EditorGUILayout.Space();
    }

    private void DrawDecorToonSettings(List<Material> mats)
    {
        Material reference = mats[0];
        EditorGUILayout.LabelField("Toon Advanced (" + mats.Count + " material(s))", EditorStyles.largeLabel);
        DrawStyleButtons(mats, true);
        DrawTwoSided(mats, reference, "Deux faces (rideaux, feuilles, tissus)",
            "Pour les surfaces fines vues des deux côtés : sans ça, elles disparaissent vues de dos.");

        if (Section("Decor_Matieres", "Matières (couleur des ombres)", "Chaque matière (bois, pierre, métal, tissu...) a sa couleur " +
            "d'ombre, de jour et de nuit : une ligne d'un atlas de ramps. Survoler un material l'allume dans la vue Scene."))
            DrawDecorMaterials(mats);
        if (Section("Decor_Ombres", "Ombres", "Netteté de la limite ombre / lumière, et douceur des ombres portées (meubles sur les murs, fenêtres sur le sol)."))
        {
            DrawRampChoice(mats, reference);
            DrawShadowSliders(mats, reference);
            DrawCastShadowSoftness(mats, reference);
        }
        DrawRimSection("Decor_Rim", mats, reference, "Coupé par les styles du décor : sur les grandes surfaces il ne se voit presque pas. " +
            "À rallumer sur les petits objets à mettre en valeur (objets à ramasser...).");
        DrawReflectionsSection("Decor_Reflets", mats, reference);
        DrawLightsSection("Decor_Lumiere", mats, reference);
        if (Section(DecorRampSection, "Créer ou retoucher une ramp", RampGeneratorSummary))
            DrawRampGenerator(mats);
    }

    private const string DecorRampSection = "Decor_Ramp";

    // =====================================================================
    // Matières : un atlas de ramps dont chaque ligne est une matière (couleur des ombres de jour et de nuit).
    // L'atlas du décor est créé au premier usage dans le dossier des ramps, puis se retouche comme les autres.
    // =====================================================================

    private const string DecorAtlasName = "RampAtlas_Decor";
    // Au-delà, la liste material par material serait trop longue à parcourir (et à dessiner)
    private const int MaxDecorRows = 40;

    private class DecorMaterialRow
    {
        public string name;
        public Color[] day;   // la nuit en est tirée (NightRampColor)
        public float[] times;
        public string[] words; // reconnus dans les noms des materials et des textures (anglais, français sans accents)
    }

    // Couleurs des ombres : la ramp multiplie la couleur de l'objet (blanc = inchangée). Bois chaud, pierre froide,
    // métal contrasté (limite plus nette), tissu doux (limite plus large), plante verte.
    private static readonly DecorMaterialRow[] DecorMaterialRows =
    {
        new DecorMaterialRow
        {
            name = "Mur / peinture",
            day = new[] { new Color(0.66f, 0.64f, 0.80f), new Color(0.78f, 0.76f, 0.90f), new Color(1f, 0.98f, 0.95f), Color.white },
            times = new[] { 0.2f, 0.44f, 0.52f, 1f },
            words = new[] { "wall", "mur", "paint", "peinture", "plaster", "platre", "ceiling", "plafond" },
        },
        new DecorMaterialRow
        {
            name = "Bois",
            day = new[] { new Color(0.70f, 0.55f, 0.56f), new Color(0.82f, 0.68f, 0.68f), new Color(1f, 0.97f, 0.92f), Color.white },
            times = new[] { 0.2f, 0.44f, 0.52f, 1f },
            words = new[] { "wood", "bois", "plank", "planche", "parquet", "timber", "oak", "chene" },
        },
        new DecorMaterialRow
        {
            name = "Pierre",
            day = new[] { new Color(0.58f, 0.62f, 0.76f), new Color(0.70f, 0.74f, 0.86f), new Color(0.98f, 0.99f, 1f), Color.white },
            times = new[] { 0.2f, 0.44f, 0.52f, 1f },
            words = new[] { "stone", "pierre", "brick", "brique", "rock", "roche", "concrete", "beton", "marble", "marbre", "granite",
                "cobble", "pave", "tile", "carrelage", "carreau", "ceramic", "ceramique" },
        },
        new DecorMaterialRow
        {
            name = "Métal",
            day = new[] { new Color(0.45f, 0.48f, 0.62f), new Color(0.65f, 0.68f, 0.84f), Color.white, Color.white },
            times = new[] { 0.25f, 0.46f, 0.5f, 1f },
            words = new[] { "metal", "iron", "steel", "acier", "gold", "copper", "cuivre", "brass", "laiton", "bronze", "chrome",
                "silver", "argent", "alumin" },
        },
        new DecorMaterialRow
        {
            name = "Tissu",
            day = new[] { new Color(0.72f, 0.58f, 0.66f), new Color(0.84f, 0.72f, 0.80f), new Color(1f, 0.95f, 0.95f), Color.white },
            times = new[] { 0.15f, 0.4f, 0.6f, 1f },
            words = new[] { "fabric", "tissu", "cloth", "textile", "curtain", "rideau", "carpet", "tapis", "rug", "sofa", "canape",
                "cushion", "coussin", "pillow", "oreiller", "linen", "drap", "wool", "laine", "leather", "cuir", "velvet", "velours" },
        },
        new DecorMaterialRow
        {
            name = "Plante",
            day = new[] { new Color(0.50f, 0.66f, 0.66f), new Color(0.66f, 0.80f, 0.76f), new Color(0.98f, 1f, 0.94f), Color.white },
            times = new[] { 0.2f, 0.44f, 0.52f, 1f },
            words = new[] { "plant", "leaf", "leaves", "feuill", "grass", "herbe", "foliage", "bush", "buisson", "flower", "fleur",
                "moss", "mousse", "ivy", "lierre" },
        },
    };

    // Ordre dans lequel les mots sont essayés : « textile » est un tissu avant d'être un carrelage (« tile »)
    private static readonly int[] DecorGuessOrder = { 4, 5, 3, 1, 2, 0 };

    private void DrawDecorMaterials(List<Material> mats)
    {
        var withAtlas = mats.Where(m => m.GetFloat("_UseRamp") > 0.5f && ReadAtlasData(m.GetTexture("_RampMap")) != null).ToList();
        var atlasSet = new HashSet<Material>(withAtlas);
        var without = mats.Where(m => !atlasSet.Contains(m)).ToList();
        if (without.Count > 0)
        {
            EditorGUILayout.HelpBox((without.Count == mats.Count ? "Ces materials n'ont" : without.Count + " material(s) n'ont") +
                " pas de matière en ce moment (ombres en 2 tons ou ramp simple). L'atlas du décor donne sa couleur d'ombre à chacune (" +
                string.Join(", ", DecorMaterialRows.Select(r => r.name)) + "), de jour et de nuit ; la matière de chaque material " +
                "est devinée d'après son nom (ceux qui en avaient déjà une la retrouvent), à corriger ensuite si besoin.", MessageType.None);
            if (GUILayout.Button(new GUIContent("Appliquer l'atlas du décor (" + without.Count + ")",
                "« " + DecorAtlasName + " » : créé au premier usage dans le dossier des ramps, puis retouchable (« Retoucher ses couleurs »)."),
                GUILayout.Height(26)))
            {
                ApplyDecorAtlas(without);
                GUIUtility.ExitGUI(); // un atlas vient peut-être d'être créé et importé
            }
        }
        // Un autre atlas (fait à la main, ou d'essai) : ses lignes ne sont pas les matières du décor
        var otherAtlas = withAtlas.Where(m => m.GetTexture("_RampMap").name != DecorAtlasName).ToList();
        if (otherAtlas.Count > 0 && GUILayout.Button(new GUIContent("Passer à l'atlas du décor (" + otherAtlas.Count + ")",
            "Remplace leur atlas par celui du décor ; la matière de chaque material est devinée d'après son nom (sinon « " +
            DecorMaterialRows[0].name + " »). Ctrl+Z annule.")))
        {
            ApplyDecorAtlas(otherAtlas);
            GUIUtility.ExitGUI();
        }
        // Un atlas à la fois (souvent un seul : celui du décor)
        foreach (var group in withAtlas.GroupBy(m => m.GetTexture("_RampMap")))
            DrawAtlasMaterials((Texture2D)group.Key, group.ToList());
    }

    private void DrawAtlasMaterials(Texture2D atlasTex, List<Material> group)
    {
        var atlas = ReadAtlasData(atlasTex);
        EditorGUILayout.Space(4);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(new GUIContent("Atlas « " + atlasTex.name + " »", AssetDatabase.GetAssetPath(atlasTex)), EditorStyles.miniBoldLabel);
        if (GUILayout.Button(new GUIContent("Retoucher ses couleurs", "Ouvre l'atlas dans « Créer ou retoucher une ramp », en bas de l'onglet"),
            EditorStyles.miniButton, GUILayout.Width(140)))
        {
            LoadRamp(atlasTex);
            EditorPrefs.SetBool(SectionPrefPrefix + DecorRampSection, true);
        }
        EditorGUILayout.EndHorizontal();

        // Toute la sélection d'un coup, ou devinée d'après les noms, puis material par material
        EditorGUI.showMixedValue = group.Select(m => AtlasRowOf(m, atlas)).Distinct().Skip(1).Any();
        EditorGUI.BeginChangeCheck();
        int all = EditorGUILayout.Popup("Toute la sélection", AtlasRowOf(group[0], atlas), atlas.names);
        EditorGUI.showMixedValue = false;
        if (EditorGUI.EndChangeCheck())
        {
            SetRampRow(group, all);
            SceneView.RepaintAll();
        }
        if (GUILayout.Button(new GUIContent("Deviner d'après les noms", "Bois pour « wood », « plank », « parquet »... d'après le nom du material, " +
            "sinon celui de sa texture. Seuls les materials reconnus changent.")))
        {
            int found = GuessDecorRows(group, atlas, false);
            ShowNotification(new GUIContent(found > 0 ? found + " material(s) reconnu(s)" : "Aucun nom reconnu"));
        }

        if (group.Count > MaxDecorRows)
        {
            EditorGUILayout.HelpBox(group.Count + " materials : sélectionne moins d'objets (" + MaxDecorRows +
                " materials au plus) pour les régler un par un.", MessageType.None);
            return;
        }
        var shortNames = GetShortNames(group);
        for (int i = 0; i < group.Count; i++)
        {
            var mat = group[i];
            var baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
            var line = EditorGUILayout.BeginHorizontal();
            DrawMaterialThumbnail(GUILayoutUtility.GetRect(20, 20, GUILayout.Width(20), GUILayout.Height(20)), mat, baseMap);
            EditorGUILayout.LabelField(new GUIContent(shortNames[i], mat.name + (baseMap != null ? "\nTexture : " + baseMap.name : "")), GUILayout.MinWidth(40));
            EditorGUI.BeginChangeCheck();
            int row = EditorGUILayout.Popup(AtlasRowOf(mat, atlas), atlas.names, GUILayout.Width(130));
            if (EditorGUI.EndChangeCheck())
            {
                SetRampRow(new List<Material> { mat }, row);
                SceneView.RepaintAll();
            }
            EditorGUILayout.EndHorizontal();
            TrackHover(line, mat);
        }
    }

    private static int AtlasRowOf(Material mat, RampAtlasData atlas) =>
        Mathf.Clamp(Mathf.RoundToInt(mat.GetFloat("_RampRow")), 0, atlas.names.Length - 1);

    private void ApplyDecorAtlas(List<Material> mats)
    {
        var atlasTex = FindDecorAtlas();
        if (atlasTex == null)
        {
            string path = (NormalizeAssetsFolder(rampFolder) ?? DefaultRampFolder) + "/" + DecorAtlasName + ".png";
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null && !ConfirmOverwrite(path, !IsGeneratedRamp(importer))) return;
            atlasTex = CreateDecorAtlas(path);
        }
        var atlas = ReadAtlasData(atlasTex);
        // Ceux qui avaient déjà cet atlas (ombres repassées en 2 tons par le style Simple) gardent leur matière,
        // peut-être choisie à la main : seuls les autres sont devinés
        var toGuess = mats.Where(m => m.GetTexture("_RampMap") != atlasTex).ToList();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Atlas du décor");
        int undoGroup = Undo.GetCurrentGroup();
        AssignRamp(mats, atlasTex, "Atlas du décor");
        int found = GuessDecorRows(toGuess, atlas, true);
        Undo.CollapseUndoOperations(undoGroup);
        int kept = mats.Count - toGuess.Count;
        ShowNotification(new GUIContent(found + " reconnu(s) d'après leur nom" +
            (found < toGuess.Count ? ", " + (toGuess.Count - found) + " en « " + atlas.names[0] + " »" : "") +
            (kept > 0 ? ", " + kept + " gardent leur matière" : "")));
    }

    // L'atlas du décor déjà dans le projet (où qu'il ait été rangé), s'il est toujours lisible comme atlas
    private static Texture2D FindDecorAtlas()
    {
        foreach (string guid in AssetDatabase.FindAssets(DecorAtlasName + " t:Texture2D"))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) != DecorAtlasName) continue;
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (ReadAtlasData(tex) != null) return tex;
        }
        return null;
    }

    private static Texture2D CreateDecorAtlas(string path)
    {
        var rows = DecorMaterialRows;
        return CreateRampAtlas(path, rows.Select(r => r.name).ToArray(),
            rows.Select(r => r.day).ToArray(), rows.Select(r => r.times).ToArray(),
            rows.Select(r => r.day.Select((c, i) => NightRampColor(c, r.times[i])).ToArray()).ToArray(), rows.Select(r => r.times).ToArray(),
            false);
    }

    // Version de nuit d'une couleur de ramp : plus sombre et plus bleue, le côté à l'ombre davantage que le côté éclairé
    private static Color NightRampColor(Color day, float time) => time < 0.5f
        ? new Color(day.r * 0.42f, day.g * 0.46f, day.b * 0.68f)
        : new Color(day.r * 0.6f, day.g * 0.66f, day.b * 0.9f);

    // Renvoie le nombre de materials reconnus. resetOthers : les autres passent sur la première ligne (matière générique)
    private static int GuessDecorRows(List<Material> mats, RampAtlasData atlas, bool resetOthers)
    {
        int found = 0;
        foreach (var mat in mats)
        {
            int row = GuessDecorRow(mat, atlas);
            if (row >= 0) found++;
            else if (resetOthers) row = 0;
            else continue;
            if (Mathf.RoundToInt(mat.GetFloat("_RampRow")) == row) continue;
            Undo.RecordObject(mat, "Matière du décor");
            mat.SetFloat("_RampRow", row);
            EditorUtility.SetDirty(mat);
        }
        SceneView.RepaintAll();
        return found;
    }

    // Ligne de l'atlas devinée d'après le nom du material, sinon celui de sa texture (-1 : rien de reconnu).
    // D'abord les noms des lignes elles-mêmes (une ligne « Verre » ajoutée à la main reconnaît « verre »), puis les mots
    // des matières de l'atlas du décor, si l'atlas a encore ces lignes.
    private static int GuessDecorRow(Material mat, RampAtlasData atlas)
    {
        var baseMap = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
        var rowNames = atlas.names.Select(Simplify).ToArray();
        foreach (string name in new[] { mat.name, baseMap != null ? baseMap.name : null })
        {
            if (string.IsNullOrEmpty(name)) continue;
            // « environment » contient « iron »
            string text = Simplify(name).Replace("environ", "");
            for (int i = 0; i < rowNames.Length; i++)
                if (rowNames[i].Split('/', ',', ' ').Any(part => part.Length >= 3 && text.Contains(part))) return i;
            foreach (int index in DecorGuessOrder)
            {
                int row = System.Array.IndexOf(rowNames, Simplify(DecorMaterialRows[index].name));
                if (row >= 0 && DecorMaterialRows[index].words.Any(text.Contains)) return row;
            }
        }
        return -1;
    }

    // Minuscules sans accents : « Métal » et « metal » se ressemblent
    private static string Simplify(string s)
    {
        var sb = new StringBuilder();
        foreach (char c in s.ToLowerInvariant().Normalize(NormalizationForm.FormD))
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString();
    }

    // =====================================================================
    // Ombres portées adoucies : le shader fond la limite sur le flou des ombres d'URP, plus large quand le soleil
    // est en ombres douces de qualité haute (7x7 au lieu de 3x3 en basse)
    // =====================================================================

    private const float SoftenedCastShadows = 0.7f;
    private const int SunShadowsHigh = 3;

    // Index = SunShadowLevel : 0 = nettes, puis la qualité des ombres douces d'URP (Low = 1, Medium = 2, High = 3)
    private static readonly string[] SunShadowChoices = { "Nettes", "Douces, qualité basse", "Douces, qualité moyenne", "Douces, qualité haute" };

    // Compromis mesuré dans la scène de test (cube de 50 cm posé au sol, soleil bas) : plus la qualité est haute, plus URP
    // éloigne l'ombre de l'objet pour éviter les taches. Lumière qui passe sous l'objet : 2 cm en basse, 3 cm en moyenne,
    // 4 cm en haute, 5 cm avec en plus la douceur 0,7.
    private const string SunShadowsTooltip = "Ombres douces : bord flou plus large en qualité haute, la douceur des ombres portées s'y voit mieux. " +
        "En échange, URP décolle un peu plus l'ombre de l'objet : au pied d'un meuble, environ 2 cm de lumière passent dessous en qualité basse, " +
        "4 à 5 cm en haute. Réglé sur le soleil de cette scène seulement.";

    private void DrawCastShadowSoftness(List<Material> mats, Material reference)
    {
        if (!reference.HasProperty("_CastShadowSoftness")) return;
        DrawFloatSlider(mats, reference, "_CastShadowSoftness", "Douceur des ombres portées", 0f, 1f);

        var sun = ToonProjectSetup.Sun();
        string problem = SunShadowProblem(sun);
        if (problem != null)
            EditorGUILayout.HelpBox(problem, MessageType.Info);
        bool sunCasts = sun != null && sun.shadows != LightShadows.None;
        if (sunCasts)
        {
            EditorGUI.BeginChangeCheck();
            int level = EditorGUILayout.Popup(new GUIContent("Ombres du soleil", SunShadowsTooltip), SunShadowLevel(sun), SunShadowChoices);
            if (EditorGUI.EndChangeCheck())
                SetSunShadows(sun, level, "Ombres du soleil");
        }

        bool matsSoft = mats.All(m => !m.HasProperty("_CastShadowSoftness") || m.GetFloat("_CastShadowSoftness") >= SoftenedCastShadows - 0.001f);
        bool sunSoft = !sunCasts || (SunShadowLevel(sun) == SunShadowsHigh && SoftShadowsAllowed());
        if ((!matsSoft || !sunSoft) && GUILayout.Button(new GUIContent("Adoucir les ombres",
            "Douceur " + SoftenedCastShadows.ToString(CultureInfo.CurrentCulture) + " sur la sélection, et ombres du soleil douces en qualité haute " +
            "(voir « Ombres du soleil » pour le compromis). Ctrl+Z annule.")))
            SoftenShadows(mats, sun);
    }

    // Ce qui empêche de régler les ombres du soleil ici (null : rien)
    private static string SunShadowProblem(Light sun)
    {
        if (sun == null) return "Pas de soleil (lumière directionnelle) dans la scène : seules les lampes projettent des ombres.";
        if (sun.shadows == LightShadows.None)
            return "Le soleil « " + sun.name + " » ne projette pas d'ombres : étape « Soleil avec ombres douces » de l'onglet « Préparer le projet ».";
        if (!SoftShadowsAllowed())
            return "Les ombres douces sont coupées dans les réglages URP utilisés (« " + UniversalRenderPipeline.asset.name + " ») : " +
                "toutes les ombres restent nettes. Choisir des ombres douces ci-dessous les rallume.";
        return null;
    }

    // Seuls les réglages URP utilisés en ce moment comptent : ceux des autres niveaux de qualité (mobile...) coupent
    // peut-être exprès les ombres douces, qui coûtent plus cher
    private static bool SoftShadowsAllowed() => UniversalRenderPipeline.asset == null || UniversalRenderPipeline.asset.supportsSoftShadows;

    private static int SunShadowLevel(Light sun) => sun.shadows == LightShadows.Soft ? (int)SoftShadowQualityOf(sun) : 0;

    // Qualité réellement utilisée par URP : celle de la lumière, ou celle des réglages URP si elle les suit
    private static SoftShadowQuality SoftShadowQualityOf(Light light)
    {
        // Lumière sans réglages URP : URP prend la qualité basse
        if (!light.TryGetComponent<UniversalAdditionalLightData>(out var data)) return SoftShadowQuality.Low;
        if (data.softShadowQuality != SoftShadowQuality.UsePipelineSettings) return data.softShadowQuality;
        if (UniversalRenderPipeline.asset == null) return SoftShadowQuality.Medium;
        // Réglage interne de l'asset URP (pas de lecture publique) : lu dans le fichier
        var property = new SerializedObject(UniversalRenderPipeline.asset).FindProperty("m_SoftShadowQuality");
        return property != null ? (SoftShadowQuality)property.intValue : SoftShadowQuality.Medium;
    }

    private static void SoftenShadows(List<Material> mats, Light sun)
    {
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName("Adoucir les ombres");
        int undoGroup = Undo.GetCurrentGroup();
        foreach (var mat in mats)
        {
            if (!mat.HasProperty("_CastShadowSoftness") || mat.GetFloat("_CastShadowSoftness") >= SoftenedCastShadows) continue;
            Undo.RecordObject(mat, "Adoucir les ombres");
            mat.SetFloat("_CastShadowSoftness", SoftenedCastShadows);
            EditorUtility.SetDirty(mat);
        }
        // Soleil sans ombres : lui en donner change bien plus que leur bord (coût, objets qui s'assombrissent),
        // c'est laissé à « Préparer le projet »
        if (sun != null && sun.shadows != LightShadows.None)
            SetSunShadows(sun, SunShadowsHigh, "Adoucir les ombres");
        Undo.CollapseUndoOperations(undoGroup);
        SceneView.RepaintAll();
    }

    // level : 0 = ombres nettes, sinon ombres douces de cette qualité. Réglé sur le soleil : les autres scènes et les
    // lampes gardent la leur.
    private static void SetSunShadows(Light sun, int level, string undoName)
    {
        if (level > 0 && !SoftShadowsAllowed())
        {
            // Pas de réglage public pour l'écrire : passé par le fichier de l'asset (avec Ctrl+Z)
            var so = new SerializedObject(UniversalRenderPipeline.asset);
            var property = so.FindProperty("m_SoftShadowsSupported");
            if (property != null)
            {
                property.boolValue = true;
                so.ApplyModifiedProperties();
            }
        }
        var shadows = level > 0 ? LightShadows.Soft : LightShadows.Hard;
        if (sun.shadows != shadows)
        {
            Undo.RecordObject(sun, undoName);
            sun.shadows = shadows;
            PrefabUtility.RecordPrefabInstancePropertyModifications(sun);
        }
        if (level > 0)
        {
            if (!sun.TryGetComponent<UniversalAdditionalLightData>(out var data))
                data = Undo.AddComponent<UniversalAdditionalLightData>(sun.gameObject);
            var quality = (SoftShadowQuality)level;
            if (data.softShadowQuality != quality)
            {
                Undo.RecordObject(data, undoName);
                data.softShadowQuality = quality;
                PrefabUtility.RecordPrefabInstancePropertyModifications(data);
            }
        }
        SceneView.RepaintAll();
    }
}
