using UnityEngine;
using UnityEngine.UI;

public class MonsterPortraitMatcher : MonoBehaviour
{
    public MonsterPortraitDatabase database;
    public Image portraitImage;
    public Sprite fallbackSprite;

    public void ApplyByMonsterName(string monsterName)
    {
        if (database == null || portraitImage == null) return;

        Sprite found = database.GetPortrait(monsterName);
        portraitImage.sprite = found != null ? found : fallbackSprite;
    }

    // Opsional: buat ngetes langsung di Play Mode
    [Header("Test Cepat")]
    public string testMonsterName;
    public bool testOnStart = false;

    void Start()
    {
        if (testOnStart && !string.IsNullOrEmpty(testMonsterName))
        {
            ApplyByMonsterName(testMonsterName);
        }
    }
}