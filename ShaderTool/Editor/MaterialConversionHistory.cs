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

    public List<Entry> entries = new List<Entry>();
    public List<Source> sources = new List<Source>();
}
