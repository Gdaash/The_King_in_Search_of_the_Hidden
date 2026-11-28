using System.Collections.Generic;
using UnityEngine;

namespace GameFoundation.MetaProgression
{
    public static class WorldCasualties
    {
        private static readonly Dictionary<ResourceType,int> dead=new(), missing=new();
        private static readonly HashSet<int> deaths=new();
        private static bool active;
        public sealed class Promotion
        {
            public string id, type;
            public int before, after;
            public bool died;
            public bool didNotReturn;
        }
        private static readonly Dictionary<string, Promotion> promotions = new();
        public static IEnumerable<Promotion> Promotions => promotions.Values;
        public static bool HasPromotions => promotions.Count > 0;
        public static void Promoted(MilitaryProfile profile, int before, int after)
        {
            if (!active || profile == null || after <= before) return;
            if (promotions.TryGetValue(profile.id, out var previous)) previous.after = after;
            else promotions[profile.id] = new Promotion { id = profile.id, type = profile.type, before = before, after = after };
        }
        public static event System.Action<ResourceType, Vector3, float> AllyDied;
        public static IReadOnlyDictionary<ResourceType,int> Dead=>dead;
        public static IReadOnlyDictionary<ResourceType,int> Missing=>missing;
        public static bool HasLosses=>dead.Count>0||missing.Count>0;
        internal static int PeopleKilled
        {
            get
            {
                int count = 0;
                foreach (var loss in dead)
                    if (loss.Key.isHumanResource || loss.Key.isMilitaryUnit) count += loss.Value;
                return count;
            }
        }
        public static void Begin(){dead.Clear();missing.Clear();deaths.Clear();promotions.Clear();active=true;}
        public static void End()=>active=false;
        public static void Death(ResourceType type,GameObject unit)
        {
            if(!active||type==null||unit==null||!deaths.Add(unit.GetEntityId().GetHashCode()))return;
            dead.TryGetValue(type,out int count);dead[type]=count+1;
            var profile = unit.GetComponent<MilitaryExperience>()?.Profile;
            if (profile != null && promotions.TryGetValue(profile.id, out var promotion)) { promotion.died = true; promotion.didNotReturn = false; }
            SpriteRenderer body = unit.GetComponent<Health>()?.BodyRenderer;
            if (body == null) body = unit.GetComponentInChildren<SpriteRenderer>();
            AllyDied?.Invoke(type, unit.transform.position, body != null ? body.bounds.size.y : .5f);
        }
        public static void DidNotReturn(ResourceType type,int count,MilitaryProfile profile=null)
        {
            if(!active||type==null||count<=0)return;
            missing.TryGetValue(type,out int before);missing[type]=before+count;
            if(profile!=null&&promotions.TryGetValue(profile.id,out var promotion)&&!promotion.died)promotion.didNotReturn=true;
        }
        // Called only after a resident has been removed from its workplace, so each loss is settled once.
        public static void WorkplaceDeath(ResourceType type, Vector3 position)
        {
            if (!active || type == null) return;
            dead.TryGetValue(type, out int before);
            dead[type] = before + 1;
            AllyDied?.Invoke(type, position, .5f);
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset(){Begin();End();}
    }
    public sealed class WorldLossIdentity:MonoBehaviour
    {
        public ResourceType resource;
        public void RecordDeath()=>WorldCasualties.Death(resource,gameObject);
    }
}
