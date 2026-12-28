# Changelog

## 1.11.0

- **Historique** : nouveau bouton « Revenir au material du prefab ». Il remet sur les objets sélectionnés dans la scène les materials de leur prefab ou de leur modèle, même s'ils n'ont pas de ligne dans l'historique (scène dupliquée, material posé à la main ou par un script). Le nombre d'objets concernés est affiché, Ctrl+Z remet les materials et les lignes. Les objets qui ne viennent pas d'un prefab ou d'un modèle ne sont pas touchés.

## 1.10.0

- **Nouveaux onglets** : la première rangée suit le travail sur le décor (« 1 Convertir », « 2 Décor », « 3 Atmosphère », « 4 Jour / Nuit »), la deuxième a « Personnages », « Historique », « Vérifier la scène » et « Préparer le projet ».
  - **Personnages** : l'ancien onglet « 2 Régler », déplacé et renommé (style de base, ombres, liseré, reflets, lumières et émissif, contour par partie). La case « version décor » disparaît : le décor a son onglet.
  - **Décor** (nouveau) : murs, sols, meubles et objets, sans contour.
    - Styles de base en version décor : sans liseré, ombres portées adoucies (Doux 0,7, Contraste 0,3, Simple 0,5).
    - **Matières** : « Appliquer l'atlas du décor » crée `RampAtlas_Decor.png` dans le dossier des ramps (`Assets/ShaderTools/Ramps` par défaut) : Mur / peinture, Bois, Pierre, Métal, Tissu, Plante, chacune avec sa couleur d'ombre de jour et de nuit. La matière de chaque material est devinée d'après son nom ou celui de sa texture, en anglais ou en français (wood, parquet, brick, tile, curtain, leaf...). Une liste material par material permet de corriger (survoler une ligne l'allume dans la vue Scene) ; aussi « Deviner d'après les noms », « Passer à l'atlas du décor » pour ceux qui ont un autre atlas, et « Retoucher ses couleurs ». Un material qui avait déjà l'atlas garde sa matière.
    - **Ombres** : nouvelle « Douceur des ombres portées », choix « Ombres du soleil » (nettes, ou douces en qualité basse, moyenne ou haute) et bouton « Adoucir les ombres » (douceur 0,7 et qualité haute). Plus la qualité est haute, plus le bord est flou, mais URP décolle aussi un peu l'ombre de l'objet : au pied d'un meuble, environ 2 cm de lumière passent dessous en qualité basse, 4 à 5 cm en haute. Réglé sur le soleil de la scène (les lampes et les autres scènes gardent le leur) ; si les réglages URP utilisés coupent les ombres douces, ils les rallument (eux seuls, pas ceux des autres niveaux de qualité).
    - Les personnages de la sélection (modèle animé, contour allumé ou parties du contour choisies) ne sont pas touchés, avec un lien vers « Personnages » ; un objet fixe qui a le contour par erreur : « C'est du décor : couper le contour ».
  - L'onglet **Ramps** devient la section « Créer ou retoucher une ramp », en bas de Décor et de Personnages (même générateur ; « Générer et appliquer » vise les materials de l'onglet).
- **Styles de base** : un material qui utilise un atlas de matières le garde, avec sa ligne (avant : remplacé par la ramp du style).
- **ToonAdvanced** : nouveau réglage `_CastShadowSoftness` (« Douceur des ombres portées », 0 par défaut : les materials existants ne changent pas). À 0, l'ombre portée passe par le seuil ombre / lumière de l'objet (limite nette, toon) ; au-dessus, elle suit le flou des ombres d'URP. Une lecture de ramp de plus quand le réglage est utilisé.
- Fenêtre découpée en trois fichiers : `ShaderToolsWindow.cs`, `ShaderToolsWindow.Decor.cs`, `ShaderToolsWindow.Personnages.cs`.

## 1.9.0

