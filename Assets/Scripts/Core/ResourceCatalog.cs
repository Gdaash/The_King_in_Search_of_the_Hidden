using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Direct resource references with stable IDs for saved data.</summary>
public static class ResourceCatalog
{
    internal static readonly string[] EquipmentResources = { "Sword", "LeatherArmor", "Bow", "IronArmor", "Spear", "Crossbow", "Sling" };
    private static readonly string[] ExpeditionMaterials = { "IronOre", "IronIngot", "Hide", "Leather", "Coal", "SilkWeb", "Wheat", "Flour" };
    internal static readonly string[] CraftResources = ExpeditionMaterials.Concat(new[] { "Board" }).ToArray();
    internal static readonly string[] FoodResources = { "Apple", "Meat", "Bread" };
    private static readonly string[] ExpeditionCargoIds = { "Apple", "Meat", "Bread", "Stone", "Wood", "MagicOre" };

    internal static IEnumerable<ResourceType> ExpeditionCargo =>
        ExpeditionCargoIds.Concat(EquipmentResources).Concat(ExpeditionMaterials)
            .Select(Find).Where(resource => resource != null && resource.defaultCarrySprite != null);

    // Berry is the historic asset ID used by food costs, quests and the HUD.
    internal static bool IsFoodGroup(ResourceType type) => type != null && type.Id == "Berry";
    internal static bool Matches(string requirement, string item) => requirement == item ||
        requirement == "Berry" && Array.IndexOf(FoodResources, item) >= 0;
    internal static bool Matches(ResourceType requirement, ResourceType item) =>
        requirement == item || IsFoodGroup(requirement) && item != null && Matches(requirement.Id, item.Id);

    private static IReadOnlyList<ResourceType> all;
    public static IReadOnlyList<ResourceType> All => all ??= (ProjectReferences.Instance != null ? ProjectReferences.Instance.resources : Array.Empty<ResourceType>()).OrderBy(item => item.Id).ToArray();
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Reset() => all = null;
    public static ResourceType Find(string id) => All.FirstOrDefault(item => item != null && item.Id == id);
}
