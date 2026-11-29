using System;
using UnityEngine;

public sealed class EquipmentLoadout
{
    public enum Slot { Helmet, Shoulders, Chest, Belt, Legs, Boots, Necklace, Earring, Ring, Bracers, Weapon, Bag }

    public sealed class Item
    {
        public string Name { get; }
        public string Quality { get; }
        public Color QualityColor { get; }
        public Sprite Icon { get; }
        public Slot Fits { get; }

        public Item(string name, string quality, Color qualityColor, Sprite icon, Slot fits)
        {
            Name = name;
            Quality = quality;
            QualityColor = qualityColor;
            Icon = icon;
            Fits = fits;
        }
    }

    public sealed class Cell
    {
        public Slot Type { get; }
        public Item Content { get; internal set; }

        public Cell(Slot type) => Type = type;
        public bool Accepts(Item item) => item == null || Type == Slot.Bag || Type == item.Fits;
    }

    public Cell Weapon { get; } = new(Slot.Weapon);
    public Cell BagCell { get; } = new(Slot.Bag);
    public Item Sword { get; }
    public event Action Changed;

    public EquipmentLoadout(Sprite swordIcon)
    {
        Sword = new Item("Двуручный меч яростного берсерка", "Добротный",
            new Color32(119, 220, 129, 255), swordIcon, Slot.Weapon);
        Weapon.Content = Sword;
    }

    public bool TryTransfer(Cell source, Cell destination)
    {
        if (source == null || destination == null || source == destination || source.Content == null ||
            !destination.Accepts(source.Content) || !source.Accepts(destination.Content))
            return false;

        (source.Content, destination.Content) = (destination.Content, source.Content);
        Changed?.Invoke();
        return true;
    }
}