- **Jour / Nuit** : nouveau bloc **« Ciel de la scène »** (visible même sans jour / nuit), pour choisir et régler le ciel sans passer par la fenêtre Lighting :
  - **Ciel toon** : jour en **dégradé** (haut, horizon, sol, douceur de l'horizon) avec un **soleil net** qui suit la lumière principale, ou en image peinte ; la nuit, dégradé, étoiles et lune. Sans aucune image : utilisable tout de suite dans un projet neuf.
  - **Ciel réaliste** : photo de jour (cubemap ou HDRI) et **photo de nuit** facultative, fondues par le curseur Nuit ; sans photo de nuit, celle du jour est assombrie. Une photo panoramique (`.hdr`, `.exr`) glissée dans le champ est convertie en cubemap à l'import, après confirmation.
  - **Autre ciel** : n'importe quel material de ciel, posé tel quel (il ne change pas la nuit), et un bouton pour le ciel procédural d'Unity.
  - **Remettre l'ancien ciel** : le ciel qu'avait la scène avant que l'outil le change, retenu dans l'historique de l'outil, donc même après avoir fermé le projet. Ctrl+Z marche aussi sur chaque changement de ciel.
  - **Ciels enregistrés** : chaque ciel est un fichier dans `Assets/ShaderTools/Skies`. « Enregistrer sous » en fait une copie nommée, la liste les réapplique à une autre scène, « Exporter… » crée un seul `.unitypackage` (le ciel et les images qu'il utilise vraiment) à importer dans un autre projet. « Réparer » rebranche un ciel venu d'un projet où le shader n'est pas le même fichier (ciel rose), en gardant ses réglages.
  - Mode Play : le ciel de la scène ne se change pas (ce serait perdu à la sortie), ses réglages oui.
- **ToonSky** : nouveaux modes `_Day` (Image / Gradient) et `_Night` (Stylized / Image), couleurs du dégradé, soleil, lune et exposition de l'image de nuit. Les ciels existants s'affichent exactement comme avant.

## 1.8.0

Relecture complète de l'outil, onglet par onglet :

- **Préparer le projet** : la liste des dossiers se modifie avant de les créer (renommer, ajouter, retirer, choisir la règle d'import de chacun), puis « Appliquer ». Un dossier déjà créé est renommé avec son contenu, un dossier retiré est supprimé s'il est vide (gardé sinon), « Réinitialiser » remet la liste de départ. Noms impossibles (caractères interdits, noms réservés de Windows) et doublons signalés.
- **Règles d'import** : normal maps et masques reconnus à la **fin** du nom (`_N`, `_Normal`, `_M`, `_Mask`, `_AO`, `_ORM`, `_RMA`...) : « Porte_Metal_Couleur » reste une image en couleurs. Un fichier de règles illisible (conflit Git mal résolu) est signalé, ne bloque plus l'import des textures et n'est jamais réécrit. Une règle retirée ne revient plus à « Appliquer », un dossier ne peut plus avoir deux règles.
- **Convertir** : objets désactivés compris ; deux originaux du même nom (`Wood.mat` dans deux packs) reçoivent chacun leur material converti (`_2`, `_3`) au lieu de s'écraser ; les réglages d'un material converti ne se perdent plus à sa création, et Ctrl+Z ne laisse plus de material cassé ; « Deux faces » et l'émissif (URP ou glTF) sont repris de l'original ; materials sans éclairage (Unlit) laissés de côté ; conversion bloquée en mode Play ; avertissement si la scène n'a jamais été enregistrée.
- **Régler** : une sélection aux valeurs différentes affiche « — » comme l'Inspector (au lieu de la valeur du premier material) ; avertissement quand le liseré Depth ou la silhouette claire du contour n'ont pas la texture de profondeur ; « Deux faces » sous les styles de base ; un œil « sans contour » sélectionné avec son material d'origine ne se détache plus de lui.
- **ToonAdvanced** : la « Lumière ambiante » marche enfin sur les objets **précalculés** (lightmaps). Unity ne leur donne pas l'ambiance par le canal que lisait le shader : elle restait à zéro, de jour comme de nuit (nouveau `ToonShaderGlobals.cs`, rien à poser). Ces objets s'éclaircissent donc légèrement dans l'ombre.
- **Atmosphère** : une pièce sélectionnée change d'ambiance au lieu d'en recevoir une deuxième par-dessus ; réglages partagés détectés (pièce dupliquée avec Ctrl+D, scène copiée) avec « Séparer » ; « Luminosité » et « Couleurs » à 0 rendent la main au post-process de la scène au lieu de l'écraser ; une ambiance de scène désactivée se rallume au clic ; seules les ambiances de la scène active sont touchées ; nouveau bouton « Ranger les réglages d'ambiance inutilisés… » (corbeille, après confirmation) ; une ambiance posée sur un calque que la caméra ne lit pas (son Volume Mask) est signalée, avec « Corriger ». L'aide rappelle qu'une pièce est un déclencheur : dans les scripts de clic, utiliser `QueryTriggerInteraction.Ignore`.
- **Jour / Nuit** :
  - en plein jour (ou en pleine nuit), le soleil, l'ambiance et les reflets réglés à la main (Light, fenêtre Lighting) deviennent les valeurs de jour (ou de nuit), au lieu d'être écrasés à la recompilation suivante (nouveau `ToonDayNightSync.cs`) ;
  - retirer ou désactiver le jour / nuit remet toute la scène au jour (soleil, ambiance et reflets compris) ;
  - deux jour / nuit chargés ensemble (changement de scène) : le plus récent garde la main, une scène de nuit ne s'affiche plus avec les ombres de jour ;
  - à l'ajout, la nuit est tirée du jour de la scène : une scène déjà sombre ne s'éclaircit plus la nuit ;
  - jour / nuit désactivé : « Réactiver » au lieu d'en ajouter un deuxième ; plusieurs allumés : avertissement ;
  - nouveau bloc « Ce qui suit la nuit » : soleil absent ou précalculé (Baked), ciel qui n'est pas un Custom/ToonSky, source d'ambiance changée.
- **Ramps** :
  - réenregistrer une ramp ou un atlas met à jour **tous** les materials du projet qui l'utilisent (avant : seulement la sélection, les autres lisaient la mauvaise ligne). Chacun garde sa ligne d'après son nom ; ceux dont la ligne a été supprimée passent sur la première, avec la liste ; les variantes suivent leur original sans s'en détacher ;
  - un atlas posé dans l'Inspector du material (sans l'outil) est remis d'accord automatiquement ;
  - « Bandes nettes » et le mode du dégradé (Fixed / Blend) restent d'accord ;
  - une texture du même nom qui ne vient pas du générateur n'est plus écrasée sans confirmation ; nom et dossier vérifiés ; une ramp aux infos abîmées ne fait plus d'erreur.
- **Historique** : objets des scènes fermées regroupés par scène (une ligne avec « Ouvrir » et « Oublier ») au lieu de centaines de lignes « introuvable » ; Ctrl+Z après un retour, un « Oublier » ou une conversion remet aussi les lignes de l'historique ; un material d'origine supprimé n'est plus remis (l'objet serait resté sans material) ; objets convertis dans une scène pas encore enregistrée recherchés après son enregistrement.
- **Vérifier la scène** : nouvelles vérifications « Ambiances que la caméra ne voit pas » et « Ombres effacées (ramp manquante) » (avec correction), « Plusieurs jour / nuit » et « Soleil précalculé avec le jour / nuit » ; « Petits objets qui projettent une ombre » et « Contour sur du décor » deviennent des conseils (de près, l'ombre d'un petit objet compte ; un style peut vouloir un contour sur le décor), les objets « Shadows Only » ne sont plus proposés ; l'analyse est refaite avant chaque « Corriger », et une scène rouverte demande une nouvelle analyse.

## 1.7.0

- Nouvel onglet **Préparer le projet** : ce qu'il faut régler une fois dans un nouveau projet, puis dans chaque nouvelle scène, pour que les shaders s'affichent comme prévu. Chaque étape est cochée quand elle est déjà faite (rien n'est modifié sans clic), « Faire » pour une étape, « Tout préparer » pour toutes, Ctrl+Z annule ce qui touche à la scène.
  - Projet : rendu URP (vérifié), espace de couleur linéaire, profondeur et HDR dans les réglages URP, effet d'atmosphère installé, dossiers du jeu avec leurs règles d'import, `.gitignore` pour Git (au choix).
  - Scène ouverte : volume global « Post-process toon » (ACES, bloom réservé aux émissifs, contraste et saturation relevés ; un seul profil `PostProcess_Toon.asset` partagé par toutes les scènes), caméras avec post-process et anti-aliasing SMAA, soleil avec ombres douces.
- **Règles d'import par dossier** (dans le même onglet) : chaque fichier qui arrive dans un dossier reçoit ses réglages, sans que personne n'ait à y penser :
  - textures : taille max par dossier (jamais agrandies), normal maps (`_n`, `_nrm`, `normal`) et masques (`mask`, `_ao`, `rough`, `metal`, `lightmap`...) reconnus à leur nom, sprites sans mipmaps pour l'interface ;
  - modèles : normales lissées du contour pour les personnages, LOD automatiques d'Unity 6 pour le décor, caméras et lumières exportées avec le modèle ignorées.
  - Les règles ne s'appliquent qu'aux nouveaux fichiers (une retouche à la main n'est jamais écrasée) ; le bouton « Appliquer aux fichiers déjà dans ce dossier » met à jour l'existant. Elles sont enregistrées dans `ProjectSettings/ShaderToolsImportRules.json` : partagées avec l'équipe par Git.
- Onglet Convertir : l'aide rappelle de commencer par « Préparer le projet » dans un nouveau projet.

## 1.6.0

- **Contour** : nouvelle partie **« Visage »** dans la liste des parties. Le visage ne s'éclaire plus selon son relief (nez, pommettes, bouche : taches anguleuses quand la lumière vient de côté) mais comme une forme ronde : une seule limite d'ombre, nette, qui glisse proprement quand la lumière tourne, comme dans les jeux anime. Les ombres portées (mèches, tête) sont coupées sur ce material.
  - Calculé à l'import du modèle (nouveau `ToonFaceNormals.cs`, le fichier du modèle n'est pas modifié) ; suit les têtes animées. Le centre de la tête est trouvé automatiquement, même si le visage est coupé en plusieurs morceaux.
  - Choisir « Visage » pour **tous** les materials de la peau du visage (certains modèles en ont deux : bas du visage, yeux et front). Les yeux coupés (« sans contour ») de ces materials suivent.
  - Le bloc « Visage » a deux curseurs en plus : « Éclairage en sphère » (0 = relief, 1 = forme ronde) et « Ombres portées (mèches, tête) ». Recul du contour à 0,02 par défaut (pas de trait sur le rebord des paupières), en gardant la couleur et la largeur du trait de peau.
  - Remettre une autre partie rend au material son éclairage normal.
- **ToonAdvanced** : nouveau réglage `_FaceSphere` (0 par défaut : les materials existants ne changent pas).
- **Contour** : sur les personnages animés, la direction du contour lissé est maintenant correcte (normale et tangente renormalisées après l'animation sur GPU).

## 1.5.2

- **Contour** : la liste « Partie de chaque material » est lisible même dans une fenêtre étroite. Chaque ligne montre une vignette de la texture, un nom court (les morceaux communs à tous les materials sont retirés, le nom de la texture est préféré : `Hair`, `Body`, `Dress`...) et le choix de la partie sur toute la largeur. Le nom complet et la texture s'affichent au survol.
- **Contour** : survoler une ligne de la liste, ou le bloc de réglages d'une partie (Cheveux, Peau, Vêtements), **allume en surbrillance** les morceaux concernés dans la vue Scene (en clair devant, en léger derrière les autres objets). Simple dessin d'éditeur : rien n'est ajouté à la scène ni au jeu.

## 1.5.1

Relecture complète de l'outil, corrections :

- **Atmosphère** : quand l'option « Depth Texture » est coupée dans les réglages URP (cas par défaut de beaucoup de projets) et que la caméra suit ces réglages (vue Scene comprise), l'effet ne recevait pas la profondeur et voilait toute l'image comme si c'était du ciel. L'effet demande maintenant la profondeur lui-même.
- **Atmosphère** : ignorée sur les caméras superposées (Overlay : interface, arme...), qui l'auraient appliquée une seconde fois sur toute l'image.
- **Atmosphère** : l'effet ajouté à la main au renderer (« Add Renderer Feature ») enregistre bien son shader ; avant, il n'existait qu'en mémoire et le jeu compilé n'avait pas d'atmosphère.
- **CelShading, ToonOutline, MangaDotsOutline(Textured)** : ajout des passes de profondeur (ces objets manquaient dans la texture de profondeur : atmosphère, liseré Depth et SSAO les ignoraient) et d'ombre portée (ToonOutline et MangaDots ne projetaient pas d'ombre). Passes communes dans `ToonSimplePasses.hlsl`. Leurs réglages sont maintenant partagés entre toutes les passes : ces shaders redeviennent compatibles avec le SRP Batcher. Le rendu de leur couleur ne change pas.
- **Conversion** : les materials découpés (alpha clip : feuillage, grillage...), transparents de l'ancien rendu, particules, sprites et texte ne sont plus proposés (ils seraient devenus des blocs pleins) ; la raison est affichée.
- **Vérifier la scène** : nouvelles vérifications « Liseré ou contour sans profondeur » (sans elle, le liseré Depth s'allume sur tout l'objet) et « Passe de contour inutile » (materials créés par script). Les objets roses des particules sont détectés, les vitres et feuillages ne sont plus signalés comme « pas en toon », les caméras superposées ne sont plus signalées pour l'anti-aliasing, les textures des packages ne sont plus proposées à la réduction, les scripts manquants des prefabs sont laissés (avec un message) au lieu de faire une erreur.
- **Contour** : « Couper sur les objets sélectionnés » prévient au lieu d'échouer quand le material n'est pas un fichier du projet.
- Onglet **Ramps** avec barre de défilement (atlas à beaucoup de lignes) ; masque peau plus rapide sur les grandes textures.

## 1.5.0

- Nouvel onglet **Vérifier la scène** : une analyse en un clic (quelques dizaines de ms) qui liste par gravité ce qui s'affiche mal ou coûte cher, avec « Voir » (sélectionne les objets) et, quand c'est possible, « Corriger » (annulable avec Ctrl+Z) :
  - à corriger : objets roses (material manquant ou shader de l'ancien rendu), scripts manquants, atmosphère invisible (effet non installé) ;
  - performances : liseré sur de grandes surfaces, contour des personnages sur du décor, petits objets qui projettent une ombre, textures de plus de 2048 px, trop de lampes avec ombres ;
  - conseils : émissif sous le seuil du bloom, objets pas encore en toon, caméra sans anti-aliasing.
- Les onglets sont maintenant sur deux rangées (les 4 étapes, puis Ramps, Historique et Vérifier la scène).

## 1.4.0

- Nouvel onglet **Atmosphère** dans l'outil : ambiances prêtes à l'emploi (Extérieur jour clair, matin brumeux, coucher de soleil, nuit ; Intérieur chaleureux, frais et lumineux, mystérieux ; Aucune) posées en un clic pour **toute la scène** ou pour une **zone** (pièce, cave…) créée autour des objets sélectionnés. Unity fond les ambiances quand la caméra passe d'une zone à l'autre. Réglages modifiables dans l'outil.
- Nouvel effet **ToonAtmosphere** (dossier `Runtime/` + shader `Hidden/Toon/Atmosphere`) : voile coloré selon la distance (couleur proche → lointaine), brume au sol en extérieur, voile sur l'horizon du ciel, halo vers le soleil, teinte de nuit qui suit ToonDayNight. Chaque ambiance règle aussi la balance des blancs et la vignette, sans toucher au reste du post-process. Aucun coût quand aucune ambiance n'est active.
- L'outil installe l'effet sur les renderers URP du projet en un bouton.
- Ambiances **Sombre / flippant** : Brouillard angoissant, Alarme rouge, Lieu abandonné, Nuit sans lune (assombrissent et désaturent aussi l'image). Les ambiances sont présentées en boutons colorés, par famille, avec une description au survol.
- Fenêtre plus simple à prendre en main : onglets dans l'ordre de travail (1 Convertir, 2 Régler, 3 Atmosphère, 4 Jour / Nuit, puis Ramps et Historique), mode d'emploi en haut de chaque onglet (bouton « Aide » pour le masquer), réglages ToonAdvanced rangés en sections dépliables, ToonAdvanced proposé par défaut pour la conversion.
- Le package dépend maintenant explicitement d'URP 17.3.

## 1.3.0

- ToonAdvanced : **contour de personnage** façon Genshin (coque inversée). La couleur vient de la texture (cheveux sombres → trait noir, peau → trait brun rosé), largeur en pixels qui grossit un peu en gros plan et s'affine au loin, recul pour rester caché derrière les tissus. Désactivé par défaut : la passe est alors coupée sur le materiau, les décors ne paient rien.
- Outil : section **Contour (personnages)** avec un bouton « Lisser les normales du contour » (bouche les trous aux arêtes vives, calculé à l'import du modèle sans toucher au fichier) et une case « Deux faces » pour les tissus et mèches simple face.
- Contour : une **partie** par material (Cheveux, Peau, Vêtements, Peau + vêtements) avec, pour chaque partie, sa couleur, sa largeur, son recul et sa silhouette extérieure. Vêtements en gris bleu par défaut. Dans un material peau + vêtements, la peau a sa propre largeur (lue dans le masque).
- Contour : **masque peau** créé automatiquement par l'outil (détection de la couleur de peau dans la texture, PNG retouchable) pour les materials qui mélangent peau et vêtements.
- Contour : **silhouette extérieure plus claire**, traits intérieurs (plis, couches) bien marqués, comme dans Genshin.
- Contour : bouton **« Couper sur les objets sélectionnés »** (yeux, reflets…) : l'objet reçoit une variante du material sans contour, qui suit tous les autres réglages.
- Contour : de loin, sous 1 pixel, le trait s'estompe au lieu de se casser en pointillés (alpha to coverage, profite du MSAA).
- ToonAdvanced : en « deux faces » (Cull Off), l'intérieur est maintenant éclairé de son côté.
- À la première ouverture du projet, la passe de contour est coupée sur les materiaux ToonAdvanced existants.

## 1.2.2

- Conversion : reprend aussi la texture / couleur des materials **glTF** (importés avec glTFast, ex. modèles Sketchfab) et **Built-in** (`_MainTex` / `_Color`). Avant, ces materials étaient convertis sans leur texture.
- Conversion : un material rangé dans un modèle (.glb, .fbx…) donne un fichier préfixé par le nom du modèle (`M_ToonAdvanced_citlali_material_0`), pour ne plus écraser les conversions d'un autre modèle aux noms génériques.

## 1.2.1

- Liseré : nouveau réglage **Mélange**. « Lumière » (comportement d'avant : le liseré éclaircit, donc un noir est invisible) ou « Encre » (le liseré remplace la couleur : un noir donne un vrai contour sombre, visible même à l'ombre). Les matériaux existants ne changent pas.
- Outil : passer en « Encre » règle le liseré en noir tout autour de l'objet ; les préréglages remettent le mode « Lumière ».

## 1.2.0

- Nouvel onglet **Jour / Nuit** dans l'outil : ajoute le composant ToonDayNight à la scène en reprenant l'éclairage actuel (l'image ne change pas), boutons Jour / Crépuscule / Nuit et curseur, annulables avec Ctrl+Z.

## 1.1.0

- Nouveau shader **ToonAdvanced** (style Genshin / ZZZ) : ramp et atlas de ramps jour/nuit, saturation des ombres, liseré Fresnel ou Depth, reflet net, reflet métal (MatCap), émissif HDR, lumières secondaires, Forward+, fondu LOD, GPU Resident Drawer (DOTS instancing), ombres précalculées (shadowmask + passe Meta).
- Nouveau shader **ToonSky** : ciel identique à Skybox/Cubemap de jour, dégradé + étoiles la nuit.
- Nouveau composant **ToonDayNight** (dossier `Runtime/`) : un curseur jour/nuit qui pilote ramps, ciel, lumière principale, ambiance et reflets.
- Outil : réglages ToonAdvanced avec 3 préréglages (+ version décor sans liseré), nouvel onglet **Ramp** (ramp simple ou atlas jour/nuit, retouche d'une ramp existante), MatCap métal générée.
- Outil allégé pour les grosses scènes : cache de la sélection, rescans différés, listes virtualisées, filtre dans Conversion.
- Conversion : copie du tiling, de l'émission, préfixe de material propre à chaque shader cible.

## 1.0.0

- Premiere version du package.
- Shaders : CelShading (avec ombres portees), ToonOutline, MangaDotsOutline, MangaDotsOutlineTextured.
- Outil d'editeur ShaderToolsWindow avec 3 onglets : Reglages, Conversion (en masse, vers n'importe quel shader cible), Historique (persistant, avec reversion, compatible prefabs).
- Surlignage de la selection Hierarchy dans les onglets Conversion et Historique.
- Creation automatique du dossier de sortie des materials si absent.
