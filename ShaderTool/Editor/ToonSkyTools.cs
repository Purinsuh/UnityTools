using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Bloc « Ciel de la scène » de l'onglet Jour / Nuit : choisir, créer et régler le ciel sans passer par la fenêtre
// Lighting. Ciel toon (dégradé, ou image peinte) ou réaliste (photo de jour + photo de nuit) qui suivent le jour / nuit
// (shader Custom/ToonSky), ou n'importe quel autre ciel, posé tel quel. Chaque ciel est un fichier (material) :
// enregistrable sous un nom, réutilisable dans une autre scène, exportable vers un autre projet.
public static class ToonSkyTools
{
    public const string SkyShaderName = "Custom/ToonSky";
    private const string OpenKey = "ShaderTools_SkyOpen";

    private static Material otherSky;
    private static string saveName = "";
    // Mode Play : un ciel posé sur la scène serait perdu à la sortie (les réglages du material, eux, sont gardés)
    private static bool sceneLocked;
    // Scène jamais enregistrée : son ciel d'origine n'est gardé que pendant la session (pas de fichier pour la retrouver)
    private static readonly Dictionary<int, Material> unsavedScenePrevious = new Dictionary<int, Material>();

    public static bool IsDayNightSky(Material m) => m != null && m.shader != null && m.shader.name == SkyShaderName;

    private static bool IsRealistic(Material m) => m.GetFloat("_SkyStyle") > 0.5f;

    // Material de ciel : shader « Skybox/... » ou marqué comme ciel (aperçu en sphère de ciel)
    private static bool IsSkyMaterial(Material m) =>
        m != null && m.shader != null && (m.shader.name.StartsWith("Skybox/") || m.GetTag("PreviewType", false) == "Skybox");

    // Ciel jour / nuit venu d'un projet où le shader n'est pas le même fichier (bac à sable → projet avec le package) :
    // Unity ne retrouve pas son shader (material rose), mais ses réglages sont toujours dans le fichier
    public static bool IsOrphanDayNightSky(Material m)
    {
        if (m == null || (m.shader != null && m.shader.name != "Hidden/InternalErrorShader")) return false;
        var floats = new SerializedObject(m).FindProperty("m_SavedProperties.m_Floats");
        for (int i = 0; floats != null && i < floats.arraySize; i++)
            if (floats.GetArrayElementAtIndex(i).FindPropertyRelative("first").stringValue == "_SkyStyle") return true;
        return false;
    }

    public static void Repair(Material m)
    {
        Undo.RecordObject(m, "Réparer le ciel");
        m.shader = Shader.Find(SkyShaderName);
        MaterialEditor.ApplyMaterialPropertyDrawers(m);
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssetIfDirty(m);
    }

    private static bool DrawRepair(Material m)
    {
        if (!IsOrphanDayNightSky(m)) return false;
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.HelpBox("« " + m.name + " » est un ciel jour / nuit venu d'un autre projet : son shader n'est pas retrouvé (ciel rose). " +
            "Ses réglages sont gardés.", MessageType.Warning);
        if (GUILayout.Button("Réparer", GUILayout.Width(70), GUILayout.Height(38)))
        {
            Repair(m);
            GUIUtility.ExitGUI();
        }
        EditorGUILayout.EndHorizontal();
        return true;
    }

