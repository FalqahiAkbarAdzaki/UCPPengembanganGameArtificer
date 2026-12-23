using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

public class MonsterPortraitAutoLinker : EditorWindow
{
    private MonsterPortraitDatabase targetDatabase;
    private string monstiesFolder = "Assets/MosterPorterai/Monsties";
    private string bossFolder = "Assets/MosterPorterai/Boss Mosters";

    [MenuItem("Tools/Monster Portraits/Auto Link From Folders")]
    public static void Open()
    {
        GetWindow<MonsterPortraitAutoLinker>("Portrait Auto Linker");
    }

    private void OnGUI()
    {
        targetDatabase = (MonsterPortraitDatabase)EditorGUILayout.ObjectField(
            "Target Database", targetDatabase, typeof(MonsterPortraitDatabase), false);

        monstiesFolder = EditorGUILayout.TextField("Monsties Folder", monstiesFolder);
        bossFolder = EditorGUILayout.TextField("Boss Folder", bossFolder);

        if (GUILayout.Button("Scan & Match Portraits") && targetDatabase != null)
        {
            LinkAll();
        }
    }

    private void LinkAll()
    {
        var results = new List<MonsterPortraitDatabase.Entry>();
        int matched = 0;

        matched += CollectFromFolder(monstiesFolder, false, results);
        matched += CollectFromFolder(bossFolder, true, results);

        Undo.RecordObject(targetDatabase, "Auto Link Monster Portraits");
        targetDatabase.entries = results;
        EditorUtility.SetDirty(targetDatabase);
        AssetDatabase.SaveAssets();

        Debug.Log($"Selesai mencocokkan {matched} foto ke {targetDatabase.name}.");
    }

    private int CollectFromFolder(string folderPath, bool isBoss, List<MonsterPortraitDatabase.Entry> output)
    {
        if (!AssetDatabase.IsValidFolder(folderPath)) return 0;

        string[] guids = AssetDatabase.FindAssets("t:Sprite", new[] { folderPath });
        int count = 0;

        foreach (string guid in guids)
        {
            string assetPath = AssetDatabase.GUIDToAssetPath(guid);
            Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null) continue;

            string fileName = Path.GetFileNameWithoutExtension(assetPath);
            output.Add(new MonsterPortraitDatabase.Entry
            {
                keyName = MonsterPortraitDatabase.NormalizeKey(fileName),
                sourceFile = fileName,
                isBoss = isBoss,
                portrait = sprite
            });
            count++;
        }

        return count;
    }
}