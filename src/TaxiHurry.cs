using System.Collections.Generic;
using Game;
using Game.Common;
using Game.Creatures;
using Game.Net;
using Game.Simulation;
using Game.Tools;
using Game.Vehicles;
using Unity.Burst;
using Unity.Burst.Intrinsics;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;
using NetFlags=Game.Net.CarLaneFlags;

namespace RoadLaneLock
{
 // People boarding a taxi that stands on a monitored road run to it. The game only makes people run for
 // public transport past its departure time; a taxi waits in the lane for as long as they take to walk.
 // The game clears the run flag itself when they get in or give up.
 // A system of its own: it writes Human, and sharing the lane hook would make all people wait for that job.
 public partial class TaxiHurrySystem:GameSystemBase
 {
  public struct Hurried{public Entity Taxi,Lane,Person;}

  [BurstCompile]
  struct HurryJob:IJobChunk
  {
   [ReadOnly] public EntityTypeHandle EntityType;
   [ReadOnly] public ComponentTypeHandle<Taxi> TaxiType;
   [ReadOnly] public ComponentTypeHandle<CarCurrentLane> LaneType;
   [ReadOnly] public BufferTypeHandle<Passenger> PassengerType;
   [ReadOnly] public BufferTypeHandle<ServiceDispatch> DispatchType;
   [ReadOnly] public ComponentLookup<Owner> Owners;
   [ReadOnly] public ComponentLookup<EdgeLane> EdgeLanes;
   [ReadOnly] public ComponentLookup<Game.Net.CarLane> CarLanes;
   [ReadOnly] public ComponentLookup<TaxiRequest> Requests;
   [ReadOnly] public ComponentLookup<RideNeeder> RideNeeders;
   [ReadOnly] public ComponentLookup<HumanCurrentLane> Walking;
   [ReadOnly] public BufferLookup<GroupCreature> Groups;
   [ReadOnly] public NativeParallelHashMap<Entity,byte> Monitors;
   public ComponentLookup<Human> Humans;
   public NativeQueue<Hurried> Log;

   public void Execute(in ArchetypeChunk chunk,int unfilteredChunkIndex,bool useEnabledMask,in v128 chunkEnabledMask)
   {
    var entities=chunk.GetNativeArray(EntityType);
    var taxis=chunk.GetNativeArray(ref TaxiType);
    var lanes=chunk.GetNativeArray(ref LaneType);
    var passengers=chunk.GetBufferAccessor(ref PassengerType);
    var dispatches=chunk.GetBufferAccessor(ref DispatchType);
    for(int i=0;i<entities.Length;i++)
    {
     if((taxis[i].m_State&TaxiFlags.Boarding)==0||!Monitored(lanes[i].m_Lane))continue;
     foreach(var p in passengers[i])Run(entities[i],lanes[i].m_Lane,p.m_Passenger);
     // Whoever called the taxi and has not started to board yet, with their group.
     if((taxis[i].m_State&TaxiFlags.Dispatched)==0||dispatches[i].Length==0)continue;
     var request=dispatches[i][0].m_Request;
     if(!Requests.TryGetComponent(request,out var r)||!RideNeeders.TryGetComponent(r.m_Seeker,out var ride)||ride.m_RideRequest!=request)continue;
     Run(entities[i],lanes[i].m_Lane,r.m_Seeker);
     if(Groups.TryGetBuffer(r.m_Seeker,out var group))foreach(var g in group)Run(entities[i],lanes[i].m_Lane,g.m_Creature);
    }
   }

   // Same lanes as LaneHookSystem.HookJob.Monitored.
   bool Monitored(Entity lane)
   {
    if(!Owners.TryGetComponent(lane,out var owner)||!Monitors.TryGetValue(owner.m_Owner,out var mask))return false;
    if(!EdgeLanes.TryGetComponent(lane,out var edge)||!CarLanes.TryGetComponent(lane,out var car)||(car.m_Flags&(NetFlags.SideConnection|NetFlags.Twoway))!=0)return false;
    return (mask&Core.NavigationSafety.Direction(edge.m_EdgeDelta.x,edge.m_EdgeDelta.y))!=0;
   }