    public static void DrawSection(string folder, string historyPath)
    {
        EditorGUILayout.Space();
        bool open = EditorPrefs.GetBool(OpenKey, true);
        bool newOpen = EditorGUILayout.Foldout(open, "Ciel de la scène", true, EditorStyles.foldoutHeader);
        if (newOpen != open) EditorPrefs.SetBool(OpenKey, newOpen);
        if (!newOpen) return;

        sceneLocked = EditorApplication.isPlayingOrWillChangePlaymode;
        if (sceneLocked)
            EditorGUILayout.HelpBox("Mode Play : le ciel de la scène ne se change pas ici (ce serait perdu à la sortie). Ses réglages, eux, se modifient.", MessageType.Info);
        var sky = RenderSettings.skybox;
        DrawRepair(sky);
        bool ours = IsDayNightSky(sky);
        EditorGUILayout.LabelField("Actuel : " + (sky != null ? "« " + sky.name + " »" : "aucun") +
            (ours ? (IsRealistic(sky) ? " (réaliste, suit la nuit)" : " (toon, suit la nuit)") : " (ne change pas la nuit)"), EditorStyles.wordWrappedLabel);

        DrawRestore(historyPath, sky);

        if (ours)
            DrawSettings(sky);
        else
        {
            EditorGUILayout.LabelField("Créer un ciel qui suit le jour / nuit (l'image du ciel actuel est gardée si c'est une cubemap) :", EditorStyles.wordWrappedMiniLabel);
            using var locked = new EditorGUI.DisabledScope(sceneLocked);
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(new GUIContent("Ciel toon", "Dégradé de couleurs avec un soleil net (ou l'image du ciel actuel), nuit étoilée")))
            {
                CreateSky(false, folder, historyPath);
                GUIUtility.ExitGUI();
            }
            if (GUILayout.Button(new GUIContent("Ciel réaliste", "Photo de jour (HDRI) et photo de nuit, fondues par le curseur Nuit")))
            {
                CreateSky(true, folder, historyPath);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
        }

        DrawOtherSky(folder, historyPath, sky);
        DrawSavedSkies(folder, historyPath, sky);
    }

    // ---- Ciel d'origine ----

    private static void DrawRestore(string historyPath, Material sky)
    {
        var scene = SceneManager.GetActiveScene();
        var record = FindRecord(historyPath, scene);
        Material previous;
        string previousName;
        if (record != null) { previous = record.previousSky; previousName = record.previousName; }
        else if (unsavedScenePrevious.TryGetValue(scene.handle, out previous)) previousName = previous != null ? previous.name : "";
        else return;
        if (previous == sky) return;

        // Material d'origine supprimé depuis : impossible d'y revenir
        bool deleted = previous == null && !string.IsNullOrEmpty(previousName);
        using (new EditorGUI.DisabledScope(deleted || sceneLocked))
        {
            string label = deleted ? "Ancien ciel « " + previousName + " » supprimé : retour impossible"
                : "Remettre l'ancien ciel (" + (previous != null ? "« " + previous.name + " »" : "aucun") + ")";
            if (GUILayout.Button(new GUIContent(label, "Le ciel qu'avait la scène avant que l'outil le change (même après avoir fermé le projet)")))
            {
                RestorePrevious(historyPath);
                GUIUtility.ExitGUI();
            }
        }
    }

    private static MaterialConversionHistory.SkyChange FindRecord(string historyPath, Scene scene)
    {
        string guid = AssetDatabase.AssetPathToGUID(scene.path);
        if (string.IsNullOrEmpty(guid)) return null;
        var history = AssetDatabase.LoadAssetAtPath<MaterialConversionHistory>(historyPath);
        return history != null ? history.skies.FirstOrDefault(s => s.sceneGuid == guid) : null;
    }

    // Ciel d'origine retenu au premier changement fait par l'outil, dans l'historique : un autre jour, le bouton
    // « Remettre l'ancien ciel » le retrouve encore
    private static void RememberPrevious(string historyPath)
    {
        var scene = SceneManager.GetActiveScene();
        string guid = AssetDatabase.AssetPathToGUID(scene.path);
        if (string.IsNullOrEmpty(guid))
        {
            if (!unsavedScenePrevious.ContainsKey(scene.handle)) unsavedScenePrevious[scene.handle] = RenderSettings.skybox;
            return;
        }
        var history = GetOrCreateHistory(historyPath);
        if (history.skies.Any(s => s.sceneGuid == guid)) return;
        // Scène enregistrée depuis le premier changement : son vrai ciel d'origine était gardé pour la session
        if (!unsavedScenePrevious.TryGetValue(scene.handle, out var previous)) previous = RenderSettings.skybox;
        unsavedScenePrevious.Remove(scene.handle);
        Undo.RecordObject(history, "Ciel de la scène");
        history.skies.Add(new MaterialConversionHistory.SkyChange
        {
            sceneGuid = guid,
            previousSky = previous,
            previousName = previous != null ? previous.name : ""
        });
        EditorUtility.SetDirty(history);
        AssetDatabase.SaveAssetIfDirty(history);
    }

