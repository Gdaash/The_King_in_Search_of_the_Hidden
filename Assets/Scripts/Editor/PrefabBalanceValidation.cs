#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using GameFoundation.Base;
using UnityEditor;
using UnityEngine;

public static class PrefabBalanceValidation
{
    [MenuItem("Tools/Those UnderHex/Balance/Validate prefab settings")]
    public static void Validate()
    {
        var references=AssetDatabase.LoadAssetAtPath<ProjectReferences>("Assets/Resources/Project References.asset");
        var errors=new List<string>();var ids=new HashSet<string>();var recipes=new HashSet<string>();var improvements=new HashSet<EquipmentKind>();
        foreach(var prefab in references.balancePrefabs)
        {
            if(prefab==null){errors.Add("Missing prefab reference");continue;}
            foreach(var entity in prefab.GetComponentsInChildren<EntityBalanceSettings>(true))
            {
                if(string.IsNullOrEmpty(entity.entityId)||!ids.Add(entity.entityId))errors.Add("Missing or duplicate entity ID: "+entity.entityId);
                void Cost(BuildingUpgradeCatalog.Level price)
                {
                    if(price==null)return;
                    if(price.costA<0||price.costB<0||price.costA>0&&price.resourceA==null||price.costB>0&&price.resourceB==null)errors.Add(entity.entityId+": invalid construction / level price");
                }
                Cost(entity.building?.constructionCost);
                if(entity.building?.levels!=null)foreach(var price in entity.building.levels)Cost(price);
                foreach(var price in entity.trainingPrices)Cost(price);
                foreach(var recipe in entity.recipes)
                    if(string.IsNullOrEmpty(recipe.id)||!recipes.Add(recipe.id)||recipe.input==null||recipe.output==null||recipe.inputAmount<1||recipe.outputAmount<1||recipe.secondaryAmount<0||recipe.secondaryAmount>0&&recipe.secondaryInput==null||recipe.baseSuccessPercent<0||recipe.baseSuccessPercent>100||recipe.seconds<=0)
                        errors.Add(entity.entityId+": invalid recipe "+recipe.id);
                foreach(var improvement in entity.improvements)
                    if(!improvements.Add(improvement.equipment)||improvement.resource==null||improvement.prices==null||improvement.prices.Any(p=>p<0)||improvement.percentPerLevel<0)errors.Add(entity.entityId+": invalid improvement "+improvement.equipment);
                foreach(var recruit in entity.recruits)
                    if(recruit.warrior==null||recruit.weaponAmount<0||recruit.armorAmount<0)errors.Add(entity.entityId+": invalid recruitment");
                if(entity.entityId=="magic_library")
                {
                    var r=entity.ring;
                    if(r==null||r.editPrices.Length!=3||r.editRisks.Length!=3||r.qualityPrices.Length!=4||r.qualityRiskMultipliers.Length!=5||r.slotPrices.Length!=5||r.minimumOpeningPairs.Length!=4||r.maximumOpeningPairs.Length!=4||r.crystalDust.Length!=3)errors.Add("Invalid ring price / risk table dimensions");
                }
            }
        }
        string report=errors.Count==0?$"PASS: {references.balancePrefabs.Length} prefabs, {ids.Count} entities, {recipes.Count} recipes, {improvements.Count} improvements":string.Join("\n",errors);
        System.IO.Directory.CreateDirectory("Logs/prefab-balance-20261124");System.IO.File.WriteAllText("Logs/prefab-balance-20261124/authoring-validation.txt",report);
        if(errors.Count>0)throw new InvalidOperationException(report);
        Debug.Log(report);
    }
}
#endif