   void Run(Entity taxi,Entity lane,Entity person)
   {
    // Seated people have no lane of their own; those at the door are about to have the flag cleared.
    if(!Walking.TryGetComponent(person,out var at)||(at.m_Flags&CreatureLaneFlags.EndReached)!=0)return;
    if(!Humans.TryGetComponent(person,out var human)||(human.m_Flags&HumanFlags.Run)!=0)return;
    human.m_Flags|=HumanFlags.Run;Humans[person]=human;
    Log.Enqueue(new Hurried{Taxi=taxi,Lane=lane,Person=person});
   }
  }

  RoadLaneLockNavigationSystem rules;
  LaneHookSystem hook;
  EntityQuery query;
  NativeParallelHashMap<Entity,byte> monitors;
  NativeQueue<Hurried> log;
  JobHandle job;
  int revision=-1;

  public override int GetUpdateInterval(SystemUpdatePhase phase)=>16;

  protected override void OnCreate()
  {
   base.OnCreate();
   rules=World.GetOrCreateSystemManaged<RoadLaneLockNavigationSystem>();
   hook=World.GetOrCreateSystemManaged<LaneHookSystem>();
   monitors=new NativeParallelHashMap<Entity,byte>(16,Allocator.Persistent);
   log=new NativeQueue<Hurried>(Allocator.Persistent);
   query=GetEntityQuery(ComponentType.ReadOnly<Taxi>(),ComponentType.ReadOnly<CarCurrentLane>(),ComponentType.ReadOnly<Passenger>(),ComponentType.ReadOnly<ServiceDispatch>(),
    ComponentType.Exclude<Deleted>(),ComponentType.Exclude<Temp>());
  }

  protected override void OnDestroy()
  {
   job.Complete();
   if(monitors.IsCreated)monitors.Dispose();
   if(log.IsCreated)log.Dispose();
   base.OnDestroy();
  }

  protected override void OnUpdate()
  {
   job.Complete();
   while(log.TryDequeue(out var h))
   {
    if(!EntityManager.Exists(h.Lane)||!EntityManager.HasComponent<Owner>(h.Lane))continue;
    Diagnostics.Event("taxiHurry",new{Taxi=h.Taxi.Index+"/"+h.Taxi.Version,Person=h.Person.Index+"/"+h.Person.Version,RoadId=EntityManager.GetComponentData<Owner>(h.Lane).m_Owner.Index,Result="跑着上车"});
   }
   // The lane hook is off while rules are paused.
   if(!hook.Enabled)return;
   if(revision!=rules.MonitorRevision)
   {
    revision=rules.MonitorRevision;monitors.Clear();
    foreach(var road in new HashSet<Entity>(rules.MonitoredRoads))
     monitors.TryAdd(road,(byte)((rules.Monitoring(road,1)?1:0)|(rules.Monitoring(road,2)?2:0)));
   }
   if(monitors.Count()==0)return;
   job=JobChunkExtensions.Schedule(new HurryJob
   {
    EntityType=GetEntityTypeHandle(),
    TaxiType=GetComponentTypeHandle<Taxi>(true),
    LaneType=GetComponentTypeHandle<CarCurrentLane>(true),
    PassengerType=GetBufferTypeHandle<Passenger>(true),
    DispatchType=GetBufferTypeHandle<ServiceDispatch>(true),
    Owners=GetComponentLookup<Owner>(true),
    EdgeLanes=GetComponentLookup<EdgeLane>(true),
    CarLanes=GetComponentLookup<Game.Net.CarLane>(true),
    Requests=GetComponentLookup<TaxiRequest>(true),
    RideNeeders=GetComponentLookup<RideNeeder>(true),
    Walking=GetComponentLookup<HumanCurrentLane>(true),
    Groups=GetBufferLookup<GroupCreature>(true),
    Monitors=monitors,
    Humans=GetComponentLookup<Human>(false),
    Log=log
   },query,Dependency);
   Dependency=job;
  }
 }
}