    public static void RestorePrevious(string historyPath)
    {
        var scene = SceneManager.GetActiveScene();
        var record = FindRecord(historyPath, scene);
        Material previous;
        if (record != null) previous = record.previousSky;
        else if (!unsavedScenePrevious.TryGetValue(scene.handle, out previous)) return;
        SetSceneSky(previous, "Remettre l'ancien ciel");
        if (record != null)
        {
            var history = AssetDatabase.LoadAssetAtPath<MaterialConversionHistory>(historyPath);
            Undo.RecordObject(history, "Remettre l'ancien ciel");
            history.skies.Remove(record);
            EditorUtility.SetDirty(history);
            AssetDatabase.SaveAssetIfDirty(history);
        }
        else unsavedScenePrevious.Remove(scene.handle);
    }

    private static MaterialConversionHistory GetOrCreateHistory(string historyPath)
    {
        var history = AssetDatabase.LoadAssetAtPath<MaterialConversionHistory>(historyPath);
        if (history != null) return history;
        history = ScriptableObject.CreateInstance<MaterialConversionHistory>();
        EnsureFolderExists(Path.GetDirectoryName(historyPath).Replace('\\', '/'));
        AssetDatabase.CreateAsset(history, historyPath);
        return history;
    }

    // ---- Poser un ciel ----

    // Pose ce ciel sur la scène (Ctrl+Z le remet) ; le premier changement fait par l'outil retient le ciel d'origine
    public static void Apply(Material sky, string historyPath)
    {
        RememberPrevious(historyPath);
        SetSceneSky(sky, "Ciel de la scène");
    }

    private static void SetSceneSky(Material sky, string undoName)
    {
        // Réglages d'éclairage de toutes les scènes chargées : Ctrl+Z ne marche que si celui de la scène active est enregistré
        Undo.RecordObjects(Resources.FindObjectsOfTypeAll<RenderSettings>(), undoName);
        RenderSettings.skybox = sky;
        // Reflets de l'environnement (vitres, materials Lit) recalculés à partir du nouveau ciel
        DynamicGI.UpdateEnvironment();
        if (!EditorApplication.isPlaying) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        SceneView.RepaintAll();
    }

    // Nouveau ciel jour / nuit enregistré dans le dossier, puis posé sur la scène. L'image du ciel actuel est reprise
    // si c'est une cubemap (le ciel ne change pas d'aspect de jour)
    public static Material CreateSky(bool realistic, string folder, string historyPath)
    {
        var current = RenderSettings.skybox;
        var sky = new Material(Shader.Find(SkyShaderName));
        if (current != null && current.HasProperty("_Tex") && current.GetTexture("_Tex") is Cubemap cube)
        {
            sky.SetTexture("_Tex", cube);
            if (current.HasProperty("_Rotation")) sky.SetFloat("_Rotation", current.GetFloat("_Rotation"));
            if (current.HasProperty("_Exposure")) sky.SetFloat("_DayExposure", current.GetFloat("_Exposure"));
            if (current.HasProperty("_Tint")) sky.SetColor("_DayTint", current.GetColor("_Tint"));
        }
        SetStyle(sky, realistic);
        // Fichier créé une fois le material rempli (sinon Unity peut le relire depuis le disque et tout effacer)
        EnsureFolderExists(folder);
        string sceneName = SceneManager.GetActiveScene().name;
        AssetDatabase.CreateAsset(sky, AssetDatabase.GenerateUniqueAssetPath(folder + "/Ciel_" + (string.IsNullOrEmpty(sceneName) ? "SansNom" : sceneName) +
            (realistic ? "_Realiste" : "_Toon") + ".mat"));
        Apply(sky, historyPath);
        return sky;
    }

