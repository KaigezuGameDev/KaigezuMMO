using UnityEngine;
using Slot = EquipmentLoadout.Slot;

public sealed class ModularArmorVisual : MonoBehaviour
{
    [SerializeField] private GameObject helmet;
    [SerializeField] private GameObject hair;
    [SerializeField] private GameObject chest;
    [SerializeField] private GameObject gloves;
    [SerializeField] private GameObject belt;
    [SerializeField] private GameObject legs;
    [SerializeField] private GameObject boots;
    private bool showHair = true;

    public void SetAppearance(string appearance)
    {
        showHair = appearance != "shaved";
        hair.SetActive(showHair && !helmet.activeSelf);
    }

    public void SetEquipped(Slot slot, bool equipped)
    {
        switch (slot)
        {
            case Slot.Helmet:
                helmet.SetActive(equipped);
                hair.SetActive(showHair && !equipped);
                break;
            case Slot.Chest:
                chest.SetActive(equipped);
                break;
            case Slot.Gloves:
                gloves.SetActive(equipped);
                break;
            case Slot.Belt:
                belt.SetActive(equipped);
                break;
            case Slot.Legs:
                legs.SetActive(equipped);
                break;
            case Slot.Boots:
                boots.SetActive(equipped);
                break;
        }
    }
}
