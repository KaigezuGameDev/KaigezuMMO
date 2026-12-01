using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

[Serializable]
public sealed class CharacterSave
{
    public const string TesterId = "kaigezu-dev";
    public const int CurrentVersion = 1;
    public const int MaxLevel = 40;
    public const int ExperiencePerLevel = 10;
    public const int MaxHealth = 100;
    public const int MaxMadness = 100;

    public int schemaVersion = CurrentVersion;
    public string id;
    public string name;
    public string characterClass = "warrior";
    public string appearance = "default";
    public string scene = CharacterSession.GameplayScene;
    public bool hasPosition;
    public Vector3 position;
    public Quaternion rotation = Quaternion.identity;
    public string[] inventory;
    public ItemState[] inventoryStates;
    public EquippedItem[] equipment;
    public SkillBarSlot.Skill[] skillBar;
    public bool swordDrawn;
    public float stamina = -1f;
    public int level = 1;
    public int experience;
    public int health = MaxHealth;
    public int madness;

    public void SetLevel(int value)
    {
        level = Mathf.Clamp(value, 1, MaxLevel);
        experience = 0;
    }

    public void AddExperience(int amount)
    {
        long total = experience + (long)Mathf.Max(0, amount);
        level = (int)Math.Min(MaxLevel, level + total / ExperiencePerLevel);
        experience = level == MaxLevel ? 0 : (int)(total % ExperiencePerLevel);
    }

    [Serializable]
    public sealed class EquippedItem
    {
        public EquipmentLoadout.Slot slot;
        public string itemId;
        public ItemState state;
    }

    [Serializable]
    public sealed class ItemState
    {
        public int level;
        public int progress;
        public int count = 1;
    }

    public bool IsEquipped(EquipmentLoadout.Slot slot)
    {
        if (equipment == null)
            return slot == EquipmentLoadout.Slot.Weapon || id == TesterId;
        return Array.Exists(equipment, entry => entry != null && entry.slot == slot &&
            !string.IsNullOrEmpty(entry.itemId));
    }
}

public static class CharacterSaveStore
{
    private static string DirectoryPath => Path.Combine(Application.persistentDataPath, "Characters");
    private static string DeletedPath => Path.Combine(DirectoryPath, "Deleted");

    public static List<CharacterSave> LoadAll()
    {
        var characters = new List<CharacterSave>();
        if (Directory.Exists(DirectoryPath))
        {
            foreach (string path in Directory.GetFiles(DirectoryPath, "*.json"))
            {
                try
                {
                    var data = JsonUtility.FromJson<CharacterSave>(File.ReadAllText(path));
                    if (data == null || data.schemaVersion != CharacterSave.CurrentVersion ||
                        data.id != Path.GetFileNameWithoutExtension(path) || string.IsNullOrWhiteSpace(data.name))
                        throw new InvalidDataException("Invalid character save or unsupported schema.");
                    data.level = Mathf.Clamp(data.level, 1, CharacterSave.MaxLevel);
                    characters.Add(data);
                }
                catch (Exception error) when (error is IOException or UnauthorizedAccessException or ArgumentException)
                {
                    Debug.LogWarning($"Character save '{Path.GetFileName(path)}': {error.Message}");
                }
            }
        }
        string testerFile = CharacterSave.TesterId + ".json";
        if (!File.Exists(Path.Combine(DirectoryPath, testerFile)) && !File.Exists(Path.Combine(DeletedPath, testerFile)))
        {
            var tester = new CharacterSave { id = CharacterSave.TesterId, name = "KaigezuDev" };
            Save(tester);
            characters.Add(tester);
        }
        characters.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.name, b.name));
        return characters;
    }

    public static bool Delete(CharacterSave data)
    {
        if (data == null || (data.id != CharacterSave.TesterId && !Guid.TryParseExact(data.id, "N", out _)))
            return false;

        try
        {
            Directory.CreateDirectory(DeletedPath);
            string filename = data.id + ".json";
            File.Move(Path.Combine(DirectoryPath, filename), Path.Combine(DeletedPath, filename));
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Debug.LogError($"Could not delete character '{data.name}': {error.Message}");
            return false;
        }
    }

    public static bool Save(CharacterSave data)
    {
        try
        {
            Directory.CreateDirectory(DirectoryPath);
            string destination = Path.Combine(DirectoryPath, data.id + ".json");
            string temporary = destination + ".tmp";
            File.WriteAllText(temporary, JsonUtility.ToJson(data, true));
            if (File.Exists(destination))
                File.Replace(temporary, destination, null);
            else
                File.Move(temporary, destination);
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            Debug.LogError($"Could not save character '{data.name}': {error.Message}");
            return false;
        }
    }
}