    // Toon : jour en dégradé (ou l'image s'il y en a une), nuit stylisée (dégradé + étoiles).
    // Réaliste : la photo de jour ; la nuit, la photo de nuit si elle est donnée, sinon la photo du jour assombrie.
    private static void SetStyle(Material sky, bool realistic)
    {
        sky.SetFloat("_SkyStyle", realistic ? 1f : 0f);
        if (realistic)
        {
            sky.SetFloat("_Day", 0f);
            sky.SetFloat("_Night", sky.GetTexture("_NightTex") != null ? 1f : 0f);
            sky.SetFloat("_NightGradient", 0f);
            sky.SetFloat("_StarAmount", 0f);
        }
        else
        {
            sky.SetFloat("_Day", sky.GetTexture("_Tex") != null ? 0f : 1f);
            sky.SetFloat("_Night", 0f);
            sky.SetFloat("_NightGradient", 0.6f);
            sky.SetFloat("_StarAmount", 0.5f);
        }
        // Les choix « Jour » et « Nuit » sont des KeywordEnum : leurs mots-clés suivent la valeur
        MaterialEditor.ApplyMaterialPropertyDrawers(sky);
    }

    // ---- Réglages du ciel jour / nuit de la scène ----

    private static void DrawSettings(Material sky)
    {
        EditorGUI.indentLevel++;
        int style = IsRealistic(sky) ? 1 : 0;
        int newStyle = GUILayout.Toolbar(style, new[] { "Toon", "Réaliste" });
        if (newStyle != style)
        {
            Undo.RecordObject(sky, "Style du ciel");
            SetStyle(sky, newStyle == 1);
            Changed(sky);
        }
        if (newStyle == 0) DrawToon(sky);
        else DrawRealistic(sky);
        EditorGUI.indentLevel--;
    }

    private static void DrawToon(Material sky)
    {
        int day = Mathf.RoundToInt(sky.GetFloat("_Day"));
        int newDay = GUILayout.Toolbar(day == 1 ? 0 : 1, new[] { "Jour en dégradé", "Jour en image peinte" }) == 0 ? 1 : 0;
        if (newDay != day) SetFloat(sky, "_Day", newDay, "Jour du ciel", true);

        if (newDay == 1)
        {
            ColorField(sky, "_DayZenith", "Haut du ciel");
            ColorField(sky, "_DayHorizon", "Horizon");
            ColorField(sky, "_DayGround", "Sol (sous l'horizon)");
            Slider(sky, "_HorizonSoftness", "Douceur de l'horizon", 0.001f, 0.5f);
            Slider(sky, "_SunSize", "Taille du soleil (0 = aucun)", 0f, 0.15f);
            ColorField(sky, "_SunDiscColor", "Couleur du soleil", true);
            ColorField(sky, "_MoonColor", "Couleur de la lune", true);
        }
        else
        {
            ImageField(sky, "_Tex", "Image du ciel (cubemap)");
            Slider(sky, "_Rotation", "Rotation", 0f, 360f);
            Slider(sky, "_DayExposure", "Luminosité", 0f, 8f);
            ColorField(sky, "_DayTint", "Teinte (gris = aucune)");
        }

        EditorGUILayout.LabelField("Nuit", EditorStyles.miniBoldLabel);
        ColorField(sky, "_NightZenith", "Haut du ciel");
        ColorField(sky, "_NightHorizon", "Horizon");
        Slider(sky, "_StarAmount", "Étoiles", 0f, 1f);
        ColorField(sky, "_StarColor", "Couleur des étoiles", true);
    }

