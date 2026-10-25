using UnityEngine;
using System.Collections.Generic;

public class MaterialConversionHistory : ScriptableObject
{
    [System.Serializable]
    public class Entry
    {
        public string globalId;
        public int slotIndex;
        public Material convertedMaterial;
        public Material originalMaterial;
        public string objectNameHint;
    }

    // Origine de chaque material converti (fichier + objet du material d'origine) : deux originaux du meme nom
    // (Wood.mat dans deux packs) recoivent chacun le leur au lieu de s'ecraser
    [System.Serializable]
    public class Source
    {
        public Material convertedMaterial;
        public string sourceId;
    }

    // Ciel d'origine de chaque scene dont l'outil a change le ciel (bouton « Remettre l'ancien ciel », meme un autre jour)
    [System.Serializable]
    public class SkyChange
    {
        public string sceneGuid;
        public Material previousSky; // null : pas de ciel, ou material supprime depuis (voir previousName)
        public string previousName;
    }

    public List<Entry> entries = new List<Entry>();
    public List<Source> sources = new List<Source>();
    public List<SkyChange> skies = new List<SkyChange>();
}
