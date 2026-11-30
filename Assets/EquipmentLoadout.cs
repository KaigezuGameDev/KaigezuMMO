using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EquipmentLoadout
{
    public enum Slot { Helmet, Gloves, Chest, Belt, Legs, Boots, Necklace, Earring, Ring, Bracers, Weapon, Bag, Inventory }
    public const int MaxCapacity = 24;

    public sealed class Item
    {
        public string Name { get; }
        public string Id { get; }
        public string Quality { get; }
        public Color QualityColor { get; }
        public Sprite Icon { get; }
        public Slot Fits { get; }
        public int Capacity { get; }

        public Item(string id, string name, string quality, Color qualityColor, Sprite icon, Slot fits, int capacity = 0)
        {
            Id = id;
            Name = name;
            Quality = quality;
            QualityColor = qualityColor;
            Icon = icon;
            Fits = fits;
            Capacity = capacity;
        }
    }

    public sealed class Cell
    {
        public Slot Type { get; }
        public Item Content { get; internal set; }

        public Cell(Slot type) => Type = type;
        public bool Accepts(Item item) => item == null || Type == Slot.Inventory || Type == item.Fits;
    }

    public Cell Weapon { get; } = new(Slot.Weapon);
    public Cell EquippedBag { get; } = new(Slot.Bag);
    private readonly Cell[] inventory = new Cell[MaxCapacity];
    private readonly Dictionary<Slot, Item> berserkerArmor = new();
    private readonly Dictionary<string, Item> catalog = new();
    private readonly Item standardBag;
    public IReadOnlyList<Cell> Inventory => inventory;
    public int Capacity => EquippedBag.Content.Capacity;
    public Item Sword { get; }
    public event Action Changed;

    public EquipmentLoadout(Sprite swordIcon, Sprite bagIcon, bool includeBerserkerArmor = false)
    {
        Sword = Register(new Item("berserker-greatsword", "Двуручный меч яростного берсерка", "Добротный",
            new Color32(119, 220, 129, 255), swordIcon, Slot.Weapon));
        Weapon.Content = Sword;
        for (int i = 0; i < inventory.Length; i++)
            inventory[i] = new Cell(Slot.Inventory);
        standardBag = Register(new Item("standard-bag", "Стандартная сумка", "Добротный",
            new Color32(119, 220, 129, 255), bagIcon, Slot.Bag, 16));
        EquippedBag.Content = standardBag;
        inventory[0].Content = Register(new Item("large-bag", "Вместительная сумка", "Необычное",
            new Color32(105, 170, 255, 255), bagIcon, Slot.Bag, MaxCapacity));

        if (includeBerserkerArmor)
        {
            AddArmor(Slot.Helmet, "Шлем");
            AddArmor(Slot.Chest, "Нагрудник");
            AddArmor(Slot.Gloves, "Перчатки");
            AddArmor(Slot.Legs, "Штаны");
            AddArmor(Slot.Belt, "Пояс");
            AddArmor(Slot.Boots, "Ботинки");
        }
    }

    public bool IsBerserkerArmorEquipped(Cell cell) =>
        berserkerArmor.TryGetValue(cell.Type, out Item item) && cell.Content == item;

    private void AddArmor(Slot slot, string name)
    {
        Sprite icon = Resources.Load<Sprite>("EquipmentSlotIcons/" + slot);
        var item = Register(new Item("berserker-" + slot.ToString().ToLowerInvariant(),
            name + " яростного берсерка", "Добротный", new Color32(119, 220, 129, 255), icon, slot));
        berserkerArmor.Add(slot, item);
        FirstFreeCell().Content = item;
    }

    private Item Register(Item item)
    {
        catalog.Add(item.Id, item);
        return item;
    }

    public Item FindItem(string id) => !string.IsNullOrEmpty(id) && catalog.TryGetValue(id, out Item item) ? item : null;

    public string GrantItem(string name, int count)
    {
        Item match = FindItem(name);
        foreach (var item in catalog.Values)
        {
            if (string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                match = item;
                break;
            }
        }
        if (match == null)
            return "Предмет не найден.";
        int free = 0;
        for (int i = 0; i < Capacity; i++)
            if (inventory[i].Content == null)
                free++;
        if (count < 1 || count > free)
            return $"Свободных ячеек в сумке: {free}.";
        for (int i = 0; i < count; i++)
            FirstFreeCell().Content = match;
        Changed?.Invoke();
        return null;
    }

    public void RestoreInventory(string[] items)
    {
        EquippedBag.Content ??= standardBag;
        for (int i = 0; i < inventory.Length; i++)
            inventory[i].Content = i < items.Length ? FindItem(items[i]) : null;
    }

    public Cell FirstFreeCell()
    {
        for (int i = 0; i < Capacity; i++)
            if (inventory[i].Content == null)
                return inventory[i];
        return null;
    }

    public bool TryTransfer(Cell source, Cell destination)
    {
        if (source == null || destination == null || source == destination || source.Content == null ||
            !IsAvailable(source) || !IsAvailable(destination) ||
            !destination.Accepts(source.Content) || !source.Accepts(destination.Content))
            return false;

        if (source == EquippedBag || destination == EquippedBag)
        {
            Cell spare = source == EquippedBag ? destination : source;
            if (spare.Type != Slot.Inventory || spare.Content?.Fits != Slot.Bag ||
                !CanFit(spare.Content.Capacity))
                return false;
        }

        (source.Content, destination.Content) = (destination.Content, source.Content);
        if (source == EquippedBag || destination == EquippedBag)
        {
            for (int i = Capacity; i < inventory.Length; i++)
            {
                if (inventory[i].Content == null)
                    continue;
                FirstFreeCell().Content = inventory[i].Content;
                inventory[i].Content = null;
            }
        }
        Changed?.Invoke();
        return true;
    }

    private bool IsAvailable(Cell cell)
    {
        if (cell.Type != Slot.Inventory)
            return true;
        int index = Array.IndexOf(inventory, cell);
        return index >= 0 && index < Capacity;
    }

    private bool CanFit(int capacity)
    {
        int occupied = 0;
        foreach (var cell in inventory)
            if (cell.Content != null)
                occupied++;
        return occupied <= capacity;
    }
}