    private static void DrawRealistic(Material sky)
    {
        ImageField(sky, "_Tex", "Photo de jour (cubemap ou HDRI)");
        Slider(sky, "_Rotation", "Rotation", 0f, 360f);
        Slider(sky, "_DayExposure", "Luminosité de jour", 0f, 8f);
        // Pas de photo de nuit : la photo du jour assombrie (nuit « stylisée » sans dégradé ni étoiles)
        ImageField(sky, "_NightTex", "Photo de nuit (facultative)", hasImage => SetFloat(sky, "_Night", hasImage ? 1f : 0f, "Nuit du ciel", true));
        // Photo de nuit montrée telle quelle (1 = sans changement) ; sans elle, la photo du jour est assombrie (0.4)
        Slider(sky, sky.GetFloat("_Night") > 0.5f ? "_NightImageExposure" : "_NightExposure", "Luminosité de nuit", 0f, 8f);
        if (sky.GetTexture("_Tex") == null)
            EditorGUILayout.HelpBox("Glisse une photo de ciel : une cubemap, ou une photo panoramique (fichier .hdr ou .exr de Poly Haven, par exemple).", MessageType.Info);
    }

    // Image de ciel : cubemap, ou image plate convertie en cubemap à l'import (une photo panoramique 2:1, comme les HDRI,
    // donne un ciel complet ; le fichier de l'image n'est pas modifié)
    private static void ImageField(Material sky, string property, string label, System.Action<bool> onChanged = null)
    {
        EditorGUI.BeginChangeCheck();
        var value = EditorGUILayout.ObjectField(label, sky.GetTexture(property), typeof(Texture), false) as Texture;
        if (!EditorGUI.EndChangeCheck()) return;
        if (value is Texture2D flat)
        {
            value = ToCubemap(flat);
            if (value == null) GUIUtility.ExitGUI();
        }
        // Texture de rendu, tableau de textures... : un ciel ne sait lire qu'une cubemap
        else if (value != null && !(value is Cubemap))
        {
            EditorUtility.DisplayDialog("Image de ciel", "Il faut une cubemap, ou une image (photo panoramique) à convertir.", "OK");
            GUIUtility.ExitGUI();
        }
        Undo.RecordObject(sky, label);
        sky.SetTexture(property, value);
        onChanged?.Invoke(value != null);
        Changed(sky);
        DynamicGI.UpdateEnvironment();
        GUIUtility.ExitGUI();
    }

    private static Cubemap ToCubemap(Texture2D tex)
    {
        string path = AssetDatabase.GetAssetPath(tex);
        if (!(AssetImporter.GetAtPath(path) is TextureImporter importer)) return null;
        // Les fichiers des packages sont en lecture seule : leur réglage d'import ne peut pas changer
        if (!path.StartsWith("Assets/"))
        {
            EditorUtility.DisplayDialog("Image de ciel", "« " + tex.name + " » est dans un package (lecture seule) : copie l'image dans le projet, puis glisse la copie.", "OK");
            return null;
        }
        if (!EditorUtility.DisplayDialog("Image de ciel", "« " + tex.name + " » est une image plate. La convertir en cubemap (réglage d'import, " +
            "le fichier de l'image n'est pas modifié) ?\n\nUne photo panoramique, deux fois plus large que haute (comme les HDRI), donne un ciel complet. " +
            "Si cette image sert ailleurs comme image plate (autre material), elle n'y marchera plus : utilise plutôt une copie.",
            "Convertir", "Annuler"))
            return null;
        importer.textureShape = TextureImporterShape.TextureCube;
        importer.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
    }

    private static void ColorField(Material sky, string property, string label, bool hdr = false)
    {
        EditorGUI.BeginChangeCheck();
        var value = EditorGUILayout.ColorField(new GUIContent(label), sky.GetColor(property), true, false, hdr);
        if (!EditorGUI.EndChangeCheck()) return;
        Undo.RecordObject(sky, label);
        sky.SetColor(property, value);
        Changed(sky);
    }

