using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public enum FieldSite { Empty, Apples, Chickens, Timber, Stone, Boars, Wheat, Iron, Coal, MagicOre, Silk, Ruins, Carts, Carpenter, Forge, Leatherworks, CharcoalPit, Mill }

    [CreateAssetMenu(menuName = "Game Foundation/World/Field Expedition")]
    public sealed class FieldExpedition : ScriptableObject
    {
        [Serializable] public class Source
        {
            public FieldSite site;
            public GameObject[] variants;
        }
        [Header("Префабы гексов, от бедного к богатому. У мастерских: сломанная, целая")]
        public Source[] sources;
        [Header("Вероятности на кольцах со второго по десятое")]
        [SerializeField, Range(0f, 1f)] private double baseSpecialtyChance = .08;
        [SerializeField, Range(0f, 1f)] private double outerRingBonus = .43;
        [SerializeField, Range(0f, 1f)] private double maximumDangerBonus = .24;
        [SerializeField, Range(0f, 1f)] private double localSpecialtyChance = .78;
        [SerializeField, Range(0f, 1f)] private double emptyChance = .09;
        [SerializeField, Range(0f, 1f)] private double workshopChance = .05;
        [SerializeField, Range(0f, 1f)] private double cartChance = .03;
        [Header("Мастерские и разведка")]
        [Range(0,1)] public float brokenWorkshopChance = .5f;
        public GameFoundation.Base.BuildingUpgradeCatalog.Level buildingSurveyPrice;
        private static FieldExpedition settings;
        public static FieldExpedition Settings => settings!=null?settings:settings=Resources.Load<FieldExpedition>("World/Field Expedition");
        public static readonly string[] ResourceIds = { "Apple","Meat","Wood","Stone","Wheat","Hide","SilkWeb","IronOre","Coal","MagicOre","IronIngot","Leather","Cart" };
        public static readonly FieldSite[] Workshops = {FieldSite.Carpenter,FieldSite.Forge,FieldSite.Leatherworks,FieldSite.CharcoalPit,FieldSite.Mill};
        static readonly FieldSite[] sectors = {FieldSite.Iron,FieldSite.Coal,FieldSite.MagicOre,FieldSite.Silk,FieldSite.Ruins,FieldSite.Wheat};
        static readonly FieldSite[] start = {FieldSite.Apples,FieldSite.Chickens,FieldSite.Apples,FieldSite.Timber,FieldSite.Timber,FieldSite.Stone};
        public const int Rings = 10;
        public static int Seed
        {
            get
            {
                int day=DayCycleService.Instance?.Day ?? 1;
                if(GameFoundation.Saves.SaveSlotPrefs.GetInt("field.map.day")!=day)
                {
                    GameFoundation.Saves.SaveSlotPrefs.SetInt("field.map.seed",UnityEngine.Random.Range(1,int.MaxValue));
                    GameFoundation.Saves.SaveSlotPrefs.SetInt("field.map.day",day);
                }
                return GameFoundation.Saves.SaveSlotPrefs.GetInt("field.map.seed",1);
            }
        }
        public static int Danger => Mathf.Clamp(GameFoundation.Saves.SaveSlotPrefs.GetInt("field.danger",1),1,6);
        public static void SetDanger(int value) => GameFoundation.Saves.SaveSlotPrefs.SetInt("field.danger",Mathf.Clamp(value,1,6));
        public static string Name(FieldSite kind) => GameFoundation.Localization.GameText.Get(kind switch {
            FieldSite.Carpenter=>"Столярный цех",FieldSite.Forge=>"Кузница",FieldSite.Leatherworks=>"Кожевенная мастерская",
            FieldSite.CharcoalPit=>"Яма углежога",FieldSite.Mill=>"Мельница",_=>kind.ToString()});
        public static string IconId(FieldSite kind) => kind switch {FieldSite.Carpenter=>"Board",FieldSite.Forge=>"Sword",FieldSite.Leatherworks=>"Leather",FieldSite.CharcoalPit=>"Coal",_=>"Flour"};
        public static string WorkshopId(FieldSite kind) => kind switch {FieldSite.Carpenter=>"blacksmith",FieldSite.Forge=>"craft_smithy",FieldSite.Leatherworks=>"craft_leather_shop",FieldSite.CharcoalPit=>"craft_charcoal_pit",_=>"field_mill"};

        public Sprite BuildingSprite(FieldSite site)
        {
            var source=sources.First(s=>s.site==site);
            return source.variants[1].GetComponent<FieldWorkshop>().production.GetComponent<SpriteRenderer>().sprite;
        }
        public readonly struct Tile
        {
            public readonly int Ring, Index; public readonly FieldSite Site; public readonly GameObject Prefab;
            public Tile(int ring,int index,FieldSite site,GameObject prefab) {Ring=ring;Index=index;Site=site;Prefab=prefab;}
        }
        public List<Tile> Generate(int seed,int danger)
        {
            var random = new System.Random(seed);
            var districts = sectors.OrderBy(_=>random.Next()).ToArray();
            var inner = start.OrderBy(_=>random.Next()).ToArray();
            var catalog = sources.ToDictionary(s=>s.site,s=>s.variants);
            var tiles = new List<Tile>(330);
            double risk = (Mathf.Clamp(danger,1,6)-1)/5d, rotation=random.NextDouble()*6;
            Tile Make(int ring,int index,FieldSite site)
            {
                GameObject prefab=null;
                if(catalog.TryGetValue(site,out var variants) && variants.Length>0)
                {
                    int variant;
                    if(Workshops.Contains(site)) variant=random.NextDouble()<brokenWorkshopChance?0:1;
                    else if(site==FieldSite.Ruins) variant=random.Next(variants.Length);
                    else variant=(int)((.42*random.NextDouble()+.44*(ring-1)/9+.14*risk)*variants.Length);
                    prefab=variants[Math.Min(variant,variants.Length-1)];
                }
                return new Tile(ring,index,site,prefab);
            }
            for(int ring=1;ring<=Rings;ring++) for(int index=0;index<6*ring;index++)
            {
                if(ring==1){tiles.Add(Make(ring,index,inner[index]));continue;}
                double depth=(ring-1)/9d, roll=random.NextDouble();
                var district=districts[(int)Math.Floor(index/(double)ring+rotation+6+(random.NextDouble()-.5)*.7)%6];
                double specialized = Math.Min(1 - emptyChance - workshopChance - cartChance,
                    baseSpecialtyChance + outerRingBonus * depth + maximumDangerBonus * risk);
                FieldSite site;
                if(roll<specialized)site=random.NextDouble()<localSpecialtyChance?district:districts[random.Next(6)];
                else if(roll<specialized+emptyChance)site=FieldSite.Empty;
                else if(roll<specialized+emptyChance+workshopChance)site=Workshops[random.Next(Workshops.Length)];
                else if(roll<specialized+emptyChance+workshopChance+cartChance)site=FieldSite.Carts;
                else {double p=random.NextDouble();site=p<.29?FieldSite.Apples:p<.43?FieldSite.Chickens:p<.49?FieldSite.Boars:p<.79?FieldSite.Timber:FieldSite.Stone;}
                tiles.Add(Make(ring,index,site));
            }
            // Three sites of every searchable kind keep all survey ranks truthful even on sparse seeds.
            foreach(var site in sectors.Concat(Workshops).Concat(new[]{FieldSite.Boars,FieldSite.Carts}))
            {
                int missing=3-tiles.Count(t=>t.Site==site);
                if(missing<=0)continue;
                foreach(int i in Enumerable.Range(6,tiles.Count-6).Where(i=>tiles[i].Site is FieldSite.Empty or FieldSite.Timber or FieldSite.Stone)
                    .OrderBy(_=>random.Next()).Take(missing).ToArray())
                    tiles[i]=Make(tiles[i].Ring,tiles[i].Index,site);
            }
            // The first field-crafting lesson must be reachable before the player can survey buildings.
            if(!tiles.Any(t=>t.Ring==2 && t.Site==FieldSite.Carpenter))
            {
                int index = Enumerable.Range(6,12).Where(i=>tiles[i].Site is FieldSite.Timber or FieldSite.Stone or FieldSite.Empty or FieldSite.Apples or FieldSite.Chickens)
                    .OrderBy(_=>random.Next()).DefaultIfEmpty(-1).First();
                if (index >= 0) tiles[index] = Make(2,tiles[index].Index,FieldSite.Carpenter);
                else
                {
                    int outer = tiles.FindIndex(t=>t.Ring>2 && t.Site==FieldSite.Carpenter);
                    int innerIndex = random.Next(6,18);
                    var previous = tiles[innerIndex];
                    var carpenter = tiles[outer];
                    tiles[innerIndex] = new Tile(2,previous.Index,carpenter.Site,carpenter.Prefab);
                    tiles[outer] = new Tile(carpenter.Ring,carpenter.Index,previous.Site,previous.Prefab);
                }
            }
            // A real source is needed for every scouting rank, including crafted salvage in ruins.
            foreach(var id in new[]{"IronIngot","Leather"})
            {
                var resource=ResourceCatalog.Find(id);
                var eligible=catalog[FieldSite.Ruins].Where(v=>Reconnaissance.Produces(v,resource)).ToArray();
                if(eligible.Length==0)continue;
                int need=3-tiles.Count(t=>t.Site==FieldSite.Ruins && eligible.Contains(t.Prefab));
                if(need<=0)continue;
                foreach(int i in Enumerable.Range(18,tiles.Count-18).Where(i=>tiles[i].Site is FieldSite.Empty or FieldSite.Timber or FieldSite.Stone)
                    .OrderBy(_=>random.Next()).Take(need).ToArray())
                    tiles[i]=new Tile(tiles[i].Ring,tiles[i].Index,FieldSite.Ruins,eligible[random.Next(eligible.Length)]);
            }
            return tiles;
        }

        public void Populate(HexMapGenerator grid,HexBlocker[] hexes,int seed,int danger)
        {
            var rings=Enumerable.Range(1,Rings).Select(i=>grid.OrderedRingHexes(hexes,i)).ToArray();
            var tiles=Generate(seed,danger);
            foreach(var tile in tiles)
            {
                var hex=rings[tile.Ring-1][tile.Index];
                if(hex==null)continue;
                var dangerSource = tile.Prefab!=null ? tile.Prefab.GetComponentInChildren<DangerSource>(true) : null;
                hex.AssignContent(tile.Prefab,dangerSource!=null ? dangerSource.dangerLevel : 0,false);
                hex.HasAbandonedCart=tile.Site==FieldSite.Carts;
                hex.FieldSite=tile.Site;
            }
            Reconnaissance.MarkField(rings);
        }
    }
}
