using System;
using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "MonsterPortraitDatabase", menuName = "Game/Monster Portrait Database")]
public class MonsterPortraitDatabase : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string keyName;      // nama monster (dinormalisasi)
        public string sourceFile;   // nama file asli buat ngecek
        public bool isBoss;
        public Sprite portrait;
    }

    public List<Entry> entries = new List<Entry>();

    private Dictionary<string, Sprite> lookup;

    public static string NormalizeKey(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        return raw.Trim().ToLowerInvariant().Replace("_", " ").Replace("-", " ");
    }

    public void BuildLookup()
    {
        lookup = new Dictionary<string, Sprite>();
        foreach (var e in entries)
        {
            string key = NormalizeKey(e.keyName);
            if (!string.IsNullOrEmpty(key) && e.portrait != null && !lookup.ContainsKey(key))
                lookup[key] = e.portrait;
        }
    }

    public Sprite GetPortrait(string monsterName)
    {
        if (lookup == null) BuildLookup();
        string key = NormalizeKey(monsterName);
        return lookup.TryGetValue(key, out var sprite) ? sprite : null;
    }
}