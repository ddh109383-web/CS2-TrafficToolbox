using System.Collections.Generic;
using Colossal.Serialization.Entities;
using Game;
using Game.Common;
using RoadLaneLock.Core;
using Unity.Entities;
namespace Game.Simulation
{
 // Lane-change rules and jam-relief directions of the city. Only storage and queries: the vehicles
 // are steered by RoadLaneLock.LaneHookSystem, which runs ahead of the game's own navigation.
 // The type name is the one the old navigation executor had, so cities saved with earlier versions
 // keep their rules (the save record is keyed by it). It never runs a job and is never scheduled.
 public partial class RoadLaneLockNavigationSystem : GameSystemBase, ISerializable, IDefaultSerializable
 {
  RuleData data=new RuleData();
  readonly HashSet<(Entity,byte)> monitorSet=new HashSet<(Entity,byte)>();
  public int RuleRevision {get;private set;}
  public int MonitorRevision {get;private set;}

  protected override void OnCreate(){base.OnCreate();Enabled=false;}
  protected override void OnUpdate(){}

  public byte DirectionMask(Entity road)=>data.Roads.TryGetValue(road,out var mask)?mask:(byte)0;
  public int SavedRoadCount=>data.Roads.Count;
  // Rules on roads that still exist: what the lane lock can act on. Read only.
  public int ProtectedRoadCount
  {
   get
   {
    int n=0;
    foreach(var pair in data.Roads)
     if(pair.Value!=0&&EntityManager.Exists(pair.Key)&&EntityManager.HasComponent<Game.Net.Edge>(pair.Key)&&!EntityManager.HasComponent<Deleted>(pair.Key))n++;
    return n;
   }
  }
  public void CopyProtectedRoads(List<Entity> output,bool includePending=false)
  {
   output.Clear();
   foreach(var pair in data.Roads)if(includePending||pair.Value!=0)output.Add(pair.Key);
  }
  // Turn one direction of a road on or off; the entry goes when its last direction does.
  public void SetRule(Entity road,byte direction,bool enable)
  {
   if(road==Entity.Null||(direction&3)==0)return;
   byte previous=DirectionMask(road);
   byte mask=(byte)(enable?previous|direction:previous&~direction);
   if(mask==previous)return;
   if(mask!=0)data.Roads[road]=mask;else data.Roads.Remove(road);
   RuleRevision++;
  }
  // Clears only the lane-change rules; jam relief and lane bans stay.
  public void ClearLaneRules(){if(data.Roads.Count==0)return;data.Roads.Clear();RuleRevision++;}

  public IEnumerable<Entity> MonitoredRoads{get{foreach(var m in data.Monitors)yield return m.Road;}}
  public bool Monitoring(Entity road,byte direction)=>monitorSet.Contains((road,direction));
  public void SetMonitoring(Entity road,byte direction,bool enable)
  {
   if(road==Entity.Null||(direction!=1&&direction!=2))return;
   var key=(road,direction);
   if(enable){if(monitorSet.Add(key)){data.Monitors.Add(key);MonitorRevision++;}}
   else if(monitorSet.Remove(key)){data.Monitors.Remove(key);MonitorRevision++;}
  }

  public object CaptureRecordingState()
  {
   var roads=new List<object>();
   foreach(var pair in data.Roads)roads.Add(new{pair.Key.Index,pair.Key.Version,DirectionMask=pair.Value});
   return new{Roads=roads,Monitors=data.Monitors.Count};
  }

  public void Serialize<W>(W writer) where W:IWriter
  {RuleCodec.Write(ref writer,data,(ref W w,int v)=>w.Write(v),(ref W w,Entity e)=>w.Write(e));}
  public void Deserialize<R>(R reader) where R:IReader
  {
   var read=RuleCodec.Read(ref reader,(ref R r)=>{r.Read(out int v);return v;},(ref R r)=>{r.Read(out Entity e);return e;});
   Replace(read);
  }
  public void SetDefaults(Context context){Replace(new RuleData());}
  void Replace(RuleData next)
  {
   data=next;monitorSet.Clear();
   foreach(var m in data.Monitors)monitorSet.Add(m);
   RuleRevision++;MonitorRevision++;
  }
 }
}