    private static void Slider(Material sky, string property, string label, float min, float max)
    {
        EditorGUI.BeginChangeCheck();
        float value = EditorGUILayout.Slider(label, sky.GetFloat(property), min, max);
        if (EditorGUI.EndChangeCheck()) SetFloat(sky, property, value, label, false);
    }

    private static void SetFloat(Material sky, string property, float value, string undoName, bool keywords)
    {
        Undo.RecordObject(sky, undoName);
        sky.SetFloat(property, value);
        if (keywords) MaterialEditor.ApplyMaterialPropertyDrawers(sky);
        Changed(sky);
    }

    private static void Changed(Material sky)
    {
        EditorUtility.SetDirty(sky);
        SceneView.RepaintAll();
    }

    // ---- Autre ciel, ciels enregistrés ----

    private static void DrawOtherSky(string folder, string historyPath, Material sky)
    {
        EditorGUILayout.Space();
        EditorGUILayout.BeginHorizontal();
        otherSky = (Material)EditorGUILayout.ObjectField(new GUIContent("Autre ciel",
            "N'importe quel material de ciel (Asset Store, ciel d'Unity...) : il est posé tel quel et ne change pas la nuit"), otherSky, typeof(Material), false);
        using (new EditorGUI.DisabledScope(otherSky == null || otherSky == sky || !IsSkyMaterial(otherSky) || sceneLocked))
        {
            if (GUILayout.Button("Appliquer", GUILayout.Width(80)))
            {
                Apply(otherSky, historyPath);
                GUIUtility.ExitGUI();
            }
        }
        EditorGUILayout.EndHorizontal();
        if (otherSky != null && !IsSkyMaterial(otherSky) && !DrawRepair(otherSky))
            EditorGUILayout.HelpBox("« " + otherSky.name + " » n'est pas un material de ciel (shader « Skybox/... »).", MessageType.Warning);
        using (new EditorGUI.DisabledScope(sceneLocked))
        {
            if (GUILayout.Button(new GUIContent("Ciel d'Unity (procédural)", "Ciel réaliste calculé par Unity (soleil, atmosphère), sans image. Il ne change pas la nuit.")))
            {
                Apply(GetOrCreateUnitySky(folder), historyPath);
                GUIUtility.ExitGUI();
            }
        }
    }

    private static Material GetOrCreateUnitySky(string folder)
    {
        string path = folder + "/Ciel_Unity_Procedural.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        EnsureFolderExists(folder);
        var sky = new Material(Shader.Find("Skybox/Procedural"));
        AssetDatabase.CreateAsset(sky, path);
        return sky;
    }

    private static void DrawSavedSkies(string folder, string historyPath, Material sky)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Ciels enregistrés", EditorStyles.miniBoldLabel);
        EditorGUILayout.BeginHorizontal();
        saveName = EditorGUILayout.TextField(new GUIContent("Enregistrer sous", "Copie du ciel actuel, à réutiliser dans une autre scène ou à exporter"), saveName);
        string name = saveName.Trim();
        bool validName = name.Length > 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && !name.EndsWith(".");
        using (new EditorGUI.DisabledScope(sky == null || !validName))
        {
            if (GUILayout.Button("Enregistrer", GUILayout.Width(80)))
            {
                SaveCopy(sky, folder, name);
                saveName = "";
                GUIUtility.ExitGUI();
            }
        }
        EditorGUILayout.EndHorizontal();
        if (name.Length > 0 && !validName)
            EditorGUILayout.HelpBox("Nom impossible pour un fichier : évite \\ / : * ? \" < > |, et le point à la fin.", MessageType.Error);

