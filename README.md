# Mathis Unity Toolkit

Boite a outils personnelle de shaders stylises et d'outils d'editeur pour URP, pensee pour etre partagee entre plusieurs projets via un package Git et mise a jour au fil du temps.

## Contenu

### Shaders (`ShaderTool/Shaders/`)

- **ToonAdvanced.shader** — Le shader principal, façon Genshin / ZZZ, pour décors, objets et personnages : ramp ou atlas de ramps (avec version nuit), ombres portées nettes (toon) ou adoucies (décor), liseré Fresnel ou Depth, reflet net, reflet métal (MatCap), émissif HDR, lumières secondaires, contour coloré par la texture pour les personnages (coupé par défaut, sans coût), éclairage « en sphère » des visages (une seule limite d'ombre nette, façon anime). Optimisé (effets désactivés = coût nul, SRP Batcher, Forward+, fondu LOD, GPU Resident Drawer, ombres précalculées shadowmask, lumière ambiante aussi sur les objets précalculés). Le liseré Depth demande la texture de profondeur de la caméra.
- **ToonSky.shader** — Ciel qui suit le jour/nuit. Toon : jour en dégradé de couleurs avec un soleil net (ou en image peinte), nuit en dégradé avec étoiles et lune. Réaliste : photo de jour (cubemap ou HDRI) et photo de nuit fondues l'une dans l'autre.
- **CelShading.shader** — Cell shading avec bandes clair/ombre nettes, recoit et projette les vraies ombres de la lumiere directionnelle (shadow map). Conserve la couleur/texture d'origine de l'objet (`_BaseMap` / `_BaseColor`).
- **ToonOutline.shader** — Toon shading 2 tons avec un contour noir integre (technique de la coque inversee).
- **MangaDotsOutline.shader** — Degrade en pois façon trame manga (halftone), couleur de base plate, avec outline.
- **MangaDotsOutlineTextured.shader** — Variante qui conserve la texture/couleur d'origine de l'objet plutot qu'une couleur plate.

### Composant de jeu (`ShaderTool/Runtime/`)

**ToonAtmosphere.cs + ToonAtmosphereFeature.cs** — Atmosphère stylisée réglée par des Volumes (voir l'onglet Atmosphère de l'outil), dessinée par un Renderer Feature URP.

**ToonDayNight.cs** — A poser sur un objet de la scène : un curseur `night` (0 = jour, 1 = nuit) pilote les ramps de tous les materials ToonAdvanced, le ciel ToonSky, la lumière principale, l'ambiance et les reflets. Fonctionne aussi en mode édition. Le retirer remet la scène au jour.

**ToonShaderGlobals.cs** — Rien à poser : avant chaque image, donne au shader ToonAdvanced la couleur moyenne de l'ambiance de la scène, qu'Unity ne fournit pas aux objets précalculés (lightmaps).

### Outil d'editeur (`ShaderTool/Editor/`)

**ShaderToolsWindow.cs** (avec `ShaderToolsWindow.Decor.cs` et `ShaderToolsWindow.Personnages.cs`) — Fenêtre accessible via `Tools > Outils Shaders > Editeur`. La première rangée d'onglets suit l'ordre de travail, la deuxième a les personnages et les outils complémentaires. Chaque onglet commence par un mode d'emploi (bouton « Aide » pour le masquer) :

1. **Convertir** — Liste tous les materials de la scène active et les convertit en masse vers un shader cible (ToonAdvanced par défaut) en conservant couleur/texture d'origine. Crée les nouveaux materials dans `Assets/ShaderTools/Materials` (dossier créé automatiquement si absent, modifiable dans l'outil).
2. **Décor** — Règle les murs, sols, meubles et objets sélectionnés, sans contour : un style de base en un clic (version décor : sans liseré, ombres portées adoucies), puis des sections dépliables. **Matières** : un atlas de ramps où chaque matière (mur, bois, pierre, métal, tissu, plante) a sa couleur d'ombre de jour et de nuit ; la matière de chaque material est devinée d'après son nom, et se corrige dans une liste (survoler une ligne l'allume dans la vue Scene). **Ombres** : douceur des ombres portées, ombres du soleil (nettes, ou douces de qualité basse à haute) et « Adoucir les ombres ». Puis liseré, reflets, lumières et émissif. Les personnages de la sélection sont laissés à leur onglet. Gère aussi `MangaDotsOutline*`.
3. **Atmosphère** — Ambiances prêtes à l'emploi en boutons colorés (extérieur, intérieur, sombre / flippant) pour toute la scène ou pour une pièce créée autour de la sélection, fondues automatiquement entre elles (sélectionner une pièce change son ambiance). Installe l'effet sur les renderers URP en un clic. Les ambiances sont enregistrées dans `Assets/ShaderTools/Atmospheres` ; réglages partagés (pièce dupliquée, scène copiée) détectés et séparables, réglages inutilisés rangés en un clic.
4. **Jour / Nuit** — Ajoute le jour/nuit à la scène en un clic (en reprenant l'éclairage actuel), puis bascule entre Jour, Crépuscule et Nuit avec des boutons ou un curseur. En plein jour (ou pleine nuit), le soleil, l'ambiance et les reflets se règlent comme d'habitude et deviennent les valeurs de jour (ou de nuit). Le bloc « Ce qui suit la nuit » signale ce qui l'empêche (soleil précalculé, ciel qui n'est pas un ToonSky...). Le bloc « Ciel de la scène » crée et règle le ciel sans passer par Lighting : toon ou réaliste (qui suivent la nuit), ou n'importe quel autre ciel ; « Remettre l'ancien ciel » marche même un autre jour ; les ciels sont des fichiers dans `Assets/ShaderTools/Skies`, réutilisables dans une autre scène et exportables en un `.unitypackage` vers un autre projet.

Puis :

- **Personnages** — Ajuste en direct les materials des personnages sélectionnés : un style de base en un clic (Doux / Contraste / Simple), puis des sections dépliables (ombres, liseré, reflets, lumières et émissif, contour avec lissage des normales du modèle, une partie par material : survoler sa ligne l'allume dans la vue Scene ; la partie « Visage » donne un éclairage propre au visage). Gère aussi `MangaDotsOutline*`.
- **Créer ou retoucher une ramp** (en bas des onglets Décor et Personnages) — Génère les textures de ramp (simple, ou atlas avec une ligne par matière et une version nuit) dans `Assets/ShaderTools/Ramps`. Une ramp créée par l'outil peut être rechargée pour être retouchée ; à chaque mise à jour, tous les materials qui l'utilisent suivent et gardent leur ligne d'après son nom.
- **Historique** — Garde la trace persistante (survit à la fermeture d'Unity, contrairement à Ctrl+Z) du material d'origine de chaque objet converti, avec possibilité de revenir en arrière. Fonctionne aussi sur les prefabs ; les objets des scènes fermées sont regroupés par scène (« Ouvrir », « Oublier »). « Revenir au material du prefab » fait la même chose sur la sélection, sans passer par l'historique (objet d'une scène dupliquée, par exemple).
- **Vérifier la scène** — Analyse en un clic ce qui s'affiche mal ou coûte cher (objets roses, scripts manquants, ambiances que la caméra ne voit pas, jour / nuit en double ou soleil précalculé, ombres effacées par une ramp manquante, liseré ou contour inutiles, petites ombres, textures trop lourdes, lampes avec ombres, émissif qui ne brille pas, caméra sans anti-aliasing...), avec sélection des objets concernés et correction en un clic.
- **Préparer le projet** — Pour un nouveau projet : une liste d'étapes cochées quand elles sont faites, et « Tout préparer ». Projet : espace linéaire, profondeur et HDR dans URP, effet d'atmosphère, dossiers du jeu (Art/Decor, Art/Objets, Art/Personnages, Art/VFX, Audio, Prefabs, Scenes, Scripts, UI : à renommer, ajouter ou retirer avant de les créer), `.gitignore` au choix. Scène ouverte : post-process toon partagé (ACES, bloom des émissifs), caméra avec post-process et anti-aliasing, soleil avec ombres. **Règles d'import par dossier** : chaque fichier qui arrive reçoit ses réglages (taille max des textures, normal maps et masques reconnus à leur nom, sprites pour l'interface, normales lissées pour les personnages, LOD automatiques pour le décor, pas de caméras ni lumières dans les modèles). Règles enregistrées dans `ProjectSettings/ShaderToolsImportRules.json`, donc partagées avec l'équipe.

La selection d'un objet dans la Hierarchy est surlignee en orange dans les deux onglets Conversion et Historique.

## Installation dans un projet

`Window > Package Manager > + > Add package from git URL`, puis coller l'URL de ce depot (eventuellement suivie de `#nom-du-tag` pour figer une version precise, ex: `...git#v1.0.0`).

Prerequis : le projet doit utiliser l'**Universal Render Pipeline (URP)**, ces shaders ne fonctionnent pas en Built-in ou HDRP.

## Mettre a jour un outil existant / en ajouter un nouveau

1. Ajouter/modifier les fichiers dans `ShaderTool/Editor/`, `ShaderTool/Runtime/` ou `ShaderTool/Shaders/` (chaque nouveau fichier ou dossier doit avoir son `.meta`)
2. Incrementer le numero de version dans `package.json`
3. `git add`, `git commit`, `git push` (+ `git tag vX.Y.Z && git push --tags` pour figer une version)
4. Dans chaque projet utilisant le package : `Window > Package Manager` puis **Update**
