using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class EquipmentLoadout
{
    public enum Slot { Helmet, Gloves, Chest, Belt, Legs, Boots, Necklace, Earring, Ring, Bracers, Weapon, Bag, Inventory, Catalyst }
    public const int MaxCapacity = 24;

    public sealed class Item
    {
        public string BaseName { get; }
        public string Name => Level > 0 ? $"{BaseName} +{Level}" : BaseName;
        public string Id { get; }
        private readonly ItemQuality baseQuality;
        public ItemQuality Grade => CanTemper ? ItemTempering.Quality(Level) : baseQuality;
        public string Quality => ItemTempering.Name(Grade);
        public Color QualityColor => ItemTempering.Color(Grade);
        public Sprite Icon { get; }
        public Slot Fits { get; }
        public int Capacity { get; }
        public bool CanTemper => Fits is Slot.Helmet or Slot.Chest or Slot.Belt or Slot.Gloves or Slot.Legs or Slot.Weapon or Slot.Boots;
        public int Level { get; internal set; }
        public int Progress { get; internal set; }
        public int Count { get; internal set; } = 1;

        public Item(string id, string name, ItemQuality quality, Sprite icon, Slot fits, int capacity = 0)
        {
            Id = id;
            BaseName = name;
            baseQuality = quality;
            Icon = icon;
            Fits = fits;
            Capacity = capacity;
        }

        public Item Create(CharacterSave.ItemState state = null)
        {
            var item = new Item(Id, BaseName, baseQuality, Icon, Fits, Capacity);
            if (state == null)
                return item;
            item.Level = CanTemper ? Mathf.Clamp(state.level, 0, ItemTempering.MaxLevel) : 0;
            item.Progress = CanTemper && item.Level < ItemTempering.MaxLevel ? Mathf.Clamp(state.progress, 0, ItemTempering.Complete - 1) : 0;
            item.Count = Fits == Slot.Catalyst ? Mathf.Max(1, state.count) : 1;
            return item;
        }

        public CharacterSave.ItemState Capture() => new() { level = Level, progress = Progress, count = Count };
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

    public EquipmentLoadout(Sprite swordIcon, Sprite bagIcon, bool includeBerserkerArmor = false, Sprite catalystIcon = null)
    {
        Sword = Register(new Item("berserker-greatsword", "Двуручный меч яростного берсерка", ItemQuality.Fine, swordIcon, Slot.Weapon));
        Weapon.Content = Sword.Create();
        for (int i = 0; i < inventory.Length; i++)
            inventory[i] = new Cell(Slot.Inventory);
        standardBag = Register(new Item("standard-bag", "Стандартная сумка", ItemQuality.Fine, bagIcon, Slot.Bag, 16));
        EquippedBag.Content = standardBag.Create();
        inventory[0].Content = Register(new Item("large-bag", "Вместительная сумка", ItemQuality.Uncommon, bagIcon, Slot.Bag, MaxCapacity)).Create();
        foreach (ItemQuality quality in Enum.GetValues(typeof(ItemQuality)))
            Register(new Item("catalyst-" + (int)quality, ItemTempering.CatalystName(quality), quality, catalystIcon, Slot.Catalyst));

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
        berserkerArmor.TryGetValue(cell.Type, out Item item) && cell.Content?.Id == item.Id;

    private void AddArmor(Slot slot, string name)
    {
        Sprite icon = Resources.Load<Sprite>("EquipmentSlotIcons/" + slot);
        var item = Register(new Item("berserker-" + slot.ToString().ToLowerInvariant(),
            name + " яростного берсерка", ItemQuality.Fine, icon, slot));
        berserkerArmor.Add(slot, item);
        FirstFreeCell().Content = item.Create();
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
            if (string.Equals(item.BaseName, name, StringComparison.OrdinalIgnoreCase) ||
                (item.Fits == Slot.Catalyst && string.Equals(name, $"Катализатор ({item.Quality})", StringComparison.OrdinalIgnoreCase)) ||
                (item.Fits == Slot.Catalyst && item.Grade == ItemQuality.Fine && string.Equals(name, "Катализатор", StringComparison.OrdinalIgnoreCase)))
            {
                match = item;
                break;
            }
        }
        if (match == null)
            return "Предмет не найден.";
        if (match.Fits == Slot.Catalyst && count > 0)
        {
            int stackIndex = Array.FindIndex(inventory, 0, Capacity, cell => cell.Content?.Id == match.Id);
            Cell destination = stackIndex >= 0 ? inventory[stackIndex] : FirstFreeCell();
            if (destination == null)
                return "Сумка заполнена.";
            long total = (long)(destination.Content?.Count ?? 0) + count;
            if (total > int.MaxValue)
                return "Слишком много катализаторов.";
            destination.Content ??= match.Create();
            destination.Content.Count = (int)total;
            Changed?.Invoke();
            return null;
        }
        int free = 0;
        for (int i = 0; i < Capacity; i++)
            if (inventory[i].Content == null)
                free++;
        if (count < 1 || count > free)
            return $"Свободных ячеек в сумке: {free}.";
        for (int i = 0; i < count; i++)
            FirstFreeCell().Content = match.Create();
        Changed?.Invoke();
        return null;
    }

    public void RestoreInventory(string[] items, CharacterSave.ItemState[] states)
    {
        EquippedBag.Content ??= standardBag.Create();
        for (int i = 0; i < inventory.Length; i++)
            inventory[i].Content = i < items.Length
                ? FindItem(items[i])?.Create(states != null && i < states.Length ? states[i] : null)
                : null;
    }

    public string Temper(Cell equipment, Cell catalyst, Func<bool> save, int roll, out bool instant)
    {
        instant = false;
        Item item = equipment?.Content;
        Item reagent = catalyst?.Content;
        if (item == null || !item.CanTemper || !IsAvailable(equipment))
            return "Выбери снаряжение.";
        if (item.Level >= ItemTempering.MaxLevel)
            return "Достигнут максимальный уровень +25.";
        if (reagent?.Fits != Slot.Catalyst || !IsAvailable(catalyst) || reagent.Grade != item.Grade)
            return $"Нужен катализатор качества «{item.Quality}».";
        int level = item.Level;
        int progress = item.Progress;
        bool proc = roll < ItemTempering.InstantChance(item.Grade);
        item.Progress = proc ? ItemTempering.Complete : item.Progress + ItemTempering.Step(item.Grade);
        if (item.Progress >= ItemTempering.Complete)
        {
            item.Level++;
            item.Progress = 0;
        }
        if (--reagent.Count == 0)
            catalyst.Content = null;
        if (!save())
        {
            item.Level = level;
            item.Progress = progress;
            catalyst.Content = reagent;
            reagent.Count++;
            return "Сохранить закалку не удалось.";
        }
        instant = proc;
        return null;
    }

    public Cell FirstFreeCell()
    {
        for (int i = 0; i < Capacity; i++)
            if (inventory[i].Content == null)
                return inventory[i];
        return null;
    }

    public bool TryDiscard(Cell cell, Item expected, Func<bool> save)
    {
        if (cell?.Type != Slot.Inventory || expected == null || cell.Content != expected || !IsAvailable(cell))
            return false;

        cell.Content = null;
        if (!save())
        {
            cell.Content = expected;
            return false;
        }

        Changed?.Invoke();
        return true;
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