        var saved = AssetDatabase.IsValidFolder(folder)
            ? AssetDatabase.FindAssets("t:Material", new[] { folder }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Select(AssetDatabase.LoadAssetAtPath<Material>).Where(m => IsSkyMaterial(m) || IsOrphanDayNightSky(m)).OrderBy(m => m.name).ToList()
            : new List<Material>();
        if (saved.Count == 0)
            EditorGUILayout.LabelField("Aucun pour l'instant (dossier « " + folder + " »).", EditorStyles.miniLabel);
        foreach (var m in saved)
        {
            if (DrawRepair(m)) continue;
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(m.name + (IsDayNightSky(m) ? "" : " (fixe)") + (m == sky ? " — actuel" : ""));
            using (new EditorGUI.DisabledScope(m == sky || sceneLocked))
            {
                if (GUILayout.Button("Appliquer", GUILayout.Width(80)))
                {
                    Apply(m, historyPath);
                    GUIUtility.ExitGUI();
                }
            }
            if (GUILayout.Button(new GUIContent("Exporter…", "Un seul fichier .unitypackage avec le ciel et ses images, à importer dans un autre projet " +
                "(Assets > Import Package). L'autre projet doit avoir ce package d'outils."), GUILayout.Width(80)))
            {
                Export(m);
                GUIUtility.ExitGUI();
            }
            EditorGUILayout.EndHorizontal();
        }
    }

    private static Material SaveCopy(Material sky, string folder, string name)
    {
        EnsureFolderExists(folder);
        string path = folder + "/" + name + ".mat";
        if (AssetDatabase.LoadAssetAtPath<Material>(path) != null &&
            !EditorUtility.DisplayDialog("Enregistrer le ciel", "« " + name + " » existe déjà : le remplacer ?", "Remplacer", "Annuler"))
            return null;
        var copy = new Material(sky);
        // Remplacer garde le fichier existant (et les scènes qui l'utilisent) : on recopie dedans
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null)
        {
            Undo.RecordObject(existing, "Enregistrer le ciel");
            existing.shader = copy.shader;
            existing.CopyPropertiesFromMaterial(copy);
            MaterialEditor.ApplyMaterialPropertyDrawers(existing);
            EditorUtility.SetDirty(existing);
            AssetDatabase.SaveAssetIfDirty(existing);
            Object.DestroyImmediate(copy);
            return existing;
        }
        AssetDatabase.CreateAsset(copy, path);
        return copy;
    }

    // Le ciel et les images qu'il utilise vraiment, sans les shaders ni les scripts (l'autre projet les a avec le
    // package). Un ciel toon en dégradé garde l'image du ciel d'avant pour y revenir : elle n'est pas emportée.
    public static void Export(Material sky, string file = null)
    {
        file = file ?? EditorUtility.SaveFilePanel("Exporter le ciel", "", sky.name + ".unitypackage", "unitypackage");
        if (string.IsNullOrEmpty(file)) return;
        var assets = new List<string> { AssetDatabase.GetAssetPath(sky) };
        foreach (string property in sky.GetTexturePropertyNames())
        {
            if (IsDayNightSky(sky) && ((property == "_Tex" && sky.GetFloat("_Day") > 0.5f) || (property == "_NightTex" && sky.GetFloat("_Night") < 0.5f)))
                continue;
            var texture = sky.GetTexture(property);
            string path = texture != null ? AssetDatabase.GetAssetPath(texture) : null;
            if (!string.IsNullOrEmpty(path) && path.StartsWith("Assets/") && !assets.Contains(path)) assets.Add(path);
        }
        AssetDatabase.ExportPackage(assets.ToArray(), file, ExportPackageOptions.Default);
    }

    private static void EnsureFolderExists(string assetsPath)
    {
        if (AssetDatabase.IsValidFolder(assetsPath)) return;
        string parent = Path.GetDirectoryName(assetsPath).Replace('\\', '/');
        EnsureFolderExists(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(assetsPath));
    }
}
